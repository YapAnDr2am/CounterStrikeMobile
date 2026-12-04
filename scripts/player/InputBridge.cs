using System;
using Godot;

namespace Tactical5v5.Player;

// Единая точка чтения мобильного управления.
// Игровой код подписывается на события в _Ready и ОБЯЗАТЕЛЬНО отписывается в _ExitTree.
public static class InputBridge
{
	private static readonly bool[] Down = new bool[Enum.GetValues<ControlAction>().Length];
	private static Vector2 _look;
	private static Vector2 _move;

	public static ControlSettings Settings { get; set; } = ControlSettings.CreateDefault();

	// Закупка (фаза заморозки): нельзя двигаться и прыгать.
	public static bool MoveLocked { get; set; }
	// Закупка (фаза заморозки): нельзя стрелять.
	public static bool FireLocked { get; set; }
	// Открыто полноэкранное меню (закупка): игровой ввод отключён целиком.
	public static bool UiBlocked { get; set; }

	// X: вправо (+1), Y: вперёд (+1). Длина вектора 0..1.
	public static Vector2 Move
	{
		get => (MoveLocked || UiBlocked) ? Vector2.Zero : _move;
		set => _move = value;
	}

	public static event Action<ControlAction> ActionPressed;
	public static event Action<ControlAction> ActionReleased;

	public static bool IsDown(ControlAction action)
	{
		return Down[(int)action];
	}

	public static bool Fire =>
		!FireLocked && !UiBlocked && (IsDown(ControlAction.FireLeft) || IsDown(ControlAction.FireRight));
	public static bool Aiming => IsDown(ControlAction.Aim);
	public static bool Crouching => IsDown(ControlAction.Crouch);
	public static bool ScoreboardHeld => IsDown(ControlAction.Scoreboard);

	public static void Press(ControlAction action)
	{
		if (UiBlocked)
		{
			return;
		}

		if (MoveLocked && action == ControlAction.Jump)
		{
			return;
		}

		if (IsToggle(action))
		{
			SetState(action, !Down[(int)action]);
			return;
		}

		SetState(action, true);
	}

	public static void Release(ControlAction action)
	{
		if (IsToggle(action))
		{
			return;
		}

		SetState(action, false);
	}

	// Накопить поворот в радианах: X — вправо, Y — вверх.
	public static void AddLook(Vector2 radians)
	{
		if (UiBlocked)
		{
			return;
		}

		_look += radians;
	}

	// Забрать накопленный поворот (радианы: X — вправо, Y — вверх).
	public static Vector2 ConsumeLook()
	{
		Vector2 result = _look;
		_look = Vector2.Zero;
		return result;
	}

	public static void ReleaseAll()
	{
		for (int i = 0; i < Down.Length; i++)
		{
			SetState((ControlAction)i, false);
		}

		_move = Vector2.Zero;
		_look = Vector2.Zero;
	}

	private static bool IsToggle(ControlAction action)
	{
		return (action == ControlAction.Aim && Settings.AimToggle)
			|| (action == ControlAction.Crouch && Settings.CrouchToggle);
	}

	private static void SetState(ControlAction action, bool value)
	{
		int index = (int)action;
		if (Down[index] == value)
		{
			return;
		}

		Down[index] = value;
		if (value)
		{
			ActionPressed?.Invoke(action);
		}
		else
		{
			ActionReleased?.Invoke(action);
		}
	}
}
