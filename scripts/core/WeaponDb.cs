using System.Collections.Generic;
using Godot;
using Tactical5v5.Weapons;

namespace Tactical5v5.Core;

// Автозагрузка. Данные хранятся статически, поэтому WeaponDb.Get("id") работает из любого места.
public partial class WeaponDb : Node
{
	public const string DataPath = "res://data/weapons.json";

	private static readonly Dictionary<string, WeaponData> ById = new Dictionary<string, WeaponData>();
	private static readonly List<WeaponData> Ordered = new List<WeaponData>();

	public static bool Loaded { get; private set; }

	public static IReadOnlyList<WeaponData> All
	{
		get
		{
			EnsureLoaded();
			return Ordered;
		}
	}

	public override void _EnterTree()
	{
		EnsureLoaded();
	}

	public static WeaponData Get(string id)
	{
		EnsureLoaded();
		if (id != null && ById.TryGetValue(id, out WeaponData data))
		{
			return data;
		}

		GD.PushWarning($"WeaponDb: unknown weapon id '{id}'");
		return null;
	}

	public static void EnsureLoaded()
	{
		if (!Loaded)
		{
			Reload();
		}
	}

	public static bool Reload()
	{
		ById.Clear();
		Ordered.Clear();
		Loaded = false;

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			GD.PushWarning($"WeaponDb: file not found: {DataPath}");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			GD.PushWarning($"WeaponDb: cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"WeaponDb: invalid JSON in {DataPath}");
			return false;
		}

		var root = parsed.AsGodotDictionary();
		if (!root.TryGetValue("weapons", out Variant list) || list.VariantType != Variant.Type.Array)
		{
			GD.PushWarning("WeaponDb: 'weapons' array not found");
			return false;
		}

		foreach (Variant item in list.AsGodotArray())
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			WeaponData data = WeaponData.FromDictionary(item.AsGodotDictionary());
			if (data.Id == "")
			{
				continue;
			}

			ById[data.Id] = data;
			Ordered.Add(data);
		}

		Loaded = true;
		return true;
	}
}
