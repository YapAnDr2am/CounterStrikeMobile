using System.Collections.Generic;
using Godot;

namespace Tactical5v5.UI;

public enum CardState
{
	Normal,
	TooExpensive,
	Owned,
	Limit,
	Unavailable
}

public sealed class CardBar
{
	public string Label = "";
	public float Value;
}

public sealed class CardInfo
{
	public string Title = "";
	public string Price = "";
	public string Subtitle = "";
	public string Badge = "";
	public CardState State = CardState.Normal;
	public readonly List<CardBar> Bars = new List<CardBar>();
	public readonly List<string> Lines = new List<string>();
}

// Карточка предмета. Тап считается тапом, только если палец почти не сдвинулся:
// так скролл списка не покупает предметы случайно.
public partial class BuyCard : Control
{
	private const float TapSlop = 22f;

	public event System.Action Tapped;

	private CardInfo _info = new CardInfo();
	private bool _pressed;
	private bool _moved;
	private Vector2 _pressPos;

	public BuyCard()
	{
		// Pass: событие доходит и до ScrollContainer, иначе список не скроллится пальцем.
		MouseFilter = MouseFilterEnum.Pass;
		FocusMode = FocusModeEnum.None;
	}

	public void Apply(CardInfo info)
	{
		_info = info;

		foreach (Node child in GetChildren())
		{
			RemoveChild(child);
			child.QueueFree();
		}

		Build();

		bool dim = info.State == CardState.TooExpensive || info.State == CardState.Unavailable;
		Modulate = dim ? new Color(1f, 1f, 1f, 0.55f) : Colors.White;
		QueueRedraw();
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton button && button.ButtonIndex == MouseButton.Left)
		{
			if (button.Pressed)
			{
				_pressed = true;
				_moved = false;
				_pressPos = button.GlobalPosition;
			}
			else
			{
				bool tap = _pressed && !_moved;
				_pressed = false;
				if (tap)
				{
					Tapped?.Invoke();
				}
			}

			QueueRedraw();
		}
		else if (@event is InputEventMouseMotion motion && _pressed)
		{
			if (motion.GlobalPosition.DistanceTo(_pressPos) > TapSlop)
			{
				_moved = true;
				QueueRedraw();
			}
		}
	}

	public override void _Draw()
	{
		var bg = new Color(0.12f, 0.14f, 0.18f);
		var border = new Color(0.26f, 0.29f, 0.35f);

		switch (_info.State)
		{
			case CardState.Owned:
				border = new Color(0.3f, 0.7f, 0.35f);
				break;
			case CardState.TooExpensive:
				border = new Color(0.55f, 0.22f, 0.2f);
				break;
			case CardState.Limit:
				border = new Color(0.75f, 0.55f, 0.2f);
				break;
		}

		if (_pressed && !_moved)
		{
			bg = bg.Lightened(0.18f);
		}

		var style = new StyleBoxFlat { BgColor = bg, BorderColor = border };
		style.SetBorderWidthAll(3);
		style.SetCornerRadiusAll(14);
		DrawStyleBox(style, new Rect2(Vector2.Zero, Size));
	}

	private void Build()
	{
		var margin = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore };
		margin.AddThemeConstantOverride("margin_left", 16);
		margin.AddThemeConstantOverride("margin_right", 16);
		margin.AddThemeConstantOverride("margin_top", 12);
		margin.AddThemeConstantOverride("margin_bottom", 12);
		AddChild(margin);
		margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		var box = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		box.AddThemeConstantOverride("separation", 4);
		margin.AddChild(box);

		Color priceColor = _info.State switch
		{
			CardState.TooExpensive => new Color(1f, 0.4f, 0.35f),
			CardState.Owned => new Color(0.6f, 0.75f, 0.6f),
			_ => new Color(0.55f, 1f, 0.55f)
		};

		var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		box.AddChild(top);
		top.AddChild(Text(_info.Title, 28, Colors.White, true));
		top.AddChild(Text(_info.Price, 28, priceColor, false, HorizontalAlignment.Right));

		if (_info.Subtitle != "" || _info.Badge != "")
		{
			var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
			box.AddChild(row);
			row.AddChild(Text(_info.Subtitle, 20, new Color(0.65f, 0.7f, 0.78f), true));
			if (_info.Badge != "")
			{
				Color badgeColor = _info.State == CardState.TooExpensive
					? new Color(1f, 0.45f, 0.4f)
					: new Color(1f, 0.85f, 0.4f);
				row.AddChild(Text(_info.Badge, 20, badgeColor, false, HorizontalAlignment.Right));
			}
		}

		foreach (CardBar bar in _info.Bars)
		{
			var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
			row.AddThemeConstantOverride("separation", 10);
			box.AddChild(row);

			Label name = Text(bar.Label, 20, new Color(0.8f, 0.82f, 0.86f));
			name.CustomMinimumSize = new Vector2(180f, 0f);
			row.AddChild(name);

			row.AddChild(new StatBar
			{
				Value = bar.Value,
				SizeFlagsHorizontal = SizeFlags.ExpandFill,
				SizeFlagsVertical = SizeFlags.ShrinkCenter,
				CustomMinimumSize = new Vector2(0f, 12f),
				MouseFilter = MouseFilterEnum.Ignore
			});
		}

		foreach (string line in _info.Lines)
		{
			box.AddChild(Text(line, 20, new Color(0.7f, 0.74f, 0.8f)));
		}
	}

	private static Label Text(string text, int size, Color color, bool expand = false,
		HorizontalAlignment align = HorizontalAlignment.Left)
	{
		var label = new Label
		{
			Text = text,
			HorizontalAlignment = align,
			ClipText = true,
			MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = expand ? SizeFlags.ExpandFill : SizeFlags.Fill
		};
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}
}
