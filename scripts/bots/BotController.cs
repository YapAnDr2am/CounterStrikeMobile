using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Player;
using Tactical5v5.Weapons;

namespace Tactical5v5.Bots;

// Тело бота: движение по навигации, прицеливание, стрельба hitscan, зрение, слух, броски гранат.
// Решения принимает BotBrain. Порядок создания: Configure → AddChild → MatchManager.AddPlayer → Attach.
public partial class BotController : CharacterBody3D, IMatchActor, IBlindable
{
	private sealed class Gun
	{
		public WeaponData Data;
		public int Mag;
		public int Reserve;
	}

	private const float Radius = 0.4f;
	private const float Gravity = 20.32f;

	private static StandardMaterial3D _tracerMaterial;

	private static double Now => Time.GetTicksMsec() / 1000.0;

	public MatchManager Match { get; private set; }
	public PlayerSlot Slot { get; private set; }
	public BotSkill Skill { get; private set; } = new BotSkill();
	public BotDifficulty Difficulty { get; private set; } = BotDifficulty.Normal;
	public BotBrain Brain { get; private set; }
	public PlayerHealth Health { get; private set; }
	public HitboxRig Rig { get; private set; }

	// IMatchActor
	public Node3D Body => this;
	public bool WantsUse => UseHeld;
	public bool IsStill => HorizontalSpeed < 0.6f && IsOnFloor();

	// Намерения, которые мозг выставляет каждый тик.
	public bool UseHeld;
	public bool WantFire;

	public int ShotCounter { get; private set; }
	public float HorizontalSpeed => new Vector2(Velocity.X, Velocity.Z).Length();
	public bool Alive => Health != null && Health.Alive;
	public bool IsBlind => _blind > 0f;
	public bool IsFrozen => _frozen;
	public Vector3 EyePos => GlobalPosition + Vector3.Up * 1.63f;
	public Basis AimBasis => new Basis(Vector3.Up, _yaw) * new Basis(Vector3.Right, _pitch);
	public Vector3 AimForward => AimBasis * Vector3.Forward;
	public WeaponData CurrentWeapon => _cur?.Data;
	public bool IsReloading => _reloading;

	// Включает цель в aim-assist игрока (только враги игрока).
	public bool AimAssistTarget
	{
		get => _aimAssist;
		set
		{
			_aimAssist = value;
			UpdateAimGroup();
		}
	}

	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
	private readonly System.Collections.Generic.List<HitReport> _reports = new System.Collections.Generic.List<HitReport>();
	private readonly System.Collections.Generic.List<Vector3> _impacts = new System.Collections.Generic.List<Vector3>();

	private CapsuleShape3D _shape;
	private NavigationAgent3D _agent;
	private Node3D _visual;
	private StandardMaterial3D _torsoMaterial;
	private Label3D _label;
	private AudioStreamPlayer3D _shotSfx;
	private AudioStreamPlayer3D _stepSfx;

	private bool _aimAssist;
	private bool _frozen;
	private float _yaw;
	private float _pitch;
	private float _blind;
	private float _labelTimer;
	private float _stride;
	private int _stepVariant;

	private bool _hasGoal;
	private Vector3 _goal;
	private float _goalSpeed;
	private float _arrive;
	private float _strafe;
	private bool _hasAim;
	private Vector3 _aimPoint;
	private bool _hasLook;
	private Vector3 _lookPoint;
	private Vector2 _noise;
	private float _noiseTimer;

	private Gun _primary;
	private Gun _secondary;
	private Gun _knife;
	private Gun _cur;
	private bool _reloading;
	private double _reloadEnd;
	private double _nextShot;
	private double _readyTime;
	private float _inaccuracy;

	public void Configure(MatchManager match, BotDifficulty difficulty)
	{
		Match = match;
		SetDifficulty(difficulty);
	}

	public void SetDifficulty(BotDifficulty difficulty)
	{
		Difficulty = difficulty;
		Skill = BotConfig.Skill(difficulty);
	}

