using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Bots;

// Создаёт ботов, назначает точки на раунд, запускает закупку, заменяет вышедших игроков.
public partial class BotManager : Node
{
	private struct PendingBuy
	{
		public PlayerSlot Slot;
		public double At;
	}

	private static double Now => Time.GetTicksMsec() / 1000.0;

	public MatchManager Match { get; private set; }
	public TeamId LocalTeam { get; private set; }
	public BotDifficulty DefaultDifficulty { get; set; } = BotDifficulty.Normal;

	private readonly List<PendingBuy> _pending = new List<PendingBuy>();
	private readonly HashSet<string> _usedNames = new HashSet<string>();
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
	private bool _subscribed;

	// Вызывать после того, как MatchManager добавлен в сцену.
	public void Init(MatchManager match, TeamId localTeam)
	{
		Match = match;
		LocalTeam = localTeam;
		_rng.Randomize();

		match.RoundStarted += OnRoundStarted;
		match.RoundEnded += OnRoundEnded;
		match.SidesSwitched += OnSidesSwitched;
		if (match.Bomb != null)
		{
			match.Bomb.PlantCompleted += OnPlanted;
		}

		_subscribed = true;
	}

	public override void _ExitTree()
	{
		if (!_subscribed || Match == null || !GodotObject.IsInstanceValid(Match))
		{
			return;
		}

		Match.RoundStarted -= OnRoundStarted;
		Match.RoundEnded -= OnRoundEnded;
		Match.SidesSwitched -= OnSidesSwitched;
		if (Match.Bomb != null && GodotObject.IsInstanceValid(Match.Bomb))
		{
			Match.Bomb.PlantCompleted -= OnPlanted;
		}
	}

	// ---------- Создание и замена ----------

	public BotController AddBot(TeamId team, BotDifficulty difficulty, string name = null)
	{
		var bot = new BotController();
		bot.Configure(Match, difficulty);
		AddChild(bot);

		string botName = name ?? BotConfig.PickName(_usedNames, _rng);
		PlayerSlot slot = Match.AddPlayer(botName, team, bot, true);
		bot.Attach(slot);
		bot.AimAssistTarget = team != LocalTeam;
		return bot;
	}

