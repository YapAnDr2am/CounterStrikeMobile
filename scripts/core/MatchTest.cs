using Godot;
using System.Collections.Generic;
using Tactical5v5.Bots;
using Tactical5v5.Player;
using Tactical5v5.UI;

namespace Tactical5v5.Core;

// Тестовая сцена: матч 5 на 5 с ботами, закупкой, бомбой и навигацией.
public partial class MatchTest : Node3D
{
	// Деньги игрока в первом раунде для проверки меню закупки.
	private const int TestMoney = 12000;

	private MatchManager _match;
	private BotManager _bots;
	private PlayerController _player;
	private PlayerSlot _local;
	private PlayerSlot _human2Slot;
	private TargetDummy _human2;
	private DummyMatchActor _human2Actor;
	private BombSite _siteA;
	private BuyMenu _buyMenu;
	private NavigationRegion3D _nav;
	private Button _replaceButton;
	private Button _difficultyButton;
	private BotDifficulty _enemyDifficulty = BotDifficulty.Normal;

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

		// Команда A: вы, «Игрок 2» (мишень, считается человеком) и три бота.
		_local = _match.AddPlayer("Вы", TeamId.A, new PlayerMatchActor(_player), false);

		_human2 = new TargetDummy { AutoRespawn = false, DisplayName = "Игрок 2" };
		AddChild(_human2);
		_human2Actor = new DummyMatchActor(_human2);
		_human2Slot = _match.AddPlayer("Игрок 2", TeamId.A, _human2Actor, false);

		_bots = new BotManager { DefaultDifficulty = BotDifficulty.Normal };
		AddChild(_bots);
		_bots.Init(_match, TeamId.A);
		_bots.FillTeam(TeamId.A, 5, BotDifficulty.Normal);
		_bots.FillTeam(TeamId.B, 5, _enemyDifficulty);

		BuildHud();
		BuildDebugButtons();

		_match.SidesSwitched += OnSidesSwitched;
		_match.MatchEnded += OnMatchEnded;