	public void Attach(PlayerSlot slot)
	{
		Slot = slot;
		Brain = new BotBrain(this, Match, slot);
		RefreshAppearance();
	}

	public override void _EnterTree()
	{
		SoundBus.Emitted += OnSound;
	}

	public override void _ExitTree()
	{
		SoundBus.Emitted -= OnSound;
	}

	public override void _Ready()
	{
		_rng.Randomize();

		CollisionLayer = 4;
		CollisionMask = 1;
		FloorMaxAngle = Mathf.DegToRad(46f);
		FloorSnapLength = 0.35f;

		_shape = new CapsuleShape3D { Radius = Radius, Height = PlayerController.StandHeight };
		AddChild(new CollisionShape3D
		{
			Shape = _shape,
			Position = new Vector3(0f, PlayerController.StandHeight * 0.5f, 0f)
		});

		Health = new PlayerHealth();
		AddChild(Health);

		Rig = new HitboxRig();
		AddChild(Rig);
		Rig.Setup(Health, PlayerController.StandHeight);
		Health.Rig = Rig;

		BuildVisual();

		_agent = new NavigationAgent3D
		{
			PathDesiredDistance = 0.6f,
			TargetDesiredDistance = 0.8f,
			Radius = Radius,
			Height = 1.8f,
			AvoidanceEnabled = false
		};
		AddChild(_agent);

		_shotSfx = new AudioStreamPlayer3D { UnitSize = 10f, VolumeDb = -3f };
		AddChild(_shotSfx);
		_stepSfx = new AudioStreamPlayer3D
		{
			UnitSize = 8f,
			MaxDistance = FootstepAudio.RunRadius,
			VolumeDb = -6f
		};
		AddChild(_stepSfx);

		Health.Died += OnDied;
		Health.Changed += UpdateLabel;
		UpdateLabel();
	}

	// ---------- IMatchActor ----------

	public void Respawn(Vector3 position, float yaw)
	{
		GlobalPosition = position;
		Velocity = Vector3.Zero;
		_yaw = yaw;
		_pitch = 0f;
		Rotation = new Vector3(0f, yaw, 0f);
		_blind = 0f;
		_reloading = false;
		_inaccuracy = 0f;

		Health.Reset();
		Rig.SetEnabled(true);
		Visible = true;
		CollisionLayer = 4;
		ClearIntent();

		if (_agent != null)
		{
			_agent.TargetPosition = position;
		}

		UpdateAimGroup();
		Brain?.OnRespawn();
	}

	public void ApplyLoadout(Loadout loadout)
	{
		_primary = MakeGun(loadout.Primary);
		_secondary = MakeGun(loadout.Secondary);
		_knife = MakeGun(EconomyConfig.KnifeId);

		Health.SetArmor(loadout.Armor, loadout.Helmet);
		Select(_primary ?? _secondary ?? _knife);
	}

	public void SetFrozen(bool frozen)
	{
		_frozen = frozen;
		if (frozen)
		{
			ClearIntent();
		}
	}

	// Принять состояние заменяемого игрока: позиция, поворот, здоровье, броня.
	public void AdoptState(Vector3 position, float yaw, int hp, int armor, bool helmet, bool frozen)
	{
		GlobalPosition = position;
		Velocity = Vector3.Zero;
		_yaw = yaw;
		_pitch = 0f;
		Rotation = new Vector3(0f, yaw, 0f);
		Health.Restore(hp, armor, helmet);

		bool alive = hp > 0;
		Rig.SetEnabled(alive);
		Visible = alive;
		CollisionLayer = alive ? 4u : 0u;
		_frozen = frozen;

		UpdateAimGroup();
		Brain?.OnRespawn();
	}

	public void Blind(float seconds)
	{
		_blind = Mathf.Max(_blind, seconds);
		Brain?.OnBlinded();
	}

	// ---------- Намерения ----------

	public void ClearIntent()
	{
		_hasGoal = false;
		_strafe = 0f;
		_hasAim = false;
		_hasLook = false;
		WantFire = false;
		UseHeld = false;
	}

