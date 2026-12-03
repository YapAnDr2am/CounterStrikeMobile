using Godot;

namespace Tactical5v5.Core;

public partial class Main : Control
{
	public override void _Ready()
	{
		var label = new Label
		{
			Text = $"Tactical5v5 v{GameState.Version}\nBuild OK",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		label.SetAnchorsPreset(LayoutPreset.FullRect);
		label.AddThemeFontSizeOverride("font_size", 48);
		AddChild(label);
	}
}
