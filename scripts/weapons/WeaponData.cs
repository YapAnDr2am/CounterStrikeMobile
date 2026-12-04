using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Weapons;

// Данные оружия. Заполняются из data/weapons.json, все поля можно менять без перекомпиляции.
public class WeaponData
{
	public string Id = "";
	public string Name = "";
	// 0 — основное, 1 — пистолет, 2 — нож.
	public int Slot;
	public bool Auto;
	public float Damage = 30f;
	// Доля урона, которая проходит сквозь броню (множитель 0.5 внутри формулы CS).
	public float ArmorRatio = 1f;
	// Дальность в метрах.
	public float Range = 100f;
	// Множитель урона на каждые ~12.7 м.
	public float RangeModifier = 0.98f;
	public float Rpm = 600f;
	public int Pellets = 1;
	// 0 — ближний бой без патронов.
	public int MagSize = 30;
	public int Reserve = 90;
	public float ReloadTime = 2.4f;
	public float DrawTime = 0.8f;
	// Максимальная скорость бега, м/с.
	public float MoveSpeed = 5.5f;
	// Максимальная толщина стены, которую пуля может пробить, м.
	public float PenetrationDepth;
	public float WallDamageMul = 0.7f;

	// Разброс в градусах (половина угла конуса).
	public float SpreadBase;
	public float CrouchMul = 0.75f;
	public float SpreadMove;
	public float SpreadAir;
	public float SpreadPerShot;
	public float SpreadMax;
	public float SpreadRecovery = 5f;
	public float UnscopedSpread;

	// Горизонтальный FOV в прицеле, 0 — прицела нет.
	public float ZoomFov;

	public float RecoilScale = 1f;
	public float RecoilResetTime = 0.4f;
	public float RecoilRecovery = 10f;

	public float SoundRadius = 50f;
	// 0..1: тяжесть звука выстрела.
	public float ShotWeight = 0.5f;

	public int Price;
	public int KillReward = 300;

	public Vector3 ViewSize = new Vector3(0.06f, 0.1f, 0.5f);
	public Color ViewColor = new Color(0.25f, 0.27f, 0.3f);

	// Накопленные смещения прицела в градусах: X — вправо, Y — вверх.
	public List<Vector2> Recoil = new List<Vector2>();

	public float FireInterval => 60f / Mathf.Max(1f, Rpm);

	public static WeaponData FromDictionary(Godot.Collections.Dictionary d)
	{
		var w = new WeaponData
		{
			Id = S(d, "id", ""),
			Name = S(d, "name", ""),
			Slot = I(d, "slot", 0),
			Auto = B(d, "auto", false),
			Damage = F(d, "damage", 30f),
			ArmorRatio = F(d, "armorRatio", 1f),
			Range = F(d, "range", 100f),
			RangeModifier = F(d, "rangeModifier", 0.98f),
			Rpm = F(d, "rpm", 600f),
			Pellets = I(d, "pellets", 1),
			MagSize = I(d, "magSize", 30),
			Reserve = I(d, "reserve", 90),
			ReloadTime = F(d, "reloadTime", 2.4f),
			DrawTime = F(d, "drawTime", 0.8f),
			MoveSpeed = F(d, "moveSpeed", 5.5f),
			PenetrationDepth = F(d, "penetrationDepth", 0f),
			WallDamageMul = F(d, "wallDamageMul", 0.7f),
			SpreadBase = F(d, "spreadBase", 0f),
			CrouchMul = F(d, "crouchMul", 0.75f),
			SpreadMove = F(d, "spreadMove", 0f),
			SpreadAir = F(d, "spreadAir", 0f),
			SpreadPerShot = F(d, "spreadPerShot", 0f),
			SpreadMax = F(d, "spreadMax", 0f),
			SpreadRecovery = F(d, "spreadRecovery", 5f),
			UnscopedSpread = F(d, "unscopedSpread", 0f),
			ZoomFov = F(d, "zoomFov", 0f),
			RecoilScale = F(d, "recoilScale", 1f),
			RecoilResetTime = F(d, "recoilResetTime", 0.4f),
			RecoilRecovery = F(d, "recoilRecovery", 10f),
			SoundRadius = F(d, "soundRadius", 50f),
			ShotWeight = F(d, "shotWeight", 0.5f),
			Price = I(d, "price", 0),
			KillReward = I(d, "killReward", 300)
		};

		if (d.TryGetValue("viewSize", out Variant vs) && vs.VariantType == Variant.Type.Array)
		{
			var arr = vs.AsGodotArray();
			if (arr.Count >= 3)
			{
				w.ViewSize = new Vector3(
					(float)arr[0].AsDouble(),
					(float)arr[1].AsDouble(),
					(float)arr[2].AsDouble());
			}
		}

		string colorText = S(d, "viewColor", "");
		if (colorText != "" && Color.HtmlIsValid(colorText))
		{
			w.ViewColor = Color.FromHtml(colorText);
		}

		if (d.TryGetValue("recoil", out Variant rv) && rv.VariantType == Variant.Type.Array)
		{
			foreach (Variant item in rv.AsGodotArray())
			{
				if (item.VariantType != Variant.Type.Array)
				{
					continue;
				}

				var pair = item.AsGodotArray();
				if (pair.Count < 2)
				{
					continue;
				}

				w.Recoil.Add(new Vector2((float)pair[0].AsDouble(), (float)pair[1].AsDouble()));
			}
		}

		if (w.Recoil.Count == 0)
		{
			w.Recoil.Add(Vector2.Zero);
		}

		return w;
	}

	private static float F(Godot.Collections.Dictionary d, string key, float def)
	{
		return d.TryGetValue(key, out Variant v) ? (float)v.AsDouble() : def;
	}

	private static int I(Godot.Collections.Dictionary d, string key, int def)
	{
		return d.TryGetValue(key, out Variant v) ? (int)v.AsDouble() : def;
	}

	private static bool B(Godot.Collections.Dictionary d, string key, bool def)
	{
		return d.TryGetValue(key, out Variant v) ? v.AsBool() : def;
	}

	private static string S(Godot.Collections.Dictionary d, string key, string def)
	{
		return d.TryGetValue(key, out Variant v) ? v.AsString() : def;
	}
}
