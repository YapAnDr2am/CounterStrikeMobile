using System;
using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Player;

// Мобильное управление: джойстик, зона обзора, кнопки, гироскоп, настройки и редактор раскладки.
// Добавьте узел в сцену (AddChild(new TouchControls())), остальной код читает InputBridge.
public partial class TouchControls : CanvasLayer
{
	private enum BindKind
	{
		Stick,
		Button,
		Look,
		Drag
	}

	private sealed class Binding
	{
		public BindKind Kind;
		public string ItemId;
		public ControlAction Action;
		public Vector2 Last;
		public Vector2 Offset;
	}

	// Диаметр кнопки при масштабе 1 — доля высоты экрана.
	private const float BaseButtonHeight = 0.12f;
	// Радиус джойстика при масштабе 1 — доля высоты экрана.
	private const float StickRadiusFraction = 0.20f;
	// Сколько радиан даёт свайп на высоту экрана при чувствительности 1.
	private const float LookRadiansPerScreenHeight = 3.0f;
	private const float GyroDeadzone = 0.02f;
	private const float StickDeadzone = 0.12f;

	private ControlSettings _settings;
	private Control _canvas;
	private ControlsSettingsMenu _menu;
	private readonly Dictionary<int, Binding> _touches = new Dictionary<int, Binding>();

	private bool _menuOpen;
	private bool _editing;
	private string _selectedId;
	private Vector2 _stickKnob;
	private int _stickTouch = -1;

	private Vector2 ScreenSize => GetViewport().GetVisibleRect().Size;
	private Vector2 GearCenter => new Vector2(ScreenSize.X * 0.5f, ScreenSize.Y * 0.08f);
	private float GearRadius => ScreenSize.Y * 0.04f;

	public override void _Ready()
	{
		Layer = 20;

		_settings = ControlSettingsStore.Load();
		InputBridge.Settings = _settings;

		_canvas = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		AddChild(_canvas);
		_canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_canvas.Draw += OnDraw;

		_menu = new ControlsSettingsMenu();
		_menu.Init(_settings);
		AddChild(_menu);

		_menu.SettingsChanged += OnSettingsChanged;
		_menu.MenuClosed += OnMenuClosed;
		_menu.EditRequested += OnEditRequested;
		_menu.EditDone += OnEditDone;
		_menu.EditReset += OnEditReset;
		_menu.EditScaleChanged += OnEditScaleChanged;
		_menu.EditVisibilityToggled += OnEditVisibilityToggled;
	}

