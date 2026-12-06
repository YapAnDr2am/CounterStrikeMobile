using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Models;

// Много одинаковых мешей одним draw call. Цвет у каждого экземпляра свой.
public sealed class PropBatch
{
	private readonly Mesh _mesh;
	private readonly List<Transform3D> _transforms = new List<Transform3D>();
	private readonly List<Color> _colors = new List<Color>();

	public PropBatch(Mesh unitMesh)
	{
		_mesh = unitMesh;
	}

	public int Count => _transforms.Count;

	// size масштабирует единичный меш (куб 1x1x1 или цилиндр радиуса 0.5 и высоты 1).
	public void Add(Vector3 center, Vector3 size, float yawRad, Color color)
	{
		Basis basis = Basis.FromEuler(new Vector3(0f, yawRad, 0f)) * Basis.FromScale(size);
		_transforms.Add(new Transform3D(basis, center));
		_colors.Add(color);
	}

	public MultiMeshInstance3D Build()
	{
		if (_transforms.Count == 0)
		{
			return null;
		}

		var mm = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
			UseColors = true,
			Mesh = _mesh,
			InstanceCount = _transforms.Count
		};

		for (int i = 0; i < _transforms.Count; i++)
		{
			mm.SetInstanceTransform(i, _transforms[i]);
			mm.SetInstanceColor(i, _colors[i]);
		}

		return new MultiMeshInstance3D
		{
			Multimesh = mm,
			MaterialOverride = PropModels.BatchMaterial,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
	}
}

// Составной реквизит: машина, забор, дверь, лестница, арка, окно, маркер точки.
public static class PropModels
{
	private static StandardMaterial3D _batchMat;

	public static StandardMaterial3D BatchMaterial => _batchMat ??= new StandardMaterial3D
	{
		VertexColorUseAsAlbedo = true,
		AlbedoColor = Colors.White,
		Roughness = 0.9f
	};

	private static readonly Color[] CarColors =
	{
		new Color(0.62f, 0.18f, 0.16f), new Color(0.20f, 0.36f, 0.58f), new Color(0.78f, 0.72f, 0.55f),
		new Color(0.28f, 0.45f, 0.32f), new Color(0.82f, 0.82f, 0.84f)
	};

	// Нос смотрит в -Z.
	public static Node3D Car(uint seed)
	{
		var r = new Node3D { Name = "Car" };
		Color body = CarColors[seed % (uint)CarColors.Length];
		Color dark = new Color(0.08f, 0.09f, 0.10f);
		Color glass = new Color(0.16f, 0.22f, 0.28f);

		ModelFactory.Box(r, new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 0.6f, 4.2f), body);
		ModelFactory.Box(r, new Vector3(0f, 1.08f, 0.25f), new Vector3(1.6f, 0.5f, 2.2f), body.Lightened(0.05f));
		ModelFactory.Box(r, new Vector3(0f, 1.1f, -0.86f), new Vector3(1.5f, 0.4f, 0.05f), glass);
		ModelFactory.Box(r, new Vector3(0f, 1.1f, 1.36f), new Vector3(1.5f, 0.4f, 0.05f), glass);
		ModelFactory.Box(r, new Vector3(-0.81f, 1.1f, 0.25f), new Vector3(0.03f, 0.4f, 1.9f), glass);
		ModelFactory.Box(r, new Vector3(0.81f, 1.1f, 0.25f), new Vector3(0.03f, 0.4f, 1.9f), glass);
		ModelFactory.Box(r, new Vector3(0f, 0.28f, -2.05f), new Vector3(1.7f, 0.18f, 0.16f), dark);
		ModelFactory.Box(r, new Vector3(0f, 0.28f, 2.05f), new Vector3(1.7f, 0.18f, 0.16f), dark);

		foreach (float sx in new[] { -1f, 1f })
		{
			foreach (float sz in new[] { -1f, 1f })
			{
				ModelFactory.Cyl(r, new Vector3(sx * 0.9f, 0.38f, sz * 1.35f), 0.38f, 0.25f, dark, Ax.X);
			}

			ModelFactory.Lit(r, new Vector3(sx * 0.6f, 0.62f, -2.11f), new Vector3(0.3f, 0.12f, 0.03f), new Color(1f, 0.95f, 0.7f));
			ModelFactory.Lit(r, new Vector3(sx * 0.6f, 0.62f, 2.11f), new Vector3(0.3f, 0.1f, 0.03f), new Color(0.9f, 0.1f, 0.1f));
		}

