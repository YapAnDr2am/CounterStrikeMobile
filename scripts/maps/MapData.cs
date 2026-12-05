using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Maps;

// Прямоугольная коробка на плане (x1, z1, x2, z2) и высота.
public sealed class MapBox
{
	public float X1;
	public float Z1;
	public float X2;
	public float Z2;
	public float Height = 3f;
	public bool IsCrate;

	public Vector3 Center => new Vector3((X1 + X2) * 0.5f, Height * 0.5f, (Z1 + Z2) * 0.5f);

	public Vector3 Size => new Vector3(
		Mathf.Max(0.05f, Mathf.Abs(X2 - X1)),
		Mathf.Max(0.05f, Height),
		Mathf.Max(0.05f, Mathf.Abs(Z2 - Z1)));
}

public sealed class MapSite
{
	public string Name = "";
	// X — по оси X, Y — по оси Z мира.
	public Vector2 Position;
	public float Radius = 6f;
}

public sealed class MapCallout
{
	public string Name = "";
	public Vector2 Position;
	public float Radius = 6f;
}

// Данные карты из data/maps/*.json. Координаты на плане: X вправо, Z вниз (север — минус Z).
public sealed class MapData
{
	public string Id = "";
	public string Name = "";
	// X, Y = минимальные x и z; Size = ширина и глубина.
	public Rect2 Bounds = new Rect2(-40f, -40f, 80f, 80f);
	public Color Sky = new Color(0.55f, 0.70f, 0.85f);
	public Color Floor = new Color(0.35f, 0.38f, 0.35f);
	public Color Wall = new Color(0.62f, 0.58f, 0.5f);
	public Color Crate = new Color(0.5f, 0.42f, 0.3f);

	public readonly List<MapBox> Boxes = new List<MapBox>();
	public readonly List<MapSite> Sites = new List<MapSite>();
	public readonly List<MapCallout> Callouts = new List<MapCallout>();
	public readonly List<SpawnPoint> SpawnsT = new List<SpawnPoint>();
	public readonly List<SpawnPoint> SpawnsCT = new List<SpawnPoint>();

	public Vector2 Center => Bounds.Position + Bounds.Size * 0.5f;

	public static MapData FromDictionary(Godot.Collections.Dictionary d)
	{
		var m = new MapData
		{
			Id = DataReader.S(d, "id", ""),
			Name = DataReader.S(d, "name", "")
		};

		var b = DataReader.A(d, "bounds");
		if (b.Count >= 4)
		{
			float x1 = N(b[0]);
			float z1 = N(b[1]);
			float x2 = N(b[2]);
			float z2 = N(b[3]);
			m.Bounds = new Rect2(x1, z1, x2 - x1, z2 - z1);
		}

		m.Sky = Col(d, "skyColor", m.Sky);
		m.Floor = Col(d, "floorColor", m.Floor);
		m.Wall = Col(d, "wallColor", m.Wall);
		m.Crate = Col(d, "crateColor", m.Crate);

		ReadBoxes(m, DataReader.A(d, "walls"), false);
		ReadBoxes(m, DataReader.A(d, "crates"), true);

		foreach (Variant v in DataReader.A(d, "sites"))
		{
			if (v.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var s = v.AsGodotDictionary();
			m.Sites.Add(new MapSite
			{
				Name = DataReader.S(s, "name", "?"),
				Position = new Vector2(DataReader.F(s, "x", 0f), DataReader.F(s, "z", 0f)),
				Radius = DataReader.F(s, "radius", 6f)
			});
		}

		foreach (Variant v in DataReader.A(d, "callouts"))
		{
			if (v.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var c = v.AsGodotDictionary();
			m.Callouts.Add(new MapCallout
			{
				Name = DataReader.S(c, "name", ""),
				Position = new Vector2(DataReader.F(c, "x", 0f), DataReader.F(c, "z", 0f)),
				Radius = DataReader.F(c, "r", 6f)
			});
		}

		var spawns = DataReader.D(d, "spawns");
		ReadSpawns(m.SpawnsT, DataReader.A(spawns, "T"));
		ReadSpawns(m.SpawnsCT, DataReader.A(spawns, "CT"));

		if (m.Sites.Count == 0)
		{
			GD.PushWarning($"MapData '{m.Id}': no bomb sites");
		}

		if (m.SpawnsT.Count == 0 || m.SpawnsCT.Count == 0)
		{
			GD.PushWarning($"MapData '{m.Id}': spawns are missing for a side");
		}

		return m;
	}

	// Запасная карта на случай, если файл не найден.
	public static MapData CreateFallback()
	{
		var m = new MapData { Id = "fallback", Name = "Запасная" };
		m.Bounds = new Rect2(-30f, -30f, 60f, 60f);
		m.Sites.Add(new MapSite { Name = "A", Position = new Vector2(0f, -14f), Radius = 6f });

		for (int i = 0; i < 5; i++)
		{
			float x = -4f + i * 2f;
			m.SpawnsT.Add(new SpawnPoint(new Vector3(x, 0f, 24f), 0f));
			m.SpawnsCT.Add(new SpawnPoint(new Vector3(x, 0f, -24f), Mathf.Pi));
		}

		return m;
	}

	private static void ReadBoxes(MapData m, Godot.Collections.Array list, bool crate)
	{
		foreach (Variant v in list)
		{
			if (v.VariantType != Variant.Type.Array)
			{
				continue;
			}

			var a = v.AsGodotArray();
			if (a.Count < 5)
			{
				continue;
			}

			m.Boxes.Add(new MapBox
			{
				X1 = N(a[0]),
				Z1 = N(a[1]),
				X2 = N(a[2]),
				Z2 = N(a[3]),
				Height = N(a[4]),
				IsCrate = crate
			});
		}
	}

	// Спавн: [x, z, поворот в градусах]. Поворот 0 — лицом на север (минус Z).
	private static void ReadSpawns(List<SpawnPoint> target, Godot.Collections.Array list)
	{
		foreach (Variant v in list)
		{
			if (v.VariantType != Variant.Type.Array)
			{
				continue;
			}

			var a = v.AsGodotArray();
			if (a.Count < 3)
			{
				continue;
			}

			target.Add(new SpawnPoint(new Vector3(N(a[0]), 0f, N(a[1])), Mathf.DegToRad(N(a[2]))));
		}
	}

	private static float N(Variant v)
	{
		return (float)v.AsDouble();
	}

	private static Color Col(Godot.Collections.Dictionary d, string key, Color def)
	{
		string text = DataReader.S(d, key, "");
		return text != "" && Color.HtmlIsValid(text) ? Color.FromHtml(text) : def;
	}
}
