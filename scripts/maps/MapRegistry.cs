using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Maps;

public sealed class MapEntry
{
	public string Id = "";
	public string Name = "";
	public string File = "";
}

// Каталог карт (data/maps/index.json), выбранная карта и поиск названия позиции.
public static class MapRegistry
{
	public const string IndexPath = "res://data/maps/index.json";

	private static readonly List<MapEntry> Entries = new List<MapEntry>();
	private static bool _loaded;

	// Карта, которая сейчас построена в сцене.
	public static MapData Current { get; set; }
	// Выбор переживает перезагрузку сцены.
	public static string SelectedId { get; set; } = "";

	public static IReadOnlyList<MapEntry> Catalog
	{
		get
		{
			EnsureLoaded();
			return Entries;
		}
	}

	public static void EnsureLoaded()
	{
		if (!_loaded)
		{
			Reload();
		}
	}

	public static void Reload()
	{
		_loaded = true;
		Entries.Clear();

		Godot.Collections.Dictionary root = ReadJson(IndexPath);
		if (root != null)
		{
			foreach (Variant v in DataReader.A(root, "maps"))
			{
				if (v.VariantType != Variant.Type.Dictionary)
				{
					continue;
				}

				var d = v.AsGodotDictionary();
				var entry = new MapEntry
				{
					Id = DataReader.S(d, "id", ""),
					Name = DataReader.S(d, "name", ""),
					File = DataReader.S(d, "file", "")
				};

				if (entry.Id != "" && entry.File != "")
				{
					Entries.Add(entry);
				}
			}
		}

		if (Entries.Count == 0)
		{
			Entries.Add(new MapEntry { Id = "canyon", Name = "Каньон", File = "res://data/maps/canyon.json" });
			Entries.Add(new MapEntry { Id = "foundry", Name = "Фабрика", File = "res://data/maps/foundry.json" });
		}
	}

	public static MapEntry SelectedEntry()
	{
		EnsureLoaded();
		foreach (MapEntry e in Entries)
		{
			if (e.Id == SelectedId)
			{
				return e;
			}
		}

		return Entries[0];
	}

	public static void CycleSelected()
	{
		EnsureLoaded();
		int index = Entries.IndexOf(SelectedEntry());
		SelectedId = Entries[(index + 1) % Entries.Count].Id;
	}

	public static MapData LoadSelected()
	{
		MapEntry entry = SelectedEntry();
		SelectedId = entry.Id;

		Godot.Collections.Dictionary root = ReadJson(entry.File);
		if (root == null)
		{
			GD.PushWarning($"MapRegistry: cannot load {entry.File}, using fallback map");
			return MapData.CreateFallback();
		}

		MapData data = MapData.FromDictionary(root);
		if (data.Id == "")
		{
			data.Id = entry.Id;
		}

		if (data.Name == "")
		{
			data.Name = entry.Name;
		}

		return data;
	}

	// Название позиции для точки мира: ближайший (по доле радиуса) круг названия.
	public static string PlaceName(Vector3 point)
	{
		MapData map = Current;
		if (map == null)
		{
			return "";
		}

		string best = "";
		float bestScore = float.MaxValue;

		foreach (MapCallout c in map.Callouts)
		{
			float dx = point.X - c.Position.X;
			float dz = point.Z - c.Position.Y;
			float distance = Mathf.Sqrt(dx * dx + dz * dz);
			if (distance > c.Radius)
			{
				continue;
			}

			float score = distance / Mathf.Max(0.5f, c.Radius);
			if (score < bestScore)
			{
				bestScore = score;
				best = c.Name;
			}
		}

		return best;
	}

	private static Godot.Collections.Dictionary ReadJson(string path)
	{
		if (!Godot.FileAccess.FileExists(path))
		{
			GD.PushWarning($"MapRegistry: file not found: {path}");
			return null;
		}

		using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			return null;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		return parsed.VariantType == Variant.Type.Dictionary ? parsed.AsGodotDictionary() : null;
	}
}