		return r;
	}

	// Тянется вдоль локальной X.
	public static Node3D Fence(float length)
	{
		var r = new Node3D { Name = "Fence" };
		Color post = new Color(0.35f, 0.36f, 0.38f);
		Color wire = new Color(0.55f, 0.57f, 0.60f);

		int n = Mathf.Max(2, Mathf.CeilToInt(length / 1.5f) + 1);
		for (int i = 0; i < n; i++)
		{
			float x = -length * 0.5f + length * i / (n - 1);
			ModelFactory.Box(r, new Vector3(x, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), post);
		}

		foreach (float y in new[] { 0.35f, 0.9f, 1.45f })
		{
			ModelFactory.Box(r, new Vector3(0f, y, 0f), new Vector3(length, 0.05f, 0.04f), wire);
		}

		int slats = Mathf.Max(2, (int)(length / 0.35f));
		for (int i = 0; i < slats; i++)
		{
			float x = -length * 0.5f + (i + 0.5f) * length / slats;
			ModelFactory.Box(r, new Vector3(x, 0.9f, 0f), new Vector3(0.03f, 1.5f, 0.02f), wire);
		}

		return r;
	}

	// Накладывается на стену, лицо в +Z.
	public static Node3D Door()
	{
		var r = new Node3D { Name = "Door" };
		Color frame = new Color(0.25f, 0.26f, 0.28f);
		Color panel = new Color(0.40f, 0.30f, 0.20f);

		ModelFactory.Box(r, new Vector3(-0.62f, 1.15f, 0.06f), new Vector3(0.12f, 2.3f, 0.14f), frame);
		ModelFactory.Box(r, new Vector3(0.62f, 1.15f, 0.06f), new Vector3(0.12f, 2.3f, 0.14f), frame);
		ModelFactory.Box(r, new Vector3(0f, 2.34f, 0.06f), new Vector3(1.36f, 0.12f, 0.14f), frame);
		ModelFactory.Box(r, new Vector3(0f, 1.15f, 0.02f), new Vector3(1.12f, 2.2f, 0.06f), panel);
		ModelFactory.Box(r, new Vector3(0.4f, 1.1f, 0.08f), new Vector3(0.05f, 0.1f, 0.05f), new Color(0.75f, 0.75f, 0.8f));
		ModelFactory.Box(r, new Vector3(0f, 1.15f, 0.055f), new Vector3(0.9f, 0.02f, 0.02f), frame);
		return r;
	}

	public static Node3D Ladder()
	{
		var r = new Node3D { Name = "Ladder" };
		Color steel = new Color(0.55f, 0.57f, 0.60f);
		ModelFactory.Box(r, new Vector3(-0.25f, 1.8f, 0.08f), new Vector3(0.06f, 3.6f, 0.06f), steel);
		ModelFactory.Box(r, new Vector3(0.25f, 1.8f, 0.08f), new Vector3(0.06f, 3.6f, 0.06f), steel);
		for (float y = 0.3f; y < 3.5f; y += 0.3f)
		{
			ModelFactory.Box(r, new Vector3(0f, y, 0.08f), new Vector3(0.5f, 0.04f, 0.04f), steel);
		}

		return r;
	}

	// Ширина между столбами; только для вида, проход свободен.
	public static Node3D Arch(float width)
	{
		var r = new Node3D { Name = "Arch" };
		Color stone = new Color(0.62f, 0.58f, 0.52f);
		float half = width * 0.5f;

		ModelFactory.Box(r, new Vector3(-half, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.7f), stone);
		ModelFactory.Box(r, new Vector3(half, 1.7f, 0f), new Vector3(0.6f, 3.4f, 0.7f), stone);
		ModelFactory.Box(r, new Vector3(0f, 3.7f, 0f), new Vector3(width + 0.6f, 0.6f, 0.7f), stone.Lightened(0.05f));
		ModelFactory.Box(r, new Vector3(-half + 0.45f, 3.25f, 0f), new Vector3(0.45f, 0.45f, 0.7f), stone, new Vector3(0f, 0f, 45f));
		ModelFactory.Box(r, new Vector3(half - 0.45f, 3.25f, 0f), new Vector3(0.45f, 0.45f, 0.7f), stone, new Vector3(0f, 0f, 45f));
		return r;
	}

	// Рама с тёмным стеклом, накладывается на стену, лицо в +Z.
	public static Node3D Window()
	{
		var r = new Node3D { Name = "Window" };
		Color frame = new Color(0.22f, 0.23f, 0.25f);
		ModelFactory.Box(r, new Vector3(0f, 2.4f, 0.01f), new Vector3(1.5f, 1.1f, 0.02f), new Color(0.15f, 0.22f, 0.30f, 0.75f));
		ModelFactory.Box(r, new Vector3(-0.8f, 2.4f, 0.05f), new Vector3(0.1f, 1.3f, 0.1f), frame);
		ModelFactory.Box(r, new Vector3(0.8f, 2.4f, 0.05f), new Vector3(0.1f, 1.3f, 0.1f), frame);
		ModelFactory.Box(r, new Vector3(0f, 3.0f, 0.05f), new Vector3(1.7f, 0.1f, 0.1f), frame);
		ModelFactory.Box(r, new Vector3(0f, 1.8f, 0.05f), new Vector3(1.7f, 0.1f, 0.1f), frame);
		ModelFactory.Box(r, new Vector3(0f, 2.4f, 0.04f), new Vector3(0.04f, 1.1f, 0.04f), frame);
		ModelFactory.Box(r, new Vector3(0f, 2.4f, 0.04f), new Vector3(1.5f, 0.04f, 0.04f), frame);
		return r;
	}

	// Буква на полу и четыре тумбы по краю зоны.
	public static Node3D SiteMarker(string name, float radius)
	{
		var r = new Node3D { Name = "Marker" + name };
		Color c = name == "A" ? new Color(1f, 0.7f, 0.1f) : new Color(0.2f, 0.7f, 1f);

		r.AddChild(new Label3D
		{
			Text = name,
			FontSize = 256,
			PixelSize = 0.02f,
			Shaded = false,
			Modulate = new Color(c.R, c.G, c.B, 0.8f),
			RotationDegrees = new Vector3(-90f, 0f, 0f),
			Position = new Vector3(0f, 0.07f, 0f)
		});

		for (int i = 0; i < 4; i++)
		{
			float a = Mathf.Pi * 0.25f + i * Mathf.Pi * 0.5f;
			var p = new Vector3(Mathf.Cos(a) * radius * 0.8f, 0f, Mathf.Sin(a) * radius * 0.8f);
			ModelFactory.Cyl(r, p + new Vector3(0f, 0.4f, 0f), 0.12f, 0.8f, new Color(0.2f, 0.2f, 0.22f), Ax.Y);
			ModelFactory.Lit(r, p + new Vector3(0f, 0.85f, 0f), new Vector3(0.18f, 0.1f, 0.18f), c);
		}

		return r;
	}
}
