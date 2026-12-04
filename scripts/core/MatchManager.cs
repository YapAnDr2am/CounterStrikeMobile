using System;
using System.Collections.Generic;
using Godot;
using Tactical5v5.Economy;
using Tactical5v5.Player;

namespace Tactical5v5.Core;

// Цикл матча: закупка → раунд → конец раунда → следующий. Награды, смена сторон, овертайм.
public partial class MatchManager : Node
{
	public MatchPhase Phase { get; private set; } = MatchPhase.Warmup;
	public int RoundNumber { get; private set; }
	public bool InOvertime { get; private set; }
	public int OvertimeNumber { get; private set; }
	// Оставшееся время текущей фазы (закупка, пауза между раундами).
	public float PhaseTimeLeft { get; private set; }
	public float RoundTimeLeft { get; private set; }
	public float LiveElapsed { get; private set; }
	public bool BombWasPlanted { get; private set; }
	// null после окончания матча означает ничью.
	public TeamId? MatchWinner { get; private set; }
	public RoundPayout LastPayout { get; private set; }
	public BombController Bomb { get; private set; }
	public EconomyManager Economy { get; } = new EconomyManager();
	public IReadOnlyList<PlayerSlot> Players => _players;

	public event Action<MatchPhase> PhaseChanged;
	public event Action<int> RoundStarted;
	public event Action<RoundPayout> RoundEnded;
	// Убийца (null — бомба), жертва, попадание, начисленные деньги.
	public event Action<PlayerSlot, PlayerSlot, HitReport, int> Kill;
	public event Action<TeamId?> MatchEnded;
	public event Action SidesSwitched;
	public event Action<string> Notice;

	private readonly List<PlayerSlot> _players = new List<PlayerSlot>();
	private readonly Dictionary<Node, PlayerSlot> _byBody = new Dictionary<Node, PlayerSlot>();
	private readonly List<(PlayerHealth health, Action<HitReport> handler)> _subscriptions =
		new List<(PlayerHealth health, Action<HitReport> handler)>();
	private readonly Dictionary<TeamSide, List<SpawnPoint>> _spawns =
		new Dictionary<TeamSide, List<SpawnPoint>>();
	private readonly int[] _score = new int[2];
	private readonly int[] _otWins = new int[2];
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();

	private bool _swapped;
	private bool _matchOver;
	private bool _pendingOvertime;
	private bool _pendingNewPeriod;
	private int _roundsInHalf;
	private int _regRounds;
	private int _roundsInPeriod;

	public override void _EnterTree()
	{
		EconomyConfig.Reload();
	}

	public override void _Ready()
	{
		_rng.Randomize();

		Bomb = new BombController();
		AddChild(Bomb);
		Bomb.Setup(this);
		Bomb.PlantCompleted += OnBombPlanted;
		Bomb.DefuseCompleted += OnBombDefused;
		Bomb.Detonated += OnBombDetonated;
	}

	public override void _ExitTree()
	{
		foreach (var sub in _subscriptions)
		{
			if (GodotObject.IsInstanceValid(sub.health))
			{
				sub.health.Damaged -= sub.handler;
			}
		}

		_subscriptions.Clear();

		if (Bomb != null && GodotObject.IsInstanceValid(Bomb))
		{
			Bomb.PlantCompleted -= OnBombPlanted;
			Bomb.DefuseCompleted -= OnBombDefused;
			Bomb.Detonated -= OnBombDetonated;
		}
	}

	// ---------- Настройка ----------

	public void SetSpawns(TeamSide side, IEnumerable<SpawnPoint> points)
	{
		_spawns[side] = new List<SpawnPoint>(points);
	}

	public PlayerSlot AddPlayer(string name, TeamId team, IMatchActor actor, bool isBot)
	{
		var slot = new PlayerSlot
		{
			Id = _players.Count,
			Name = name,
			Team = team,
			IsBot = isBot,
			Actor = actor
		};

		_players.Add(slot);
		_byBody[actor.Body] = slot;

		Action<HitReport> handler = report => OnDamaged(slot, report);
		actor.Health.Damaged += handler;
		_subscriptions.Add((actor.Health, handler));
		return slot;
	}

