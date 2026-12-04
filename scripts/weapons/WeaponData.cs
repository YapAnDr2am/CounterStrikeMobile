using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Weapons;

// Данные оружия. Заполняются из data/weapons.json, все поля можно менять без перекомпиляции.
public class WeaponData
{
	public string Id = "";
	public string Name = "";
	// pistol, smg, rifle, sniper, shotgun, machinegun, taser, knife.
	public string Category = "";
	// Группа меню закупки (берётся из classes в JSON).
	public string BuyGroup = "";
	public TeamSide Side = TeamSide.Any;
	public bool Suppressed;

	// 0 — основное, 1 — пистолет, 2 — нож, 3 — электрошокер.
	public int Slot;
	public bool Auto;
	public float Damage = 30f;
	// Доля урона, которая проходит сквозь броню (внутри формулы CS множитель 0.5).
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
			Id = DataReader.S(d, "id", ""),
			Name = DataReader.S(d, "name", ""),
			Category = DataReader.S(d, "category", ""),
			Side = TeamSideUtil.Parse(DataReader.S(d, "side", "any")),
			Suppressed = DataReader.B(d, "suppressed", false),
			Slot = DataReader.I(d, "slot", 0),
			Auto = DataReader.B(d, "auto", false),
			Damage = DataReader.F(d, "damage", 30f),
			ArmorRatio = DataReader.F(d, "armorRatio", 1f),
			Range = DataReader.F(d, "range", 100f),
			RangeModifier = DataReader.F(d, "rangeModifier", 0.98f),
			Rpm = DataReader.F(d, "rpm", 600f),
			Pellets = DataReader.I(d, "pellets", 1),
			MagSize = DataReader.I(d, "magSize", 30),
			Reserve = DataReader.I(d, "reserve", 90),
			ReloadTime = DataReader.F(d, "reloadTime", 2.4f),
			DrawTime = DataReader.F(d, "drawTime", 0.8f),
			MoveSpeed = DataReader.F(d, "moveSpeed", 5.5f),
			PenetrationDepth = DataReader.F(d, "penetrationDepth", 0f),
			WallDamageMul = DataReader.F(d, "wallDamageMul", 0.7f),
			SpreadBase = DataReader.F(d, "spreadBase", 0f),
			CrouchMul = DataReader.F(d, "crouchMul", 0.75f),
			SpreadMove = DataReader.F(d, "spreadMove", 0f),
			SpreadAir = DataReader.F(d, "spreadAir", 0f),
			SpreadPerShot = DataReader.F(d, "spreadPerShot", 0f),
			SpreadMax = DataReader.F(d, "spreadMax", 0f),
			SpreadRecovery = DataReader.F(d, "spreadRecovery", 5f),
			UnscopedSpread = DataReader.F(d, "unscopedSpread", 0f),
			ZoomFov = DataReader.F(d, "zoomFov", 0f),
			RecoilScale = DataReader.F(d, "recoilScale", 1f),
			RecoilResetTime = DataReader.F(d, "recoilResetTime", 0.4f),
			RecoilRecovery = DataReader.F(d, "recoilRecovery", 10f),
			SoundRadius = DataReader.F(d, "soundRadius", 50f),
			ShotWeight = DataReader.F(d, "shotWeight", 0.5f),
			Price = DataReader.I(d, "price", 0),
			KillReward = DataReader.I(d, "killReward", 300)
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

		string colorText = DataReader.S(d, "viewColor", "");
		if (colorText != "" && Color.HtmlIsValid(colorText))
		{
			w.ViewColor = Color.FromHtml(colorText);
		}

		// Явный паттерн важнее генератора.
		foreach (Variant item in DataReader.A(d, "recoil"))
		{
			if (item.VariantType != Variant.Type.Array)
			{
				continue;
			}

			var pair = item.AsGodotArray();
			if (pair.Count >= 2)
			{
				w.Recoil.Add(new Vector2((float)pair[0].AsDouble(), (float)pair[1].AsDouble()));
			}
		}

		if (w.Recoil.Count == 0 && d.ContainsKey("recoilGen"))
		{
			var g = DataReader.D(d, "recoilGen");
			w.Recoil = RecoilPattern.Generate(
				DataReader.I(g, "shots", 30),
				DataReader.F(g, "climb", 8f),
				DataReader.F(g, "climbShots", 10f),
				DataReader.F(g, "sway", 2f),
				DataReader.F(g, "period", 12f),
				DataReader.F(g, "jitter", 0.2f),
				DataReader.I(g, "seed", 1));
		}

		if (w.Recoil.Count == 0)
		{
			w.Recoil.Add(Vector2.Zero);
		}

		return w;
	}
}
