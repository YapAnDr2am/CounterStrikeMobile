using System.Collections.Generic;
using Tactical5v5.Core;

namespace Tactical5v5.Economy;

// Что игрок несёт с собой. Хранится между раундами, поэтому выжившие сохраняют снаряжение.
public sealed class Loadout
{
	public string Primary;
	public string Secondary;
	public bool HasTaser;
	public int Armor;
	public bool Helmet;
	public bool DefuseKit;
	public readonly List<string> Grenades = new List<string>();

	public void ResetToDefault(TeamSide side)
	{
		Primary = null;
		Secondary = EconomyConfig.DefaultPistol(side);
		HasTaser = false;
		Armor = 0;
		Helmet = false;
		DefuseKit = false;
		Grenades.Clear();
	}

	// Оружие для WeaponController.ResetLoadout. Электрошокер пока не выдаётся (нет слота).
	public string[] WeaponIds()
	{
		var list = new List<string>();
		if (!string.IsNullOrEmpty(EconomyConfig.KnifeId))
		{
			list.Add(EconomyConfig.KnifeId);
		}

		if (!string.IsNullOrEmpty(Secondary))
		{
			list.Add(Secondary);
		}

		if (!string.IsNullOrEmpty(Primary))
		{
			list.Add(Primary);
		}

		return list.ToArray();
	}

	public int CountGrenade(string id)
	{
		int count = 0;
		foreach (string g in Grenades)
		{
			if (g == id)
			{
				count++;
			}
		}

		return count;
	}
}
