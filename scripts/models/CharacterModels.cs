using Godot;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Models;

// Низкополигональный персонаж с анимацией. Начало координат у ног, лицо в -Z.
public partial class CharacterRig : Node3D
{
	public Node3D Body, Pelvis, Upper, Aim, Head, ThighL, ThighR, ShinL, ShinR;
	public Node3D HatSlot, HelmetSlot, VestSlot, WeaponSlot;
	public Vector3 TorsoSize;

	public TeamSide Side { get; private set; } = TeamSide.Any;
	public int Variant { get; private set; } = -1;
	public bool IsDead => _dead;

	private WeaponData _weapon;
	private bool _armor;
	private bool _helmet;
	private bool _vestShown;
	private bool _helmetShown;
	private bool _dead;
	private float _phase;
	private float _swing;
	private float _crouch;
	private float _lean;
	private Tween _tween;

	public void Configure(TeamSide side, int variant)
	{
		variant = Mathf.Abs(variant) % 5;
		if (side == Side && variant == Variant && Body != null)
		{
			return;
		}

		Side = side;
		Variant = variant;
		_tween?.Kill();

		if (Body != null)
		{
			RemoveChild(Body);
			Body.QueueFree();
		}

		CharacterModels.Build(this, side, variant);
		ModelFactory.Check(Body, "character_" + variant, 3000);

		_vestShown = false;
		_helmetShown = false;
		ApplyProtection();
		ApplyWeapon();
		if (_dead)
		{
			Die(true);
		}
	}

	public void SetProtection(int armor, bool helmet)
	{
		bool a = armor > 0;
		if (a == _armor && helmet == _helmet)
		{
			return;
		}

		_armor = a;
		_helmet = helmet;
		ApplyProtection();
	}

	public void SetWeapon(WeaponData weapon)
	{
		_weapon = weapon;
		ApplyWeapon();
	}

	private static void Clear(Node3D slot)
	{
		foreach (Node c in slot.GetChildren())
		{
			slot.RemoveChild(c);
			c.QueueFree();
		}
	}

	private void ApplyProtection()
	{
		if (Body == null)
		{
			return;
		}

		if (_armor != _vestShown)
		{
			Clear(VestSlot);
			if (_armor)
			{
				Color vc = Side == TeamSide.CT ? new Color(0.17f, 0.19f, 0.25f) : new Color(0.30f, 0.28f, 0.20f);
				VestSlot.AddChild(EquipmentModels.Vest(TorsoSize, vc));
			}

			_vestShown = _armor;
		}

		if (_helmet != _helmetShown)
		{
			Clear(HelmetSlot);
			if (_helmet)
			{
				Color hc = Side == TeamSide.CT ? new Color(0.22f, 0.25f, 0.33f) : new Color(0.36f, 0.32f, 0.22f);
				HelmetSlot.AddChild(EquipmentModels.Helmet(hc));
			}

			_helmetShown = _helmet;
		}

		HatSlot.Visible = !_helmet;
	}

	private void ApplyWeapon()
	{
		if (Body == null)
		{
			return;
		}

		Clear(WeaponSlot);
		if (_weapon != null)
		{
			WeaponSlot.AddChild(WeaponModels.Build(_weapon, false, Side));
		}
	}

	// speed — горизонтальная скорость, pitch — наклон взгляда в радианах (вверх положительный).
	public void Animate(float dt, float speed, float maxSpeed, bool grounded, bool crouched, float pitch)
	{
		if (Body == null || _dead)
		{
			return;
		}

		float k = Mathf.Min(1f, 12f * dt);
		float run = Mathf.Clamp(speed / Mathf.Max(0.1f, maxSpeed), 0f, 1f);
		bool moving = speed > 0.3f && grounded;

		if (moving)
		{
			_phase += dt * speed * (crouched ? 3.2f : 2.4f);
		}

		float amp = moving ? Mathf.Lerp(0.35f, 0.85f, run) : 0f;
		if (!grounded)
		{
			amp = 0.45f;
		}

		_swing = Mathf.Lerp(_swing, amp, k);
		_crouch = Mathf.Lerp(_crouch, crouched ? 1f : 0f, k);

		float s = Mathf.Sin(_phase) * _swing;
		float airSplit = grounded ? 0f : 0.35f;
		ThighL.Rotation = new Vector3(s + _crouch * 1.25f + airSplit, 0f, 0f);
		ThighR.Rotation = new Vector3(-s + _crouch * 1.25f - airSplit, 0f, 0f);

		float bendL = Mathf.Max(0f, Mathf.Cos(_phase)) * _swing * 0.9f;
		float bendR = Mathf.Max(0f, -Mathf.Cos(_phase)) * _swing * 0.9f;
		ShinL.Rotation = new Vector3(-(bendL + _crouch * 1.85f + (grounded ? 0f : 0.5f)), 0f, 0f);
		ShinR.Rotation = new Vector3(-(bendR + _crouch * 1.85f + (grounded ? 0f : 0.3f)), 0f, 0f);

		float bob = Mathf.Abs(Mathf.Sin(_phase)) * 0.03f * _swing;
		Pelvis.Position = new Vector3(0f, 0.77f - _crouch * 0.31f - bob, 0f);

		float leanTarget = (moving ? -0.10f * run : 0f) - _crouch * 0.2f;
		_lean = Mathf.Lerp(_lean, leanTarget, k);
		Upper.Rotation = new Vector3(_lean, Mathf.Sin(_phase) * 0.08f * _swing, 0f);

		Aim.Rotation = new Vector3(Mathf.Clamp(pitch * 0.8f, -0.9f, 0.9f), 0f, 0f);
		Head.Rotation = new Vector3(Mathf.Clamp(pitch * 0.6f, -0.8f, 0.8f) - _lean, 0f, 0f);
	}

