using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Economy;

// Когда разрешена закупка. Единое место для меню, передачи оружия и ботов.
public static class BuyWindow
{
	public static bool IsOpen(MatchManager match)
	{
		if (match == null)
		{
			return false;
		}

		return match.Phase == MatchPhase.Freeze
			|| (match.Phase == MatchPhase.Live && match.LiveElapsed <= EconomyConfig.ExtraBuyTime);
	}

	public static float TimeLeft(MatchManager match)
	{
		if (match == null)
		{
			return 0f;
		}

		if (match.Phase == MatchPhase.Freeze)
		{
			return match.PhaseTimeLeft;
		}

		if (match.Phase == MatchPhase.Live)
		{
			return Mathf.Max(0f, EconomyConfig.ExtraBuyTime - match.LiveElapsed);
		}

		return 0f;
	}
}
