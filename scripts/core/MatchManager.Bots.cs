using System;
using Godot;
using Tactical5v5.Player;

namespace Tactical5v5.Core;

// Расширение MatchManager для ботов: поиск слота по телу и замена исполнителя слота.
public partial class MatchManager
{
	public PlayerSlot SlotOfBody(Node body)
	{
		if (body == null)
		{
			return null;
		}

		return _byBody.TryGetValue(body, out PlayerSlot slot) ? slot : null;
	}

	// Передаёт слот другому исполнителю (например, бот занимает место вышедшего игрока).
	public void ReplaceActor(PlayerSlot slot, IMatchActor newActor, bool isBot)
	{
		if (slot == null || newActor == null)
		{
			return;
		}

		IMatchActor old = slot.Actor;
		if (old != null)
		{
			if (old.Body != null)
			{
				_byBody.Remove(old.Body);
			}

			for (int i = _subscriptions.Count - 1; i >= 0; i--)
			{
				if (_subscriptions[i].health == old.Health)
				{
					if (GodotObject.IsInstanceValid(_subscriptions[i].health))
					{
						_subscriptions[i].health.Damaged -= _subscriptions[i].handler;
					}

					_subscriptions.RemoveAt(i);
				}
			}
		}

		slot.Actor = newActor;
		slot.IsBot = isBot;
		_byBody[newActor.Body] = slot;

		Action<HitReport> handler = report => OnDamaged(slot, report);
		newActor.Health.Damaged += handler;
		_subscriptions.Add((newActor.Health, handler));
	}
}
