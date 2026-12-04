using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;

namespace Tactical5v5.Player;

// Адаптер: мишень как участник матча. Нужен для проверки цикла раундов до появления ботов.
public sealed class DummyMatchActor : IMatchActor
{
	private readonly TargetDummy _dummy;

	// Тестовая сцена включает это, чтобы мишень с бомбой сама поставила её.
	public bool ForceUse;

	public DummyMatchActor(TargetDummy dummy)
	{
		_dummy = dummy;
	}

	public Node3D Body => _dummy;
	public PlayerHealth Health => _dummy.Health;
	public bool WantsUse => ForceUse;
	public bool IsStill => true;

	public void Respawn(Vector3 position, float yaw)
	{
		_dummy.RoundReset(position, yaw);
	}

	public void ApplyLoadout(Loadout loadout)
	{
		_dummy.Health.SetArmor(loadout.Armor, loadout.Helmet);
	}

	public void SetFrozen(bool frozen)
	{
	}
}
