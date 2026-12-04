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
			if (_noiseTimer <= 0f)
			{
				_noiseTimer = _rng.RandfRange(0.2f, 0.4f);
				_noise = new Vector2(_rng.RandfRange(-1f, 1f), _rng.RandfRange(-1f, 1f));
			}

			Vector3 toTarget = _aimPoint - EyePos;
			float dist = toTarget.Length();
			float err = Mathf.Tan(Mathf.DegToRad(Skill.AimError)) * (1f + HorizontalSpeed * 0.12f);
			if (_blind > 0f)
			{
				err *= 3f;
			}

			Vector3 right = new Basis(Vector3.Up, _yaw) * Vector3.Right;
			Vector3 noisy = _aimPoint + right * (_noise.X * err * dist) + Vector3.Up * (_noise.Y * err * dist);
			Angles(noisy - EyePos, out yawTarget, out pitchTarget);
		}
		else if (_hasLook)
		{
			turn = Mathf.DegToRad(200f);
			Angles(_lookPoint - EyePos, out yawTarget, out pitchTarget);
		}
		else if (HorizontalSpeed > 0.5f)
		{
			turn = Mathf.DegToRad(360f);
			yawTarget = Mathf.Atan2(-Velocity.X, -Velocity.Z);
			pitchTarget = 0f;
		}
		else
		{
			return;
		}

		float dy = WrapAngle(yawTarget - _yaw);
		float stepY = Mathf.Min(Mathf.Abs(dy), turn * dt);
		_yaw += (dy < 0f ? -1f : 1f) * stepY;

		float dp = pitchTarget - _pitch;
		float stepP = Mathf.Min(Mathf.Abs(dp), turn * dt);
		_pitch = Mathf.Clamp(_pitch + (dp < 0f ? -1f : 1f) * stepP, -1.4f, 1.4f);

		Rotation = new Vector3(0f, _yaw, 0f);
	}

	private static void Angles(Vector3 dir, out float yaw, out float pitch)
	{
		if (dir.LengthSquared() < 0.0001f)
		{
			yaw = 0f;
			pitch = 0f;
			return;
		}

		yaw = Mathf.Atan2(-dir.X, -dir.Z);
		pitch = Mathf.Asin(Mathf.Clamp(dir.Normalized().Y, -1f, 1f));
	}

	private static float WrapAngle(float a)
	{
		while (a > Mathf.Pi)
		{
			a -= Mathf.Tau;
		}

		while (a < -Mathf.Pi)
		{
			a += Mathf.Tau;
		}

		return a;
	}

	// Угол в градусах между текущим прицелом и точкой.
	public float AimErrorTo(Vector3 point)
	{
		Vector3 d = point - EyePos;
		if (d.LengthSquared() < 0.001f)
		{
			return 0f;
		}

		return Mathf.RadToDeg(AimForward.AngleTo(d.Normalized()));
	}

	// ---------- Зрение ----------

	// point — видимая точка врага (грудь или голова).
	public bool CanSee(PlayerSlot enemy, out Vector3 point)
	{
		point = Vector3.Zero;
		if (_blind > 0f || enemy == null || !enemy.Alive)
		{
			return false;
		}

		Vector3 eye = EyePos;
		Vector3 chest = enemy.Position + Vector3.Up * 1.1f;
		Vector3 to = chest - eye;
		float dist = to.Length();
		if (dist > Skill.ViewRange || dist < 0.1f)
		{
			return false;
		}

		float cos = Mathf.Cos(Mathf.DegToRad(Skill.Fov * 0.5f));
		if (AimForward.Dot(to / dist) < cos)
		{
			return false;
		}

		PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
		Vector3 head = enemy.Position + Vector3.Up * 1.62f;

		foreach (Vector3 target in new[] { chest, head })
		{
			if (GrenadeEffects.SmokeBlocks(eye, target))
			{
				continue;
			}

			var query = PhysicsRayQueryParameters3D.Create(eye, target, 1);
			query.CollideWithAreas = false;
			if (space.IntersectRay(query).Count == 0)
			{
				point = target;
				return true;
			}
		}

		return false;
	}

	// ---------- Оружие ----------

	private static Gun MakeGun(string id)
	{
		if (string.IsNullOrEmpty(id))
		{
			return null;
		}

		WeaponData d = WeaponDb.Get(id);
		return d == null ? null : new Gun { Data = d, Mag = d.MagSize, Reserve = d.Reserve };
	}

	private void Select(Gun gun)
	{
		_cur = gun;
		_reloading = false;
		_inaccuracy = 0f;
		if (gun != null)
		{
			_readyTime = Now + gun.Data.DrawTime;
			_nextShot = _readyTime;
		}
	}

	private void UpdateWeapon(float dt)
	{
		if (_cur == null)
		{
			return;
		}

		double now = Now;
		WeaponData d = _cur.Data;

		if (_reloading && now >= _reloadEnd)
		{
			int take = Mathf.Min(d.MagSize - _cur.Mag, _cur.Reserve);
			_cur.Mag += take;
			_cur.Reserve -= take;
			_reloading = false;
		}

		_inaccuracy = Mathf.Max(0f, _inaccuracy - d.SpreadRecovery * dt);

		if (d.MagSize > 0)
		{
			if (_cur.Mag <= 0 && _cur.Reserve > 0 && !_reloading)
			{
				StartReload();
			}
			else if (_cur.Mag <= 0 && _cur.Reserve <= 0)
			{
				SwitchToBackup();
				return;
			}
			else if (!_hasAim && !_reloading && _cur.Reserve > 0 && _cur.Mag < d.MagSize * 0.35f)
			{
				StartReload();
			}
		}

		if (!WantFire || !_hasAim || _reloading || now < _nextShot || now < _readyTime)
		{
			return;
		}

		float dist = EyePos.DistanceTo(_aimPoint);
		float cone = Mathf.Max(2.5f, Mathf.RadToDeg(Mathf.Atan2(0.3f, Mathf.Max(dist, 1f))));
		if (d.MagSize <= 0 && dist > d.Range)
		{
			return;
		}

		if (AimErrorTo(_aimPoint) <= cone)
		{
			Shoot(now);
		}
	}

	private void StartReload()
	{
		WeaponData d = _cur.Data;
		if (_reloading || d.MagSize <= 0 || _cur.Mag >= d.MagSize || _cur.Reserve <= 0)
		{
			return;
		}

		_reloading = true;
		_reloadEnd = Now + d.ReloadTime;
		SoundBus.Emit(GlobalPosition, 12f, SoundKind.Reload, this);
	}

	private void SwitchToBackup()
	{
		Gun pick = _knife;
		foreach (Gun g in new[] { _primary, _secondary })
		{
			if (g != null && (g.Mag > 0 || g.Reserve > 0))
			{
				pick = g;
				break;
			}
		}

		if (pick != null && pick != _cur)
		{
			Select(pick);
		}
	}

	private void Shoot(double now)
	{
		WeaponData d = _cur.Data;
		bool melee = d.MagSize <= 0;
		if (!melee)
		{
			_cur.Mag--;
		}

		_nextShot = now + d.FireInterval + (d.Auto ? 0.0 : Skill.SemiDelay * _rng.RandfRange(0.5f, 1.5f));
		ShotCounter++;

		float spread = ComputeSpread(d);
		PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
		Basis aim = AimBasis;
		Vector3 origin = EyePos;
		Vector3 muzzle = origin + aim * new Vector3(0.18f, -0.15f, -0.6f);
		Godot.Collections.Array<Rid> exclude = Rig.GetRids();

		int pellets = Mathf.Max(1, d.Pellets);
		for (int i = 0; i < pellets; i++)
		{
			Vector3 dir = ApplySpread(aim, spread);
			_reports.Clear();
			_impacts.Clear();
			Vector3 end = Ballistics.Trace(space, origin, dir, d, this, exclude, _reports, _impacts);

			if (!melee)
			{
				SpawnTracer(muzzle, end);
			}
		}

		_inaccuracy = Mathf.Min(d.SpreadMax, _inaccuracy + d.SpreadPerShot);

		if (!melee)
		{
			_shotSfx.Stream = ProceduralSfx.Shot(d.ShotWeight);
			_shotSfx.MaxDistance = Mathf.Max(10f, d.SoundRadius);
			_shotSfx.PitchScale = _rng.RandfRange(0.95f, 1.05f);
			_shotSfx.Play();
		}

		SoundBus.Emit(GlobalPosition, d.SoundRadius, SoundKind.Shot, this);
	}

	private float ComputeSpread(WeaponData d)
	{
		float ratio = HorizontalSpeed / Mathf.Max(0.1f, d.MoveSpeed);
		float moveFactor = Mathf.Clamp((ratio - 0.34f) / 0.66f, 0f, 1f);

		float spread = d.SpreadBase + d.SpreadMove * moveFactor + _inaccuracy;
		if (!IsOnFloor())
		{
			spread += d.SpreadAir;
		}

		return spread * Skill.SpreadMul;
	}

	private Vector3 ApplySpread(Basis aim, float spreadDeg)
	{
		Vector3 forward = aim * Vector3.Forward;
		if (spreadDeg <= 0.001f)
		{
			return forward;
		}

		float angle = _rng.Randf() * Mathf.Tau;
		float radius = Mathf.Tan(Mathf.DegToRad(spreadDeg)) * Mathf.Sqrt(_rng.Randf());
		Vector3 right = aim * Vector3.Right;
		Vector3 up = aim * Vector3.Up;
		return (forward + (right * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * radius).Normalized();
	}

	private void SpawnTracer(Vector3 from, Vector3 to)
	{
		float len = from.DistanceTo(to);
		Node root = GetParent();
		if (len < 0.5f || root == null)
		{
			return;
		}

		_tracerMaterial ??= new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(1f, 0.85f, 0.45f)
		};

		var mesh = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3(0.015f, 0.015f, len) },
			MaterialOverride = _tracerMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		root.AddChild(mesh);
		mesh.GlobalPosition = (from + to) * 0.5f;

		Vector3 dir = (to - from) / len;
		Vector3 up = Mathf.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up;
		mesh.LookAt(to, up);

		GetTree().CreateTimer(0.06).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(mesh))
			{
				mesh.QueueFree();
			}
		};
	}

	// ---------- Гранаты ----------

	public bool ThrowGrenade(GrenadeData grenade, Vector3 target)
	{
		if (grenade == null || Slot == null || Match == null)
		{
			return false;
		}

		int index = Slot.Loadout.Grenades.IndexOf(grenade.Id);
		if (index < 0)
		{
			return false;
		}

		Slot.Loadout.Grenades.RemoveAt(index);

		Vector3 forward = new Basis(Vector3.Up, _yaw) * Vector3.Forward;
		Vector3 origin = EyePos + forward * 0.5f;
		GrenadeProjectile.Spawn(Match, this, grenade, origin, ComputeThrow(origin, target));
		return true;
	}

	private static Vector3 ComputeThrow(Vector3 origin, Vector3 target)
	{
		const float g = 9.8f;
		Vector3 delta = target - origin;
		var flat = new Vector3(delta.X, 0f, delta.Z);
		float d = Mathf.Max(0.5f, flat.Length());
		Vector3 dir = flat.LengthSquared() > 0.0001f ? flat.Normalized() : Vector3.Forward;

		foreach (float theta in new[] { 0.62f, 0.8f, 1.0f })
		{
			float cos = Mathf.Cos(theta);
			float denom = 2f * cos * cos * (d * Mathf.Tan(theta) - delta.Y);
			if (denom <= 0.01f)
			{
				continue;
			}

			float v = Mathf.Sqrt(g * d * d / denom);
			if (v <= 28f)
			{
				return dir * (cos * v) + Vector3.Up * (Mathf.Sin(theta) * v);
			}
		}

		return dir * (Mathf.Cos(0.7f) * 28f) + Vector3.Up * (Mathf.Sin(0.7f) * 28f);
	}

	// ---------- Звук, внешний вид ----------

	private void UpdateSteps(float dt)
	{
		float max = (_cur != null ? _cur.Data.MoveSpeed : 6f) * Skill.SpeedMul;
		float speed = HorizontalSpeed;
		bool noisy = IsOnFloor() && speed > max * 0.58f;
		if (!noisy)
		{
			_stride = FootstepAudio.StrideMeters * 0.6f;
			return;
		}

		_stride += speed * dt;
		if (_stride >= FootstepAudio.StrideMeters)
		{
			_stride -= FootstepAudio.StrideMeters;
			_stepVariant++;
			_stepSfx.Stream = ProceduralSfx.Footstep(_stepVariant);
			_stepSfx.PitchScale = _rng.RandfRange(0.92f, 1.08f);
			_stepSfx.Play();
			SoundBus.Emit(GlobalPosition, FootstepAudio.RunRadius, SoundKind.Footstep, this);
		}
	}

	private void OnSound(Vector3 position, float radius, SoundKind kind, Node source)
	{
		if (Brain != null && Health != null && Health.Alive && source != this)
		{
			Brain.OnSound(position, radius, kind, source);
		}
	}

	private void OnDied(Node attacker)
	{
		Brain?.OnDeath();
		Visible = false;
		Rig.SetEnabled(false);
		CollisionLayer = 0;
		Velocity = Vector3.Zero;
		_reloading = false;
		WantFire = false;
		UseHeld = false;
		UpdateAimGroup();
	}

	private void UpdateAimGroup()
	{
		if (!IsInsideTree())
		{
			return;
		}

		bool want = _aimAssist && Health != null && Health.Alive;
		bool has = IsInGroup(AimAssist.TargetGroup);
		if (want && !has)
		{
			AddToGroup(AimAssist.TargetGroup);
		}
		else if (!want && has)
		{
			RemoveFromGroup(AimAssist.TargetGroup);
		}
	}

	public void RefreshAppearance()
	{
		if (_torsoMaterial == null || Slot == null || Match == null)
		{
			return;
		}

		bool attackers = Match.SideOf(Slot.Team) == TeamSide.T;
		_torsoMaterial.AlbedoColor = attackers ? new Color(0.85f, 0.45f, 0.15f) : new Color(0.2f, 0.4f, 0.8f);
	}

	// Название места для реплик рации.
	public string Describe(Vector3 position)
	{
		foreach (Node n in GetTree().GetNodesInGroup(BombSite.Group))
		{
			if (n is BombSite site && position.DistanceTo(site.GlobalPosition) <= site.Radius * 2.2f)
			{
				return BotConfig.PlaceNearSite.Replace("{site}", site.SiteName);
			}
		}

		return BotConfig.PlaceMid;
	}

	private void BuildVisual()
	{
		float h = PlayerController.StandHeight;
		float legs = h * 0.41f;
		float body = h * 0.41f;
		float head = h * 0.18f;

		_visual = new Node3D();
		AddChild(_visual);

		_torsoMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.3f, 0.3f, 0.3f) };

		AddBox(new Vector3(0f, legs * 0.5f, 0f), new Vector3(0.55f, legs, 0.35f),
			new StandardMaterial3D { AlbedoColor = new Color(0.22f, 0.25f, 0.33f) });
		AddBox(new Vector3(0f, legs + body * 0.5f, 0f), new Vector3(0.68f, body, 0.42f), _torsoMaterial);
		AddBox(new Vector3(0f, legs + body + head * 0.5f, 0f), new Vector3(0.30f, head, 0.30f),
			new StandardMaterial3D { AlbedoColor = new Color(0.85f, 0.70f, 0.55f) });
		AddBox(new Vector3(0.28f, legs + body * 0.7f, -0.35f), new Vector3(0.08f, 0.1f, 0.55f),
			new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.12f, 0.14f) });

		_label = new Label3D
		{
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.006f,
			FontSize = 40,
			OutlineSize = 8,
			NoDepthTest = true,
			Position = new Vector3(0f, h + 0.35f, 0f)
		};
		AddChild(_label);
	}

	private void AddBox(Vector3 position, Vector3 size, StandardMaterial3D material)
	{
		_visual.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = material,
			Position = position
		});
	}

	private void UpdateLabel()
	{
		if (_label == null)
		{
			return;
		}

		string name = Slot != null ? Slot.Name : "Бот";
		string state = Brain != null ? Brain.State.ToString() : "";
		_label.Text = Health.Alive ? $"{name}\nHP {Health.Health}  {state}" : "";
	}
}
