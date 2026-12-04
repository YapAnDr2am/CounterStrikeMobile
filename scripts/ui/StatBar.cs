using Godot;

namespace Tactical5v5.UI;

// Маленькая полоска характеристики для карточки.
public partial class StatBar : Control
{
	private float _value;

	public Color Fill { get; set; } = new Color(0.45f, 0.75f, 1f);

	public float Value
	{
		get => _value;
		set
		{
			_value = Mathf.Clamp(value, 0f, 1f);
			QueueRedraw();
		}
	}

	public override void _Draw()
	{
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(1f, 1f, 1f, 0.10f));
		DrawRect(new Rect2(0f, 0f, Size.X * _value, Size.Y), Fill);
	}
}
