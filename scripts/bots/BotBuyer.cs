using System.Collections.Generic;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Bots;

public enum BuyMode
{
	Save,
	Half,
	Full,
	Force
}

// Решение бота о закупке по экономике команды. Саму покупку делает MatchManager.TryBuy.
public static class BotBuyer
{
	// Примерная стоимость винтовка + броня + шлем.
	private const int FullBuyMoney = 3500;

	public static BuyMode Decide(MatchManager m, PlayerSlot slot)
	{
		int money = slot.Money;
		bool hasPrimary = !string.IsNullOrEmpty(slot.Loadout.Primary);

		if (hasPrimary)
		{
			return money >= 650 ? BuyMode.Full : BuyMode.Save;
		}

		if (money >= FullBuyMoney)
		{
			return BuyMode.Full;
		}

		bool pistolRound = m.RoundNumber == 1
			|| (!m.InOvertime && m.RoundNumber == EconomyConfig.HalfRounds + 1);
		if (pistolRound)
		{
			return BuyMode.Half;
		}

		bool lastRoundOfHalf = !m.InOvertime
			&& (m.RoundNumber == EconomyConfig.HalfRounds || m.RoundNumber == EconomyConfig.HalfRounds * 2);
		int streak = m.Economy.LossStreak(slot.Team);
		if (lastRoundOfHalf || streak >= EconomyConfig.LossBonus.Length - 1)
		{
			return BuyMode.Force;
		}

		if (TeamAverage(m, slot.Team) >= 2600 && money >= 1800)
		{
			return BuyMode.Half;
		}

		return BuyMode.Save;
	}

	// Принимает решение и покупает. Возвращает выбранный режим.
	public static BuyMode Execute(MatchManager m, PlayerSlot slot, out List<string> bought)
	{
		bought = new List<string>();
		BuyMode mode = Decide(m, slot);
		if (mode == BuyMode.Save)
		{
			return mode;
		}

		BuyPlan plan = QuickBuy.PlanFull(slot, m.SideOf(slot.Team));
		foreach (string id in plan.Items)
		{
			if (mode == BuyMode.Half && IsGrenade(id))
			{
				continue;
			}

			if (m.TryBuy(slot, id, out string name) == BuyResult.Ok)
			{
				bought.Add(name);
			}
		}

		return mode;
	}

	private static int TeamAverage(MatchManager m, TeamId team)
	{
		int sum = 0;
		int count = 0;
		foreach (PlayerSlot p in m.Players)
		{
			if (p.Team == team)
			{
				sum += p.Money;
				count++;
			}
		}

		return count == 0 ? 0 : sum / count;
	}

	private static bool IsGrenade(string id)
	{
		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			if (g.Id == id)
			{
				return true;
			}
		}

		return false;
	}
}