	// Добирает команду ботами до нужного размера. Возвращает число добавленных.
	public int FillTeam(TeamId team, int size, BotDifficulty difficulty)
	{
		int count = 0;
		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Team == team)
			{
				count++;
			}
		}

		int added = 0;
		while (count < size)
		{
			AddBot(team, difficulty);
			count++;
			added++;
		}

		return added;
	}

	// Бот занимает слот вышедшего игрока: деньги, статистика, снаряжение, позиция и здоровье сохраняются.
	public BotController ReplaceWithBot(PlayerSlot slot, BotDifficulty difficulty, bool freeOld = true)
	{
		if (slot == null || slot.Actor == null)
		{
			return null;
		}

		IMatchActor old = slot.Actor;
		Node3D oldBody = old.Body;
		Vector3 position = oldBody.GlobalPosition;
		float yaw = oldBody.GlobalRotation.Y;
		int hp = old.Health.Health;
		int armor = old.Health.Armor;
		bool helmet = old.Health.HasHelmet;

		var bot = new BotController();
		bot.Configure(Match, difficulty);
		AddChild(bot);

		Match.ReplaceActor(slot, bot, true);
		bot.Attach(slot);
		bot.AimAssistTarget = slot.Team != LocalTeam;

		slot.Loadout.Armor = armor;
		slot.Loadout.Helmet = helmet;
		slot.Name += " (бот)";
		_usedNames.Add(slot.Name);

		bot.ApplyLoadout(slot.Loadout);
		bot.AdoptState(position, yaw, hp, armor, helmet, Match.Phase == MatchPhase.Freeze);

		if (freeOld && GodotObject.IsInstanceValid(oldBody))
		{
			oldBody.QueueFree();
		}

		bot.Brain.Say("replace", null, 30f);
		return bot;
	}

	public void SetTeamDifficulty(TeamId team, BotDifficulty difficulty)
	{
		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Team == team && p.Actor is BotController b)
			{
				b.SetDifficulty(difficulty);
			}
		}
	}

	// ---------- События матча ----------

	private void OnSidesSwitched()
	{
		RefreshAppearance();
	}

	private void OnRoundStarted(int round)
	{
		GrenadeEffects.ClearAll(GetTree());
		Tactical5v5.Models.EffectModels.ClearDecals();
		RefreshAppearance();
		AssignPlans();
		ScheduleBuys();
	}

	private void OnRoundEnded(RoundPayout payout)
	{
		PlayerSlot winner = RandomAliveBot(payout.Winner);
		winner?.Actor.Let(a => ((BotController)a).Brain.Say("round_win", null, 30f));

		PlayerSlot loser = RandomAliveBot(TeamIdUtil.Other(payout.Winner));
		loser?.Actor.Let(a => ((BotController)a).Brain.Say("round_lose", null, 30f));
	}

	private void OnPlanted(PlayerSlot planter, BombSite site)
	{
		if (planter.Actor is BotController b)
		{
			b.Brain.Say("bomb_planted", site.GlobalPosition, 20f);
			return;
		}

		TeamId attackers = Match.TeamOf(TeamSide.T);
		RandomAliveBot(attackers)?.Actor.Let(a =>
			((BotController)a).Brain.Say("bomb_planted", site.GlobalPosition, 20f));
	}

	private PlayerSlot RandomAliveBot(TeamId team)
	{
		var list = new List<PlayerSlot>();
		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Team == team && p.Alive && p.Actor is BotController)
			{
				list.Add(p);
			}
		}

		return list.Count == 0 ? null : list[_rng.RandiRange(0, list.Count - 1)];
	}

	private void RefreshAppearance()
	{
		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Actor is BotController b)
			{
				b.RefreshAppearance();
			}
		}
	}

	// Атака выбирает одну точку, защита распределяется по точкам.
	private void AssignPlans()
	{
		var sites = new List<BombSite>();
		foreach (Node n in GetTree().GetNodesInGroup(BombSite.Group))
		{
			if (n is BombSite s)
			{
				sites.Add(s);
			}
		}

		if (sites.Count == 0)
		{
			return;
		}

		BombSite attackSite = sites[_rng.RandiRange(0, sites.Count - 1)];
		int offset = _rng.RandiRange(0, sites.Count - 1);
		int index = 0;

		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Actor is not BotController b || b.Brain == null)
			{
				continue;
			}

			if (Match.SideOf(p.Team) == TeamSide.T)
			{
				b.Brain.Plan(attackSite);
			}
			else
			{
				b.Brain.Plan(sites[(offset + index++) % sites.Count]);
			}
		}
	}

	// ---------- Закупка ----------

	private void ScheduleBuys()
	{
		_pending.Clear();
		double now = Now;
		foreach (PlayerSlot p in Match.Players)
		{
			if (p.Actor is BotController b)
			{
				float delay = _rng.RandfRange(b.Skill.BuyDelayMin, Mathf.Max(b.Skill.BuyDelayMin, b.Skill.BuyDelayMax));
				_pending.Add(new PendingBuy { Slot = p, At = now + delay });
			}
		}
	}

	public override void _Process(double delta)
	{
		if (_pending.Count == 0 || Match == null)
		{
			return;
		}

		if (!BuyWindow.IsOpen(Match))
		{
			_pending.Clear();
			return;
		}

		double now = Now;
		for (int i = _pending.Count - 1; i >= 0; i--)
		{
			if (now < _pending[i].At)
			{
				continue;
			}

			PlayerSlot slot = _pending[i].Slot;
			_pending.RemoveAt(i);
			if (slot.Alive && slot.Actor is BotController b)
			{
				BuyMode mode = BotBuyer.Execute(Match, slot, out List<string> _);
				string category = mode switch
				{
					BuyMode.Save => "buy_save",
					BuyMode.Force => "buy_force",
					_ => "buy_full"
				};
				b.Brain.Say(category, null, 30f);
			}
		}
	}
}

internal static class ActorExtensions
{
	// Небольшой помощник: выполнить действие над актором.
	public static void Let(this IMatchActor actor, System.Action<IMatchActor> action)
	{
		action(actor);
	}
}