	// Команда A начинает за защиту, команда B за атаку. После смены сторон наоборот.
	public TeamSide SideOf(TeamId team)
	{
		bool isA = team == TeamId.A;
		bool defenders = isA != _swapped;
		return defenders ? TeamSide.CT : TeamSide.T;
	}

	public TeamId TeamOf(TeamSide side)
	{
		return SideOf(TeamId.A) == side ? TeamId.A : TeamId.B;
	}

	public int ScoreOf(TeamId team)
	{
		return _score[(int)team];
	}

	public int AliveCount(TeamSide side)
	{
		int count = 0;
		foreach (PlayerSlot p in _players)
		{
			if (p.Alive && SideOf(p.Team) == side)
			{
				count++;
			}
		}

		return count;
	}

	public void Say(string text)
	{
		Notice?.Invoke(text);
	}

	// ---------- Старт матча ----------

	public void StartMatch()
	{
		_score[0] = 0;
		_score[1] = 0;
		_otWins[0] = 0;
		_otWins[1] = 0;
		_swapped = false;
		_matchOver = false;
		_pendingOvertime = false;
		_pendingNewPeriod = false;
		_roundsInHalf = 0;
		_regRounds = 0;
		_roundsInPeriod = 0;
		RoundNumber = 0;
		InOvertime = false;
		OvertimeNumber = 0;
		MatchWinner = null;
		LastPayout = null;
		Economy.ResetStreaks();

		foreach (PlayerSlot p in _players)
		{
			p.Money = EconomyConfig.StartMoney;
			p.Kills = 0;
			p.Deaths = 0;
			p.Survived = false;
			p.Loadout.ResetToDefault(SideOf(p.Team));
		}

		SidesSwitched?.Invoke();
		BeginRound();
	}

	// ---------- Закупка ----------

	public BuyResult TryBuy(PlayerSlot slot, string itemId, out string itemName)
	{
		itemName = "";
		bool open = Phase == MatchPhase.Freeze
			|| (Phase == MatchPhase.Live && LiveElapsed <= EconomyConfig.ExtraBuyTime);

		if (!open || slot == null || !slot.Alive)
		{
			return BuyResult.WrongTime;
		}

		BuyResult result = BuyService.TryBuy(slot, SideOf(slot.Team), itemId, out itemName);
		if (result == BuyResult.Ok)
		{
			slot.Actor.ApplyLoadout(slot.Loadout);
		}

		return result;
	}

	// ---------- Раунд ----------

	private void BeginRound()
	{
		RoundNumber++;
		Bomb.Reset();
		BombWasPlanted = false;
		LiveElapsed = 0f;
		RoundTimeLeft = EconomyConfig.RoundTime;
		PhaseTimeLeft = EconomyConfig.FreezeTime;

		var counters = new Dictionary<TeamSide, int>();
		foreach (PlayerSlot p in _players)
		{
			TeamSide side = SideOf(p.Team);

			// Погибшие теряют снаряжение, выжившие переносят его.
			if (!p.Survived)
			{
				p.Loadout.ResetToDefault(side);
			}

			counters.TryGetValue(side, out int index);
			counters[side] = index + 1;

			SpawnPoint sp = GetSpawn(side, index);
			p.Actor.Respawn(sp.Position, sp.Yaw);
			p.Actor.ApplyLoadout(p.Loadout);
			p.Actor.SetFrozen(true);
			p.Survived = false;
		}

		var attackers = new List<PlayerSlot>();
		foreach (PlayerSlot p in _players)
		{
			if (SideOf(p.Team) == TeamSide.T)
			{
				attackers.Add(p);
			}
		}

		if (attackers.Count > 0)
		{
			Bomb.GiveTo(attackers[_rng.RandiRange(0, attackers.Count - 1)]);
		}

		SetPhase(MatchPhase.Freeze);
		RoundStarted?.Invoke(RoundNumber);
	}

	private SpawnPoint GetSpawn(TeamSide side, int index)
	{
		if (_spawns.TryGetValue(side, out List<SpawnPoint> list) && list.Count > 0)
		{
			return list[index % list.Count];
		}

		return new SpawnPoint(Vector3.Zero, 0f);
	}

