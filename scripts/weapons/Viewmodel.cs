using Godot;
using Tactical5v5.Core;
using Tactical5v5.Models;

namespace Tactical5v5.Weapons;

// Модель оружия от первого лица: собирается WeaponModels, дальше покачивание, отдача, посадка,
// перезарядка, доставание, удар и осмотр ножа. Должна быть дочерней для Camera3D.
public partial class Viewmodel : Node3D
{
	private static readonly Vector3 BasePosition = new Vector3(0.17f, -0.19f, -0.32f);

	private Node3D _pivot;
	private Node3D _gunRoot;
	private Node3D _flash;
	private WeaponData _weapon;
	private TeamSide _side = TeamSide.T;

	private float _time;
	private float _bobPhase;
	private float _bobAmp;
	private float _kick;
	private float _landDip;
	private float _drawElapsed = 1f;
	private float _drawDuration = 0.01f;
	private float _reloadProgress = -1f;
	private float _attack = -1f;
	private float _inspect = -1f;
	private float _idle;
	private Vector2 _sway;

	public override void _Ready()
	{
		_pivot = new Node3D { Position = BasePosition };
		AddChild(_pivot);
		_gunRoot = new Node3D();
		_pivot.AddChild(_gunRoot);

		if (_weapon != null)
		{
			Rebuild();
		}
	}

	public void SetWeapon(WeaponData weapon)
	{
		_weapon = weapon;
		_attack = -1f;
		_inspect = -1f;
		_idle = 0f;
		if (_gunRoot != null)
		{
			Rebuild();
		}
	}

	// Цвет рукавов зависит от стороны.
	public void SetSide(TeamSide side)
	{
		if (_side == side)
		{
			return;
		}

		_side = side;
		if (_gunRoot != null && _weapon != null)
		{
			Rebuild();
		}
	}

	public void BeginDraw(float duration)
	{
		_drawDuration = Mathf.Max(0.05f, duration);
		_drawElapsed = 0f;
		// Нож после доставания показывает осмотр.
		_idle = _weapon != null && _weapon.MagSize <= 0 ? 7.5f : 0f;
	}

	// -1 — перезарядки нет, 0..1 — прогресс.
	public void SetReloadProgress(float progress)
	{
		_reloadProgress = progress;
	}

	public void Kick(float strength = 1f)
	{
		_kick = Mathf.Min(1.5f, _kick + strength);
	}

	public void Attack()
	{
		_attack = 0f;
		_inspect = -1f;
	}

	public void Inspect()
	{
		if (_attack < 0f)
		{
			_inspect = 0f;
		}
	}

	public void Flash()
	{
		if (_flash != null)
		{
			EffectModels.Pulse(_flash, GetTree());
		}
	}

	public void Landed(float strength)
	{
		_landDip = Mathf.Max(_landDip, Mathf.Clamp(strength, 0f, 1f) * 0.06f);
	}

	// look — поворот камеры за кадр в радианах (X вправо, Y вверх).
	public void Animate(float dt, float speedRatio, bool grounded, Vector2 look)
	{
		if (_pivot == null)
		{
			return;
		}

		_time += dt;

		float targetAmp = grounded ? Mathf.Clamp(speedRatio, 0f, 1f) : 0f;
		_bobAmp = Mathf.Lerp(_bobAmp, targetAmp, Mathf.Min(1f, 8f * dt));
		_bobPhase += dt * (4f + 7f * _bobAmp);

		float bobX = Mathf.Sin(_bobPhase) * 0.012f * _bobAmp;
		float bobY = -Mathf.Abs(Mathf.Cos(_bobPhase)) * 0.014f * _bobAmp;
		float idleY = Mathf.Sin(_time * 1.6f) * 0.0018f;

		Vector2 rate = dt > 0.0001f ? look / dt : Vector2.Zero;
		var swayTarget = new Vector2(
			Mathf.Clamp(rate.X * 0.012f, -0.10f, 0.10f),
			Mathf.Clamp(-rate.Y * 0.012f, -0.08f, 0.08f));
		_sway = _sway.Lerp(swayTarget, Mathf.Min(1f, 10f * dt));

		_kick = Mathf.Lerp(_kick, 0f, Mathf.Min(1f, 14f * dt));
		_landDip = Mathf.Lerp(_landDip, 0f, Mathf.Min(1f, 9f * dt));

		_drawElapsed = Mathf.Min(_drawElapsed + dt, _drawDuration);
		float d = _drawElapsed / _drawDuration;
		float hide = (1f - d) * (1f - d);

		float reload = _reloadProgress >= 0f ? Mathf.Sin(_reloadProgress * Mathf.Pi) : 0f;

		// Нож: удар и осмотр.
		bool melee = _weapon != null && _weapon.MagSize <= 0;
		_idle = speedRatio < 0.05f && _attack < 0f && _inspect < 0f ? _idle + dt : 0f;
		if (melee && _inspect < 0f && _attack < 0f && _idle > 9f)
		{
			_idle = 0f;
			Inspect();
		}

		Vector3 posAdd = Vector3.Zero;
		Vector3 rotAdd = Vector3.Zero;

		if (_attack >= 0f)
		{
			_attack += dt / 0.3f;
			if (_attack >= 1f)
			{
				_attack = -1f;
			}
			else
			{
				float t = _attack;
				float k = Mathf.Sin(t * Mathf.Pi);
				posAdd += new Vector3(Mathf.Lerp(0.12f, -0.18f, t) * k, -0.03f * k, -0.16f * k);
				rotAdd += new Vector3(-0.5f * k, Mathf.Lerp(0.6f, -0.7f, t) * k, Mathf.Lerp(0.9f, -0.9f, t) * k);
			}
		}

		if (_inspect >= 0f)
		{
			_inspect += dt / 2.4f;
			if (_inspect >= 1f)
			{
				_inspect = -1f;
			}
			else
			{
				float t = _inspect;
				float k = Mathf.Sin(t * Mathf.Pi);
				posAdd += new Vector3(-0.07f * k, 0.03f * k, 0.06f * k);
				rotAdd += new Vector3(0.6f * k, -1.1f * k, Mathf.Sin(t * Mathf.Tau) * 0.9f);
			}
		}

		_pivot.Position = BasePosition + posAdd + new Vector3(
			bobX,
			bobY + idleY - _landDip - reload * 0.10f - hide * 0.25f,
			_kick * 0.045f);

		_pivot.Rotation = rotAdd + new Vector3(
			_sway.Y + _kick * 0.08f - reload * 0.55f - hide * 0.9f,
			_sway.X,
			-_sway.X * 0.5f + reload * 0.25f);
	}

	private void Rebuild()
	{
		foreach (Node child in _gunRoot.GetChildren())
		{
			child.QueueFree();
		}

		_flash = null;
		if (_weapon == null)
		{
			return;
		}

		Node3D model = WeaponModels.Build(_weapon, true, _side);
		_gunRoot.AddChild(model);

		if (_weapon.MagSize > 0 && model.FindChild("Muzzle", true, false) is Node3D muzzle)
		{
			_flash = EffectModels.CreateMuzzleFlash(_weapon.Suppressed);
			muzzle.AddChild(_flash);
		}
	}
}
