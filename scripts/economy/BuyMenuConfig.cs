using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Economy;

// Настройки меню закупки и списки приоритета быстрой закупки из data/buy_menu.json.
public static class BuyMenuConfig
{
	public const string DataPath = "res://data/buy_menu.json";

	public sealed class QuickLists
	{
		public List<string> Primary = new List<string>();
		public List<string> Pistol = new List<string>();
		public List<string> Grenades = new List<string>();
	}

	private static readonly Dictionary<TeamSide, QuickLists> Lists = new Dictionary<TeamSide, QuickLists>();

	public static bool Loaded { get; private set; }
	public static string DefaultCategory { get; private set; } = "rifles";
	public static int Columns { get; private set; } = 3;
	public static float ToastSeconds { get; private set; } = 2.5f;

	public static QuickLists For(TeamSide side)
	{
		EnsureLoaded();
		if (Lists.TryGetValue(side, out QuickLists lists))
		{
			return lists;
		}

		return Lists[TeamSide.T];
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
		Loaded = true;
		SetDefaults();

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			GD.PushWarning($"BuyMenuConfig: file not found: {DataPath}, using defaults");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			GD.PushWarning($"BuyMenuConfig: cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"BuyMenuConfig: invalid JSON in {DataPath}");
			return false;
		}

		var root = parsed.AsGodotDictionary();
		DefaultCategory = DataReader.S(root, "defaultCategory", DefaultCategory);
		Columns = Mathf.Clamp(DataReader.I(root, "columns", Columns), 1, 5);
		ToastSeconds = Mathf.Clamp(DataReader.F(root, "toastSeconds", ToastSeconds), 0.5f, 10f);

		var quick = DataReader.D(root, "quickBuy");
		ReadSide(quick, "T", TeamSide.T);
		ReadSide(quick, "CT", TeamSide.CT);
		return true;
	}

	private static void ReadSide(Godot.Collections.Dictionary quick, string key, TeamSide side)
	{
		var d = DataReader.D(quick, key);
		QuickLists lists = Lists[side];
		Fill(lists.Primary, DataReader.A(d, "primary"));
		Fill(lists.Pistol, DataReader.A(d, "pistol"));
		Fill(lists.Grenades, DataReader.A(d, "grenades"));
	}

	// Заменяет список, только если в JSON он задан и не пуст.
	private static void Fill(List<string> target, Godot.Collections.Array source)
	{
		var temp = new List<string>();
		foreach (Variant v in source)
		{
			if (v.VariantType == Variant.Type.String)
			{
				temp.Add(v.AsString());
			}
		}

		if (temp.Count > 0)
		{
			target.Clear();
			target.AddRange(temp);
		}
	}

	private static void SetDefaults()
	{
		DefaultCategory = "rifles";
		Columns = 3;
		ToastSeconds = 2.5f;
		Lists.Clear();

		var t = new QuickLists();
		t.Primary.AddRange(new[] { "rifle_r4", "rifle_ridge", "smg_wasp", "shotgun_sawn" });
		t.Pistol.AddRange(new[] { "pistol_stinger", "pistol_twins" });
		t.Grenades.AddRange(new[] { "nade_flash", "nade_smoke", "nade_frag", "nade_fire" });
		Lists[TeamSide.T] = t;

		var ct = new QuickLists();
		ct.Primary.AddRange(new[] { "rifle_meridian", "rifle_dart", "smg_hornet", "shotgun_bastion" });
		ct.Pistol.AddRange(new[] { "pistol_stinger", "pistol_twins" });
		ct.Grenades.AddRange(new[] { "nade_flash", "nade_smoke", "nade_frag", "nade_fire" });
		Lists[TeamSide.CT] = ct;
	}
}