	public override void _ExitTree()
	{
		ReleaseAllTouches();
		Save();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationApplicationFocusOut
			|| what == NotificationApplicationPaused
			|| what == NotificationWMWindowFocusOut)
		{
			ReleaseAllTouches();
			Save();
		}
	}

	public override void _Process(double delta)
	{
		if (_settings == null)
		{
			return;
		}

		if (!_menuOpen && !_editing && _settings.GyroEnabled)
		{
			ApplyGyro((float)delta);
		}

		_canvas.QueueRedraw();
	}

	public override void _Input(InputEvent @event)
	{
		if (_settings == null)
		{
			return;
		}

		if (@event is InputEventScreenTouch touch)
		{
			OnTouch(touch);
		}
		else if (@event is InputEventScreenDrag drag)
		{
			OnDrag(drag);
		}
	}

	// ---------- Гироскоп ----------

	private void ApplyGyro(float delta)
	{
		Vector3 g = Input.GetGyroscope();

		// Предполагаем, что Godot отдаёт значения в системе экрана:
		// X — вокруг горизонтальной оси экрана, Y — вокруг вертикальной.
		// Если оси перепутаны или инвертированы на вашем устройстве, меняйте инверсии в настройках.
		float yaw = -g.Y;
		float pitch = g.X;

		if (_settings.GyroInvertX)
		{
			yaw = -yaw;
		}

		if (_settings.GyroInvertY)
		{
			pitch = -pitch;
		}

		if (Mathf.Abs(yaw) < GyroDeadzone)
		{
			yaw = 0f;
		}

		if (Mathf.Abs(pitch) < GyroDeadzone)
		{
			pitch = 0f;
		}

		if (yaw == 0f && pitch == 0f)
		{
			return;
		}

		float k = delta * _settings.GyroSensitivity;
		if (InputBridge.Aiming)
		{
			k *= _settings.AimSensitivityMultiplier;
		}

		InputBridge.AddLook(new Vector2(yaw, pitch) * k);
	}

	// ---------- Касания ----------

	private void OnTouch(InputEventScreenTouch e)
	{
		if (_menuOpen)
		{
			return;
		}

		if (!e.Pressed)
		{
			EndTouch(e.Index);
			return;
		}

		if (_editing)
		{
			BeginEditTouch(e.Index, e.Position);
		}
		else
		{
			BeginPlayTouch(e.Index, e.Position);
		}
	}

	private void OnDrag(InputEventScreenDrag e)
	{
		if (_menuOpen)
		{
			return;
		}

		if (!_touches.TryGetValue(e.Index, out Binding binding))
		{
			return;
		}

		Vector2 pos = e.Position;
		Vector2 delta = pos - binding.Last;
		binding.Last = pos;

		switch (binding.Kind)
		{
			case BindKind.Look:
				AddTouchLook(delta);
				break;
			case BindKind.Button:
				if (binding.Action == ControlAction.FireLeft || binding.Action == ControlAction.FireRight)
				{
					AddTouchLook(delta);
				}

				break;
			case BindKind.Stick:
				UpdateStick(pos);
				break;
			case BindKind.Drag:
				MoveItem(binding.ItemId, pos + binding.Offset);
				break;
		}
	}

	private void BeginPlayTouch(int index, Vector2 pos)
	{
		if (pos.DistanceTo(GearCenter) <= GearRadius * 1.4f)
		{
			OpenMenu();
			return;
		}

		ButtonLayout hit = HitItem(pos, false);
		if (hit != null)
		{
			if (hit.Id == ControlSettings.StickId)
			{
				if (_stickTouch >= 0)
				{
					return;
				}

				_stickTouch = index;
				_touches[index] = new Binding { Kind = BindKind.Stick, ItemId = hit.Id, Last = pos };
				UpdateStick(pos);
			}
			else if (Enum.TryParse(hit.Id, out ControlAction action))
			{
				_touches[index] = new Binding
				{
					Kind = BindKind.Button,
					ItemId = hit.Id,
					Action = action,
					Last = pos
				};
				InputBridge.Press(action);

				if (_settings.Haptics && action != ControlAction.FireLeft && action != ControlAction.FireRight)
				{
					Input.VibrateHandheld(12);
				}
			}

			return;
		}

		if (pos.X >= ScreenSize.X * _settings.LookZoneStart)
		{
			_touches[index] = new Binding { Kind = BindKind.Look, Last = pos };
		}
	}

	private void BeginEditTouch(int index, Vector2 pos)
	{
		if (_menu.EditBarContains(pos))
		{
			return;
		}

		ButtonLayout hit = HitItem(pos, true);
		if (hit == null)
		{
			return;
		}

		SelectItem(hit.Id);
		_touches[index] = new Binding
		{
			Kind = BindKind.Drag,
			ItemId = hit.Id,
			Last = pos,
			Offset = ItemCenter(hit) - pos
		};
	}

	private void EndTouch(int index)
	{
		if (!_touches.Remove(index, out Binding binding))
		{
			return;
		}

		switch (binding.Kind)
		{
			case BindKind.Button:
				InputBridge.Release(binding.Action);
				break;
			case BindKind.Stick:
				_stickTouch = -1;
				_stickKnob = Vector2.Zero;
				InputBridge.Move = Vector2.Zero;
				break;
		}
	}

	private void ReleaseAllTouches()
	{
		_touches.Clear();
		_stickTouch = -1;
		_stickKnob = Vector2.Zero;
		InputBridge.ReleaseAll();
	}

	private void AddTouchLook(Vector2 delta)
	{
		float k = LookRadiansPerScreenHeight / ScreenSize.Y * _settings.LookSensitivity;
		if (InputBridge.Aiming)
		{
			k *= _settings.AimSensitivityMultiplier;
		}

		float yaw = delta.X * k;
		float pitch = -delta.Y * k;
		if (_settings.InvertLookY)
		{
			pitch = -pitch;
		}

		InputBridge.AddLook(new Vector2(yaw, pitch));
	}

	private void UpdateStick(Vector2 pos)
	{
		ButtonLayout stick = _settings.Find(ControlSettings.StickId);
		if (stick == null)
		{
			return;
		}

		float radius = ItemRadius(stick);
		Vector2 offset = pos - ItemCenter(stick);
		if (offset.Length() > radius)
		{
			offset = offset.Normalized() * radius;
		}

		_stickKnob = offset;

		Vector2 normalized = offset / radius;
		float length = normalized.Length();
		if (length < StickDeadzone)
		{
			InputBridge.Move = Vector2.Zero;
			return;
		}

		float magnitude = (length - StickDeadzone) / (1f - StickDeadzone);
		Vector2 dir = normalized.Normalized() * magnitude;
		InputBridge.Move = new Vector2(dir.X, -dir.Y);
	}

	private void MoveItem(string id, Vector2 center)
	{
		ButtonLayout item = _settings.Find(id);
		if (item == null)
		{
			return;
		}

		Vector2 size = ScreenSize;
		item.X = Mathf.Clamp(center.X / size.X, 0.02f, 0.98f);
		item.Y = Mathf.Clamp(center.Y / size.Y, 0.02f, 0.98f);
	}

	// ---------- Геометрия ----------

	private Vector2 ItemCenter(ButtonLayout item)
	{
		Vector2 size = ScreenSize;
		return new Vector2(item.X * size.X, item.Y * size.Y);
	}

	private float ItemRadius(ButtonLayout item)
	{
		float h = ScreenSize.Y;
		if (item.Id == ControlSettings.StickId)
		{
			return StickRadiusFraction * h * item.Scale;
		}

		return 0.5f * BaseButtonHeight * h * _settings.ButtonScale * item.Scale;
	}

	private ButtonLayout HitItem(Vector2 pos, bool allowHidden)
	{
		for (int i = _settings.Items.Count - 1; i >= 0; i--)
		{
			ButtonLayout item = _settings.Items[i];
			if (item.Id == ControlSettings.StickId)
			{
				continue;
			}

			if (!item.Visible && !allowHidden)
			{
				continue;
			}

			if (pos.DistanceTo(ItemCenter(item)) <= ItemRadius(item) * 1.1f)
			{
				return item;
			}
		}

		ButtonLayout stick = _settings.Find(ControlSettings.StickId);
		if (stick != null)
		{
			float reach = _editing ? 1.0f : 1.6f;
			if (pos.DistanceTo(ItemCenter(stick)) <= ItemRadius(stick) * reach)
			{
				return stick;
			}
		}

		return null;
	}

	// ---------- Меню и редактор ----------

	private void OpenMenu()
	{
		ReleaseAllTouches();
		_menuOpen = true;
		_menu.ShowMenu();
	}

	private void OnMenuClosed()
	{
		_menuOpen = false;
		Save();
	}

	private void OnSettingsChanged()
	{
		_canvas.QueueRedraw();
	}

	private void OnEditRequested()
	{
		_menu.HideMenu();
		_menuOpen = false;
		_editing = true;
		_selectedId = null;
		RefreshEditBar();
		_menu.ShowEditBar();
	}

	private void OnEditDone()
	{
		_editing = false;
		_selectedId = null;
		_touches.Clear();
		_menu.HideEditBar();
		Save();
	}

	private void OnEditReset()
	{
		_settings.ResetLayout();
		RefreshEditBar();
	}

	private void OnEditScaleChanged(float value)
	{
		ButtonLayout item = _settings.Find(_selectedId);
		if (item != null)
		{
			item.Scale = Mathf.Clamp(value, 0.5f, 2.5f);
		}
	}

	private void OnEditVisibilityToggled()
	{
		ButtonLayout item = _settings.Find(_selectedId);
		if (item != null && item.Id != ControlSettings.StickId)
		{
			item.Visible = !item.Visible;
			RefreshEditBar();
		}
	}

	private void SelectItem(string id)
	{
		_selectedId = id;
		RefreshEditBar();
	}

	private void RefreshEditBar()
	{
		ButtonLayout item = _settings.Find(_selectedId);
		if (item == null)
		{
			_menu.UpdateEditBar("", 1f, true, false, false);
			return;
		}

		_menu.UpdateEditBar(
			ControlSettings.Title(item.Id),
			item.Scale,
			item.Visible,
			item.Id != ControlSettings.StickId,
			true);
	}

	private void Save()
	{
		if (_settings != null)
		{
			ControlSettingsStore.Save(_settings);
		}
	}

	// ---------- Отрисовка ----------

	private void OnDraw()
	{
		float a = _settings.Opacity;
		Font font = ThemeDB.FallbackFont;

		foreach (ButtonLayout item in _settings.Items)
		{
			if (!item.Visible && !_editing)
			{
				continue;
			}

			Vector2 c = ItemCenter(item);
			float r = ItemRadius(item);
			float k = item.Visible ? 1f : 0.35f;
			bool selected = _editing && item.Id == _selectedId;

			Color outline = selected
				? new Color(1f, 0.8f, 0.1f, 1f)
				: new Color(1f, 1f, 1f, a * k);
			float lineWidth = selected ? 5f : 3f;

			if (item.Id == ControlSettings.StickId)
			{
				_canvas.DrawCircle(c, r, new Color(1f, 1f, 1f, 0.12f * a * k));
				_canvas.DrawArc(c, r, 0f, Mathf.Tau, 64, outline, lineWidth, true);
				Vector2 knob = c + (_editing ? Vector2.Zero : _stickKnob);
				_canvas.DrawCircle(knob, r * 0.42f, new Color(1f, 1f, 1f, 0.45f * a * k));
				continue;
			}

			bool pressed = Enum.TryParse(item.Id, out ControlAction action) && InputBridge.IsDown(action);
			float fill = (pressed ? 0.5f : 0.2f) * a * k;
			_canvas.DrawCircle(c, r, new Color(1f, 1f, 1f, fill));
			_canvas.DrawArc(c, r, 0f, Mathf.Tau, 48, outline, lineWidth, true);

			int fontSize = Mathf.Clamp((int)(r * 0.42f), 14, 40);
			_canvas.DrawString(
				font,
				new Vector2(c.X - r, c.Y + fontSize * 0.35f),
				ControlSettings.ShortLabel(item.Id),
				HorizontalAlignment.Center,
				r * 2f,
				fontSize,
				new Color(1f, 1f, 1f, Mathf.Min(1f, a * k + 0.2f)));
		}

		if (!_editing)
		{
			Vector2 gear = GearCenter;
			float gr = GearRadius;
			_canvas.DrawCircle(gear, gr, new Color(1f, 1f, 1f, 0.2f * a));
			_canvas.DrawArc(gear, gr, 0f, Mathf.Tau, 32, new Color(1f, 1f, 1f, a), 2f, true);
			int fs = Mathf.Clamp((int)(gr * 0.6f), 12, 24);
			_canvas.DrawString(
				font,
				new Vector2(gear.X - gr, gear.Y + fs * 0.35f),
				"SET",
				HorizontalAlignment.Center,
				gr * 2f,
				fs,
				new Color(1f, 1f, 1f, Mathf.Min(1f, a + 0.2f)));
		}
	}
}
