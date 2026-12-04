using Godot;

namespace Tactical5v5.Weapons;

// Процедурная модель оружия от первого лица с покачиванием.
// Должна быть дочерней для Camera3D.
public partial class Viewmodel : Node3D
{
	private static readonly Vector3 BasePosition = new Vector3(0.17f, -0.19f, -0.32f);

	private Node3D _pivot;
	private Node3D _gunRoot;
	private MeshInstance3D _flash;
	private WeaponData _weapon;

	private float _time;
	private float _bobPhase;
	private float _bobAmp;
	private float _kick;
	private float _landDip;
	private float _flashTimer;
	private float _drawElapsed = 1f;
	private float _drawDuration = 0.01f;
	private float _reloadProgress = -1f;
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
		if (_gunRoot != null)
		{
			Rebuild();
		}
	}

	public void BeginDraw(float duration)
	{
		_drawDuration = Mathf.Max(0.05f, duration);
		_drawElapsed = 0f;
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

	public void Flash()
	{
		if (_flash == null)
		{
			return;
		}

		_flash.Visible = true;
		_flashTimer = 0.04f;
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

		if (_flashTimer > 0f)
		{
			_flashTimer -= dt;
			if (_flashTimer <= 0f && _flash != null)
			{
				_flash.Visible = false;
			}
		}

		_drawElapsed = Mathf.Min(_drawElapsed + dt, _drawDuration);
		float d = _drawElapsed / _drawDuration;
		float hide = (1f - d) * (1f - d);

		float reload = _reloadProgress >= 0f ? Mathf.Sin(_reloadProgress * Mathf.Pi) : 0f;

		_pivot.Position = BasePosition + new Vector3(
			bobX,
			bobY + idleY - _landDip - reload * 0.10f - hide * 0.25f,
			_kick * 0.045f);

		_pivot.Rotation = new Vector3(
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

		WeaponData w = _weapon;
		Vector3 s = w.ViewSize;
		Color body = w.ViewColor;
		Color dark = body.Darkened(0.35f);
		var skin = new Color(0.78f, 0.60f, 0.48f);
		float hw = Mathf.Max(s.X, 0.06f) * 1.2f;

		AddPart(new Vector3(0f, 0f, -s.Z * 0.5f), s, body);

		if (w.MagSize > 0)
		{
			// Ствол, магазин, рукоятка.
			AddPart(
				new Vector3(0f, s.Y * 0.2f, -(s.Z + s.Z * 0.2f)),
				new Vector3(s.X * 0.35f, s.X * 0.35f, s.Z * 0.4f),
				dark);
			AddPart(
				new Vector3(0f, -s.Y * 0.95f, -s.Z * 0.58f),
				new Vector3(s.X * 0.7f, s.Y * 1.3f, s.X * 0.9f),
				dark);
			AddPart(
				new Vector3(0f, -s.Y * 0.95f, -s.Z * 0.12f),
				new Vector3(s.X * 0.8f, s.Y * 1.5f, s.X * 0.9f),
				dark);

			// Левая рука.
			AddPart(
				new Vector3(-0.01f, -s.Y * 0.35f, -s.Z * 0.75f),
				new Vector3(hw, 0.07f, 0.10f),
				skin);

			// Вспышка выстрела.
			_flash = new MeshInstance3D
			{
				Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.07f, 0.03f) },
				MaterialOverride = new StandardMaterial3D
				{
					ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
					AlbedoColor = new Color(1f, 0.85f, 0.4f)
				},
				Position = new Vector3(0f, s.Y * 0.2f, -(s.Z * 1.42f)),
				CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
				Visible = false
			};
			_gunRoot.AddChild(_flash);
		}

		// Правая рука.
		AddPart(
			new Vector3(0f, -s.Y * 0.9f, -s.Z * 0.10f),
			new Vector3(hw, 0.09f, 0.10f),
			skin);
	}

	private void AddPart(Vector3 position, Vector3 size, Color color)
	{
		var mesh = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = color, Roughness = 0.8f },
			Position = position,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		_gunRoot.AddChild(mesh);
	}
}
