using System.Collections.Generic;
using System.Text;
using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.UI;

// Лента текстовой рации: показывает реплики своей команды.
public partial class RadioFeed : Control
{
	private const int MaxLines = 5;
	private const float LineSeconds = 9f;

	private static float Now => Time.GetTicksMsec() / 1000f;

	private TeamId _team;
	private bool _subscribed;
	private Label _label;
	private readonly List<(string text, float time)> _lines = new List<(string text, float time)>();

	public void Init(TeamId team)
	{
		_team = team;
		if (!_subscribed)
		{
			RadioChat.Message += OnMessage;
			_subscribed = true;
		}
	}

	public override void _ExitTree()
	{
		if (_subscribed)
		{
			RadioChat.Message -= OnMessage;
			_subscribed = false;
		}
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;

		_label = new Label
		{
			Position = new Vector2(260f, 150f),
			MouseFilter = MouseFilterEnum.Ignore
		};
		_label.AddThemeFontSizeOverride("font_size", 22);
		_label.AddThemeColorOverride("font_color", new Color(0.75f, 0.9f, 1f));
		_label.AddThemeColorOverride("font_outline_color", Colors.Black);
		_label.AddThemeConstantOverride("outline_size", 6);
		AddChild(_label);
	}

	public override void _Process(double delta)
	{
		float now = Now;
		_lines.RemoveAll(l => now - l.time > LineSeconds);

		var sb = new StringBuilder();
		foreach (var line in _lines)
		{
			sb.AppendLine(line.text);
		}

		_label.Text = sb.ToString();
	}

	private void OnMessage(RadioMessage message)
	{
		if (message.Team != _team)
		{
			return;
		}

		_lines.Add(($"[рация] {message.From.Name}: {message.Text}", Now));
		while (_lines.Count > MaxLines)
		{
			_lines.RemoveAt(0);
		}
	}
}
