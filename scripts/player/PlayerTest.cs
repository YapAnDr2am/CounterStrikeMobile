using Godot;
using Tactical5v5.UI;
using Tactical5v5.Weapons;

namespace Tactical5v5.Player;

// Тестовая сцена: стены разной толщины, манекены, перекладины для присеста и прыжка.
public partial class PlayerTest : Node3D
{
	private static readonly string[] Primaries = { "rifle_r4", "smg_hornet", "sniper_hawk", "shotgun_scatter" };

	private readonly Vector3 _spawn = new Vector3(0f, 0f, 4f);
	private PlayerController _player;
	private Label _debug;
	private string _lastHit = "-";
	private int _primaryIndex;

	public override void _Ready()
	{
		BuildWorld();

		_player = new PlayerController { Position = _spawn };
		AddChild(_player);
		_player.Gun.ResetLoadout("knife_edge", "pistol_guard", Primaries[0]);
		_player.Gun.HitConfirmed += OnHit;
		_player.Health.Died += OnPlayerDied;

		AddChild(new TouchControls());

		var hud = new CanvasLayer { Layer = 10 };
		AddChild(hud);

		var crosshair = new Crosshair();
		crosshair.Init(_player);
		hud.AddChild(crosshair);

		_debug = new Label { Position = new Vector2(24f, 16f) };
		_debug.AddThemeFontSizeOverride("font_size", 20);
		hud.AddChild(_debug);

		InputBridge.ActionPressed += OnAction;
	}

	public override void _ExitTree()
	{
		InputBridge.ActionPressed -= OnAction;
		if (_player != null && IsInstanceValid(_player))
		{
			_player.Gun.HitConfirmed -= OnHit;
		}
	}

	public override void _Process(double delta)
	{
		var gun = _player.Gun;
		var st = gun.Current;
		string ammo = st == null ? "-" : (st.Data.MagSize <= 0 ? "--" : $"{st.Mag}/{st.Reserve}");
		string stance = _player.IsCrouched ? "CROUCH" : (_player.IsWalking ? "WALK" : "RUN");
		var health = _player.Health;

		_debug.Text =
			$"{(st != null ? st.Data.Name : "-")}  {ammo}{(gun.IsReloading ? "  RELOAD" : "")}\n" +
			$"HP {health.Health}  AR {health.Armor}{(health.HasHelmet ? "+H" : "")}\n" +
			$"Speed {_player.HorizontalSpeed:0.0} m/s  {stance}{(_player.IsOnFloor() ? "" : "  AIR")}\n" +
			$"Spread {gun.CurrentSpreadDeg:0.00} deg\n" +
			$"Last hit: {_lastHit}\n" +
			$"BUY = next primary (test)   FPS {Engine.GetFramesPerSecond()}";
	}

	private void OnAction(ControlAction action)
	{
		if (action != ControlAction.Buy)
		{
			return;
		}

		_primaryIndex = (_primaryIndex + 1) % Primaries.Length;
		_player.Gun.Give(Primaries[_primaryIndex], false);
		_player.Gun.EquipSlot(0);
	}

	private void OnHit(HitReport report)
	{
		_lastHit = $"{report.Zone} -{report.Damage} HP" +
			(report.ArmorLost > 0 ? $" (armor -{report.ArmorLost})" : "") +
			(report.Killed ? "  KILL" : "");
	}

	private void OnPlayerDied(Node attacker)
	{
		GetTree().CreateTimer(3.0).Timeout += () =>
		{
			if (IsInstanceValid(this) && IsInsideTree())
			{
				_player.Respawn(_spawn, 0f);
				_player.Gun.ResetLoadout("knife_edge", "pistol_guard", Primaries[_primaryIndex]);
			}
		};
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

		// Пол.
		AddSolid(new Vector3(0f, -0.5f, -20f), new Vector3(100f, 1f, 120f), new Color(0.35f, 0.38f, 0.35f));

		// Три стены на z = -8: тонкая, средняя, толстая.
		AddWall(-6f, 0.1f);
		AddWall(0f, 0.5f);
		AddWall(6f, 1.5f);

		AddDummy(new Vector3(-6f, 0f, -12f), 0, false, 0f);
		AddDummy(new Vector3(0f, 0f, -12f), 0, false, 0f);
		AddDummy(new Vector3(6f, 0f, -12f), 0, false, 0f);

		// Открытое пространство: без брони, с бронёй и шлемом, движущийся, дальний.
		AddDummy(new Vector3(-10f, 0f, -22f), 0, false, 0f);
		AddDummy(new Vector3(0f, 0f, -26f), 100, true, 0f);
		AddDummy(new Vector3(10f, 0f, -22f), 0, false, 4f);
		AddDummy(new Vector3(0f, 0f, -60f), 100, false, 0f);

		// Укрытия для проверки присеста и прыжка.
		AddSolid(new Vector3(3f, 0.5f, -2f), new Vector3(1.5f, 1.0f, 1.5f), new Color(0.6f, 0.5f, 0.35f));
		AddSolid(new Vector3(-3f, 0.7f, -2f), new Vector3(1.5f, 1.4f, 1.5f), new Color(0.55f, 0.45f, 0.3f));
		AddSolid(new Vector3(0f, 0.55f, -3f), new Vector3(2.5f, 1.1f, 0.4f), new Color(0.5f, 0.5f, 0.55f));
	}

	private void AddWall(float x, float thickness)
	{
		AddSolid(new Vector3(x, 1.5f, -8f), new Vector3(4f, 3f, thickness), new Color(0.65f, 0.62f, 0.58f));

		var label = new Label3D
		{
			Text = $"{thickness:0.0} m",
			Position = new Vector3(x, 3.4f, -7f),
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.01f,
			FontSize = 64
		};
		AddChild(label);
	}

	private void AddDummy(Vector3 position, int armor, bool helmet, float strafe)
	{
		AddChild(new TargetDummy
		{
			Position = position,
			StartArmor = armor,
			StartHelmet = helmet,
			StrafeAmplitude = strafe
		});
	}

	private StaticBody3D AddSolid(Vector3 center, Vector3 size, Color color)
	{
		var body = new StaticBody3D { Position = center };
		body.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = color }
		});
		body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
		AddChild(body);
		return body;
	}
}