	public void Die(bool instant = false)
	{
		if (Body == null)
		{
			_dead = true;
			return;
		}

		_dead = true;
		_tween?.Kill();
		Pelvis.Position = new Vector3(0f, 0.77f, 0f);

		var target = new Vector3(Mathf.Pi * 0.5f, 0f, (GD.Randf() - 0.5f) * 0.5f);
		var lowered = new Vector3(0f, 0.14f, 0f);
		if (instant)
		{
			Body.Rotation = target;
			Body.Position = lowered;
			return;
		}

		_tween = CreateTween();
		_tween.SetParallel(true);
		_tween.TweenProperty(Body, "rotation", target, 0.55).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
		_tween.TweenProperty(Body, "position", lowered, 0.55);
	}

	public void Revive()
	{
		_tween?.Kill();
		_dead = false;
		_crouch = 0f;
		_swing = 0f;
		if (Body != null)
		{
			Body.Rotation = Vector3.Zero;
			Body.Position = Vector3.Zero;
		}
	}
}

public static class CharacterModels
{
	public static readonly string[] VariantNames = { "Штурмовик", "Тяжёлый", "Разведчик", "Связист", "Стрелок" };

	private static readonly Color[] Skins =
	{
		new Color(0.80f, 0.62f, 0.50f), new Color(0.55f, 0.38f, 0.27f), new Color(0.90f, 0.74f, 0.62f),
		new Color(0.42f, 0.28f, 0.20f), new Color(0.72f, 0.55f, 0.42f)
	};

	public static CharacterRig Create(TeamSide side, int variant)
	{
		var rig = new CharacterRig();
		rig.Configure(side, variant);
		return rig;
	}

	// Мелкая деталь: исчезает на расстоянии (LOD).
	private static void Fine(MeshInstance3D m)
	{
		m.VisibilityRangeEnd = 28f;
		m.VisibilityRangeEndMargin = 4f;
	}

