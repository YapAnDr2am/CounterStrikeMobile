using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Player;

// Адаптер: делает локального игрока участником матча.
public sealed class PlayerMatchActor : IMatchActor, IBlindable, ISideAware
{
	private readonly PlayerController _player;

	public PlayerMatchActor(PlayerController player)
	{
		_player = player;
	}

	public Node3D Body => _player;
	public PlayerHealth Health => _player.Health;
	public bool WantsUse => InputBridge.IsDown(ControlAction.Use);
	public bool IsStill => _player.HorizontalSpeed < 0.6f && _player.IsOnFloor();

	public void Respawn(Vector3 position, float yaw)
	{
		_player.Respawn(position, yaw);
	}

	public void ApplyLoadout(Loadout loadout)
	{
		_player.Gun.ResetLoadout(loadout.WeaponIds());
		_player.Health.SetArmor(loadout.Armor, loadout.Helmet);
	}

	public void SetFrozen(bool frozen)
	{
		InputBridge.MoveLocked = frozen;
		InputBridge.FireLocked = frozen;
	}

	public void Blind(float seconds)
	{
		GrenadeEffects.RaiseLocalFlashed(seconds);
	}

	public void SetSide(TeamSide side)
	{
		_player.View.SetSide(side);
	}
}
