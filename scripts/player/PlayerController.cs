using Godot;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Player;

// Игрок от первого лица. Собирается целиком из кода: добавьте узел в сцену и вызовите Gun.ResetLoadout(...).
public partial class PlayerController : CharacterBody3D
{
	// Горизонтальный FOV (камера с KeepAspect.Width).
	public const float BaseFov = 100f;

	public const float StandHeight = 1.83f;
	public const float CrouchHeight = 1.37f;
	public const float StandEye = 1.63f;
	public const float CrouchEye = 1.17f;

	private const float Radius = 0.4f;
	// Значения CS (юниты × 0.0254): gravity 800, jump 301.99, friction 5.2, stopspeed 80.
	private const float Gravity = 20.32f;
	private const float JumpSpeed = 7.67f;
	private const float Friction = 5.2f;
	private const float StopSpeed = 2.03f;
	private const float GroundAccel = 5.5f;
	private const float AirAccel = 12f;
	private const float AirWishCap = 0.76f;
	private const float CrouchSpeedMul = 0.34f;
	private const float WalkSpeedMul = 0.52f;
	// Отклонение джойстика меньше этой доли радиуса — медленный шаг.
	private const float WalkStickThreshold = 0.6f;
	// Бесшумно, пока скорость ниже этой доли максимальной.
	private const float NoisySpeedFraction = 0.58f;

	public Camera3D Cam { get; private set; }
	public Node3D Head { get; private set; }
	public PlayerHealth Health { get; private set; }
	public HitboxRig Rig { get; private set; }
	public WeaponController Gun { get; private set; }
	public Viewmodel View { get; private set; }
	public FootstepAudio Footsteps { get; private set; }

	public bool InputEnabled { get; set; } = true;
	public bool IsCrouched { get; private set; }
	public bool IsWalking { get; private set; }
	public float HorizontalSpeed { get; private set; }

	private CapsuleShape3D _shape;
	private CollisionShape3D _collision;
	private float _yaw;
	private float _pitch;
	private float _eye = StandEye;
	private float _jumpBuffer;

	public override void _EnterTree()
	{
		InputBridge.ActionPressed += OnActionPressed;
	}

	public override void _ExitTree()
	{
		InputBridge.ActionPressed -= OnActionPressed;
	}

	public override void _Ready()
	{
		// Слой 2 — player, сталкиваемся только с миром (слой 1).
		CollisionLayer = 2;
		CollisionMask = 1;
		FloorMaxAngle = Mathf.DegToRad(46f);
		FloorSnapLength = 0.35f;
		UpDirection = Vector3.Up;

		_shape = new CapsuleShape3D { Radius = Radius, Height = StandHeight };
		_collision = new CollisionShape3D
		{
			Shape = _shape,
			Position = new Vector3(0f, StandHeight * 0.5f, 0f)
		};
		AddChild(_collision);

		Head = new Node3D { Position = new Vector3(0f, StandEye, 0f) };
		AddChild(Head);

		Cam = new Camera3D
		{
			Fov = BaseFov,
			KeepAspect = Camera3D.KeepAspectEnum.Width,
			Near = 0.05f,
			Far = 300f,
			Current = true
		};
		Head.AddChild(Cam);

		Health = new PlayerHealth();
		AddChild(Health);

		Rig = new HitboxRig();
		AddChild(Rig);
		Rig.Setup(Health, StandHeight);
		Health.Rig = Rig;

		Footsteps = new FootstepAudio();
		AddChild(Footsteps);

		View = new Viewmodel();
		Cam.AddChild(View);

		Gun = new WeaponController();
		AddChild(Gun);
		Gun.Init(this, View);

		Health.Died += OnDied;
	}

	// Базис прицеливания: рыскание + тангаж + отдача (в градусах: X вправо, Y вверх).
	public Basis GetAimBasis(Vector2 punchDeg)
	{
		float yaw = _yaw - Mathf.DegToRad(punchDeg.X);
		float pitch = _pitch + Mathf.DegToRad(punchDeg.Y);
		return new Basis(Vector3.Up, yaw) * new Basis(Vector3.Right, pitch);
	}

	public void Respawn(Vector3 position, float yaw)
	{
		GlobalPosition = position;
		Velocity = Vector3.Zero;
		_yaw = yaw;
		_pitch = 0f;
		SetCrouched(false);
		Health.Reset();
		Rig.SetEnabled(true);
		InputEnabled = true;
	}

	private void OnActionPressed(ControlAction action)
	{
		if (action == ControlAction.Jump)
		{
			_jumpBuffer = 0.12f;
		}
	}