	internal static void Build(CharacterRig r, TeamSide side, int v)
	{
		bool atk = side != TeamSide.CT;
		Color baseCol = atk ? new Color(0.58f, 0.42f, 0.24f) : new Color(0.20f, 0.32f, 0.55f);
		Color uniform = v switch
		{
			1 => baseCol.Darkened(0.25f),
			2 => baseCol.Lightened(0.15f),
			4 => baseCol.Darkened(0.4f),
			_ => baseCol
		};
		Color pants = atk ? new Color(0.32f, 0.28f, 0.20f) : new Color(0.14f, 0.17f, 0.26f);
		Color trim = uniform.Darkened(0.45f);
		Color boots = new Color(0.10f, 0.10f, 0.11f);
		Color skin = Skins[v];
		float w = v == 1 ? 1.12f : (v == 2 ? 0.93f : 1f);
		r.TorsoSize = new Vector3(0.62f * w, 0.62f, 0.34f);

		r.Body = new Node3D { Name = "Body" };
		r.AddChild(r.Body);
		r.Pelvis = new Node3D { Position = new Vector3(0f, 0.77f, 0f) };
		r.Body.AddChild(r.Pelvis);
		ModelFactory.Box(r.Pelvis, Vector3.Zero, new Vector3(0.44f * w, 0.2f, 0.3f), pants);

		// Ноги.
		for (int i = 0; i < 2; i++)
		{
			float sx = i == 0 ? -1f : 1f;
			var thigh = new Node3D { Position = new Vector3(sx * 0.12f * w, 0f, 0f) };
			r.Pelvis.AddChild(thigh);
			ModelFactory.Box(thigh, new Vector3(0f, -0.19f, 0f), new Vector3(0.17f * w, 0.38f, 0.19f), pants);

			var knee = new Node3D { Position = new Vector3(0f, -0.38f, 0f) };
			thigh.AddChild(knee);
			ModelFactory.Box(knee, new Vector3(0f, -0.17f, 0f), new Vector3(0.15f * w, 0.34f, 0.17f), pants);
			ModelFactory.Box(knee, new Vector3(0f, -0.345f, -0.04f), new Vector3(0.17f * w, 0.09f, 0.27f), boots);
			Fine(ModelFactory.Box(knee, new Vector3(0f, 0f, -0.1f), new Vector3(0.13f, 0.1f, 0.04f), trim));

			if (i == 0)
			{
				r.ThighL = thigh;
				r.ShinL = knee;
			}
			else
			{
				r.ThighR = thigh;
				r.ShinR = knee;
			}
		}

		// Корпус.
		r.Upper = new Node3D();
		r.Pelvis.AddChild(r.Upper);
		var torso = new Node3D { Position = new Vector3(0f, 0.36f, 0f) };
		r.Upper.AddChild(torso);
		ModelFactory.Box(torso, Vector3.Zero, r.TorsoSize, uniform);
		r.VestSlot = new Node3D();
		torso.AddChild(r.VestSlot);

		Fine(ModelFactory.Box(r.Upper, new Vector3(0f, 0.06f, 0f), new Vector3(0.64f * w, 0.07f, 0.36f), trim));
		Fine(ModelFactory.Box(torso, new Vector3(-0.15f, 0f, -0.19f), new Vector3(0.12f, 0.14f, 0.05f), trim));
		Fine(ModelFactory.Box(torso, new Vector3(0.15f, 0f, -0.19f), new Vector3(0.12f, 0.14f, 0.05f), trim));

		Color pack = trim.Lightened(0.1f);
		switch (v)
		{
			case 1:
				ModelFactory.Box(torso, new Vector3(0f, 0.04f, 0.27f), new Vector3(0.5f, 0.55f, 0.2f), pack);
				Fine(ModelFactory.Box(torso, new Vector3(0f, -0.3f, 0.27f), new Vector3(0.4f, 0.12f, 0.22f), trim));
				break;
			case 3:
				ModelFactory.Box(torso, new Vector3(0f, 0.05f, 0.24f), new Vector3(0.38f, 0.4f, 0.14f), pack);
				Fine(ModelFactory.Cyl(torso, new Vector3(0.14f, 0.45f, 0.26f), 0.006f, 0.5f, boots, Ax.Y));
				break;
			case 4:
				ModelFactory.Box(torso, new Vector3(0f, 0.0f, 0.23f), new Vector3(0.3f, 0.45f, 0.12f), pack);
				Fine(ModelFactory.Cyl(torso, new Vector3(0f, 0.3f, 0.3f), 0.05f, 0.55f, boots, Ax.X));
				break;
			default:
				ModelFactory.Box(torso, new Vector3(0f, 0.05f, 0.23f), new Vector3(0.4f, 0.38f, 0.13f), pack);
				break;
		}

		// Шея и голова.
		ModelFactory.Box(r.Upper, new Vector3(0f, 0.73f, 0f), new Vector3(0.1f, 0.08f, 0.1f), skin);
		r.Head = new Node3D { Position = new Vector3(0f, 0.9f, 0f) };
		r.Upper.AddChild(r.Head);
		ModelFactory.Box(r.Head, Vector3.Zero, new Vector3(0.28f, 0.3f, 0.28f), skin);
		Fine(ModelFactory.Box(r.Head, new Vector3(0f, 0.02f, -0.142f), new Vector3(0.2f, 0.04f, 0.01f), boots));
		r.HelmetSlot = new Node3D();
		r.Head.AddChild(r.HelmetSlot);
		r.HatSlot = new Node3D();
		r.Head.AddChild(r.HatSlot);
		BuildHat(r, v, uniform, trim, boots);

		// Руки: узел Aim наклоняется вслед за взглядом, оружие в нём.
		r.Aim = new Node3D { Position = new Vector3(0f, 0.62f, 0f) };
		r.Upper.AddChild(r.Aim);

		for (int i = 0; i < 2; i++)
		{
			float sx = i == 0 ? -1f : 1f;
			var shoulder = new Node3D
			{
				Position = new Vector3(sx * (0.31f * w + 0.1f), 0f, 0f),
				Rotation = i == 0 ? new Vector3(1.0f, -0.5f, 0f) : new Vector3(0.9f, 0.35f, 0f)
			};
			r.Aim.AddChild(shoulder);
			ModelFactory.Box(shoulder, new Vector3(0f, -0.15f, 0f), new Vector3(0.13f, 0.3f, 0.14f), uniform);
			Fine(ModelFactory.Box(shoulder, new Vector3(0f, 0.03f, 0f), new Vector3(0.17f, 0.08f, 0.18f), trim));

			var elbow = new Node3D
			{
				Position = new Vector3(0f, -0.3f, 0f),
				Rotation = new Vector3(i == 0 ? 0.6f : 0.7f, 0f, 0f)
			};
			shoulder.AddChild(elbow);
			ModelFactory.Box(elbow, new Vector3(0f, -0.14f, 0f), new Vector3(0.12f, 0.28f, 0.12f), uniform);
			ModelFactory.Box(elbow, new Vector3(0f, -0.3f, 0f), new Vector3(0.11f, 0.1f, 0.11f), boots);
		}

		r.WeaponSlot = new Node3D { Position = new Vector3(0.1f, -0.2f, -0.5f) };
		r.Aim.AddChild(r.WeaponSlot);
	}

