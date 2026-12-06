using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Models;

// Эффекты без Decal и GPU-частиц (Compatibility-рендерер): меши, CPUParticles3D, твины.
public static class EffectModels
{
	private const int MaxHoles = 40;

	private static readonly Queue<MeshInstance3D> TracerPool = new Queue<MeshInstance3D>();
	private static readonly Queue<MeshInstance3D> Holes = new Queue<MeshInstance3D>();
	private static QuadMesh _holeMesh;
	private static StandardMaterial3D _holeMat;
	private static StandardMaterial3D _vcMat;
	private static BoxMesh _sparkMesh;

	// Материал для частиц: цвет берётся из градиента частицы.
	private static StandardMaterial3D VcMat => _vcMat ??= new StandardMaterial3D
	{
		ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
		VertexColorUseAsAlbedo = true,
		AlbedoColor = Colors.White
	};

	private static Gradient Ramp(Color[] colors, float[] offsets)
	{
		var g = new Gradient();
		g.Offsets = offsets;
		g.Colors = colors;
		return g;
	}

	private static void FreeAfter(Node n, double seconds)
	{
		n.GetTree().CreateTimer(seconds).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(n))
			{
				n.QueueFree();
			}
		};
	}

	// ---------- Выстрел ----------

	public static Node3D CreateMuzzleFlash(bool suppressed)
	{
		var n = new Node3D { Visible = false, Name = "Flash" };
		float k = suppressed ? 0.35f : 1f;
		Color c = new Color(1f, 0.85f, 0.4f);
		ModelFactory.Lit(n, new Vector3(0f, 0f, -0.04f * k), new Vector3(0.015f, 0.1f * k, 0.015f), c);
		ModelFactory.Lit(n, new Vector3(0f, 0f, -0.04f * k), new Vector3(0.1f * k, 0.015f, 0.015f), c);
		ModelFactory.Lit(n, new Vector3(0f, 0f, -0.08f * k), new Vector3(0.02f, 0.02f, 0.14f * k), new Color(1f, 0.95f, 0.7f));
		ModelFactory.Ball(n, new Vector3(0f, 0f, -0.03f), Vector3.One * 0.05f * k, new Color(1f, 0.95f, 0.6f), true);
		return n;
	}

	public static void Pulse(Node3D flash, SceneTree tree, double seconds = 0.04)
	{
		if (flash == null || tree == null)
		{
			return;
		}

		flash.Rotation = new Vector3(0f, 0f, GD.Randf() * Mathf.Tau);
		flash.Visible = true;
		tree.CreateTimer(seconds).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(flash))
			{
				flash.Visible = false;
			}
		};
	}

	public static void Tracer(Node parent, Vector3 from, Vector3 to)
	{
		float len = from.DistanceTo(to);
		if (parent == null || !parent.IsInsideTree() || len < 0.5f)
		{
			return;
		}

		MeshInstance3D m = null;
		while (TracerPool.Count > 0)
		{
			MeshInstance3D c = TracerPool.Dequeue();
			if (GodotObject.IsInstanceValid(c))
			{
				m = c;
				break;
			}
		}

		m ??= new MeshInstance3D
		{
			Mesh = ModelFactory.UnitBox,
			MaterialOverride = ModelFactory.Mat(new Color(1f, 0.88f, 0.5f), 0.5f, 0f, 0f, true),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};

		if (m.GetParent() != parent)
		{
			m.GetParent()?.RemoveChild(m);
			parent.AddChild(m);
		}

		m.Visible = true;
		m.Scale = new Vector3(0.014f, 0.014f, len);
		m.GlobalPosition = (from + to) * 0.5f;
		Vector3 dir = (to - from) / len;
		m.LookAt(to, Mathf.Abs(dir.Y) > 0.99f ? Vector3.Right : Vector3.Up);

		parent.GetTree().CreateTimer(0.06).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(m))
			{
				m.Visible = false;
				TracerPool.Enqueue(m);
			}
		};
	}

	public static void EjectShell(Node parent, Vector3 pos, Vector3 right, Vector3 up)
	{
		Vector3 vel = right * (1.6f + GD.Randf() * 1.2f) + up * (1.4f + GD.Randf()) + new Vector3(GD.Randf() - 0.5f, 0f, GD.Randf() - 0.5f);
		ShellCasing.Spawn(parent, pos, vel);
	}

	// ---------- Попадания ----------

	public static void BulletHole(Node parent, Vector3 point, Vector3 normal, bool sparks = true)
	{
		if (parent == null || !parent.IsInsideTree())
		{
			return;
		}

		_holeMesh ??= new QuadMesh { Size = new Vector2(0.11f, 0.11f) };
		_holeMat ??= new StandardMaterial3D
		{
			AlbedoColor = new Color(0.05f, 0.05f, 0.05f, 0.85f),
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled
		};

		Vector3 n = normal.LengthSquared() < 0.01f ? Vector3.Up : normal.Normalized();
		var m = new MeshInstance3D
		{
			Mesh = _holeMesh,
			MaterialOverride = _holeMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(m);
		m.GlobalPosition = point + n * 0.012f;
		m.LookAt(m.GlobalPosition - n, Mathf.Abs(n.Y) > 0.95f ? Vector3.Right : Vector3.Up);

		Holes.Enqueue(m);
		while (Holes.Count > MaxHoles)
		{
			MeshInstance3D old = Holes.Dequeue();
			if (GodotObject.IsInstanceValid(old))
			{
				old.QueueFree();
			}
		}

		if (sparks)
		{
			Sparks(parent, m.GlobalPosition, n);
		}
	}

	public static void ClearDecals()
	{
		while (Holes.Count > 0)
		{
			MeshInstance3D m = Holes.Dequeue();
			if (GodotObject.IsInstanceValid(m))
			{
				m.QueueFree();
			}
		}
	}

	public static void Sparks(Node parent, Vector3 pos, Vector3 normal, int amount = 6, float spread = 55f)
	{
		if (parent == null || !parent.IsInsideTree())
		{
			return;
		}

		_sparkMesh ??= new BoxMesh
		{
			Size = new Vector3(0.015f, 0.015f, 0.04f),
			Material = ModelFactory.Mat(new Color(1f, 0.8f, 0.3f), 0.5f, 0f, 0f, true)
		};

		var p = new CPUParticles3D
		{
			Amount = amount,
			Lifetime = 0.35,
			OneShot = true,
			Explosiveness = 1f,
			Direction = normal,
			Spread = spread,
			InitialVelocityMin = 2f,
			InitialVelocityMax = 4.5f,
			Gravity = new Vector3(0f, -9f, 0f),
			Mesh = _sparkMesh,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(p);
		p.GlobalPosition = pos;
		p.Emitting = true;
		FreeAfter(p, 0.8);
	}

	// ---------- Гранаты и взрывы ----------

	public static void FlashBurst(Node parent, Vector3 pos)
	{
		if (parent == null || !parent.IsInsideTree())
		{
			return;
		}

		var mat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = Colors.White,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha
		};
		var m = new MeshInstance3D
		{
			Mesh = ModelFactory.UnitSphere,
			MaterialOverride = mat,
			Scale = Vector3.One * 0.4f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(m);
		m.GlobalPosition = pos;

		Tween t = m.CreateTween();
		t.SetParallel(true);
		t.TweenProperty(m, "scale", Vector3.One * 5f, 0.3);
		t.TweenProperty(mat, "albedo_color:a", 0f, 0.3);
		t.Chain().TweenCallback(Callable.From(m.QueueFree));

		Sparks(parent, pos, Vector3.Up, 14, 180f);
	}

	public static void Explosion(Node parent, Vector3 pos, float radius)
	{
		if (parent == null || !parent.IsInsideTree())
		{
			return;
		}

		var fireMat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			AlbedoColor = new Color(1f, 0.55f, 0.1f, 0.95f),
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha
		};
		var fire = new MeshInstance3D
		{
			Mesh = ModelFactory.UnitSphere,
			MaterialOverride = fireMat,
			Scale = Vector3.One * radius * 0.3f,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(fire);
		fire.GlobalPosition = pos + Vector3.Up * radius * 0.15f;

		Tween t = fire.CreateTween();
		t.SetParallel(true);
		t.TweenProperty(fire, "scale", Vector3.One * radius * 1.6f, 0.4);
		t.TweenProperty(fireMat, "albedo_color:a", 0f, 0.4);
		t.Chain().TweenCallback(Callable.From(fire.QueueFree));

		var smoke = new CPUParticles3D
		{
			Amount = 12,
			Lifetime = 2.2,
			OneShot = true,
			Explosiveness = 0.9f,
			Direction = Vector3.Up,
			Spread = 70f,
			InitialVelocityMin = 1f,
			InitialVelocityMax = 3f,
			Gravity = new Vector3(0f, 0.4f, 0f),
			ScaleAmountMin = 0.8f,
			ScaleAmountMax = 1.6f,
			Mesh = new SphereMesh { Radius = radius * 0.25f, Height = radius * 0.5f, RadialSegments = 8, Rings = 4, Material = VcMat },
			ColorRamp = Ramp(
				new[] { new Color(0.25f, 0.24f, 0.24f, 0.8f), new Color(0.4f, 0.4f, 0.42f, 0.55f), new Color(0.5f, 0.5f, 0.52f, 0f) },
				new[] { 0f, 0.4f, 1f }),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(smoke);
		smoke.GlobalPosition = pos;
		smoke.Emitting = true;
		FreeAfter(smoke, 3.0);

		Sparks(parent, pos, Vector3.Up, 24, 180f);
	}

	// ---------- Дым и огонь ----------

	public static Node3D Smoke(float radius, float duration)
	{
		var root = new Node3D { Name = "SmokeFx" };

		MeshInstance3D core = ModelFactory.Ball(root, Vector3.Zero, Vector3.One * radius * 1.5f, new Color(0.74f, 0.76f, 0.80f, 0.75f), true);

		var p = new CPUParticles3D
		{
			Amount = 34,
			Lifetime = 4.0,
			Preprocess = 2.5,
			EmissionShape = CPUParticles3D.EmissionShapeEnum.Sphere,
			EmissionSphereRadius = radius * 0.55f,
			Direction = Vector3.Up,
			Spread = 180f,
			InitialVelocityMin = 0.1f,
			InitialVelocityMax = 0.4f,
			Gravity = Vector3.Zero,
			ScaleAmountMin = 0.8f,
			ScaleAmountMax = 1.2f,
			Mesh = new SphereMesh { Radius = radius * 0.5f, Height = radius, RadialSegments = 8, Rings = 4, Material = VcMat },
			ColorRamp = Ramp(
				new[]
				{
					new Color(0.8f, 0.82f, 0.86f, 0f), new Color(0.8f, 0.82f, 0.86f, 0.75f),
					new Color(0.72f, 0.74f, 0.78f, 0.6f), new Color(0.7f, 0.72f, 0.76f, 0f)
				},
				new[] { 0f, 0.15f, 0.8f, 1f }),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		root.AddChild(p);

		// В последние 3 секунды дым редеет.
		var timer = new Timer { OneShot = true, WaitTime = Mathf.Max(0.5f, duration - 3f), Autostart = true };
		timer.Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(p))
			{
				p.Emitting = false;
			}

			if (GodotObject.IsInstanceValid(core))
			{
				core.QueueFree();
			}
		};
		root.AddChild(timer);
		return root;
	}

	public static Node3D Fire(float radius, float duration)
	{
		var root = new Node3D { Name = "FireFx" };
		ModelFactory.Cyl(root, new Vector3(0f, 0.03f, 0f), radius, 0.04f, new Color(1f, 0.4f, 0.1f, 0.5f), Ax.Y);

		var p = new CPUParticles3D
		{
			Amount = 26,
			Lifetime = 0.8,
			Preprocess = 0.8,
			EmissionShape = CPUParticles3D.EmissionShapeEnum.Box,
			EmissionBoxExtents = new Vector3(radius * 0.7f, 0.05f, radius * 0.7f),
			Direction = Vector3.Up,
			Spread = 12f,
			InitialVelocityMin = 1f,
			InitialVelocityMax = 2.4f,
			Gravity = new Vector3(0f, 0.5f, 0f),
			ScaleAmountMin = 0.7f,
			ScaleAmountMax = 1.4f,
			Mesh = new BoxMesh { Size = Vector3.One * 0.22f, Material = VcMat },
			ColorRamp = Ramp(
				new[]
				{
					new Color(1f, 0.9f, 0.3f, 0.9f), new Color(1f, 0.5f, 0.1f, 0.8f),
					new Color(0.7f, 0.15f, 0.05f, 0.4f), new Color(0.2f, 0.05f, 0.02f, 0f)
				},
				new[] { 0f, 0.3f, 0.7f, 1f }),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		root.AddChild(p);
		return root;
	}
}

// Гильза: летит по параболе, ложится на пол и исчезает. Не больше 18 одновременно.
public partial class ShellCasing : Node3D
{
	private static int _active;

	private Vector3 _vel;
	private float _life = 1.8f;
	private bool _settled;

	public static void Spawn(Node parent, Vector3 pos, Vector3 vel)
	{
		if (_active >= 18 || parent == null || !parent.IsInsideTree())
		{
			return;
		}

		var s = new ShellCasing { _vel = vel };
		s.AddChild(new MeshInstance3D
		{
			Mesh = ModelFactory.UnitBox,
			Scale = new Vector3(0.012f, 0.012f, 0.04f),
			MaterialOverride = ModelFactory.Mat(new Color(0.85f, 0.65f, 0.2f), 0.4f, 0.4f),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		parent.AddChild(s);
		s.GlobalPosition = pos;
	}

	public override void _EnterTree()
	{
		_active++;
	}

	public override void _ExitTree()
	{
		_active--;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_life -= dt;
		if (_life <= 0f)
		{
			QueueFree();
			return;
		}

		if (_settled)
		{
			return;
		}

		_vel.Y -= 9.8f * dt;
		GlobalPosition += _vel * dt;
		RotateObjectLocal(Vector3.Right, 14f * dt);
		RotateObjectLocal(Vector3.Up, 9f * dt);

		if (GlobalPosition.Y <= 0.02f)
		{
			GlobalPosition = new Vector3(GlobalPosition.X, 0.02f, GlobalPosition.Z);
			_settled = true;
		}
	}
}
