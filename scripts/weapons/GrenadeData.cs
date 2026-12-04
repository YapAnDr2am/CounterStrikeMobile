using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Weapons;

// Данные гранаты. Сама механика броска и эффектов появится в отдельном промте.
public class GrenadeData
{
	public const string Frag = "frag";
	public const string Flash = "flash";
	public const string Smoke = "smoke";
	public const string Fire = "fire";
	public const string Decoy = "decoy";

	public string Id = "";
	public string Name = "";
	public string Type = "";
	public TeamSide Side = TeamSide.Any;
	public int Price;
	// -1 — цена не переопределена.
	public int PriceT = -1;
	public int PriceCT = -1;
	public int KillReward;
	public int MaxCarry = 1;

	// Задержка до срабатывания, с (0 — сразу при ударе).
	public float Fuse = 1.6f;
	public float ThrowSpeed = 18f;
	public float Bounce = 0.45f;

	// Осколочная: урон в центре, радиус, показатель спада.
	public float Damage;
	public float Radius;
	public float FalloffPower = 1f;
	public float ArmorRatio = 1f;

	// Светошумовая: радиус действия и длительность ослепления, с.
	public float EffectRadius;
	public float BlindMax;
	public float BlindMin;

	// Дым, огонь, обманка: длительность, с.
	public float Duration;
	public float DamagePerSecond;
	public bool ExtinguishedBySmoke;

	// Обманка: радиус слышимости и имитация оружия владельца.
	public float SoundRadius;
	public bool MimicOwnerWeapon;

	public int PriceFor(TeamSide team)
	{
		if (team == TeamSide.CT && PriceCT >= 0)
		{
			return PriceCT;
		}

		if (team == TeamSide.T && PriceT >= 0)
		{
			return PriceT;
		}

		return Price;
	}

	// Урон осколочной на расстоянии distance: Damage * (1 - d / Radius) ^ FalloffPower.
	public float DamageAt(float distance)
	{
		if (Radius <= 0f || distance >= Radius)
		{
			return 0f;
		}

		return Damage * Mathf.Pow(1f - Mathf.Max(0f, distance) / Radius, FalloffPower);
	}

	public static GrenadeData FromDictionary(Godot.Collections.Dictionary d)
	{
		return new GrenadeData
		{
			Id = DataReader.S(d, "id", ""),
			Name = DataReader.S(d, "name", ""),
			Type = DataReader.S(d, "type", ""),
			Side = TeamSideUtil.Parse(DataReader.S(d, "side", "any")),
			Price = DataReader.I(d, "price", 0),
			PriceT = DataReader.I(d, "priceT", -1),
			PriceCT = DataReader.I(d, "priceCT", -1),
			KillReward = DataReader.I(d, "killReward", 0),
			MaxCarry = DataReader.I(d, "maxCarry", 1),
			Fuse = DataReader.F(d, "fuse", 1.6f),
			ThrowSpeed = DataReader.F(d, "throwSpeed", 18f),
			Bounce = DataReader.F(d, "bounce", 0.45f),
			Damage = DataReader.F(d, "damage", 0f),
			Radius = DataReader.F(d, "radius", 0f),
			FalloffPower = DataReader.F(d, "falloffPower", 1f),
			ArmorRatio = DataReader.F(d, "armorRatio", 1f),
			EffectRadius = DataReader.F(d, "effectRadius", 0f),
			BlindMax = DataReader.F(d, "blindMax", 0f),
			BlindMin = DataReader.F(d, "blindMin", 0f),
			Duration = DataReader.F(d, "duration", 0f),
			DamagePerSecond = DataReader.F(d, "damagePerSecond", 0f),
			ExtinguishedBySmoke = DataReader.B(d, "extinguishedBySmoke", false),
			SoundRadius = DataReader.F(d, "soundRadius", 0f),
			MimicOwnerWeapon = DataReader.B(d, "mimicOwnerWeapon", false)
		};
	}
}
