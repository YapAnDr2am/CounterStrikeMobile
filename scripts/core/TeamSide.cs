namespace Tactical5v5.Core;

public enum TeamSide
{
	Any = 0,
	T = 1,
	CT = 2
}

public static class TeamSideUtil
{
	public static TeamSide Parse(string text)
	{
		if (text == null)
		{
			return TeamSide.Any;
		}

		return text.Trim().ToUpperInvariant() switch
		{
			"T" => TeamSide.T,
			"CT" => TeamSide.CT,
			_ => TeamSide.Any
		};
	}

	// Предмет стороны itemSide доступен команде team.
	public static bool Allows(TeamSide itemSide, TeamSide team)
	{
		return itemSide == TeamSide.Any || team == TeamSide.Any || itemSide == team;
	}

	public static string Label(TeamSide side)
	{
		return side switch
		{
			TeamSide.T => "T",
			TeamSide.CT => "CT",
			_ => "все"
		};
	}
}
