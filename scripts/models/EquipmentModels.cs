using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Models;

// Гранаты, броня, шлем, набор сапёра, бомба, чемоданчик. Размеры в метрах, начало координат у основания.
public static class EquipmentModels
{
	private static readonly Color Steel = new Color(0.72f, 0.74f, 0.78f);
	private static readonly Color Dark = new Color(0.14f, 0.15f, 0.17f);

	public static Node3D Grenade(GrenadeData g)
	{
		Node3D glb = ModelFactory.TryLoadGlb(g.Id);
		if (glb != null)
		{
			return glb;
		}

		var r = new Node3D { Name = g.Id };
		switch (g.Type)
		{
			case GrenadeData.Frag:
			{
				Color green = new Color(0.30f, 0.38f, 0.20f);
				ModelFactory.Ball(r, new Vector3(0f, 0.05f, 0f), new Vector3(0.085f, 0.1f, 0.085f), green);
				ModelFactory.Cyl(r, new Vector3(0f, 0.105f, 0f), 0.014f, 0.03f, Steel);
				ModelFactory.Box(r, new Vector3(0.022f, 0.12f, 0f), new Vector3(0.05f, 0.01f, 0.016f), Steel);
				ModelFactory.Cyl(r, new Vector3(-0.018f, 0.122f, 0f), 0.013f, 0.004f, new Color(0.9f, 0.8f, 0.2f), Ax.Z);
				ModelFactory.Cyl(r, new Vector3(0f, 0.05f, 0f), 0.044f, 0.012f, green.Darkened(0.4f), Ax.Y);
				break;
			}

			case GrenadeData.Flash:
			{
				ModelFactory.Cyl(r, new Vector3(0f, 0.05f, 0f), 0.028f, 0.1f, new Color(0.76f, 0.78f, 0.82f), Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.035f, 0f), 0.0295f, 0.025f, new Color(0.95f, 0.8f, 0.15f), Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.105f, 0f), 0.026f, 0.015f, Dark, Ax.Y);
				ModelFactory.Box(r, new Vector3(0.02f, 0.118f, 0f), new Vector3(0.045f, 0.008f, 0.014f), Steel);
				break;
			}

