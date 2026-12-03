using Godot;

namespace Tactical5v5.Player;

// Временная тестовая сцена для проверки управления. Позже заменим на настоящую карту и игрока.
public partial class ControlsTest : Node3D
{
	private Node3D _player;
	private Node3D _head;
	private Camera3D _camera;
	private Label _debug;
	private float _pitch;
	private float _velocityY;
	private string _lastAction = "-";

	public override void _Ready()
	{
		BuildWorld();

		AddChild(new TouchControls());

		var layer = new CanvasLayer { Layer = 10 };
		_debug = new Label { Position = new Vector2(24f, 16f) };
		_debug.AddThemeFontSizeOverride("font_size", 22);
		layer.AddChild(_debug);
		AddChild(layer);

		InputBridge.ActionPressed += OnActionPressed;
	}

	public override void _ExitTree()
	{
		InputBridge.ActionPressed -= OnActionPressed;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		Vector2 look = InputBridge.ConsumeLook();
		look = AimAssist.Apply(_camera, look, dt);

		_player.RotateY(-look.X);
		_pitch = Mathf.Clamp(_pitch + look.Y, -1.5f, 1.5f);
		_head.Rotation = new Vector3(_pitch, 0f, 0f);

		Vector2 move = InputBridge.Move;
		float speed = 4.5f * (InputBridge.Crouching ? 0.5f : 1f);
		Vector3 direction = _player.GlobalTransform.Basis * new Vector3(move.X, 0f, -move.Y);

		Vector3 position = _player.Position + direction * speed * dt;

		bool onGround = position.Y <= 0.001f;
		if (onGround && InputBridge.IsDown(ControlAction.Jump))
		{
			_velocityY = 5f;
		}

		_velocityY -= 14f * dt;
		position.Y += _velocityY * dt;
		if (position.Y < 0f)
		{
			position.Y = 0f;
			_velocityY = 0f;
		}

		_player.Position = position;

		float headY = InputBridge.Crouching ? 1.1f : 1.6f;
		_head.Position = _head.Position.Lerp(new Vector3(0f, headY, 0f), Mathf.Min(1f, 12f * dt));

		_debug.Text =
			$"Move: {move.X:0.00}, {move.Y:0.00}\n" +
			$"Fire: {InputBridge.Fire}  Aim: {InputBridge.Aiming}  Crouch: {InputBridge.Crouching}\n" +
			$"Scoreboard: {InputBridge.ScoreboardHeld}\n" +
			$"Last action: {_lastAction}\n" +
			$"FPS: {Engine.GetFramesPerSecond()}";
	}

	private void OnActionPressed(ControlAction action)
	{
		_lastAction = action.ToString();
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

		AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(80f, 80f) },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.38f, 0.35f) }
		});

		// Ориентиры, чтобы было видно движение.
		for (int i = 0; i < 12; i++)
		{
			float angle = i * Mathf.Tau / 12f;
			var pillar = new MeshInstance3D
			{
				Mesh = new BoxMesh { Size = new Vector3(1f, 3f, 1f) },
				MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.6f, 0.55f, 0.4f) },
				Position = new Vector3(Mathf.Cos(angle) * 20f, 1.5f, Mathf.Sin(angle) * 20f)
			};
			AddChild(pillar);
		}

		// Цели для проверки aim-assist.
		Vector3[] targetPositions =
		{
			new Vector3(0f, 0f, -8f),
			new Vector3(6f, 0f, -12f),
			new Vector3(-6f, 0f, -12f),
			new Vector3(10f, 0f, -4f),
			new Vector3(-10f, 0f, -4f)
		};

		foreach (Vector3 p in targetPositions)
		{
			var target = new Node3D { Name = "Target", Position = p };
			target.AddChild(new MeshInstance3D
			{
				Mesh = new BoxMesh { Size = new Vector3(0.8f, 1.8f, 0.8f) },
				MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.25f, 0.2f) },
				Position = new Vector3(0f, 0.9f, 0f)
			});
			target.AddToGroup(AimAssist.TargetGroup);
			AddChild(target);
		}

		_player = new Node3D();
		AddChild(_player);

		_head = new Node3D { Position = new Vector3(0f, 1.6f, 0f) };
		_player.AddChild(_head);

		_camera = new Camera3D { Fov = 75f, Current = true };
		_head.AddChild(_camera);
	}
}