		_match.StartMatch();
		_local.Money = TestMoney;
	}

	public override void _ExitTree()
	{
		if (_match != null && IsInstanceValid(_match))
		{
			_match.SidesSwitched -= OnSidesSwitched;
			_match.MatchEnded -= OnMatchEnded;
		}
	}

	public override void _Process(double delta)
	{
		// «Игрок 2» с бомбой сам ставит её на точку A через 6 секунд раунда.
		if (_human2Actor == null || _human2Slot == null)
		{
			return;
		}

		PlayerSlot carrier = _match.Bomb.Carrier;
		bool isCarrier = _match.Phase == MatchPhase.Live
			&& _match.LiveElapsed > 6f
			&& carrier == _human2Slot
			&& carrier.Alive
			&& (_match.Bomb.State == BombState.Carried || _match.Bomb.State == BombState.Planting);

		if (isCarrier && _match.Bomb.State == BombState.Carried)
		{
			_human2.GlobalPosition = _siteA.GlobalPosition;
		}

		_human2Actor.ForceUse = isCarrier;
	}

	// ---------- Интерфейс ----------

	private void BuildHud()
	{
		var hud = new CanvasLayer { Layer = 10 };
		AddChild(hud);

		var crosshair = new Crosshair();
		crosshair.Init(_player);
		hud.AddChild(crosshair);

		var matchHud = new MatchHud();
		matchHud.Init(_match, _local, _player);
		hud.AddChild(matchHud);

		var radio = new RadioFeed();
		radio.Init(_local.Team);
		hud.AddChild(radio);

		hud.AddChild(new FlashOverlay());

		_buyMenu = new BuyMenu();
		_buyMenu.Init(_match, _local);
		AddChild(_buyMenu);
	}

	private void BuildDebugButtons()
	{
		var layer = new CanvasLayer { Layer = 11 };
		AddChild(layer);

		_replaceButton = MakeButton("Игрок 2 вышел", new Vector2(24f, 300f));
		_replaceButton.Pressed += OnReplacePressed;
		layer.AddChild(_replaceButton);

		_difficultyButton = MakeButton("", new Vector2(24f, 380f));
		_difficultyButton.Pressed += OnDifficultyPressed;
		layer.AddChild(_difficultyButton);
		UpdateDifficultyText();
	}

	private static Button MakeButton(string text, Vector2 position)
	{
		var button = new Button
		{
			Text = text,
			Position = position,
			CustomMinimumSize = new Vector2(300f, 64f),
			FocusMode = Control.FocusModeEnum.None
		};
		button.AddThemeFontSizeOverride("font_size", 22);
		return button;
	}

	private void OnReplacePressed()
	{
		if (_human2Slot == null || _human2Slot.Actor is not DummyMatchActor)
		{
			return;
		}

		_bots.ReplaceWithBot(_human2Slot, BotDifficulty.Normal);
		_human2 = null;
		_human2Actor = null;
		_replaceButton.Disabled = true;
		_replaceButton.Text = "Игрок 2 заменён ботом";
	}

	private void OnDifficultyPressed()
	{
		_enemyDifficulty = (BotDifficulty)(((int)_enemyDifficulty + 1) % 3);
		_bots.SetTeamDifficulty(TeamId.B, _enemyDifficulty);
		UpdateDifficultyText();
	}

	private void UpdateDifficultyText()
	{
		_difficultyButton.Text = "Враги: " + BotConfig.Skill(_enemyDifficulty).Name;
	}

	// ---------- События матча ----------

	private void OnSidesSwitched()
	{
		// Союзники-боты перекрашиваются сами, здесь только «Игрок 2».
		if (_human2 != null && IsInstanceValid(_human2))
		{
			bool attackers = _match.SideOf(_human2Slot.Team) == TeamSide.T;
			_human2.SetTeamColor(attackers ? new Color(0.85f, 0.45f, 0.15f) : new Color(0.2f, 0.4f, 0.8f));
		}
	}

	private void OnMatchEnded(TeamId? winner)
	{
		GetTree().CreateTimer(8.0).Timeout += () =>
		{
			if (IsInstanceValid(this) && IsInsideTree())
			{
				_match.StartMatch();
				_local.Money = TestMoney;
			}
		};
	}

	// ---------- Мир ----------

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

		// Всё, что должно влиять на навигацию, лежит внутри региона.
		_nav = new NavigationRegion3D
		{
			NavigationMesh = new NavigationMesh { AgentRadius = 0.5f, AgentHeight = 1.8f }
		};
		AddChild(_nav);

		AddSolid(new Vector3(0f, -0.5f, -10f), new Vector3(100f, 1f, 100f), new Color(0.35f, 0.38f, 0.35f));
		AddSolid(new Vector3(0f, 1.2f, -10f), new Vector3(2f, 2.4f, 8f), new Color(0.6f, 0.55f, 0.45f));
		AddSolid(new Vector3(-8f, 0.6f, -4f), new Vector3(2f, 1.2f, 2f), new Color(0.55f, 0.45f, 0.3f));
		AddSolid(new Vector3(8f, 0.6f, -4f), new Vector3(2f, 1.2f, 2f), new Color(0.55f, 0.45f, 0.3f));
		AddSolid(new Vector3(-14f, 0.6f, -20f), new Vector3(3f, 1.2f, 1f), new Color(0.5f, 0.5f, 0.55f));
		AddSolid(new Vector3(14f, 0.6f, -20f), new Vector3(3f, 1.2f, 1f), new Color(0.5f, 0.5f, 0.55f));
		AddSolid(new Vector3(-14f, 1.5f, -6f), new Vector3(1f, 3f, 6f), new Color(0.6f, 0.55f, 0.45f));
		AddSolid(new Vector3(14f, 1.5f, -6f), new Vector3(1f, 3f, 6f), new Color(0.6f, 0.55f, 0.45f));

		// Точки закладки. Они лежат вне региона и не мешают запеканию.
		_siteA = new BombSite { SiteName = "A", Radius = 6f, Position = new Vector3(-14f, 0f, -12f) };
		AddChild(_siteA);
		AddChild(new BombSite { SiteName = "B", Radius = 6f, Position = new Vector3(14f, 0f, -12f) });

		// Запекаем сразу, в том же потоке: карта небольшая.
		_nav.BakeNavigationMesh(false);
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
		_nav.AddChild(body);
	}
}
