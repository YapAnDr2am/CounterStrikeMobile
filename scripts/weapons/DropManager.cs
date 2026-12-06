using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Player;

namespace Tactical5v5.Weapons;

// Оружие на земле: падает со смертью владельца, подбирается кнопкой USE (игрок) или само (боты без основного).
public partial class DropManager : Node
{
	private const float PickupRadius = 1.7f;
	private const float ShowRadius = 4.5f;

	private MatchManager _match;
	private PlayerSlot _local;
	private readonly List<WeaponDrop> _drops = new List<WeaponDrop>();
	private float _botTimer;
	private bool _subscribed;

	public void Init(MatchManager match, PlayerSlot local)
	{
		_match = match;
		_local = local;
		match.Kill += OnKill;
		match.RoundStarted += OnRoundStarted;
		InputBridge.ActionPressed += OnAction;
		_subscribed = true;
	}

	public override void _ExitTree()
	{
		if (!_subscribed)
		{
			return;
		}

		InputBridge.ActionPressed -= OnAction;
		if (_match != null && GodotObject.IsInstanceValid(_match))
		{
			_match.Kill -= OnKill;
			_match.RoundStarted -= OnRoundStarted;
		}
	}

	public WeaponDrop Spawn(string weaponId, Vector3 position)
	{
		WeaponData w = WeaponDb.Get(weaponId);
		Node parent = _match?.GetParent();
		if (w == null || parent == null)
		{
			return null;
		}

		WeaponDrop drop = WeaponDrop.Spawn(parent, w, position);
		_drops.Add(drop);
		return drop;
	}

	private void OnKill(PlayerSlot killer, PlayerSlot victim, HitReport report, int reward)
	{
		Loadout l = victim.Loadout;
		string id = l.Primary;
		if (string.IsNullOrEmpty(id))
		{
			string def = EconomyConfig.DefaultPistol(_match.SideOf(victim.Team));
			if (!string.IsNullOrEmpty(l.Secondary) && l.Secondary != def)
			{
				id = l.Secondary;
			}
		}

		if (!string.IsNullOrEmpty(id))
		{
			Spawn(id, victim.Position);
		}
	}

	private void OnRoundStarted(int round)
	{
		foreach (WeaponDrop d in _drops)
		{
			if (GodotObject.IsInstanceValid(d))
			{
				d.QueueFree();
			}
		}

		_drops.Clear();
	}

	private void OnAction(ControlAction action)
	{
		if (action != ControlAction.Use || _local == null || !_local.Alive)
		{
			return;
		}

		WeaponDrop nearest = Nearest(_local.Position, PickupRadius);
		if (nearest != null)
		{
			TryPickup(_local, nearest);
		}
	}

	private WeaponDrop Nearest(Vector3 from, float radius)
	{
		WeaponDrop best = null;
		float bestDist = radius;
		foreach (WeaponDrop d in _drops)
		{
			if (!GodotObject.IsInstanceValid(d))
			{
				continue;
			}

			float dist = new Vector2(d.GlobalPosition.X - from.X, d.GlobalPosition.Z - from.Z).Length();
			if (dist < bestDist)
			{
				bestDist = dist;
				best = d;
			}
		}

		return best;
	}

	private void TryPickup(PlayerSlot slot, WeaponDrop drop)
	{
		WeaponData w = drop.Data;
		Loadout l = slot.Loadout;
		string old;

		if (w.Slot == 0)
		{
			old = l.Primary;
			l.Primary = w.Id;
		}
		else if (w.Slot == 1)
		{
			old = l.Secondary;
			l.Secondary = w.Id;
			if (old == EconomyConfig.DefaultPistol(_match.SideOf(slot.Team)))
			{
				old = null;
			}
		}
		else
		{
			return;
		}

		_drops.Remove(drop);
		drop.QueueFree();

		if (!string.IsNullOrEmpty(old))
		{
			Spawn(old, slot.Position + new Vector3(0.6f, 0f, 0.6f));
		}

		// ApplyLoadout выдаёт патроны заново: подобранное оружие приходит с полным магазином.
		slot.Actor.ApplyLoadout(l);
		if (slot == _local)
		{
			_match.Say($"Подобрано: {w.Name}");
		}
	}

	public override void _Process(double delta)
	{
		_drops.RemoveAll(d => !GodotObject.IsInstanceValid(d));

		WeaponDrop shown = _local != null && _local.Alive ? Nearest(_local.Position, ShowRadius) : null;
		foreach (WeaponDrop d in _drops)
		{
			d.Highlight = d == shown;
		}

		_botTimer -= (float)delta;
		if (_botTimer > 0f || _match == null || _match.Phase != MatchPhase.Live)
		{
			return;
		}

		_botTimer = 0.3f;
		foreach (PlayerSlot p in _match.Players)
		{
			if (!p.IsBot || !p.Alive || !string.IsNullOrEmpty(p.Loadout.Primary))
			{
				continue;
			}

			WeaponDrop d = Nearest(p.Position, PickupRadius * 0.8f);
			if (d != null && d.Data.Slot == 0)
			{
				TryPickup(p, d);
			}
		}
	}
}
