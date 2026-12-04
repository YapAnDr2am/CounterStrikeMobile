using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Economy;

// Снаряжение: броня, шлем, набор сапёра, а также ссылки на оружие (электрошокер, нож).
public class GearData
{
	public const string KindArmor = "armor";
	public const string KindHelmet = "helmet";
	public const string KindDefuseKit = "defuse_kit";
	public const string KindWeapon = "weapon";

	public string Id = "";
	public string Name = "";
	public string Kind = "";
	public TeamSide Side = TeamSide.Any;
	public int Price;
	public int MaxCarry = 1;

	// Броня: сколько единиц даёт.
	public int Armor;
	// Шлем: цена комплекта «броня + шлем», если брони нет, и сколько брони он даёт.
	public int ComboPrice;
	public int ComboArmor;
	// Набор сапёра: время обезвреживания с набором, с.
	public float DefuseTime;
	// Для kind = weapon: id из массива weapons.
	public string WeaponId = "";

	public static GearData FromDictionary(Godot.Collections.Dictionary d)
	{
		return new GearData
		{
			Id = DataReader.S(d, "id", ""),
			Name = DataReader.S(d, "name", ""),
			Kind = DataReader.S(d, "kind", ""),
			Side = TeamSideUtil.Parse(DataReader.S(d, "side", "any")),
			Price = DataReader.I(d, "price", 0),
			MaxCarry = DataReader.I(d, "maxCarry", 1),
			Armor = DataReader.I(d, "armor", 0),
			ComboPrice = DataReader.I(d, "comboPrice", 0),
			ComboArmor = DataReader.I(d, "comboArmor", 0),
			DefuseTime = DataReader.F(d, "defuseTime", 0f),
			WeaponId = DataReader.S(d, "weaponId", "")
		};
	}
}