	private void OnDied(Node attacker)
	{
		InputEnabled = false;
		Rig.SetEnabled(false);
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		bool alive = Health.Alive && InputEnabled;

		UpdateStance(alive && InputBridge.Crouching);

		Vector3 vel = Velocity;
		bool grounded = IsOnFloor();

		Vector2 input = alive ? InputBridge.Move : Vector2.Zero;
		float mag = Mathf.Min(1f, input.Length());
		bool moving = mag > 0.01f;
		IsWalking = moving && mag < WalkStickThreshold;

		float maxSpeed = Gun.CurrentMoveSpeed;
		float wishSpeed = 0f;
		Vector3 wishDir = Vector3.Zero;
		if (moving)
		{
			wishSpeed = maxSpeed * (IsWalking ? WalkSpeedMul : 1f);
			if (IsCrouched)
			{
				wishSpeed = Mathf.Min(wishSpeed, maxSpeed * CrouchSpeedMul);
			}

			wishDir = (new Basis(Vector3.Up, _yaw) * new Vector3(input.X, 0f, -input.Y)).Normalized();
		}

		_jumpBuffer = Mathf.Max(0f, _jumpBuffer - dt);
		bool jumped = false;
		if (_jumpBuffer > 0f && grounded && alive)
		{
			vel.Y = JumpSpeed;
			jumped = true;
			_jumpBuffer = 0f;
			Footsteps.Jumped();
		}

		if (grounded && !jumped)
		{
			// Трение как в Source.
			float speed = new Vector2(vel.X, vel.Z).Length();
			if (speed > 0.001f)
			{
				float drop = Mathf.Max(speed, StopSpeed) * Friction * dt;
				float scale = Mathf.Max(speed - drop, 0f) / speed;
				vel.X *= scale;
				vel.Z *= scale;
			}

			vel = Accelerate(vel, wishDir, wishSpeed, wishSpeed, GroundAccel, dt);
			vel.Y = -1f;
		}
		else
		{
			vel.Y -= Gravity * dt;
			vel = Accelerate(vel, wishDir, wishSpeed, Mathf.Min(wishSpeed, AirWishCap), AirAccel, dt);
		}

		Velocity = vel;
		MoveAndSlide();

		bool nowGrounded = IsOnFloor();
		if (!grounded && nowGrounded && vel.Y < -3f)
		{
			Footsteps.Landed(-vel.Y);
			View.Landed(Mathf.Clamp(-vel.Y / 10f, 0f, 1f));
		}

		Vector3 v = Velocity;
		HorizontalSpeed = new Vector2(v.X, v.Z).Length();

		bool noisy = alive && nowGrounded && HorizontalSpeed > maxSpeed * NoisySpeedFraction;
		Footsteps.Tick(dt, HorizontalSpeed, noisy);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		bool alive = Health.Alive && InputEnabled;

		Vector2 look = InputBridge.ConsumeLook();
		if (alive)
		{
			look = AimAssist.Apply(Cam, look, dt);
		}
		else
		{
			look = Vector2.Zero;
		}

		_yaw -= look.X;
		_pitch = Mathf.Clamp(_pitch + look.Y, -1.5f, 1.5f);
		Rotation = new Vector3(0f, _yaw, 0f);

		Vector2 punch = Gun.VisualPunch;
		Head.Rotation = new Vector3(
			_pitch + Mathf.DegToRad(punch.Y),
			-Mathf.DegToRad(punch.X),
			0f);

		float eyeTarget = !Health.Alive ? 0.4f : (IsCrouched ? CrouchEye : StandEye);
		_eye = Mathf.Lerp(_eye, eyeTarget, Mathf.Min(1f, 14f * dt));
		Head.Position = new Vector3(0f, _eye, 0f);

		Cam.Fov = Mathf.Lerp(Cam.Fov, Gun.TargetFov, Mathf.Min(1f, 14f * dt));

		float speedRatio = HorizontalSpeed / Mathf.Max(0.1f, Gun.CurrentMoveSpeed);
		View.Animate(dt, speedRatio, IsOnFloor(), look);
	}

	private static Vector3 Accelerate(Vector3 vel, Vector3 wishDir, float wishSpeed, float cap, float accel, float dt)
	{
		float current = vel.Dot(wishDir);
		float add = cap - current;
		if (add <= 0f)
		{
			return vel;
		}

		float amount = Mathf.Min(accel * dt * wishSpeed, add);
		return vel + wishDir * amount;
	}

	private void UpdateStance(bool wantCrouch)
	{
		if (wantCrouch && !IsCrouched)
		{
			SetCrouched(true);
		}
		else if (!wantCrouch && IsCrouched && HasHeadroom())
		{
			SetCrouched(false);
		}
	}

	private void SetCrouched(bool value)
	{
		IsCrouched = value;
		float h = value ? CrouchHeight : StandHeight;
		_shape.Height = h;
		_collision.Position = new Vector3(0f, h * 0.5f, 0f);
		Rig.SetHeight(h);
	}

	private bool HasHeadroom()
	{
		PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
		Vector3 from = GlobalPosition + Vector3.Up * (CrouchHeight - 0.05f);
		Vector3 to = GlobalPosition + Vector3.Up * (StandHeight + 0.02f);
		var query = PhysicsRayQueryParameters3D.Create(from, to, 1);
		return space.IntersectRay(query).Count == 0;
	}
}
