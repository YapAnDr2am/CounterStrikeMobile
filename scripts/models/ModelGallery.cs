using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Models;

// Галерея моделей для проверки на телефоне: листание, вид от первого лица или мировая, смена команды,
// счётчик треугольников. Запускается как главная сцена (scenes/model_gallery.tscn).
public partial class ModelGallery : Node3D
{
	private readonly List<(string name, float half, System.Func<bool, TeamSide, Node3D> make)> _items =
		new List<(string name, float half, System.Func<bool, TeamSide, Node3D> make)>();

	private Node3D _holder;
	private Node3D _current;
	private Label _label;
	private int _index;
	private bool _view = true;
	private TeamSide _side = TeamSide.T;

	public override void _Ready()
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = new Color(0.16f, 0.17f, 0.2f),
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = Colors.White,
			AmbientLightEnergy = 0.6f
		};
		AddChild(new WorldEnvironment { Environment = env });
		AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-40f, 30f, 0f) });
		AddChild(new Camera3D { Position = new Vector3(0f, 0.1f, 1.3f), Fov = 50f, Current = true });

		_holder = new Node3D { RotationDegrees = new Vector3(0f, -70f, 0f) };
		AddChild(_holder);

		foreach (WeaponData w in WeaponDb.All)
		{
			WeaponData weapon = w;
			_items.Add(($"{weapon.Name} [{weapon.Id}]", weapon.ViewSize.Z * 0.5f,
				(view, side) => WeaponModels.Build(weapon, view, side)));
		}

		foreach (GrenadeData g in WeaponDb.Grenades)
		{
			GrenadeData grenade = g;
			_items.Add((grenade.Name, 0f, (view, side) => EquipmentModels.Grenade(grenade)));
		}

		foreach (GearData g in WeaponDb.Gear)
		{
			GearData gear = g;
			if (gear.Kind != GearData.KindWeapon)
			{
				_items.Add((gear.Name, 0f, (view, side) => EquipmentModels.Gear(gear)));
			}
		}

		_items.Add(("Бомба", 0f, (view, side) => new BombModel()));
		_items.Add(("Чемоданчик", 0f, (view, side) => EquipmentModels.Briefcase()));

		for (int i = 0; i < 5; i++)
		{
			int variant = i;
			_items.Add(($"Персонаж: {CharacterModels.VariantNames[variant]}", 0f, (view, side) =>
			{
				var preview = new CharacterPreview();
				preview.Setup(side, variant, WeaponDb.Get("rifle_r4"));
				return preview;
			}));
		}

		BuildUi();
		ShowCurrent();
	}

	public override void _Process(double delta)
	{
		_holder.RotateY((float)delta * 0.7f);
	}

	private void BuildUi()
	{
		var layer = new CanvasLayer();
		AddChild(layer);

		_label = new Label { Position = new Vector2(24f, 16f) };
		_label.AddThemeFontSizeOverride("font_size", 28);
		layer.AddChild(_label);

		var row = new HBoxContainer
		{
			AnchorLeft = 0f,
			AnchorRight = 1f,
			AnchorTop = 1f,
			AnchorBottom = 1f,
			OffsetLeft = 24f,
			OffsetRight = -24f,
			OffsetTop = -100f,
			OffsetBottom = -24f
		};
		row.AddThemeConstantOverride("separation", 16);
		layer.AddChild(row);

		AddButton(row, "<", () => Step(-1));
		AddButton(row, ">", () => Step(1));
		AddButton(row, "Вид / мир", () =>
		{
			_view = !_view;
			ShowCurrent();
		});
		AddButton(row, "Команда", () =>
		{
			_side = _side == TeamSide.T ? TeamSide.CT : TeamSide.T;
			ShowCurrent();
		});
	}

	private static void AddButton(Control parent, string text, System.Action onPressed)
	{
		var b = new Button
		{
			Text = text,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			FocusMode = Control.FocusModeEnum.None
		};
		b.AddThemeFontSizeOverride("font_size", 28);
		b.Pressed += onPressed;
		parent.AddChild(b);
	}

	private void Step(int dir)
	{
		_index = (_index + dir + _items.Count) % _items.Count;
		ShowCurrent();
	}

	private void ShowCurrent()
	{
		_current?.QueueFree();
		var item = _items[_index];
		_current = item.make(_view, _side);
		_current.Position = new Vector3(0f, 0f, item.half);
		_holder.AddChild(_current);

		int tris = ModelFactory.CountTriangles(_current);
		_label.Text = $"{_index + 1}/{_items.Count}  {item.name}\n" +
			$"Треугольников: {tris}   {(_view ? "от первого лица" : "мировая")}   {MatchText.Side(_side)}";
	}
}
