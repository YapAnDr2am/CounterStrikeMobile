using System;

namespace Tactical5v5.Core;

public readonly struct RadioMessage
{
	public readonly PlayerSlot From;
	public readonly TeamId Team;
	public readonly string Text;

	public RadioMessage(PlayerSlot from, TeamId team, string text)
	{
		From = from;
		Team = team;
		Text = text;
	}
}

// Шина текстовых реплик рации. Подписчик обязан отписаться в _ExitTree.
public static class RadioChat
{
	public static event Action<RadioMessage> Message;

	public static void Send(PlayerSlot from, string text)
	{
		if (from == null || string.IsNullOrEmpty(text))
		{
			return;
		}

		Message?.Invoke(new RadioMessage(from, from.Team, text));
	}
}
