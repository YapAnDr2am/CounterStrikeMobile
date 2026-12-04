using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Player;

namespace Tactical5v5.Weapons;

// Оружие игрока: патроны, перезарядка, смена, стрельба, отдача и разброс.
public partial class WeaponController : Node
{
	public sealed class WeaponState
	{
		public WeaponData Data;
		public int Mag;
		public int Reserve;
	}

	public event System.Action<HitReport> HitConfirmed;
	public event System.Action<WeaponState> WeaponChanged;
	public event System.Action Fired;

	private static double Now => Time.GetTicksMsec() / 1000.0;

	private PlayerController _owner;
	private Viewmodel _view;
	private readonly WeaponState[] _slots = new WeaponState[3];
	private WeaponState _current;
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
	private readonly AudioStreamPlayer[] _sfx = new AudioStreamPlayer[3];
	private int _sfxIndex;

	private readonly List<HitReport> _reports = new List<HitReport>();
	private readonly List<Vector3> _impacts = new List<Vector3>();

	private StandardMaterial3D _tracerMaterial;
	private StandardMaterial3D _impactMaterial;

	private double _nextFireTime;
	private double _readyTime;
	private double _lastShotTime = -100.0;
	private double _reloadEndTime;
	private bool _reloading;
	private bool _prevFire;
	private int _shotIndex;
	private float _fireInaccuracy;
	private Vector2 _punch;
	private Vector2 _visualPunch;

	public WeaponState Current => _current;
	public bool IsReloading => _reloading;
	public float CurrentMoveSpeed => _current?.Data.MoveSpeed ?? 6.35f;
	// Визуальная отдача камеры в градусах: X вправо, Y вверх.
	public Vector2 VisualPunch => _visualPunch;

	public bool IsZoomed =>
		_current != null && _current.Data.ZoomFov > 0f && InputBridge.Aiming && !_reloading;

	public float TargetFov => IsZoomed ? _current.Data.ZoomFov : PlayerController.BaseFov;
	public float CurrentSpreadDeg => ComputeSpread();

	public void Init(PlayerController owner, Viewmodel view)
	{
		_owner = owner;
		_view = view;
		if (_current != null && _view != null)
		{
			_view.SetWeapon(_current.Data);
			_view.BeginDraw(Mathf.Max(0.05f, _current.Data.DrawTime));
		}
	}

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
		_rng.Randomize();

		for (int i = 0; i < _sfx.Length; i++)
		{
			_sfx[i] = new AudioStreamPlayer { VolumeDb = -3f };
			AddChild(_sfx[i]);
		}

