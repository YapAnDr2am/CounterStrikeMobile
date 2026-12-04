using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Economy;

// Передача оружия союзнику в фазе закупки. Позже заменится физическим дропом.
public static class WeaponTransfer
{
	public static bool Check(MatchManager match, PlayerSlot from, PlayerSlot to, bool primary, out string reason)
	{
		reason = "";

		if (!BuyWindow.IsOpen(match))
		{
			reason = "закупка закрыта";
			return false;
		}

		if (from == null || to == null || from == to)
		{
			reason = "нет получателя";
			return false;
		}

		if (from.Team != to.Team)
		{
			reason = "это не союзник";
			return false;
		}

		if (!from.Alive || !to.Alive)
		{
			reason = "игрок мёртв";
			return false;
		}

		if (primary)
		{
			if (string.IsNullOrEmpty(from.Loadout.Primary))
			{
				reason = "у вас нет основного оружия";
				return false;
			}

			if (!string.IsNullOrEmpty(to.Loadout.Primary))
			{
				reason = "у союзника уже есть основное";
				return false;
			}

			return true;
		}

		string fromDefault = EconomyConfig.DefaultPistol(match.SideOf(from.Team));
		string toDefault = EconomyConfig.DefaultPistol(match.SideOf(to.Team));

		if (string.IsNullOrEmpty(from.Loadout.Secondary) || from.Loadout.Secondary == fromDefault)
		{
			reason = "у вас стартовый пистолет";
			return false;
		}

		if (to.Loadout.Secondary != toDefault)
		{
			reason = "у союзника уже есть пистолет";
			return false;
		}

		return true;
	}

	public static bool TryGive(MatchManager match, PlayerSlot from, PlayerSlot to, bool primary, out string message)
	{
		if (!Check(match, from, to, primary, out string reason))
		{
			message = reason;
			return false;
		}

		string id;
		if (primary)
		{
			id = from.Loadout.Primary;
			from.Loadout.Primary = null;
			to.Loadout.Primary = id;
		}
		else
		{
			id = from.Loadout.Secondary;
			from.Loadout.Secondary = EconomyConfig.DefaultPistol(match.SideOf(from.Team));
			to.Loadout.Secondary = id;
		}

		from.Actor.ApplyLoadout(from.Loadout);
		to.Actor.ApplyLoadout(to.Loadout);

		string name = id;
		foreach (WeaponData w in WeaponDb.All)
		{
			if (w.Id == id)
			{
				name = w.Name;
				break;
			}
		}

		message = $"Отдано: {name} → {to.Name}";
		return true;
	}
}
