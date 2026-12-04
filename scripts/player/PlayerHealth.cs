using Godot;

namespace Tactical5v5.Player;

// Здоровье, броня и шлем. Урон считается по формуле брони CS.
public partial class PlayerHealth : Node
{
	public const int MaxHealth = 100;
	public const int MaxArmor = 100;

	public int Health { get; private set; } = MaxHealth;
	public int Armor { get; private set; }
	public bool HasHelmet { get; private set; }
	public bool Alive => Health > 0;
	public HitboxRig Rig { get; set; }

	public event System.Action Changed;
	public event System.Action<HitReport> Damaged;
	public event System.Action<Node> Died;

	public void Reset(int armor = 0, bool helmet = false)
	{
		Health = MaxHealth;
		Armor = Mathf.Clamp(armor, 0, MaxArmor);
		HasHelmet = helmet;
		Changed?.Invoke();
	}

	// Принять состояние другого участника (замена игрока ботом). Здоровье 0 — мёртв.
	public void Restore(int health, int armor, bool helmet)
	{
		Health = Mathf.Clamp(health, 0, MaxHealth);
		Armor = Mathf.Clamp(armor, 0, MaxArmor);
		HasHelmet = helmet;
		Changed?.Invoke();
	}

	public void SetArmor(int armor, bool helmet)
	{
		Armor = Mathf.Clamp(armor, 0, MaxArmor);
		HasHelmet = helmet;
		Changed?.Invoke();
	}

	// damage — урон после дальности и множителя зоны, до брони.
	public HitReport ApplyHit(float damage, HitZone zone, float armorRatio, Node attacker, string weaponId)
	{
		var report = new HitReport
		{
			Zone = zone,
			Victim = this,
			Attacker = attacker,
			WeaponId = weaponId
		};

		if (!Alive || damage <= 0f)
		{
			return report;
		}

		float dmg = damage;
		int armorLost = 0;

		bool protectedZone = Armor > 0 && (
			zone == HitZone.Body
			|| (zone == HitZone.Head && HasHelmet)
			|| (zone == HitZone.Legs && HitZones.LegsProtectedByArmor));

		if (protectedZone)
		{
			float newDamage = dmg * armorRatio * 0.5f;
			float armorDamage = (dmg - newDamage) * 0.5f;
			if (armorDamage > Armor)
			{
				armorDamage = Armor;
				newDamage = dmg - armorDamage * 2f;
			}

			armorLost = Mathf.RoundToInt(armorDamage);
			Armor = Mathf.Max(0, Armor - armorLost);
			dmg = newDamage;
		}

		int dealt = Mathf.Max(1, Mathf.RoundToInt(dmg));
		dealt = Mathf.Min(dealt, Health);
		Health -= dealt;

		report.Damage = dealt;
		report.ArmorLost = armorLost;
		report.Killed = Health <= 0;

		Changed?.Invoke();
		Damaged?.Invoke(report);

		if (report.Killed)
		{
			Died?.Invoke(attacker);
		}

		return report;
	}
}
