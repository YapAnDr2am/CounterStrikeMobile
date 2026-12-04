using Godot;

namespace Tactical5v5.Player;

public enum HitZone
{
	Head = 0,
	Body = 1,
	Legs = 2
}

public static class HitZones
{
	public const float HeadMultiplier = 4f;
	public const float BodyMultiplier = 1f;
	public const float LegsMultiplier = 0.75f;

	// В CS броня не защищает ноги. Поставьте true, чтобы защищала.
	public const bool LegsProtectedByArmor = false;

	public static float Multiplier(HitZone zone)
	{
		return zone switch
		{
			HitZone.Head => HeadMultiplier,
			HitZone.Legs => LegsMultiplier,
			_ => BodyMultiplier
		};
	}
}

// Результат одного попадания по игроку или боту.
public struct HitReport
{
	public HitZone Zone;
	// Реально снятое здоровье.
	public int Damage;
	public int ArmorLost;
	public bool Killed;
	public Vector3 Point;
	public PlayerHealth Victim;
	public Node Attacker;
	public string WeaponId;
}
