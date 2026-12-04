using Godot;

namespace Tactical5v5.Player;

// Зона попадания. Находится на слое «hitbox» (физический слой 4), луч оружия ищет именно её.
public partial class Hitbox : Area3D
{
	public HitZone Zone { get; set; }
	public PlayerHealth Health { get; set; }
}
