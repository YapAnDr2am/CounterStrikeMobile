using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Economy;

public enum BuyResult
{
	Ok,
	NotEnoughMoney,
	WrongSide,
	AlreadyOwned,
	LimitReached,
	NotFound,
	WrongTime,
	NotAvailable
}

// Логика покупки без интерфейса: меню закупки и боты вызывают TryBuy. Проверку времени закупки делает MatchManager.
public static class BuyService
{
	public static BuyResult TryBuy(PlayerSlot slot, TeamSide side, string itemId, out string itemName)
	{
		itemName = "";

		WeaponData weapon = FindWeapon(itemId);
		if (weapon != null)
		{
			itemName = weapon.Name;
			return BuyWeapon(slot, side, weapon);
		}

		GrenadeData grenade = FindGrenade(itemId);
		if (grenade != null)
		{
			itemName = grenade.Name;
			return BuyGrenade(slot, side, grenade);
		}

		GearData gear = FindGear(itemId);
		if (gear != null)
		{
			itemName = gear.Name;
			return BuyGear(slot, side, gear);
		}

		return BuyResult.NotFound;
	}

	public static string Describe(BuyResult result)
	{
		return result switch
		{
			BuyResult.Ok => "куплено",
			BuyResult.NotEnoughMoney => "не хватает денег",
			BuyResult.WrongSide => "недоступно для вашей стороны",
			BuyResult.AlreadyOwned => "уже есть",
			BuyResult.LimitReached => "достигнут лимит",
			BuyResult.NotFound => "предмет не найден",
			BuyResult.WrongTime => "закупка закрыта",
			_ => "пока недоступно"
		};
	}

	private static BuyResult BuyWeapon(PlayerSlot slot, TeamSide side, WeaponData w)
	{
		if (w == null || w.Price <= 0 || w.BuyGroup == "" || w.Slot == 2 || w.Slot == 3)
		{
			return BuyResult.NotAvailable;
		}

		if (!TeamSideUtil.Allows(w.Side, side))
		{
			return BuyResult.WrongSide;
		}

		Loadout l = slot.Loadout;
		string current = w.Slot == 0 ? l.Primary : l.Secondary;
		if (current == w.Id)
		{
			return BuyResult.AlreadyOwned;
		}

		if (slot.Money < w.Price)
		{
			return BuyResult.NotEnoughMoney;
		}

		slot.Money -= w.Price;
		if (w.Slot == 0)
		{
			l.Primary = w.Id;
		}
		else
		{
			l.Secondary = w.Id;
		}

		return BuyResult.Ok;
	}

	private static BuyResult BuyGrenade(PlayerSlot slot, TeamSide side, GrenadeData g)
	{
		if (!TeamSideUtil.Allows(g.Side, side))
		{
			return BuyResult.WrongSide;
		}

		Loadout l = slot.Loadout;
		if (l.CountGrenade(g.Id) >= g.MaxCarry || l.Grenades.Count >= WeaponDb.MaxGrenadesTotal)
		{
			return BuyResult.LimitReached;
		}

		int price = g.PriceFor(side);
		if (slot.Money < price)
		{
			return BuyResult.NotEnoughMoney;
		}

		slot.Money -= price;
		l.Grenades.Add(g.Id);
		return BuyResult.Ok;
	}

	private static BuyResult BuyGear(PlayerSlot slot, TeamSide side, GearData gear)
	{
		if (!TeamSideUtil.Allows(gear.Side, side))
		{
			return BuyResult.WrongSide;
		}

		Loadout l = slot.Loadout;

		switch (gear.Kind)
		{
			case GearData.KindArmor:
			{
				int full = gear.Armor > 0 ? gear.Armor : 100;
				if (l.Armor >= full)
				{
					return BuyResult.AlreadyOwned;
				}

				if (slot.Money < gear.Price)
				{
					return BuyResult.NotEnoughMoney;
				}

				slot.Money -= gear.Price;
				l.Armor = full;
				return BuyResult.Ok;
			}

			case GearData.KindHelmet:
			{
				if (l.Helmet)
				{
					return BuyResult.AlreadyOwned;
				}

				// Без брони шлем покупается комплектом.
				bool combo = l.Armor <= 0 && gear.ComboPrice > 0;
				int price = combo ? gear.ComboPrice : gear.Price;
				if (slot.Money < price)
				{
					return BuyResult.NotEnoughMoney;
				}

				slot.Money -= price;
				l.Helmet = true;
				if (combo)
				{
					l.Armor = gear.ComboArmor > 0 ? gear.ComboArmor : 100;
				}

				return BuyResult.Ok;
			}

			case GearData.KindDefuseKit:
			{
				if (l.DefuseKit)
				{
					return BuyResult.AlreadyOwned;
				}

				if (slot.Money < gear.Price)
				{
					return BuyResult.NotEnoughMoney;
				}

				slot.Money -= gear.Price;
				l.DefuseKit = true;
				return BuyResult.Ok;
			}

			case GearData.KindWeapon:
				return BuyWeapon(slot, side, FindWeapon(gear.WeaponId));

			default:
				return BuyResult.NotFound;
		}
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

	private static GrenadeData FindGrenade(string id)
	{
		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			if (g.Id == id)
			{
				return g;
			}
		}

		return null;
	}

	private static GearData FindGear(string id)
	{
		foreach (GearData g in WeaponDb.Gear)
		{
			if (g.Id == id)
			{
				return g;
			}
		}

		return null;
	}
}
