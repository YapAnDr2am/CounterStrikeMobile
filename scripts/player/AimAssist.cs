using Godot;

namespace Tactical5v5.Player;

// Aim-assist: замедляет камеру на цели и подтягивает прицел, пока игрок стреляет или целится.
// Цели — любые Node3D из группы "aim_targets". Точка прицеливания: GlobalPosition + 1.4 м вверх.
// Проверки видимости (raycast) пока нет, её добавим вместе с игроком и картой.
public static class AimAssist
{
	public const string TargetGroup = "aim_targets";
	public const float AimPointHeight = 1.4f;

	// look: радианы (X — вправо, Y — вверх). Возвращает скорректированный поворот.
	public static Vector2 Apply(Camera3D camera, Vector2 look, float delta)
	{
		ControlSettings s = InputBridge.Settings;
		if (camera == null || !s.AimAssistEnabled || s.AimAssistStrength <= 0.01f)
		{
			return look;
		}

		SceneTree tree = camera.GetTree();
		if (tree == null)
		{
			return look;
		}

		float strength = s.AimAssistStrength;
		float cone = Mathf.DegToRad(3f + 7f * strength);
		Transform3D inverse = camera.GlobalTransform.AffineInverse();

		bool found = false;
		float bestScore = float.MaxValue;
		Vector2 bestError = Vector2.Zero;

		foreach (Node node in tree.GetNodesInGroup(TargetGroup))
		{
			if (node is not Node3D target || !target.IsVisibleInTree())
			{
				continue;
			}

			Vector3 local = inverse * (target.GlobalPosition + Vector3.Up * AimPointHeight);
			if (local.Z > -0.5f)
			{
				continue;
			}

			float flat = Mathf.Sqrt(local.X * local.X + local.Z * local.Z);
			float yawError = Mathf.Atan2(local.X, -local.Z);
			float pitchError = Mathf.Atan2(local.Y, flat);
			float bodySize = Mathf.Atan2(0.45f, flat);
			float score = new Vector2(yawError, pitchError).Length();

			if (score > cone + bodySize || score >= bestScore)
			{
				continue;
			}

			bestScore = score;
			bestError = new Vector2(yawError, pitchError);
			found = true;
		}

		if (!found)
		{
			return look;
		}

		// Трение: на цели камера двигается медленнее.
		look *= Mathf.Lerp(1f, 0.55f, strength);

		// Подтягивание: только при стрельбе или прицеливании.
		if (InputBridge.Fire || InputBridge.Aiming)
		{
			float pull = Mathf.Min(1f, strength * 5f * delta);
			look += bestError * pull;
		}

		return look;
	}
}