		_tracerMaterial = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(1f, 0.85f, 0.45f)
		};
		_impactMaterial = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(1f, 0.45f, 0.1f)
		};
	}

	// ---------- Инвентарь ----------

	public void ResetLoadout(params string[] ids)
	{
		for (int i = 0; i < _slots.Length; i++)
		{
			_slots[i] = null;
		}

		_current = null;
		_reloading = false;

		foreach (string id in ids)
		{
			Give(id, false);
		}

		for (int i = 0; i < _slots.Length; i++)
		{
			if (_slots[i] != null)
			{
				Equip(_slots[i]);
				break;
			}
		}
	}

	public bool Give(string id, bool equipIfEmpty = true)
	{
		WeaponData data = WeaponDb.Get(id);
		if (data == null)
		{
			return false;
		}

		int slot = Mathf.Clamp(data.Slot, 0, 2);
		var state = new WeaponState { Data = data, Mag = data.MagSize, Reserve = data.Reserve };
		bool replacingCurrent = _current != null && _current == _slots[slot];
		_slots[slot] = state;

		if (equipIfEmpty && (_current == null || replacingCurrent))
		{
			Equip(state);
		}

		return true;
	}

	public void EquipSlot(int slot)
	{
		if (slot < 0 || slot >= _slots.Length)
		{
			return;
		}

		WeaponState state = _slots[slot];
		if (state != null && state != _current)
		{
			Equip(state);
		}
	}

	public void CycleWeapon()
	{
		if (_current == null)
		{
			return;
		}

		int start = Mathf.Clamp(_current.Data.Slot, 0, 2);
		for (int step = 1; step <= _slots.Length; step++)
		{
			int index = (start + step) % _slots.Length;
			if (_slots[index] != null && _slots[index] != _current)
			{
				Equip(_slots[index]);
				return;
			}
		}
	}

	private void Equip(WeaponState state)
	{
		_current = state;
		_reloading = false;
		_shotIndex = 0;
		_fireInaccuracy = 0f;
		_readyTime = Now + state.Data.DrawTime;
		_nextFireTime = _readyTime;

		// Прицел в режиме переключателя не должен «залипать» после смены оружия.
		if (InputBridge.Aiming && InputBridge.Settings.AimToggle)
		{
			InputBridge.Press(ControlAction.Aim);
		}

		if (_view != null)
		{
			_view.SetWeapon(state.Data);
			_view.BeginDraw(Mathf.Max(0.05f, state.Data.DrawTime));
			_view.SetReloadProgress(-1f);
		}

		WeaponChanged?.Invoke(state);
	}

	// ---------- Ввод ----------

	private void OnActionPressed(ControlAction action)
	{
		if (_owner == null || !_owner.Health.Alive || !_owner.InputEnabled)
		{
			return;
		}

		if (action == ControlAction.Reload)
		{
			StartReload();
		}
		else if (action == ControlAction.SwitchWeapon)
		{
			CycleWeapon();
		}
	}

	public void StartReload()
	{
		if (_current == null || _reloading)
		{
			return;
		}

		WeaponData d = _current.Data;
		if (d.MagSize <= 0 || _current.Mag >= d.MagSize || _current.Reserve <= 0)
		{
			return;
		}

		_reloading = true;
		_reloadEndTime = Now + d.ReloadTime;
		PlayClick();
		SoundBus.Emit(_owner.GlobalPosition, 12f, SoundKind.Reload, _owner);
	}

	private void FinishReload()
	{
		WeaponData d = _current.Data;
		int need = d.MagSize - _current.Mag;
		int take = Mathf.Min(need, _current.Reserve);
		_current.Mag += take;
		_current.Reserve -= take;
		_reloading = false;
		_view?.SetReloadProgress(-1f);
	}

	// ---------- Кадр ----------

	public override void _Process(double delta)
	{
		if (_current == null || _owner == null)
		{
			return;
		}

		float dt = (float)delta;
		double now = Now;
		WeaponData d = _current.Data;
		bool alive = _owner.Health.Alive && _owner.InputEnabled;

		if (_reloading)
		{
			if (!alive)
			{
				_reloading = false;
				_view?.SetReloadProgress(-1f);
			}
			else if (now >= _reloadEndTime)
			{
				FinishReload();
			}
			else
			{
				float progress = 1f - (float)((_reloadEndTime - now) / Mathf.Max(0.01f, d.ReloadTime));
				_view?.SetReloadProgress(progress);
			}
		}

		bool fire = alive && InputBridge.Fire;
		bool edge = fire && !_prevFire;
		_prevFire = fire;

		if (fire && !_reloading && now >= _readyTime)
		{
			int guard = 0;
			while (now >= _nextFireTime && guard++ < 3)
			{
				if (!d.Auto && !edge)
				{
					break;
				}

				if (!Shoot(now) || !d.Auto)
				{
					break;
				}
			}
		}

		// Восстановление отдачи и разброса после паузы в стрельбе.
		double hold = Mathf.Min(d.FireInterval * 1.4f + 0.03f, 0.4f);
		if (now - _lastShotTime > hold)
		{
			_punch = _punch.Lerp(Vector2.Zero, 1f - Mathf.Exp(-d.RecoilRecovery * dt));
			_fireInaccuracy = Mathf.Max(0f, _fireInaccuracy - d.SpreadRecovery * dt);
		}

		if (now - _lastShotTime > d.RecoilResetTime)
		{
			_shotIndex = 0;
		}

		_visualPunch = _visualPunch.Lerp(_punch, 1f - Mathf.Exp(-28f * dt));

		if (_view != null)
		{
			_view.Visible = !IsZoomed;
		}
	}

	// ---------- Выстрел ----------

	private bool Shoot(double now)
	{
		WeaponData d = _current.Data;
		bool melee = d.MagSize <= 0;

		if (!melee)
		{
			if (_current.Mag <= 0)
			{
				_nextFireTime = now + 0.25;
				PlayClick();
				StartReload();
				return false;
			}

			_current.Mag--;
		}

		double interval = d.FireInterval;
		_nextFireTime = (now - _nextFireTime > 0.05) ? now + interval : _nextFireTime + interval;
		_lastShotTime = now;

		FireBullets(d);
		ApplyRecoil(d);
		_fireInaccuracy = Mathf.Min(d.SpreadMax, _fireInaccuracy + d.SpreadPerShot);

		if (_view != null)
		{
			_view.Kick(melee ? 0.6f : 1f);
			if (!melee)
			{
				_view.Flash();
			}
		}

		if (!melee)
		{
			PlayShot(d);
		}

		SoundBus.Emit(_owner.GlobalPosition, d.SoundRadius, SoundKind.Shot, _owner);
		Fired?.Invoke();
		return true;
	}

	private void FireBullets(WeaponData d)
	{
		PhysicsDirectSpaceState3D space = _owner.GetWorld3D().DirectSpaceState;
		Basis aim = _owner.GetAimBasis(_punch);
		Vector3 origin = _owner.Cam.GlobalPosition;
		Vector3 muzzle = _owner.Cam.GlobalTransform * new Vector3(0.14f, -0.12f, -0.6f);
		float spread = ComputeSpread();
		Godot.Collections.Array<Rid> exclude = _owner.Rig.GetRids();

		int pellets = Mathf.Max(1, d.Pellets);
		for (int i = 0; i < pellets; i++)
		{
			Vector3 dir = ApplySpread(aim, spread);
			_reports.Clear();
			_impacts.Clear();

			Vector3 end = Ballistics.Trace(space, origin, dir, d, _owner, exclude, _reports, _impacts);

			if (d.MagSize > 0)
			{
				SpawnTracer(muzzle, end);
			}

			foreach (Vector3 impact in _impacts)
			{
				SpawnImpact(impact);
			}

			foreach (HitReport report in _reports)
			{
				HitConfirmed?.Invoke(report);
			}
		}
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

	// Разброс в градусах: база + бег + прыжок + накопленная неточность.
	private float ComputeSpread()
	{
		if (_current == null)
		{
			return 0f;
		}

		WeaponData d = _current.Data;
		float ratio = _owner != null ? _owner.HorizontalSpeed / Mathf.Max(0.1f, d.MoveSpeed) : 0f;
		// До 34% максимальной скорости штраф не действует (как в CS).
		float moveFactor = Mathf.Clamp((ratio - 0.34f) / 0.66f, 0f, 1f);

		float spread = d.SpreadBase * (_owner != null && _owner.IsCrouched ? d.CrouchMul : 1f);
		spread += d.SpreadMove * moveFactor;

		if (_owner != null && !_owner.IsOnFloor())
		{
			spread += d.SpreadAir;
		}

		spread += _fireInaccuracy;

		if (d.ZoomFov > 0f && !IsZoomed)
		{
			spread += d.UnscopedSpread;
		}

		return spread;
	}

	// Пуля i летит с punch = pattern[i]; после выстрела готовим pattern[i + 1].
	private void ApplyRecoil(WeaponData d)
	{
		int last = d.Recoil.Count - 1;
		int next = Mathf.Min(_shotIndex + 1, last);
		Vector2 target = d.Recoil[next] * d.RecoilScale;

		if (_shotIndex >= last)
		{
			// Паттерн закончился: небольшой шум по горизонтали.
			target.X += _rng.RandfRange(-0.25f, 0.25f);
		}

		_punch = target;
		_shotIndex = Mathf.Min(_shotIndex + 1, last);
	}

	// ---------- Эффекты ----------

	private void PlayShot(WeaponData d)
	{
		_sfxIndex = (_sfxIndex + 1) % _sfx.Length;
		AudioStreamPlayer p = _sfx[_sfxIndex];
		p.Stream = ProceduralSfx.Shot(d.ShotWeight);
		p.PitchScale = _rng.RandfRange(0.95f, 1.05f);
		p.Play();
	}

	private void PlayClick()
	{
		_sfxIndex = (_sfxIndex + 1) % _sfx.Length;
		AudioStreamPlayer p = _sfx[_sfxIndex];
		p.Stream = ProceduralSfx.Click();
		p.PitchScale = 1f;
		p.Play();
	}

	private void SpawnTracer(Vector3 from, Vector3 to)
	{
		float len = from.DistanceTo(to);
		if (len < 0.5f)
		{
			return;
		}

		Node root = _owner.GetParent();
		if (root == null)
		{
			return;
		}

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

		Despawn(mesh, 0.06);
	}

	private void SpawnImpact(Vector3 point)
	{
		Node root = _owner.GetParent();
		if (root == null)
		{
			return;
		}

		var mesh = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.07f, 0.07f) },
			MaterialOverride = _impactMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		root.AddChild(mesh);
		mesh.GlobalPosition = point;
		Despawn(mesh, 1.0);
	}

	private void Despawn(Node node, double seconds)
	{
		GetTree().CreateTimer(seconds).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(node))
			{
				node.QueueFree();
			}
		};
	}
}
