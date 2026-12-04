using System.Collections.Generic;
using Godot;
using Tactical5v5.Economy;
using Tactical5v5.Player;
using Tactical5v5.UI;

namespace Tactical5v5.Core;

// Тестовая сцена цикла раундов. Позже заменится реальной картой, ботами и меню закупки.
public partial class MatchTest : Node3D
{
	// Кнопка BUY по очереди покупает эти предметы (только в фазе закупки).
	private static readonly string[] BuyCycle =
	{
		"gear_vest", "gear_helmet", "rifle_r4", "smg_hornet", "sniper_hawk", "shotgun_bastion",
		"nade_flash", "nade_smoke", "nade_frag", "gear_defuse", "pistol_revolver"
	};

	private readonly List<(PlayerSlot slot, TargetDummy dummy, DummyMatchActor actor)> _bots =
		new List<(PlayerSlot slot, TargetDummy dummy, DummyMatchActor actor)>();

	private MatchManager _match;
	private PlayerController _player;
	private PlayerSlot _local;
	private BombSite _siteA;
	private int _buyIndex;

	public override void _Ready()
	{
		BuildWorld();

		_player = new PlayerController { Position = new Vector3(0f, 0f, -34f) };
		AddChild(_player);

		AddChild(new TouchControls());

		_match = new MatchManager();
		AddChild(_match);

		var attack = new List<SpawnPoint>();
		var defense = new List<SpawnPoint>();
		for (int i = 0; i < 5; i++)
		{
			float x = -4f + i * 2f;
			attack.Add(new SpawnPoint(new Vector3(x, 0f, 16f), 0f));
			defense.Add(new SpawnPoint(new Vector3(x, 0f, -34f), Mathf.Pi));
		}

		_match.SetSpawns(TeamSide.T, attack);
		_match.SetSpawns(TeamSide.CT, defense);

		_local = _match.AddPlayer("Вы", TeamId.A, new PlayerMatchActor(_player), false);
		for (int i = 1; i <= 4; i++)
		{
			AddDummy($"Союзник {i}", TeamId.A);
		}

		for (int i = 1; i <= 5; i++)
		{
			AddDummy($"Противник {i}", TeamId.B);
		}

		var hud = new CanvasLayer { Layer = 10 };
		AddChild(hud);

		var crosshair = new Crosshair();
		crosshair.Init(_player);
		hud.AddChild(crosshair);

		var matchHud = new MatchHud();
		matchHud.Init(_match, _local, _player);
		hud.AddChild(matchHud);

		_match.SidesSwitched += RecolorDummies;
		_match.MatchEnded += OnMatchEnded;
		InputBridge.ActionPressed += OnAction;

		_match.StartMatch();
	}

	public override void _ExitTree()
	{
		InputBridge.ActionPressed -= OnAction;
		if (_match != null && IsInstanceValid(_match))
		{
			_match.SidesSwitched -= RecolorDummies;
			_match.MatchEnded -= OnMatchEnded;
		}
	}

	public override void _Process(double delta)
	{
		// Мишень с бомбой сама ставит её на точку A через 6 секунд раунда.
		PlayerSlot carrier = _match.Bomb.Carrier;
		bool script = _match.Phase == MatchPhase.Live
			&& _match.LiveElapsed > 6f
			&& carrier != null
			&& carrier.Alive
			&& (_match.Bomb.State == BombState.Carried || _match.Bomb.State == BombState.Planting);

		foreach (var bot in _bots)
		{
			bool isCarrier = script && carrier == bot.slot;
			if (isCarrier && _match.Bomb.State == BombState.Carried)
			{
				bot.dummy.GlobalPosition = _siteA.GlobalPosition;
			}

			bot.actor.ForceUse = isCarrier;
		}
	}

	private void AddDummy(string name, TeamId team)
	{
		var dummy = new TargetDummy { AutoRespawn = false, DisplayName = name };
		AddChild(dummy);

		var actor = new DummyMatchActor(dummy);
		PlayerSlot slot = _match.AddPlayer(name, team, actor, true);
		_bots.Add((slot, dummy, actor));
	}

	private void RecolorDummies()
	{
		foreach (var bot in _bots)
		{
			bool attackers = _match.SideOf(bot.slot.Team) == TeamSide.T;
			bot.dummy.SetTeamColor(attackers ? new Color(0.85f, 0.45f, 0.15f) : new Color(0.2f, 0.4f, 0.8f));
		}
	}

	private void OnMatchEnded(TeamId? winner)
	{
		GetTree().CreateTimer(8.0).Timeout += () =>
		{
			if (IsInstanceValid(this) && IsInsideTree())
			{
				_match.StartMatch();
			}
		};
	}

	private void OnAction(ControlAction action)
	{
		if (action != ControlAction.Buy)
		{
			return;
		}

		string id = BuyCycle[_buyIndex % BuyCycle.Length];
		_buyIndex++;

		BuyResult result = _match.TryBuy(_local, id, out string name);
		string title = name == "" ? id : name;
		_match.Say(result == BuyResult.Ok
			? $"Куплено: {title}"
			: $"{title}: {BuyService.Describe(result)}");
	}

	private void BuildWorld()
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = new Color(0.55f, 0.70f, 0.85f),
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = Colors.White,
			AmbientLightEnergy = 0.5f
		};
		AddChild(new WorldEnvironment { Environment = env });
		AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-55f, 35f, 0f) });

		AddSolid(new Vector3(0f, -0.5f, -10f), new Vector3(100f, 1f, 100f), new Color(0.35f, 0.38f, 0.35f));

		_siteA = new BombSite { SiteName = "A", Radius = 6f, Position = new Vector3(-14f, 0f, -12f) };
		AddChild(_siteA);
		AddChild(new BombSite { SiteName = "B", Radius = 6f, Position = new Vector3(14f, 0f, -12f) });

		AddSolid(new Vector3(0f, 1.2f, -10f), new Vector3(2f, 2.4f, 8f), new Color(0.6f, 0.55f, 0.45f));
		AddSolid(new Vector3(-8f, 0.6f, -4f), new Vector3(2f, 1.2f, 2f), new Color(0.55f, 0.45f, 0.3f));
		AddSolid(new Vector3(8f, 0.6f, -4f), new Vector3(2f, 1.2f, 2f), new Color(0.55f, 0.45f, 0.3f));
		AddSolid(new Vector3(-14f, 0.6f, -20f), new Vector3(3f, 1.2f, 1f), new Color(0.5f, 0.5f, 0.55f));
		AddSolid(new Vector3(14f, 0.6f, -20f), new Vector3(3f, 1.2f, 1f), new Color(0.5f, 0.5f, 0.55f));
	}

	private void AddSolid(Vector3 center, Vector3 size, Color color)
	{
		var body = new StaticBody3D { Position = center };
		body.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = color }
		});
		body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
		AddChild(body);
	}
}
