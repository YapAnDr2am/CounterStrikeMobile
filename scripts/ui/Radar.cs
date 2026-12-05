using Godot;
using Tactical5v5.Core;
using Tactical5v5.Player;

namespace Tactical5v5.UI;

// Радар (слева сверху) и полная карта по тапу. Init вызывать до или после AddChild.
public partial class Radar : Control
{
	private MatchManager _match;
	private PlayerSlot _local;
	private PlayerController _player;
	private RadarTracker _tracker;
	private RadarView _mini;
	private RadarView _full;
	private bool _built;

	public void Init(MatchManager match, PlayerSlot local, PlayerController player)
	{
		_match = match;
		_local = local;
		_player = player;

		if (IsInsideTree())
		{
			Build();
		}
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;

		if (_match != null)
		{
			Build();
		}
	}

	private void Build()
	{
		if (_built)
		{
			return;
		}

		_built = true;
		_tracker = new RadarTracker(_match, _local, _player);

		_mini = new RadarView
		{
			Full = false,
			AnchorLeft = 0f,
			AnchorTop = 0f,
			AnchorRight = 0f,
			AnchorBottom = 0f,
			OffsetLeft = 24f,
			OffsetTop = 150f,
			OffsetRight = 234f,
			OffsetBottom = 360f
		};
		_mini.Setup(_match, _local, _player, _tracker);
		AddChild(_mini);

		_full = new RadarView
		{
			Full = true,
			Visible = false,
			AnchorLeft = 0.18f,
			AnchorTop = 0.06f,
			AnchorRight = 0.82f,
			AnchorBottom = 0.94f
		};
		_full.Setup(_match, _local, _player, _tracker);
		AddChild(_full);

		_mini.Tapped += () => _full.Visible = !_full.Visible;
		_full.Tapped += () => _full.Visible = false;
	}

	public override void _Process(double delta)
	{
		_tracker?.Update((float)delta);
	}
}
