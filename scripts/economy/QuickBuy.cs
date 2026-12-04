using System.Collections.Generic;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Economy;

public sealed class BuyPlan
{
	public readonly List<string> Items = new List<string>();
	public int Cost;
}

// Планировщик закупки. Работает на копии игрока и ничего не покупает сам:
// меню выполняет план через MatchManager.TryBuy. Боты смогут использовать те же методы.
public static class QuickBuy
{
	public static Loadout Clone(Loadout src)
	{
		var copy = new Loadout
		{
			Primary = src.Primary,
			Secondary = src.Secondary,
			HasTaser = src.HasTaser,
			Armor = src.Armor,
			Helmet = src.Helmet,
			DefuseKit = src.DefuseKit
		};
		copy.Grenades.AddRange(src.Grenades);
		return copy;
	}

	// Полная закупка на имеющиеся деньги.
	public static BuyPlan PlanFull(PlayerSlot real, TeamSide side)
	{
		var plan = new BuyPlan();
		PlayerSlot s = Scratch(real);
		Loadout l = s.Loadout;
		BuyMenuConfig.QuickLists lists = BuyMenuConfig.For(side);

		if (string.IsNullOrEmpty(l.Primary))
		{
			int core = ProtectionCost(l);
			int kit = KitCost(l, side);

			// Сначала пробуем оставить деньги на броню, шлем и набор, затем только на броню, затем без резерва.
			int[] reserves = { core + kit, core, 0 };
			foreach (int reserve in reserves)
			{
				if (BuyFirst(s, side, lists.Primary, reserve, plan))
				{
					break;
				}
			}
		}

		TryGear(s, side, GearData.KindArmor, plan);
		TryGear(s, side, GearData.KindHelmet, plan);
		if (side == TeamSide.CT)
		{
			TryGear(s, side, GearData.KindDefuseKit, plan);
		}

		// Основное не купили: улучшаем пистолет.
		if (string.IsNullOrEmpty(l.Primary))
		{
			BuyFirst(s, side, lists.Pistol, 0, plan);
		}

		foreach (string id in lists.Grenades)
		{
			while (Try(s, side, id, plan))
			{
			}
		}

		plan.Cost = real.Money - s.Money;
		return plan;
	}

	// Докупить то, что было на старте прошлого раунда (target).
	public static BuyPlan PlanRebuy(PlayerSlot real, TeamSide side, Loadout target)
	{
		var plan = new BuyPlan();
		if (target == null)
		{
			return plan;
		}

		PlayerSlot s = Scratch(real);
		Loadout l = s.Loadout;

		if (!string.IsNullOrEmpty(target.Primary) && string.IsNullOrEmpty(l.Primary))
		{
			Try(s, side, target.Primary, plan);
		}

		string defaultPistol = EconomyConfig.DefaultPistol(side);
		if (!string.IsNullOrEmpty(target.Secondary)
			&& target.Secondary != defaultPistol
			&& l.Secondary == defaultPistol)
		{
			Try(s, side, target.Secondary, plan);
		}

		if (target.Armor > l.Armor)
		{
			TryGear(s, side, GearData.KindArmor, plan);
		}

		if (target.Helmet && !l.Helmet)
		{
			TryGear(s, side, GearData.KindHelmet, plan);
		}

		if (target.DefuseKit && !l.DefuseKit)
		{
			TryGear(s, side, GearData.KindDefuseKit, plan);
		}

		var done = new HashSet<string>();
		foreach (string id in target.Grenades)
		{
			if (!done.Add(id))
			{
				continue;
			}

			int want = target.CountGrenade(id);
			while (l.CountGrenade(id) < want)
			{
				if (!Try(s, side, id, plan))
				{
					break;
				}
			}
		}

		plan.Cost = real.Money - s.Money;
		return plan;
	}

	// ---------- Вспомогательное ----------

	private static PlayerSlot Scratch(PlayerSlot real)
	{
		return new PlayerSlot { Money = real.Money, Loadout = Clone(real.Loadout) };
	}

	private static bool Try(PlayerSlot s, TeamSide side, string id, BuyPlan plan)
	{
		BuyResult result = BuyService.TryBuy(s, side, id, out string _);
		if (result != BuyResult.Ok)
		{
			return false;
		}

		plan.Items.Add(id);
		return true;
	}

	private static bool BuyFirst(PlayerSlot s, TeamSide side, List<string> ids, int reserve, BuyPlan plan)
	{
		foreach (string id in ids)
		{
			WeaponData w = FindWeapon(id);
			if (w == null || w.Price > s.Money - reserve)
			{
				continue;
			}

			if (Try(s, side, id, plan))
			{
				return true;
			}
		}

		return false;
	}

	private static void TryGear(PlayerSlot s, TeamSide side, string kind, BuyPlan plan)
	{
		GearData g = FindGear(kind);
		if (g != null)
		{
			Try(s, side, g.Id, plan);
		}
	}

	private static int ProtectionCost(Loadout l)
	{
		int cost = 0;
		GearData vest = FindGear(GearData.KindArmor);
		GearData helmet = FindGear(GearData.KindHelmet);

		if (vest != null && l.Armor < (vest.Armor > 0 ? vest.Armor : 100))
		{
			cost += vest.Price;
		}

		if (helmet != null && !l.Helmet)
		{
			cost += helmet.Price;
		}

		return cost;
	}

	private static int KitCost(Loadout l, TeamSide side)
	{
		GearData kit = FindGear(GearData.KindDefuseKit);
		return side == TeamSide.CT && !l.DefuseKit && kit != null ? kit.Price : 0;
	}

	private static WeaponData FindWeapon(string id)
	{
		foreach (WeaponData w in WeaponDb.All)
		{
			if (w.Id == id)
			{
				return w;
			}
		}

		return null;
	}

	private static GearData FindGear(string kind)
	{
		foreach (GearData g in WeaponDb.Gear)
		{
			if (g.Kind == kind)
			{
				return g;
			}
		}

		return null;
	}
}