	private static void BuildHat(CharacterRig r, int v, Color uniform, Color trim, Color dark)
	{
		Node3D hat = r.HatSlot;
		switch (v)
		{
			case 0:
				ModelFactory.Box(hat, new Vector3(0f, 0.15f, 0f), new Vector3(0.31f, 0.07f, 0.31f), trim);
				ModelFactory.Box(hat, new Vector3(0f, 0.12f, -0.18f), new Vector3(0.28f, 0.02f, 0.12f), trim.Darkened(0.2f));
				break;
			case 1:
				ModelFactory.Ball(hat, new Vector3(0f, 0.09f, 0f), new Vector3(0.34f, 0.24f, 0.34f), trim.Lightened(0.1f));
				break;
			case 2:
				ModelFactory.Ball(hat, new Vector3(0f, 0.09f, 0f), new Vector3(0.34f, 0.22f, 0.34f), uniform.Lightened(0.2f));
				ModelFactory.Box(r.Upper, new Vector3(0f, 0.7f, 0f), new Vector3(0.2f, 0.12f, 0.2f), new Color(0.85f, 0.35f, 0.2f));
				break;
			case 3:
				ModelFactory.Box(hat, new Vector3(0f, 0.16f, 0f), new Vector3(0.3f, 0.03f, 0.08f), dark);
				ModelFactory.Box(hat, new Vector3(-0.15f, 0f, 0f), new Vector3(0.05f, 0.1f, 0.1f), dark);
				ModelFactory.Box(hat, new Vector3(0.15f, 0f, 0f), new Vector3(0.05f, 0.1f, 0.1f), dark);
				Fine(ModelFactory.Box(hat, new Vector3(-0.14f, -0.07f, -0.1f), new Vector3(0.02f, 0.02f, 0.1f), dark));
				break;
			default:
				ModelFactory.Cyl(hat, new Vector3(0f, 0.12f, 0f), 0.22f, 0.02f, uniform, Ax.Y);
				ModelFactory.Cyl(hat, new Vector3(0f, 0.17f, 0f), 0.15f, 0.1f, uniform, Ax.Y);
				break;
		}
	}
}

// Показ персонажа в галерее: циклически стойка, ходьба, бег, присед, смерть.
public partial class CharacterPreview : Node3D
{
	private CharacterRig _rig;
	private float _t;
	private int _phase;

	public void Setup(TeamSide side, int variant, WeaponData weapon)
	{
		_rig = CharacterModels.Create(side, variant);
		_rig.SetWeapon(weapon);
		_rig.SetProtection(100, variant % 2 == 0);
		_rig.Scale = Vector3.One * 0.5f;
		_rig.Position = new Vector3(0f, -0.45f, 0f);
		AddChild(_rig);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_t += dt;
		int phase = (int)(_t / 3f) % 5;
		if (phase != _phase)
		{
			if (_phase == 4)
			{
				_rig.Revive();
			}

			_phase = phase;
			if (phase == 4)
			{
				_rig.Die();
			}
		}

		float speed = phase == 1 ? 2.2f : (phase == 2 ? 5.5f : 0f);
		_rig.Animate(dt, speed, 5.5f, true, phase == 3, 0f);
	}
}