			case GrenadeData.Smoke:
			{
				ModelFactory.Cyl(r, new Vector3(0f, 0.065f, 0f), 0.03f, 0.13f, new Color(0.58f, 0.64f, 0.70f), Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.07f, 0f), 0.0315f, 0.02f, new Color(0.92f, 0.94f, 0.96f), Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.135f, 0f), 0.026f, 0.016f, Dark, Ax.Y);
				ModelFactory.Box(r, new Vector3(0.02f, 0.148f, 0f), new Vector3(0.045f, 0.008f, 0.014f), Steel);
				ModelFactory.Box(r, new Vector3(0f, 0.03f, 0.031f), new Vector3(0.012f, 0.02f, 0.006f), Dark);
				break;
			}

			case GrenadeData.Fire:
			{
				Color red = new Color(0.78f, 0.28f, 0.12f);
				ModelFactory.Cyl(r, new Vector3(0f, 0.045f, 0f), 0.032f, 0.09f, red, Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.115f, 0f), 0.012f, 0.05f, red.Darkened(0.2f), Ax.Y);
				ModelFactory.Cyl(r, new Vector3(0f, 0.145f, 0f), 0.015f, 0.014f, Dark, Ax.Y);
				MeshInstance3D band = ModelFactory.Cyl(r, new Vector3(0f, 0.045f, 0f), 0.0335f, 0.03f, new Color(1f, 0.6f, 0.15f), Ax.Y);
				band.MaterialOverride = ModelFactory.Mat(new Color(1f, 0.6f, 0.15f), 0.6f, 0f, 0.9f);
				break;
			}

			default:
			{
				// Обманка: маленькая рация с антенной и зелёным индикатором.
				ModelFactory.Box(r, new Vector3(0f, 0.04f, 0f), new Vector3(0.07f, 0.08f, 0.045f), new Color(0.2f, 0.22f, 0.25f));
				ModelFactory.Box(r, new Vector3(0f, 0.04f, 0.024f), new Vector3(0.05f, 0.05f, 0.004f), Dark);
				ModelFactory.Cyl(r, new Vector3(0.025f, 0.12f, 0f), 0.003f, 0.09f, Steel, Ax.Y);
				ModelFactory.Lit(r, new Vector3(-0.02f, 0.082f, 0f), new Vector3(0.012f, 0.006f, 0.012f), new Color(0.2f, 1f, 0.3f));
				ModelFactory.Box(r, new Vector3(0f, 0.015f, 0f), new Vector3(0.072f, 0.012f, 0.047f), new Color(0.9f, 0.6f, 0.1f));
				break;
			}
		}

		ModelFactory.Check(r, g.Id, 400);
		return r;
	}

	// Бронежилет для торса размера torso (центр в нуле, лицо в -Z).
	public static Node3D Vest(Vector3 torso, Color color)
	{
		var r = new Node3D { Name = "Vest" };
		Color dark = color.Darkened(0.3f);
		ModelFactory.Box(r, new Vector3(0f, 0.02f, -torso.Z * 0.5f - 0.015f), new Vector3(torso.X * 1.04f, torso.Y * 0.8f, 0.05f), color);
		ModelFactory.Box(r, new Vector3(0f, 0.02f, torso.Z * 0.5f + 0.015f), new Vector3(torso.X * 1.04f, torso.Y * 0.8f, 0.05f), color);
		ModelFactory.Box(r, new Vector3(-torso.X * 0.48f, 0f, 0f), new Vector3(0.05f, torso.Y * 0.7f, torso.Z * 1.0f), dark);
		ModelFactory.Box(r, new Vector3(torso.X * 0.48f, 0f, 0f), new Vector3(0.05f, torso.Y * 0.7f, torso.Z * 1.0f), dark);
		ModelFactory.Box(r, new Vector3(-torso.X * 0.28f, torso.Y * 0.5f, 0f), new Vector3(0.1f, 0.03f, torso.Z * 1.1f), dark);
		ModelFactory.Box(r, new Vector3(torso.X * 0.28f, torso.Y * 0.5f, 0f), new Vector3(0.1f, 0.03f, torso.Z * 1.1f), dark);
		for (int i = -1; i <= 1; i++)
		{
			ModelFactory.Box(r, new Vector3(i * 0.2f, -torso.Y * 0.2f, -torso.Z * 0.5f - 0.06f), new Vector3(0.14f, 0.12f, 0.06f), dark);
		}

		return r;
	}

	// Шлем для головы диаметром около 0.3 (центр головы в нуле, лицо в -Z).
	public static Node3D Helmet(Color color)
	{
		var r = new Node3D { Name = "Helmet" };
		ModelFactory.Ball(r, new Vector3(0f, 0.05f, 0f), new Vector3(0.37f, 0.3f, 0.39f), color);
		ModelFactory.Box(r, new Vector3(0f, -0.02f, 0f), new Vector3(0.375f, 0.03f, 0.395f), color.Darkened(0.3f));
		ModelFactory.Box(r, new Vector3(0f, 0.0f, -0.2f), new Vector3(0.3f, 0.025f, 0.07f), color.Darkened(0.2f));
		ModelFactory.Box(r, new Vector3(-0.17f, -0.09f, 0.0f), new Vector3(0.02f, 0.12f, 0.05f), Dark);
		ModelFactory.Box(r, new Vector3(0.17f, -0.09f, 0.0f), new Vector3(0.02f, 0.12f, 0.05f), Dark);
		return r;
	}

	public static Node3D DefuseKit()
	{
		var r = new Node3D { Name = "DefuseKit" };
		Color orange = new Color(0.9f, 0.45f, 0.1f);
		ModelFactory.Box(r, new Vector3(0f, 0.05f, 0f), new Vector3(0.2f, 0.1f, 0.14f), orange);
		ModelFactory.Box(r, new Vector3(0f, 0.1f, 0f), new Vector3(0.205f, 0.012f, 0.145f), Dark);
		ModelFactory.Box(r, new Vector3(0f, 0.115f, 0f), new Vector3(0.08f, 0.02f, 0.02f), Steel);
		ModelFactory.Cyl(r, new Vector3(-0.05f, 0.112f, 0.03f), 0.018f, 0.04f, new Color(0.8f, 0.15f, 0.15f), Ax.X);
		ModelFactory.Cyl(r, new Vector3(0.05f, 0.112f, 0.03f), 0.018f, 0.04f, new Color(0.15f, 0.5f, 0.9f), Ax.X);
		ModelFactory.Box(r, new Vector3(-0.03f, 0.115f, -0.04f), new Vector3(0.012f, 0.012f, 0.08f), new Color(0.95f, 0.85f, 0.2f), new Vector3(0f, 25f, 0f));
		ModelFactory.Box(r, new Vector3(0.03f, 0.115f, -0.04f), new Vector3(0.012f, 0.012f, 0.08f), new Color(0.95f, 0.85f, 0.2f), new Vector3(0f, -25f, 0f));
		ModelFactory.Lit(r, new Vector3(0.07f, 0.1f, -0.071f), new Vector3(0.02f, 0.012f, 0.004f), new Color(0.2f, 1f, 0.3f));
		return r;
	}

	public static Node3D Briefcase()
	{
		var r = new Node3D { Name = "Briefcase" };
		Color shell = new Color(0.22f, 0.23f, 0.26f);
		ModelFactory.Box(r, new Vector3(0f, 0.065f, 0f), new Vector3(0.5f, 0.13f, 0.34f), shell);
		ModelFactory.Box(r, new Vector3(0f, 0.131f, 0f), new Vector3(0.505f, 0.008f, 0.345f), shell.Lightened(0.15f));
		ModelFactory.Box(r, new Vector3(0f, 0.07f, -0.171f), new Vector3(0.51f, 0.018f, 0.005f), new Color(0.85f, 0.2f, 0.15f));
		ModelFactory.Box(r, new Vector3(-0.08f, 0.15f, 0f), new Vector3(0.02f, 0.03f, 0.04f), Steel);
		ModelFactory.Box(r, new Vector3(0.08f, 0.15f, 0f), new Vector3(0.02f, 0.03f, 0.04f), Steel);
		ModelFactory.Box(r, new Vector3(0f, 0.168f, 0f), new Vector3(0.18f, 0.016f, 0.03f), Steel);
		ModelFactory.Box(r, new Vector3(-0.12f, 0.1f, -0.175f), new Vector3(0.05f, 0.03f, 0.014f), Steel);
		ModelFactory.Box(r, new Vector3(0.12f, 0.1f, -0.175f), new Vector3(0.05f, 0.03f, 0.014f), Steel);
		foreach (float sx in new[] { -1f, 1f })
		{
			foreach (float sz in new[] { -1f, 1f })
			{
				ModelFactory.Box(r, new Vector3(sx * 0.245f, 0.065f, sz * 0.165f), new Vector3(0.03f, 0.135f, 0.03f), Steel);
			}
		}

		return r;
	}

	// Модель снаряжения для галереи и значков.
	public static Node3D Gear(GearData g)
	{
		switch (g.Kind)
		{
			case GearData.KindArmor:
				return Vest(new Vector3(0.68f, 0.75f, 0.42f), new Color(0.3f, 0.34f, 0.28f));
			case GearData.KindHelmet:
				return Helmet(new Color(0.3f, 0.34f, 0.28f));
			case GearData.KindDefuseKit:
				return DefuseKit();
			default:
				return new Node3D();
		}
	}
}