	private void GoLive()
	{
		SetPhase(MatchPhase.Live);
		foreach (PlayerSlot p in _players)
		{
			p.Actor.SetFrozen(false);
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		switch (Phase)
		{
			case MatchPhase.Freeze:
				PhaseTimeLeft -= dt;
				if (PhaseTimeLeft <= 0f)
				{
					GoLive();
				}

				break;

			case MatchPhase.Live:
				TickLive(dt);
				break;

			case MatchPhase.RoundEnd:
				PhaseTimeLeft -= dt;
				if (PhaseTimeLeft <= 0f)
				{
					AfterRoundEnd();
				}

				break;
		}
	}

	private void TickLive(float dt)
	{
		LiveElapsed += dt;

		CheckEndConditions();
		if (Phase != MatchPhase.Live)
		{
			return;
		}

		if (!Bomb.IsPlanted)
		{
			RoundTimeLeft = Mathf.Max(0f, RoundTimeLeft - dt);
			// Закладка, начатая до конца времени, успевает завершиться.
			if (RoundTimeLeft <= 0f && !Bomb.IsPlanting)
			{
				EndRound(TeamOf(TeamSide.CT), RoundEndReason.TimeExpired);
			}
		}
	}

	private void CheckEndConditions()
	{
		int tTotal = 0;
		int ctTotal = 0;
		int tAlive = 0;
		int ctAlive = 0;

		foreach (PlayerSlot p in _players)
		{
			bool attacker = SideOf(p.Team) == TeamSide.T;
			if (attacker)
			{
				tTotal++;
				if (p.Alive)
				{
					tAlive++;
				}
			}
			else
			{
				ctTotal++;
				if (p.Alive)
				{
					ctAlive++;
				}
			}
		}

		if (tTotal == 0 || ctTotal == 0)
		{
			return;
		}

		bool planted = Bomb.IsPlanted;

		if (ctAlive == 0 && tAlive == 0)
		{
			if (planted)
			{
				EndRound(TeamOf(TeamSide.T), RoundEndReason.CounterTerroristsEliminated);
			}
			else
			{
				EndRound(TeamOf(TeamSide.CT), RoundEndReason.TerroristsEliminated);
			}
		}
		else if (ctAlive == 0)
		{
			EndRound(TeamOf(TeamSide.T), RoundEndReason.CounterTerroristsEliminated);
		}
		else if (tAlive == 0 && !planted)
		{
			EndRound(TeamOf(TeamSide.CT), RoundEndReason.TerroristsEliminated);
		}
	}

	private void EndRound(TeamId winner, RoundEndReason reason)
	{
		if (Phase != MatchPhase.Live)
		{
			return;
		}

		SetPhase(MatchPhase.RoundEnd);
		PhaseTimeLeft = EconomyConfig.RoundEndDelay;

		foreach (PlayerSlot p in _players)
		{
			p.Survived = p.Alive;
			if (p.Alive)
			{
				p.Loadout.Armor = p.Actor.Health.Armor;
				p.Loadout.Helmet = p.Actor.Health.HasHelmet;
			}
		}

		LastPayout = Economy.PayRound(_players, winner, reason, TeamOf(TeamSide.T), BombWasPlanted);
		LastPayout.WinnerSide = SideOf(winner);

		_score[(int)winner]++;
		_roundsInHalf++;

		if (InOvertime)
		{
			_otWins[(int)winner]++;
			_roundsInPeriod++;

			if (_otWins[(int)winner] >= EconomyConfig.OvertimeWinRounds)
			{
				_matchOver = true;
				MatchWinner = winner;
			}
			else if (_roundsInPeriod >= EconomyConfig.OvertimeHalfRounds * 2)
			{
				_pendingNewPeriod = true;
			}
		}
		else
		{
			_regRounds++;

			if (_score[(int)winner] >= EconomyConfig.WinRounds)
			{
				_matchOver = true;
				MatchWinner = winner;
			}
			else if (_regRounds >= EconomyConfig.HalfRounds * 2)
			{
				if (EconomyConfig.OvertimeEnabled)
				{
					_pendingOvertime = true;
				}
				else
				{
					_matchOver = true;
					MatchWinner = null;
				}
			}
		}

		RoundEnded?.Invoke(LastPayout);
	}

	private void AfterRoundEnd()
	{
		if (_matchOver)
		{
			SetPhase(MatchPhase.MatchEnd);
			foreach (PlayerSlot p in _players)
			{
				p.Actor.SetFrozen(true);
			}

			MatchEnded?.Invoke(MatchWinner);
			return;
		}

		bool newHalf = false;
		bool resetOvertimeMoney = false;

		if (_pendingOvertime)
		{
			_pendingOvertime = false;
			InOvertime = true;
			OvertimeNumber = 1;
			_otWins[0] = 0;
			_otWins[1] = 0;
			_roundsInPeriod = 0;
			_roundsInHalf = 0;
			newHalf = true;
			resetOvertimeMoney = true;
			Say("Овертайм");
		}
		else if (_pendingNewPeriod)
		{
			_pendingNewPeriod = false;
			OvertimeNumber++;
			_otWins[0] = 0;
			_otWins[1] = 0;
			_roundsInPeriod = 0;
			_roundsInHalf = 0;
			newHalf = true;
			resetOvertimeMoney = true;
			Say($"Овертайм {OvertimeNumber}");
		}
		else
		{
			int halfLength = InOvertime ? EconomyConfig.OvertimeHalfRounds : EconomyConfig.HalfRounds;
			if (_roundsInHalf >= halfLength)
			{
				_roundsInHalf = 0;
				newHalf = true;
				resetOvertimeMoney = InOvertime && EconomyConfig.OvertimeResetMoneyEveryHalf;
				Say("Смена сторон");
			}
		}

		if (newHalf)
		{
			_swapped = !_swapped;
			Economy.ResetStreaks();

			foreach (PlayerSlot p in _players)
			{
				p.Loadout.ResetToDefault(SideOf(p.Team));
				p.Survived = false;

				if (!InOvertime)
				{
					p.Money = EconomyConfig.StartMoney;
				}
				else if (resetOvertimeMoney)
				{
					p.Money = EconomyConfig.OvertimeStartMoney;
				}
			}

			SidesSwitched?.Invoke();
		}

		BeginRound();
	}

	// ---------- События ----------

	private void OnDamaged(PlayerSlot victim, HitReport report)
	{
		if (!report.Killed || Phase != MatchPhase.Live)
		{
			return;
		}

		victim.Deaths++;

		PlayerSlot killer = null;
		if (report.Attacker != null)
		{
			_byBody.TryGetValue(report.Attacker, out killer);
		}

		int reward = 0;
		if (killer != null && killer != victim)
		{
			reward = Economy.AwardKill(killer, victim, report.WeaponId);
			if (killer.Team != victim.Team)
			{
				killer.Kills++;
			}
		}

		if (Bomb.Carrier == victim)
		{
			Bomb.Drop(victim.Position);
		}

		Kill?.Invoke(killer, victim, report, reward);
	}

	private void OnBombPlanted(PlayerSlot planter, BombSite site)
	{
		BombWasPlanted = true;
		Economy.AddMoney(planter, EconomyConfig.PlanterBonus);
		Say($"Бомба установлена: точка {site.SiteName}");
	}

	private void OnBombDefused(PlayerSlot defuser)
	{
		Economy.AddMoney(defuser, EconomyConfig.DefuserBonus);
		EndRound(TeamOf(TeamSide.CT), RoundEndReason.BombDefused);
	}

	private void OnBombDetonated()
	{
		ApplyExplosion();
		EndRound(TeamOf(TeamSide.T), RoundEndReason.BombExploded);
	}

	private void ApplyExplosion()
	{
		Vector3 center = Bomb.GlobalPosition;
		float radius = EconomyConfig.ExplosionRadius;

		foreach (PlayerSlot p in _players)
		{
			if (!p.Alive)
			{
				continue;
			}

			float distance = p.Position.DistanceTo(center);
			if (distance >= radius)
			{
				continue;
			}

			float damage = EconomyConfig.ExplosionDamage * (1f - distance / radius);
			p.Actor.Health.ApplyHit(damage, HitZone.Body, 1f, null, "bomb");
		}
	}

	private void SetPhase(MatchPhase phase)
	{
		Phase = phase;
		GetNodeOrNull<GameState>("/root/GameState")?.SetPhase(phase);
		PhaseChanged?.Invoke(phase);
	}
}
