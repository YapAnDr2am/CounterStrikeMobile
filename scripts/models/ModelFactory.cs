using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Models;

public enum Ax
{
	X,
	Y,
	Z
}

// Общие мешы, материалы и помощники для процедурных low-poly моделей.
public static class ModelFactory
{
	public const string ModelDir = "res://models/";
	public static readonly Color Skin = new Color(0.78f, 0.60f, 0.48f);

	private static readonly Dictionary<(uint, int, int, int, bool), StandardMaterial3D> Mats =
		new Dictionary<(uint, int, int, int, bool), StandardMaterial3D>();
	private static readonly Dictionary<ulong, int> Tris = new Dictionary<ulong, int>();
	private static BoxMesh _box;
	private static CylinderMesh _cyl;
	private static SphereMesh _sphere;

	public static BoxMesh UnitBox => _box ??= new BoxMesh { Size = Vector3.One };

	public static CylinderMesh UnitCylinder => _cyl ??= new CylinderMesh
	{
		TopRadius = 0.5f,
		BottomRadius = 0.5f,
		Height = 1f,
		RadialSegments = 8,
		Rings = 0
	};

	public static SphereMesh UnitSphere => _sphere ??= new SphereMesh
	{
		Radius = 0.5f,
		Height = 1f,
		RadialSegments = 8,
		Rings = 4
	};

	public static Color TeamColor(TeamSide side)
	{
		return side == TeamSide.CT ? new Color(0.20f, 0.38f, 0.66f) : new Color(0.78f, 0.46f, 0.18f);
	}

	// Один материал на одинаковые параметры: меньше draw call и памяти.
	public static StandardMaterial3D Mat(Color c, float rough = 0.85f, float metal = 0f, float glow = 0f, bool unshaded = false)
	{
		var key = (c.ToRgba32(), (int)(rough * 100f), (int)(metal * 100f), (int)(glow * 10f), unshaded);
		if (Mats.TryGetValue(key, out StandardMaterial3D cached) && GodotObject.IsInstanceValid(cached))
		{
			return cached;
		}

		var m = new StandardMaterial3D { AlbedoColor = c, Roughness = rough, Metallic = metal };
		if (unshaded)
		{
			m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
		}

		if (glow > 0f)
		{
			m.EmissionEnabled = true;
			m.Emission = c;
			m.EmissionEnergyMultiplier = glow;
		}

		if (c.A < 0.99f)
		{
			m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
		}

		Mats[key] = m;
		return m;
	}

	private static MeshInstance3D Add(Node3D parent, Mesh mesh, Material mat, Vector3 pos, Vector3 rotDeg, Vector3 scale)
	{
		var m = new MeshInstance3D
		{
			Mesh = mesh,
			MaterialOverride = mat,
			Position = pos,
			RotationDegrees = rotDeg,
			Scale = scale,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(m);
		return m;
	}

	public static MeshInstance3D Box(Node3D parent, Vector3 pos, Vector3 size, Color color, Vector3 rotDeg = default, float metal = 0f)
	{
		return Add(parent, UnitBox, Mat(color, 0.85f, metal), pos, rotDeg, size);
	}

	// Свечение без освещения (дисплеи, вспышки, индикаторы).
	public static MeshInstance3D Lit(Node3D parent, Vector3 pos, Vector3 size, Color color)
	{
		return Add(parent, UnitBox, Mat(color, 0.5f, 0f, 0f, true), pos, Vector3.Zero, size);
	}

	public static MeshInstance3D Cyl(Node3D parent, Vector3 pos, float radius, float length, Color color, Ax axis = Ax.Z, float metal = 0f)
	{
		Vector3 rot = axis == Ax.Z ? new Vector3(90f, 0f, 0f) : (axis == Ax.X ? new Vector3(0f, 0f, 90f) : Vector3.Zero);
		return Add(parent, UnitCylinder, Mat(color, 0.8f, metal), pos, rot, new Vector3(radius * 2f, length, radius * 2f));
	}

	public static MeshInstance3D Ball(Node3D parent, Vector3 pos, Vector3 size, Color color, bool unshaded = false)
	{
		return Add(parent, UnitSphere, Mat(color, 0.8f, 0f, 0f, unshaded), pos, Vector3.Zero, size);
	}

	public static Marker3D Marker(Node3D parent, string name, Vector3 pos)
	{
		var m = new Marker3D { Name = name, Position = pos };
		parent.AddChild(m);
		return m;
	}

	public static void EnsureMarker(Node3D root, string name, Vector3 pos)
	{
		if (root.FindChild(name, true, false) == null)
		{
			Marker(root, name, pos);
		}
	}

	// Стабильный хеш (string.GetHashCode в .NET рандомизируется).
	public static uint Hash(string s)
	{
		uint h = 2166136261u;
		foreach (char c in s)
		{
			h ^= c;
			h *= 16777619u;
		}

		return h;
	}

	// Детерминированное число 0..1 для вариаций внешнего вида.
	public static float Rand01(uint seed, int salt)
	{
		uint h = seed ^ (uint)(salt * 374761393);
		h = (h ^ (h >> 15)) * 2246822519u;
		h = (h ^ (h >> 13)) * 3266489917u;
		h ^= h >> 16;
		return (h & 0xFFFFFFu) / 16777215f;
	}

	// Модель из res://models/<name>.glb, если файл есть.
	public static Node3D TryLoadGlb(string name)
	{
		string path = ModelDir + name + ".glb";
		if (!ResourceLoader.Exists(path))
		{
			return null;
		}

		var scene = ResourceLoader.Load<PackedScene>(path);
		return scene?.Instantiate() as Node3D;
	}

	public static int CountTriangles(Node node)
	{
		int total = 0;
		if (node is MeshInstance3D mi && mi.Mesh != null)
		{
			ulong id = mi.Mesh.GetInstanceId();
			if (!Tris.TryGetValue(id, out int t))
			{
				t = mi.Mesh.GetFaces().Length / 3;
				Tris[id] = t;
			}

			total += t;
		}

		foreach (Node child in node.GetChildren())
		{
			total += CountTriangles(child);
		}

		return total;
	}

	public static void Check(Node3D root, string id, int budget)
	{
		if (!OS.IsDebugBuild())
		{
			return;
		}

		int tris = CountTriangles(root);
		if (tris > budget)
		{
			GD.PushWarning($"Model '{id}': {tris} triangles, budget {budget}");
		}
	}
}
