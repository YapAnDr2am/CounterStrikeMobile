using System.Collections.Generic;
using Godot;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Core;

public sealed class WeaponClassInfo
{
	public string Id = "";
	public string Name = "";
	public string BuyGroup = "";
}

public sealed class BuyGroupInfo
{
	public string Id = "";
	public string Name = "";
}

// Автозагрузка. Все данные статические, поэтому WeaponDb.Get("id") работает из любого места.
public partial class WeaponDb : Node
{
	public const string DataPath = "res://data/weapons.json";

	private static readonly Dictionary<string, WeaponData> WeaponsById = new();
	private static readonly List<WeaponData> WeaponList = new();
	private static readonly Dictionary<string, GrenadeData> GrenadesById = new();
	private static readonly List<GrenadeData> GrenadeList = new();
	private static readonly Dictionary<string, GearData> GearById = new();
	private static readonly List<GearData> GearList = new();
	private static readonly Dictionary<string, WeaponClassInfo> ClassesById = new();
	private static readonly List<WeaponClassInfo> ClassList = new();
	private static readonly List<BuyGroupInfo> BuyGroupList = new();
	private static readonly List<string> ProblemList = new();

	public static bool Loaded { get; private set; }
	public static int MaxGrenadesTotal { get; private set; } = 4;
	public static float DefuseTimeBase { get; private set; } = 10f;

	public static IReadOnlyList<WeaponData> All { get { EnsureLoaded(); return WeaponList; } }
	public static IReadOnlyList<GrenadeData> Grenades { get { EnsureLoaded(); return GrenadeList; } }
	public static IReadOnlyList<GearData> Gear { get { EnsureLoaded(); return GearList; } }
	public static IReadOnlyList<WeaponClassInfo> Classes { get { EnsureLoaded(); return ClassList; } }
	public static IReadOnlyList<BuyGroupInfo> BuyGroups { get { EnsureLoaded(); return BuyGroupList; } }
	// Найденные при загрузке проблемы данных (дубликаты, неверные значения).
	public static IReadOnlyList<string> Problems { get { EnsureLoaded(); return ProblemList; } }

	public override void _EnterTree()
	{
		EnsureLoaded();
	}

	public static WeaponData Get(string id)
	{
		EnsureLoaded();
		if (id != null && WeaponsById.TryGetValue(id, out WeaponData data))
		{
			return data;
		}

		GD.PushWarning($"WeaponDb: unknown weapon id '{id}'");
		return null;
	}

	public static GrenadeData GetGrenade(string id)
	{
		EnsureLoaded();
		if (id != null && GrenadesById.TryGetValue(id, out GrenadeData data))
		{
			return data;
		}

		GD.PushWarning($"WeaponDb: unknown grenade id '{id}'");
		return null;
	}

	public static GearData GetGear(string id)
	{
		EnsureLoaded();
		if (id != null && GearById.TryGetValue(id, out GearData data))
		{
			return data;
		}

		GD.PushWarning($"WeaponDb: unknown gear id '{id}'");
		return null;
	}

	// Всё оружие категории в порядке, заданном в JSON.
	public static List<WeaponData> InCategory(string category)
	{
		EnsureLoaded();
		var result = new List<WeaponData>();
		foreach (WeaponData w in WeaponList)
		{
			if (w.Category == category)
			{
				result.Add(w);
			}
		}

		return result;
	}

	// Оружие группы меню закупки, доступное команде, по возрастанию цены. Бесплатное в список не попадает.
	public static List<WeaponData> BuyList(string buyGroup, TeamSide team)
	{
		EnsureLoaded();
		var result = new List<WeaponData>();
		foreach (WeaponData w in WeaponList)
		{
			if (w.BuyGroup == buyGroup && w.Price > 0 && TeamSideUtil.Allows(w.Side, team))
			{
				result.Add(w);
			}
		}

		result.Sort((a, b) => a.Price.CompareTo(b.Price));
		return result;
	}

	public static List<GrenadeData> GrenadesFor(TeamSide team)
	{
		EnsureLoaded();
		var result = new List<GrenadeData>();
		foreach (GrenadeData g in GrenadeList)
		{
			if (TeamSideUtil.Allows(g.Side, team))
			{
				result.Add(g);
			}
		}

		return result;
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
		WeaponsById.Clear();
		WeaponList.Clear();
		GrenadesById.Clear();
		GrenadeList.Clear();
		GearById.Clear();
		GearList.Clear();
		ClassesById.Clear();
		ClassList.Clear();
		BuyGroupList.Clear();
		ProblemList.Clear();
		MaxGrenadesTotal = 4;
		DefuseTimeBase = 10f;
		Loaded = false;

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			Problem($"file not found: {DataPath}");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			Problem($"cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			Problem($"invalid JSON in {DataPath}");
			return false;
		}

		var root = parsed.AsGodotDictionary();

		var rules = DataReader.D(root, "rules");
		MaxGrenadesTotal = DataReader.I(rules, "maxGrenadesTotal", 4);
		DefuseTimeBase = DataReader.F(rules, "defuseTimeBase", 10f);

		ReadGroupsAndClasses(root);
		ReadWeapons(root);
		ReadGrenades(root);
		ReadGear(root);

		Loaded = WeaponList.Count > 0;
		GD.Print($"WeaponDb: {WeaponList.Count} weapons, {GrenadeList.Count} grenades, " +
			$"{GearList.Count} gear, {ProblemList.Count} problems");
		return Loaded;
	}

	// ---------- Чтение ----------