	// speed: 0..1 от максимальной скорости (0.5 — тихий шаг).
	public void GoTo(Vector3 position, float speed = 1f, float arrive = 1f)
	{
		_hasGoal = true;
		_goal = position;
		_goalSpeed = Mathf.Clamp(speed, 0.1f, 1f);
		_arrive = arrive;
	}

	public void SetStrafe(float value)
	{
		_strafe = Mathf.Clamp(value, -1f, 1f);
	}

	public void AimAt(Vector3 point)
	{
		_hasAim = true;
		_aimPoint = point;
	}

	public void Face(Vector3 point)
	{
		_hasLook = true;
		_lookPoint = point;
	}

	// ---------- Кадр ----------

	public override void _PhysicsProcess(double delta)
	{
		if (Brain == null || Health == null)
		{
			return;
		}

		float dt = (float)delta;
		_blind = Mathf.Max(0f, _blind - dt);

		if (!Health.Alive)
		{
			return;
		}

		ClearIntent();
		if (!_frozen)
		{
			Brain.Tick(dt);
		}

		UpdateMovement(dt);
		UpdateAim(dt);
		UpdateWeapon(dt);
		UpdateSteps(dt);

		_labelTimer -= dt;
		if (_labelTimer <= 0f)
		{
			_labelTimer = 0.3f;
			UpdateLabel();
		}
	}

	private void UpdateMovement(float dt)
	{
		float max = (_cur != null ? _cur.Data.MoveSpeed : 6f) * Skill.SpeedMul;
		Vector3 desired = Vector3.Zero;
		float factor = 0f;

		if (_hasGoal && !_frozen)
		{
			Vector3 flat = _goal - GlobalPosition;
			flat.Y = 0f;
			if (flat.Length() > _arrive)
			{
				Vector3 next = NextPathPoint();
				Vector3 dir = next - GlobalPosition;
				dir.Y = 0f;
				if (dir.LengthSquared() > 0.0004f)
				{
					desired = dir.Normalized();
					factor = _goalSpeed;
				}
			}
		}

		if (Mathf.Abs(_strafe) > 0.01f && !_frozen)
		{
			Vector3 right = new Basis(Vector3.Up, _yaw) * Vector3.Right;
			desired += right * _strafe;
			factor = Mathf.Max(factor, 0.75f);
		}

		if (desired.LengthSquared() > 1f)
		{
			desired = desired.Normalized();
		}

		Vector3 targetVel = desired * max * factor;
		Vector3 v = Velocity;
		var horiz = new Vector3(v.X, 0f, v.Z);
		float accel = targetVel.LengthSquared() > horiz.LengthSquared() ? 30f : 40f;
		horiz = horiz.MoveToward(targetVel, accel * dt);
		v.X = horiz.X;
		v.Z = horiz.Z;

		if (IsOnFloor())
		{
			v.Y = -1f;
		}
		else
		{
			v.Y -= Gravity * dt;
		}

		Velocity = v;
		MoveAndSlide();
	}

	private Vector3 NextPathPoint()
	{
		if (!NavReady())
		{
			return _goal;
		}

		if (_agent.TargetPosition.DistanceSquaredTo(_goal) > 0.25f)
		{
			_agent.TargetPosition = _goal;
		}

		return _agent.GetNextPathPosition();
	}

	private bool NavReady()
	{
		if (_agent == null)
		{
			return false;
		}

		Rid map = _agent.GetNavigationMap();
		return map.IsValid && NavigationServer3D.MapGetRegions(map).Count > 0;
	}

	public Vector3 SnapToNav(Vector3 point)
	{
		if (!NavReady())
		{
			return point;
		}

		return NavigationServer3D.MapGetClosestPoint(_agent.GetNavigationMap(), point);
	}

	private void UpdateAim(float dt)
	{
		float turn = Mathf.DegToRad(Skill.TurnSpeed) * (_blind > 0f ? 0.4f : 1f);
		float yawTarget;
		float pitchTarget;

		if (_hasAim)
		{
			_noiseTimer -= dt;
			if (_noiseTimer
