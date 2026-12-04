using Godot;
using Tactical5v5.Weapons;

namespace Tactical5v5.UI;

// Белая вспышка поверх экрана, когда игрока ослепила светошумовая.
public partial class FlashOverlay : ColorRect
{
	private float _time;

	public override void _EnterTree()
	{
		GrenadeEffects.LocalFlashed += OnFlashed;
	}

	public override void _ExitTree()
	{
		GrenadeEffects.LocalFlashed -= OnFlashed;
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
		Color = new Color(1f, 1f, 1f, 0f);
	}

	private void OnFlashed(float seconds)
	{
		_time = Mathf.Max(_time, seconds);
	}

	public override void _Process(double delta)
	{
		if (_time <= 0f)
		{
			if (Color.A > 0f)
			{
				Color = new Color(1f, 1f, 1f, 0f);
			}

			return;
		}

		_time = Mathf.Max(0f, _time - (float)delta);
		float alpha = _time > 1.2f ? 1f : _time / 1.2f;
		Color = new Color(1f, 1f, 1f, alpha);
	}
}