// Бомба с дисплеем таймера и мигающим индикатором.
public partial class BombModel : Node3D
{
	private Label3D _display;
	private MeshInstance3D _led;
	private StandardMaterial3D _ledOn;
	private StandardMaterial3D _ledOff;

	public override void _Ready()
	{
		Color olive = new Color(0.28f, 0.31f, 0.22f);
		Color sand = new Color(0.72f, 0.65f, 0.45f);

		ModelFactory.Box(this, new Vector3(0f, 0.05f, 0f), new Vector3(0.36f, 0.1f, 0.25f), olive);
		for (int i = 0; i < 3; i++)
		{
			ModelFactory.Box(this, new Vector3(-0.12f + i * 0.04f, 0.125f, 0f), new Vector3(0.035f, 0.05f, 0.2f), sand);
		}

		ModelFactory.Box(this, new Vector3(0.08f, 0.103f, 0f), new Vector3(0.15f, 0.008f, 0.2f), new Color(0.04f, 0.04f, 0.05f));
		ModelFactory.Cyl(this, new Vector3(-0.02f, 0.11f, -0.06f), 0.004f, 0.1f, new Color(0.85f, 0.15f, 0.15f), Ax.X);
		ModelFactory.Cyl(this, new Vector3(-0.02f, 0.11f, 0.06f), 0.004f, 0.1f, new Color(0.15f, 0.4f, 0.9f), Ax.X);
		ModelFactory.Cyl(this, new Vector3(0.14f, 0.15f, 0.09f), 0.003f, 0.09f, new Color(0.7f, 0.72f, 0.76f), Ax.Y);

		_ledOn = ModelFactory.Mat(new Color(1f, 0.15f, 0.1f), 0.5f, 0f, 0f, true);
		_ledOff = ModelFactory.Mat(new Color(0.25f, 0.05f, 0.05f), 0.5f, 0f, 0f, true);
		_led = ModelFactory.Lit(this, new Vector3(0.08f, 0.109f, 0.088f), new Vector3(0.025f, 0.008f, 0.02f), new Color(1f, 0.15f, 0.1f));
		_led.MaterialOverride = _ledOff;

		_display = new Label3D
		{
			Text = "--:--",
			FontSize = 40,
			PixelSize = 0.0014f,
			Shaded = false,
			DoubleSided = false,
			Modulate = new Color(1f, 0.2f, 0.15f),
			OutlineSize = 0,
			RotationDegrees = new Vector3(-90f, 0f, 0f),
			Position = new Vector3(0.08f, 0.111f, -0.02f)
		};
		AddChild(_display);
	}

	public void SetState(BombState state, float timeLeft, bool blinkOn)
	{
		if (_display == null)
		{
			return;
		}

		switch (state)
		{
			case BombState.Planting:
				_display.Text = "ARM";
				_display.Modulate = new Color(1f, 0.75f, 0.2f);
				break;
			case BombState.Planted:
			{
				int t = Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
				_display.Text = $"{t / 60:00}:{t % 60:00}";
				_display.Modulate = new Color(1f, 0.2f, 0.15f);
				break;
			}

			case BombState.Defused:
				_display.Text = "SAFE";
				_display.Modulate = new Color(0.3f, 1f, 0.4f);
				break;
			default:
				_display.Text = "--:--";
				_display.Modulate = new Color(1f, 0.2f, 0.15f);
				break;
		}

		_led.MaterialOverride = blinkOn && state == BombState.Planted ? _ledOn : _ledOff;
	}
}
