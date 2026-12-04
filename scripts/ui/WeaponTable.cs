using Godot;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.UI;

// Отладочная таблица всех данных из weapons.json. Помогает балансировать цифры прямо на телефоне.
public partial class WeaponTable : Control
{
	private const int FontSize = 18;

	private static readonly string[] Headers =
	{
		"Название", "Сторона", "Цена", "Урон", "RPM", "Маг/запас",
		"Скорость", "Пробитие", "Награда", "В тело", "В голову"
	};

	public override void _Ready()
	{
		WeaponDb.EnsureLoaded();

		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var bg = new ColorRect { Color = new Color(0.08f, 0.09f, 0.11f) };
		AddChild(bg);
		bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var scroll = new ScrollContainer();
		AddChild(scroll);
		scroll.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		margin.AddThemeConstantOverride("margin_left", 24);
		margin.AddThemeConstantOverride("margin_right", 24);
		margin.AddThemeConstantOverride("margin_top", 16);
		margin.AddThemeConstantOverride("margin_bottom", 40);
		scroll.AddChild(margin);

		var root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 10);
		margin.AddChild(root);

		root.AddChild(MakeLabel(
			$"Оружие: {WeaponDb.All.Count}   Гранаты: {WeaponDb.Grenades.Count}   Снаряжение: {WeaponDb.Gear.Count}",
			new Color(1f, 0.85f, 0.4f)));

		foreach (string problem in WeaponDb.Problems)
		{
			root.AddChild(MakeLabel("ПРОБЛЕМА: " + problem, new Color(1f, 0.35f, 0.3f)));
		}

		root.AddChild(MakeLabel("Выстрелов до убийства (100 HP, без брони, вплотную, все дробины).", new Color(0.7f, 0.7f, 0.7f)));

		var grid = new GridContainer { Columns = Headers.Length };
		grid.AddThemeConstantOverride("h_separation", 22);
		grid.AddThemeConstantOverride("v_separation", 4);
		root.AddChild(grid);

		foreach (string header in Headers)
		{
			grid.AddChild(MakeLabel(header, new Color(0.6f, 0.8f, 1f)));
		}

		foreach (WeaponClassInfo cls in WeaponDb.Classes)
		{
			var list = WeaponDb.InCategory(cls.Id);
			if (list.Count == 0)
			{
				continue;
			}

			AddSection(grid, $"{cls.Name} ({list.Count})");
			foreach (WeaponData w in list)
			{
				AddWeaponRow(grid, w);
			}
		}

		root.AddChild(MakeLabel("Гранаты", new Color(1f, 0.85f, 0.4f)));
		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			string price = g.PriceCT >= 0 || g.PriceT >= 0
				? $"${g.PriceT >= 0 ? g.PriceT : g.Price} (T) / ${g.PriceCT >= 0 ? g.PriceCT : g.Price} (CT)"
				: $"${g.Price}";
			root.AddChild(MakeLabel(
				$"{g.Name} [{g.Type}]  {price}  лимит {g.MaxCarry}  взрыв {g.Fuse:0.0} с  награда {g.KillReward}"));
		}

		root.AddChild(MakeLabel("Снаряжение", new Color(1f, 0.85f, 0.4f)));
		foreach (var g in WeaponDb.Gear)
		{
			root.AddChild(MakeLabel(
				$"{g.Name} [{g.Kind}]  ${g.Price}  сторона {TeamSideUtil.Label(g.Side)}" +
				(g.ComboPrice > 0 ? $"  комплект ${g.ComboPrice}" : "")));
		}
	}

	private static void AddSection(GridContainer grid, string title)
	{
		grid.AddChild(MakeLabel(title, new Color(1f, 0.85f, 0.4f)));
		for (int i = 1; i < Headers.Length; i++)
		{
			grid.AddChild(MakeLabel(""));
		}
	}

	private static void AddWeaponRow(GridContainer grid, WeaponData w)
	{
		float perShot = w.Damage * w.Pellets;
		int bodyShots = Mathf.CeilToInt(100f / Mathf.Max(1f, perShot));
		int headShots = Mathf.CeilToInt(100f / Mathf.Max(1f, perShot * HitZones4()));

		string damage = w.Pellets > 1 ? $"{w.Damage:0}x{w.Pellets}" : $"{w.Damage:0}";
		string ammo = w.MagSize > 0 ? $"{w.MagSize}/{w.Reserve}" : "-";
		string name = w.Suppressed ? w.Name + " (глуш.)" : w.Name;

		grid.AddChild(MakeLabel(name));
		grid.AddChild(MakeLabel(TeamSideUtil.Label(w.Side)));
		grid.AddChild(MakeLabel($"${w.Price}"));
		grid.AddChild(MakeLabel(damage));
		grid.AddChild(MakeLabel($"{w.Rpm:0}"));
		grid.AddChild(MakeLabel(ammo));
		grid.AddChild(MakeLabel($"{w.MoveSpeed:0.00}"));
		grid.AddChild(MakeLabel($"{w.PenetrationDepth:0.0} м"));
		grid.AddChild(MakeLabel($"${w.KillReward}"));
		grid.AddChild(MakeLabel($"{bodyShots}"));
		grid.AddChild(MakeLabel($"{headShots}"));
	}

	private static float HitZones4()
	{
		return Player.HitZones.HeadMultiplier;
	}

	private static Label MakeLabel(string text, Color? color = null)
	{
		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", FontSize);
		if (color.HasValue)
		{
			label.AddThemeColorOverride("font_color", color.Value);
		}

		return label;
	}
}
