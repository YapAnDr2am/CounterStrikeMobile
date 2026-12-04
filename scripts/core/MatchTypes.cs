using Godot;
using Tactical5v5.Economy;
using Tactical5v5.Player;

namespace Tactical5v5.Core;

// Команда (не сторона): стороны T и CT меняются местами, команды остаются.
public enum TeamId
{
	A = 0,
	B = 1
}

public enum RoundEndReason
{
	None,
	TerroristsEliminated,
	CounterTerroristsEliminated,
	BombExploded,
	BombDefused,
	TimeExpired
}

public readonly struct SpawnPoint
{
	public readonly Vector3 Position;
	public readonly float Yaw;

	public SpawnPoint(Vector3 position, float yaw)
	{
		Position = position;
		Yaw = yaw;
	}
}

public sealed class RoundPayout
{
	public TeamId Winner;
	public TeamSide WinnerSide;
	public RoundEndReason Reason;
	public int WinAmount;
	public int LossAmount;
	public int PlantBonus;
}

// Всё, что нужно MatchManager от игрока или бота. Бот в следующих промтах реализует тот же интерфейс.
public interface IMatchActor
{
	Node3D Body { get; }
	PlayerHealth Health { get; }
	// Игрок удерживает кнопку «использовать» (закладка и обезвреживание).
	bool WantsUse { get; }
	// Игрок стоит на месте (закладка и обезвреживание требуют неподвижности).
	bool IsStill { get; }
	void Respawn(Vector3 position, float yaw);
	void ApplyLoadout(Loadout loadout);
	void SetFrozen(bool frozen);
}

public static class TeamIdUtil
{
	public static TeamId Other(TeamId team)
	{
		return team == TeamId.A ? TeamId.B : TeamId.A;
	}
}

public static class MatchText
{
	public static string Reason(RoundEndReason reason)
	{
		return reason switch
		{
			RoundEndReason.TerroristsEliminated => "Атака уничтожена",
			RoundEndReason.CounterTerroristsEliminated => "Защита уничтожена",
			RoundEndReason.BombExploded => "Бомба взорвалась",
			RoundEndReason.BombDefused => "Бомба обезврежена",
			RoundEndReason.TimeExpired => "Время вышло",
			_ => ""
		};
	}

	public static string Side(TeamSide side)
	{
		return side switch
		{
			TeamSide.T => "Атака",
			TeamSide.CT => "Защита",
			_ => "-"
		};
	}

	public static string Clock(float seconds)
	{
		int t = Mathf.CeilToInt(Mathf.Max(0f, seconds));
		return $"{t / 60}:{t % 60:00}";
	}
}
