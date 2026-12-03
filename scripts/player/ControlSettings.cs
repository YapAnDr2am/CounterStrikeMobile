using System;
using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Player;

public enum ControlAction
{
	FireLeft,
	FireRight,
	Aim,
	Reload,
	Crouch,
	Jump,
	SwitchWeapon,
	Grenade,
	Use,
	Buy,
	Scoreboard
}

public class ButtonLayout
{
	public string Id { get; set; } = "";
	public float X { get; set; }
	public float Y { get; set; }
	public float Scale { get; set; } = 1f;
	public bool Visible { get; set; } = true;

	public ButtonLayout()
	{
	}

	public ButtonLayout(string id, float x, float y, float scale = 1f)
	{
		Id = id;
		X = x;
		Y = y;
		Scale = scale;
	}

	public ButtonLayout Clone()
	{
		return new ButtonLayout(Id, X, Y, Scale) { Visible = Visible };
	}
}

public class ControlSettings
{
	public const string StickId = "stick";
	public const int CurrentVersion = 1;

	public int Version { get; set; } = CurrentVersion;

	// Общий множитель размера кнопок.
	public float ButtonScale { get; set; } = 1f;
	// Прозрачность элементов управления.
	public float Opacity { get; set; } = 0.6f;
	// Чувствительность обзора свайпом.
	public float LookSensitivity { get; set; } = 1f;
	// Множитель чувствительности при прицеливании.
	public float AimSensitivityMultiplier { get; set; } = 0.6f;
	public bool InvertLookY { get; set; } = false;

	public bool GyroEnabled { get; set; } = false;
	public float GyroSensitivity { get; set; } = 1f;
	public bool GyroInvertX { get; set; } = false;
	public bool GyroInvertY { get; set; } = false;

	public bool AimAssistEnabled { get; set; } = true;
	public float AimAssistStrength { get; set; } = 0.5f;

	public bool AimToggle { get; set; } = true;
	public bool CrouchToggle { get; set; } = false;
	public bool Haptics { get; set; } = true;

	// Начиная с этой доли ширины экрана свайп вращает камеру.
	public float LookZoneStart { get; set; } = 0.4f;

	public List<ButtonLayout> Items { get; set; } = DefaultItems();

	public static ControlSettings CreateDefault()
	{
		return new ControlSettings();
	}

	public static List<ButtonLayout> DefaultItems()
	{
		return new List<ButtonLayout>
		{
			new ButtonLayout(StickId, 0.14f, 0.72f, 1f),
			new ButtonLayout(nameof(ControlAction.FireLeft), 0.30f, 0.50f, 1.1f),
			new ButtonLayout(nameof(ControlAction.FireRight), 0.88f, 0.62f, 1.3f),
			new ButtonLayout(nameof(ControlAction.Aim), 0.76f, 0.50f, 1f),
			new ButtonLayout(nameof(ControlAction.Reload), 0.96f, 0.40f, 1f),
			new ButtonLayout(nameof(ControlAction.Use), 0.86f, 0.38f, 1f),
			new ButtonLayout(nameof(ControlAction.Jump), 0.95f, 0.84f, 1f),
			new ButtonLayout(nameof(ControlAction.Crouch), 0.82f, 0.86f, 1f),
			new ButtonLayout(nameof(ControlAction.Grenade), 0.72f, 0.86f, 1f),
			new ButtonLayout(nameof(ControlAction.SwitchWeapon), 0.62f, 0.86f, 1f),
			new ButtonLayout(nameof(ControlAction.Buy), 0.40f, 0.10f, 1f),
			new ButtonLayout(nameof(ControlAction.Scoreboard), 0.60f, 0.10f, 1f)
		};
	}

	public ButtonLayout Find(string id)
	{
		if (id == null)
		{
			return null;
		}

		return Items.Find(i => i != null && i.Id == id);
	}

	public void ResetLayout()
	{
		Items = DefaultItems();
	}

	public void CopyFrom(ControlSettings other)
	{
		Version = other.Version;
		ButtonScale = other.ButtonScale;
		Opacity = other.Opacity;
		LookSensitivity = other.LookSensitivity;
		AimSensitivityMultiplier = other.AimSensitivityMultiplier;
		InvertLookY = other.InvertLookY;
		GyroEnabled = other.GyroEnabled;
		GyroSensitivity = other.GyroSensitivity;
		GyroInvertX = other.GyroInvertX;
		GyroInvertY = other.GyroInvertY;
		AimAssistEnabled = other.AimAssistEnabled;
		AimAssistStrength = other.AimAssistStrength;
		AimToggle = other.AimToggle;
		CrouchToggle = other.CrouchToggle;
		Haptics = other.Haptics;
		LookZoneStart = other.LookZoneStart;

		Items = new List<ButtonLayout>();
		foreach (var item in other.Items)
		{
			Items.Add(item.Clone());
		}
	}

	// Приводит значения к допустимым диапазонам, добавляет недостающие
	// элементы раскладки и убирает неизвестные.
	public void Normalize()
	{
		Items ??= new List<ButtonLayout>();

		var result = new List<ButtonLayout>();
		foreach (var def in DefaultItems())
		{
			var found = Items.Find(i => i != null && i.Id == def.Id) ?? def;
			found.X = Mathf.Clamp(found.X, 0.02f, 0.98f);
			found.Y = Mathf.Clamp(found.Y, 0.02f, 0.98f);
			found.Scale = Mathf.Clamp(found.Scale, 0.5f, 2.5f);
			if (found.Id == StickId)
			{
				found.Visible = true;
			}

			result.Add(found);
		}

		Items = result;

		ButtonScale = Mathf.Clamp(ButtonScale, 0.5f, 2f);
		Opacity = Mathf.Clamp(Opacity, 0.15f, 1f);
		LookSensitivity = Mathf.Clamp(LookSensitivity, 0.1f, 5f);
		AimSensitivityMultiplier = Mathf.Clamp(AimSensitivityMultiplier, 0.1f, 2f);
		GyroSensitivity = Mathf.Clamp(GyroSensitivity, 0.1f, 6f);
		AimAssistStrength = Mathf.Clamp(AimAssistStrength, 0f, 1f);
		LookZoneStart = Mathf.Clamp(LookZoneStart, 0.3f, 0.7f);
		Version = CurrentVersion;
	}

	// Короткая подпись на кнопке (только ASCII, чтобы не зависеть от шрифта).
	public static string ShortLabel(string id)
	{
		return id switch
		{
			"FireLeft" => "FIRE",
			"FireRight" => "FIRE",
			"Aim" => "AIM",
			"Reload" => "RLD",
			"Crouch" => "DUCK",
			"Jump" => "JUMP",
			"SwitchWeapon" => "SWAP",
			"Grenade" => "NADE",
			"Use" => "USE",
			"Buy" => "BUY",
			"Scoreboard" => "TAB",
			_ => ""
		};
	}

	// Название для меню редактирования.
	public static string Title(string id)
	{
		return id switch
		{
			"stick" => "Джойстик",
			"FireLeft" => "Стрельба (левая)",
			"FireRight" => "Стрельба (правая)",
			"Aim" => "Прицел",
			"Reload" => "Перезарядка",
			"Crouch" => "Присед",
			"Jump" => "Прыжок",
			"SwitchWeapon" => "Смена оружия",
			"Grenade" => "Граната",
			"Use" => "Использовать",
			"Buy" => "Закупка",
			"Scoreboard" => "Табло",
			_ => id
		};
	}
}
