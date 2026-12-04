using Godot;
using Tactical5v5.Economy;

namespace Tactical5v5.Core;

// Участник матча: человек или бот. Деньги, статистика и снаряжение живут здесь, а не в узле игрока.
public sealed class PlayerSlot
{
	public int Id;
	public string Name = "";
	public TeamId Team;
	public bool IsBot;

	public int Money;
	public int Kills;
	public int Deaths;
	// Пережил ли прошлый раунд (тогда снаряжение сохраняется).
	public bool Survived;

	public Loadout Loadout = new Loadout();
	public IMatchActor Actor;

	public bool Alive => Actor != null && Actor.Health != null && Actor.Health.Alive;
	public Vector3 Position => Actor.Body.GlobalPosition;
}
