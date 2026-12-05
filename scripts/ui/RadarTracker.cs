using System.Collections.Generic;
using Godot;
using Tactical5v5.Bots;
using Tactical5v5.Core;
using Tactical5v5.Player;
using Tactical5v5.Weapons;

namespace Tactical5v5.UI;

// Какие враги сейчас замечены вами или союзными ботами. Проверка раз в 0.2 с, чтобы не грузить телефон.
public sealed class RadarTracker
{
	private const double Memory = 1.2;

	private static double Now => Time.GetTicksMsec() / 1000.0;

	private readonly MatchManager _match;
	private readonly PlayerSlot _local;
	private readonly PlayerController _player;
	private readonly Dictionary<PlayerSlot, double> _seen = new Dictionary<PlayerSlot, double>();
	private float _timer;

	public RadarTracker(MatchManager match, PlayerSlot local, PlayerController player)
	{
		_match = match;
		_local = local;
		_player = player;
	}

	public bool IsSpotted(PlayerSlot enemy)
	{
		return _seen.TryGetValue(enemy, out double time) && Now - time < Memory;
	}

	public void Update(float dt)
	{
		_timer -= dt;
		if (_timer > 0f)
		{
			return;
		}

		_timer = 0.2f;

		if (_match.Phase != MatchPhase.Live)
		{
			_seen.Clear();
			return;
		}

		foreach (PlayerSlot enemy in _match.Players)
		{
			if (enemy.Team == _local.Team || !enemy.Alive)
			{
				continue;
			}

			bool seen = LocalSees(enemy);
			if (!seen)
			{
				foreach (PlayerSlot mate in _match.Players)
				{
					if (mate == _local || mate.Team != _local.Team || !mate.Alive)
					{
						continue;
					}

					if (mate.Actor is BotController bot && bot.CanSee(enemy, out Vector3 _))
					{
						seen = true;
						break;
					}
				}
			}

			if (seen)
			{
				_seen[enemy] = Now;
			}
		}
	}

	private bool LocalSees(PlayerSlot enemy)
	{
		if (!_local.Alive || !GodotObject.IsInstanceValid(_player))
		{
			return false;
		}

		Vector3 eye = _player.Cam.GlobalPosition;
		Vector3 chest = enemy.Position + Vector3.Up * 1.1f;
		Vector3 to = chest - eye;
		float distance = to.Length();
		if (distance > 80f || distance < 0.1f)
		{
			return false;
		}

		Vector3 forward = -_player.Cam.GlobalTransform.Basis.Z;
		if (forward.Dot(to / distance) < 0.4f)
		{
			return false;
		}

		if (GrenadeEffects.SmokeBlocks(eye, chest))
		{
			return false;
		}

		var query = PhysicsRayQueryParameters3D.Create(eye, chest, 1);
		query.CollideWithAreas = false;
		return _player.GetWorld3D().DirectSpaceState.IntersectRay(query).Count == 0;
	}
}