	private static void ReadGroupsAndClasses(Godot.Collections.Dictionary root)
	{
		foreach (Variant item in DataReader.A(root, "buyGroups"))
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var d = item.AsGodotDictionary();
			BuyGroupList.Add(new BuyGroupInfo
			{
				Id = DataReader.S(d, "id", ""),
				Name = DataReader.S(d, "name", "")
			});
		}

		foreach (Variant item in DataReader.A(root, "classes"))
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var d = item.AsGodotDictionary();
			var info = new WeaponClassInfo
			{
				Id = DataReader.S(d, "id", ""),
				Name = DataReader.S(d, "name", ""),
				BuyGroup = DataReader.S(d, "buyGroup", "")
			};

			if (info.Id == "" || ClassesById.ContainsKey(info.Id))
			{
				Problem($"class: empty or duplicate id '{info.Id}'");
				continue;
			}

			ClassesById[info.Id] = info;
			ClassList.Add(info);
		}
	}

	private static void ReadWeapons(Godot.Collections.Dictionary root)
	{
		var defaults = DataReader.D(root, "classDefaults");

		foreach (Variant item in DataReader.A(root, "weapons"))
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var raw = item.AsGodotDictionary();
			string category = DataReader.S(raw, "category", "");
			var merged = Merge(DataReader.D(defaults, category), raw);

			WeaponData w = WeaponData.FromDictionary(merged);
			if (w.Id == "")
			{
				Problem("weapon without id");
				continue;
			}

			if (WeaponsById.ContainsKey(w.Id))
			{
				Problem($"duplicate weapon id '{w.Id}'");
				continue;
			}

			if (ClassesById.TryGetValue(w.Category, out WeaponClassInfo info))
			{
				w.BuyGroup = info.BuyGroup;
			}
			else
			{
				Problem($"{w.Id}: unknown category '{w.Category}'");
			}

			ValidateWeapon(w);
			WeaponsById[w.Id] = w;
			WeaponList.Add(w);
		}
	}

	private static void ReadGrenades(Godot.Collections.Dictionary root)
	{
		var defaults = DataReader.D(root, "grenadeDefaults");

		foreach (Variant item in DataReader.A(root, "grenades"))
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			GrenadeData g = GrenadeData.FromDictionary(Merge(defaults, item.AsGodotDictionary()));
			if (g.Id == "" || GrenadesById.ContainsKey(g.Id))
			{
				Problem($"grenade: empty or duplicate id '{g.Id}'");
				continue;
			}

			if (g.Price < 0)
			{
				Problem($"{g.Id}: negative price");
			}

			GrenadesById[g.Id] = g;
			GrenadeList.Add(g);
		}
	}

	private static void ReadGear(Godot.Collections.Dictionary root)
	{
		var defaults = DataReader.D(root, "gearDefaults");

		foreach (Variant item in DataReader.A(root, "gear"))
		{
			if (item.VariantType != Variant.Type.Dictionary)
			{
				continue;
			}

			var raw = item.AsGodotDictionary();
			GearData g = GearData.FromDictionary(Merge(defaults, raw));
			if (g.Id == "" || GearById.ContainsKey(g.Id))
			{
				Problem($"gear: empty or duplicate id '{g.Id}'");
				continue;
			}

			// Для оружия без своей цены берём цену из описания оружия.
			if (g.Kind == GearData.KindWeapon)
			{
				if (!WeaponsById.TryGetValue(g.WeaponId, out WeaponData w))
				{
					Problem($"{g.Id}: unknown weaponId '{g.WeaponId}'");
				}
				else if (!raw.ContainsKey("price"))
				{
					g.Price = w.Price;
				}
			}

			GearById[g.Id] = g;
			GearList.Add(g);
		}
	}

	private static void ValidateWeapon(WeaponData w)
	{
		if (w.Damage <= 0f)
		{
			Problem($"{w.Id}: damage <= 0");
		}

		if (w.Rpm <= 0f)
		{
			Problem($"{w.Id}: rpm <= 0");
		}

		if (w.Pellets < 1)
		{
			Problem($"{w.Id}: pellets < 1");
		}

		if (w.Price < 0)
		{
			Problem($"{w.Id}: negative price");
		}

		if (w.Category != "knife" && w.MagSize <= 0)
		{
			Problem($"{w.Id}: magSize <= 0 for non-melee weapon");
		}

		if (w.Range <= 0f)
		{
			Problem($"{w.Id}: range <= 0");
		}
	}

	// Глубокое слияние: значения из over перекрывают значения из baseDict, вложенные словари сливаются.
	private static Godot.Collections.Dictionary Merge(
		Godot.Collections.Dictionary baseDict, Godot.Collections.Dictionary over)
	{
		Godot.Collections.Dictionary result = baseDict != null
			? baseDict.Duplicate(true)
			: new Godot.Collections.Dictionary();

		foreach (KeyValuePair<Variant, Variant> kv in over)
		{
			if (kv.Value.VariantType == Variant.Type.Dictionary
				&& result.TryGetValue(kv.Key, out Variant existing)
				&& existing.VariantType == Variant.Type.Dictionary)
			{
				result[kv.Key] = Merge(existing.AsGodotDictionary(), kv.Value.AsGodotDictionary());
			}
			else
			{
				result[kv.Key] = kv.Value;
			}
		}

		return result;
	}

	private static void Problem(string message)
	{
		ProblemList.Add(message);
		GD.PushWarning($"WeaponDb: {message}");
	}
}
