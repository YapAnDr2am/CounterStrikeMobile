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
			if (p.Actor is ISideAware aware)
			{
				aware.SetSide(side);
			}

			p.Actor.Respawn(sp
