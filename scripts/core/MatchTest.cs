using Godot;
using Tactical5v5.Bots;
using Tactical5v5.Maps;
using Tactical5v5.Player;
using Tactical5v5.UI;
using Tactical5v5.Weapons;

namespace Tactical5v5.Core;

// Тестовая сцена: матч 5 на 5 с ботами на карте из data/maps.
public partial class MatchTest : Node3D
{
	// Деньги игрока в первом раунде для проверки меню закупки.
	private const int TestMoney = 12000;

	private MapInstance _map;
	private MatchManager _match;
	private BotManager _bots;
	private PlayerController _player;
	private PlayerSlot _local;
	private PlayerSlot _human2Slot;
	private TargetDummy _human2;
	private DummyMatchActor _human2Actor;
	private BuyMenu _buyMenu;
	private Button _replaceButton;
	private Button _difficultyButton;
	private BotDifficulty _enemyDifficulty = BotDifficulty.Normal;

	public override void _Ready()
	{
		MapData data = MapRegistry.LoadSelected();
		_map = MapInstance.Create(data);
		AddChild(_map);
		_map.Build();

		_player = new PlayerController();
		AddChild(_player);

		AddChild(new TouchControls());

		_match = new MatchManager();
		AddChild(_match);
		_map.ApplySpawns(_match);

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

		var drops = new DropManager();
		AddChild(drops);
		drops.Init(_match, _local);

		BuildHud();
		BuildDebugButtons(data);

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
		if (_human2Actor == null || _human2Slot == null || _human2 == null)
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
			_human2.GlobalPosition = _map.SitePosition(0);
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

		var radar = new Radar();
		radar.Init(_match, _local, _player);
		hud.AddChild(radar);

		var radio = new RadioFeed();
		radio.Init(_local.Team);
		hud.AddChild(radio);

		hud.AddChild(new FlashOverlay());

		_buyMenu = new BuyMenu();
		_buyMenu.Init(_match, _local);
		AddChild(_buyMenu);
	}

	private void BuildDebugButtons(MapData data)
	{
		var layer = new CanvasLayer { Layer = 11 };
		AddChild(layer);

		_replaceButton = MakeButton("Игрок 2 вышел", new Vector2(640f, 880f));
		_replaceButton.Pressed += OnReplacePressed;
		layer.AddChild(_replaceButton);

		_difficultyButton = MakeButton("", new Vector2(900f, 880f));
		_difficultyButton.Pressed += OnDifficultyPressed;
		layer.AddChild(_difficultyButton);
		UpdateDifficultyText();

		Button mapButton = MakeButton("Карта: " + data.Name, new Vector2(640f, 950f));
		mapButton.Pressed += OnMapPressed;
		layer.AddChild(mapButton);
	}

	private static Button MakeButton(string text, Vector2 position)
	{
		var button = new Button
		{
			Text = text,
			Position = position,
			CustomMinimumSize = new Vector2(240f, 60f),
			FocusMode = Control.FocusModeEnum.None
		};
		button.AddThemeFontSizeOverride("font_size", 20);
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
		_replaceButton.Text = "Игрок 2 заменён";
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

	// Выбор карты переживает перезагрузку сцены.
	private void OnMapPressed()
	{
		MapRegistry.CycleSelected();
		GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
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
}
