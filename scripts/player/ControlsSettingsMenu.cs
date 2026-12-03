using System;
using Godot;

namespace Tactical5v5.Player;

// Меню настроек и панель редактирования раскладки. Всё строится из кода.
public partial class ControlsSettingsMenu : Control
{
	public event Action SettingsChanged;
	public event Action MenuClosed;
	public event Action EditRequested;
	public event Action EditDone;
	public event Action EditReset;
	public event Action<float> EditScaleChanged;
	public event Action EditVisibilityToggled;

	private ControlSettings _settings;
	private Control _menuRoot;
	private PanelContainer _panel;
	private PanelContainer _editBar;
	private Label _editTitle;
	private HSlider _editSlider;
	private Button _editVisibleButton;
	private bool _suppress;

	public void Init(ControlSettings settings)
	{
		_settings = settings;
	}

	public bool EditBarContains(Vector2 point)
	{
		return _editBar != null && _editBar.Visible && _editBar.GetGlobalRect().HasPoint(point);
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;

		var theme = new Theme();
		theme.SetFontSize("font_size", "Label", 26);
		theme.SetFontSize("font_size", "Button", 26);
		theme.SetFontSize("font_size", "CheckButton", 26);

		_menuRoot = new Control { Visible = false, MouseFilter = MouseFilterEnum.Stop };
		AddChild(_menuRoot);
		_menuRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var dim = new ColorRect
		{
			Color = new Color(0f, 0f, 0f, 0.65f),
			MouseFilter = MouseFilterEnum.Ignore
		};
		_menuRoot.AddChild(dim);
		dim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
		_menuRoot.AddChild(center);
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		_panel = new PanelContainer { Theme = theme };
		center.AddChild(_panel);

		BuildEditBar(theme);
	}

	public void ShowMenu()
	{
		BuildMenu();
		_menuRoot.Visible = true;
	}

	public void HideMenu()
	{
		_menuRoot.Visible = false;
	}

	public void ShowEditBar()
	{
		_editBar.Visible = true;
	}

	public void HideEditBar()
	{
		_editBar.Visible = false;
	}

	public void UpdateEditBar(string title, float scale, bool visible, bool canHide, bool hasSelection)
	{
		_suppress = true;
		_editTitle.Text = hasSelection ? title : "Перетащите элемент пальцем";
		_editSlider.Value = scale;
		_editSlider.Editable = hasSelection;
		_editVisibleButton.Disabled = !hasSelection || !canHide;
		_editVisibleButton.Text = visible ? "Скрыть" : "Показать";
		_suppress = false;
	}

	private void BuildMenu()
	{
		foreach (Node child in _panel.GetChildren())
		{
			child.QueueFree();
		}

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 32);
		margin.AddThemeConstantOverride("margin_right", 32);
		margin.AddThemeConstantOverride("margin_top", 24);
		margin.AddThemeConstantOverride("margin_bottom", 24);
		_panel.AddChild(margin);

		var root = new VBoxContainer();
		root.AddThemeConstantOverride("separation", 14);
		margin.AddChild(root);

