using Godot;

namespace Tactical5v5.Core;

public enum SoundKind
{
	Footstep,
	Landing,
	Jump,
	Shot,
	Reload,
	BombPlant,
	BombDefuse,
	BombBeep
}

// Шина звуковых событий. Боты подписываются и «слышат» всё, что попадает в радиус.
// Подписчик обязан отписаться в _ExitTree.
public static class SoundBus
{
	public static event System.Action<Vector3, float, SoundKind, Node> Emitted;

	public static void Emit(Vector3 position, float radius, SoundKind kind, Node source)
	{
		if (radius <= 0f)
		{
			return;
		}

		Emitted?.Invoke(position, radius, kind, source);
	}
}
