using System;
using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Bots;

public enum BotDifficulty
{
	Easy = 0,
	Normal = 1,
	Hard = 2
}

// Параметры сложности. Значения по умолчанию соответствуют «Нормальному».
public sealed class BotSkill
{
	public string Name = "Нормальный";
	public float Reaction = 0.38f;
	public float ReactionJitter = 0.15f;
	public float TurnSpeed = 260f;
	public float AimError = 2.2f;
	public float HeadChance = 0.2f;
	public float SpreadMul = 1.15f;
	public float SemiDelay = 0.12f;
	public float Fov = 110f;
	public float ViewRange = 70f;
	public float Hearing = 1f;
	public float Investigate = 0.7f;
	public float LoseTrack = 5f;
	// 0 — стоит, 1 — случайный стрейф, 2 — стрейф и остановка для выстрела.
	public int StrafeMode = 1;
	public int Burst = 7;
	public float BurstPause = 0.22f;
	public float Grenade = 0.6f;
	public float Radio = 0.5f;
	public float SpeedMul = 1f;
	public float ThinkInterval = 0.1f;
	public float BuyDelayMin = 0.5f;
	public float BuyDelayMax = 3.5f;

	public static BotSkill FromDictionary(Godot.Collections.Dictionary d)
	{
		return new BotSkill
		{
			Name = DataReader.S(d, "name", "Нормальный"),
			Reaction = DataReader.F(d, "reaction", 0.38f),
			ReactionJitter = DataReader.F(d, "reactionJitter", 0.15f),
			TurnSpeed = DataReader.F(d, "turnSpeed", 260f),
			AimError = DataReader.F(d, "aimError", 2.2f),
			HeadChance = DataReader.F(d, "headChance", 0.2f),
			SpreadMul = DataReader.F(d, "spreadMul", 1.15f),
			SemiDelay = DataReader.F(d, "semiDelay", 0.12f),
			Fov = DataReader.F(d, "fov", 110f),
			ViewRange = DataReader.F(d, "viewRange", 70f),
			Hearing = DataReader.F(d, "hearing", 1f),
			Investigate = DataReader.F(d, "investigate", 0.7f),
			LoseTrack = DataReader.F(d, "loseTrack", 5f),
			StrafeMode = DataReader.I(d, "strafeMode", 1),
			Burst = Mathf.Max(1, DataReader.I(d, "burst", 7)),
			BurstPause = DataReader.F(d, "burstPause", 0.22f),
			Grenade = DataReader.F(d, "grenade", 0.6f),
			Radio = DataReader.F(d, "radio", 0.5f),
			SpeedMul = DataReader.F(d, "speedMul", 1f),
			ThinkInterval = Mathf.Max(0.03f, DataReader.F(d, "thinkInterval", 0.1f)),
			BuyDelayMin = DataReader.F(d, "buyDelayMin", 0.5f),
			BuyDelayMax = DataReader.F(d, "buyDelayMax", 3.5f)
		};
	}
}

// Настройки ботов из data/bots.json: сложности, имена, реплики рации.
public static class BotConfig
{
	public const string DataPath = "res://data/bots.json";

	private static readonly Dictionary<BotDifficulty, BotSkill> Skills = new Dictionary<BotDifficulty, BotSkill>();
	private static readonly List<string> Names = new List<string>();
	private static readonly Dictionary<string, List<string>> Radio = new Dictionary<string, List<string>>();

	public static bool Loaded { get; private set; }
	public static string PlaceNearSite { get; private set; } = "у точки {site}";
	public static string PlaceMid { get; private set; } = "в центре";

	public static BotSkill Skill(BotDifficulty difficulty)
	{
		EnsureLoaded();
		return Skills[difficulty];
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
		Skills.Clear();
		Names.Clear();
		Radio.Clear();
		foreach (BotDifficulty d in Enum.GetValues<BotDifficulty>())
		{
			Skills[d] = new BotSkill();
		}

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			GD.PushWarning($"BotConfig: file not found: {DataPath}, using defaults");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			GD.PushWarning($"BotConfig: cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"BotConfig: invalid JSON in {DataPath}");
			return false;
		}

		var root = parsed.AsGodotDictionary();

		var diffs = DataReader.D(root, "difficulties");
		ReadSkill(diffs, "easy", BotDifficulty.Easy);
		ReadSkill(diffs, "normal", BotDifficulty.Normal);
		ReadSkill(diffs, "hard", BotDifficulty.Hard);

		foreach (Variant v in DataReader.A(root, "names"))
		{
			if (v.VariantType == Variant.Type.String)
			{
				Names.Add(v.AsString());
			}
		}

		var places = DataReader.D(root, "places");
		PlaceNearSite = DataReader.S(places, "nearSite", PlaceNearSite);
		PlaceMid = DataReader.S(places, "mid", PlaceMid);

		var radio = DataReader.D(root, "radio");
		foreach (KeyValuePair<Variant, Variant> kv in radio)
		{
			if (kv.Value.VariantType != Variant.Type.Array)
			{
				continue;
			}

			var lines = new List<string>();
			foreach (Variant line in kv.Value.AsGodotArray())
			{
				if (line.VariantType == Variant.Type.String)
				{
					lines.Add(line.AsString());
				}
			}

			Radio[kv.Key.AsString()] = lines;
		}

		return true;
	}

	public static string PickName(HashSet<string> used, RandomNumberGenerator rng)
	{
		EnsureLoaded();
		var free = new List<string>();
		foreach (string n in Names)
		{
			if (!used.Contains(n))
			{
				free.Add(n);
			}
		}

		string name = free.Count > 0
			? free[rng.RandiRange(0, free.Count - 1)]
			: $"Бот {used.Count + 1}";
		used.Add(name);
		return name;
	}

	public static string RadioLine(string category, RandomNumberGenerator rng)
	{
		EnsureLoaded();
		if (Radio.TryGetValue(category, out List<string> list) && list.Count > 0)
		{
			return list[rng.RandiRange(0, list.Count - 1)];
		}

		return "";
	}

	private static void ReadSkill(Godot.Collections.Dictionary diffs, string key, BotDifficulty difficulty)
	{
		if (diffs.TryGetValue(key, out Variant v) && v.VariantType == Variant.Type.Dictionary)
		{
			Skills[difficulty] = BotSkill.FromDictionary(v.AsGodotDictionary());
		}
	}
}