		var title = new Label { Text = "Настройки управления" };
		title.AddThemeFontSizeOverride("font_size", 34);
		root.AddChild(title);

		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 48);
		root.AddChild(columns);

		var left = new VBoxContainer { CustomMinimumSize = new Vector2(620f, 0f) };
		left.AddThemeConstantOverride("separation", 8);
		columns.AddChild(left);

		var right = new VBoxContainer { CustomMinimumSize = new Vector2(520f, 0f) };
		right.AddThemeConstantOverride("separation", 6);
		columns.AddChild(right);

		ControlSettings s = _settings;

		AddSlider(left, "Размер кнопок", 0.5f, 2f, 0.05f, s.ButtonScale, "0.00", v => s.ButtonScale = v);
		AddSlider(left, "Прозрачность", 0.15f, 1f, 0.05f, s.Opacity, "0.00", v => s.Opacity = v);
		AddSlider(left, "Чувствительность обзора", 0.2f, 4f, 0.05f, s.LookSensitivity, "0.00", v => s.LookSensitivity = v);
		AddSlider(left, "Чувствительность в прицеле", 0.2f, 1.5f, 0.05f, s.AimSensitivityMultiplier, "0.00", v => s.AimSensitivityMultiplier = v);
		AddSlider(left, "Чувствительность гироскопа", 0.2f, 5f, 0.1f, s.GyroSensitivity, "0.0", v => s.GyroSensitivity = v);
		AddSlider(left, "Сила aim-assist", 0f, 1f, 0.05f, s.AimAssistStrength, "0.00", v => s.AimAssistStrength = v);

		AddCheck(right, "Гироскоп", s.GyroEnabled, v => s.GyroEnabled = v);
		AddCheck(right, "Гиро: инверсия по горизонтали", s.GyroInvertX, v => s.GyroInvertX = v);
		AddCheck(right, "Гиро: инверсия по вертикали", s.GyroInvertY, v => s.GyroInvertY = v);
		AddCheck(right, "Aim-assist", s.AimAssistEnabled, v => s.AimAssistEnabled = v);
		AddCheck(right, "Инверсия обзора по вертикали", s.InvertLookY, v => s.InvertLookY = v);
		AddCheck(right, "Прицел: переключатель", s.AimToggle, v => s.AimToggle = v);
		AddCheck(right, "Присед: переключатель", s.CrouchToggle, v => s.CrouchToggle = v);
		AddCheck(right, "Вибрация", s.Haptics, v => s.Haptics = v);

		var buttons = new HBoxContainer();
		buttons.AddThemeConstantOverride("separation", 16);
		root.AddChild(buttons);

		AddButton(buttons, "Редактировать раскладку", () => EditRequested?.Invoke());
		AddButton(buttons, "Сбросить всё", () =>
		{
			_settings.CopyFrom(ControlSettings.CreateDefault());
			SettingsChanged?.Invoke();
			BuildMenu();
		});
		AddButton(buttons, "Закрыть", () =>
		{
			HideMenu();
			MenuClosed?.Invoke();
		});
	}

	private void BuildEditBar(Theme theme)
	{
		_editBar = new PanelContainer { Visible = false, Theme = theme };
		AddChild(_editBar);
		_editBar.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
		_editBar.GrowHorizontal = GrowDirection.Both;
		_editBar.GrowVertical = GrowDirection.Both;

		var margin = new MarginContainer();
		margin.AddThemeConstantOverride("margin_left", 20);
		margin.AddThemeConstantOverride("margin_right", 20);
		margin.AddThemeConstantOverride("margin_top", 14);
		margin.AddThemeConstantOverride("margin_bottom", 14);
		_editBar.AddChild(margin);

		var box = new VBoxContainer { CustomMinimumSize = new Vector2(620f, 0f) };
		box.AddThemeConstantOverride("separation", 10);
		margin.AddChild(box);

		_editTitle = new Label
		{
			Text = "Перетащите элемент пальцем",
			HorizontalAlignment = HorizontalAlignment.Center
		};
		box.AddChild(_editTitle);

		_editSlider = new HSlider
		{
			MinValue = 0.5,
			MaxValue = 2.5,
			Step = 0.05,
			Value = 1.0,
			CustomMinimumSize = new Vector2(0f, 48f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		_editSlider.ValueChanged += value =>
		{
			if (!_suppress)
			{
				EditScaleChanged?.Invoke((float)value);
			}
		};
		box.AddChild(_editSlider);

		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 12);
		box.AddChild(row);

		_editVisibleButton = AddButton(row, "Скрыть", () => EditVisibilityToggled?.Invoke());
		AddButton(row, "Сброс раскладки", () => EditReset?.Invoke());
		AddButton(row, "Готово", () => EditDone?.Invoke());
	}

	private void AddSlider(Control parent, string title, float min, float max, float step,
		float value, string format, Action<float> apply)
	{
		var box = new VBoxContainer();

		var head = new HBoxContainer();
		var name = new Label { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var valueLabel = new Label { Text = value.ToString(format) };
		head.AddChild(name);
		head.AddChild(valueLabel);
		box.AddChild(head);

		var slider = new HSlider
		{
			MinValue = min,
			MaxValue = max,
			Step = step,
			Value = value,
			CustomMinimumSize = new Vector2(0f, 48f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		slider.ValueChanged += v =>
		{
			float f = (float)v;
			valueLabel.Text = f.ToString(format);
			apply(f);
			SettingsChanged?.Invoke();
		};
		box.AddChild(slider);

		parent.AddChild(box);
	}

	private void AddCheck(Control parent, string text, bool value, Action<bool> apply)
	{
		var check = new CheckButton
		{
			Text = text,
			ButtonPressed = value,
			CustomMinimumSize = new Vector2(0f, 56f)
		};
		check.Toggled += on =>
		{
			apply(on);
			SettingsChanged?.Invoke();
		};
		parent.AddChild(check);
	}

	private Button AddButton(Control parent, string text, Action onClick)
	{
		var button = new Button
		{
			Text = text,
			CustomMinimumSize = new Vector2(0f, 64f),
			SizeFlagsHorizontal = SizeFlags.ExpandFill
		};
		button.Pressed += () => onClick();
		parent.AddChild(button);
		return button;
	}
}
