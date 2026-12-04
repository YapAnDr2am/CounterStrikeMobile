using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Weapons;

// Генератор паттернов отдачи. Результат детерминирован: одинаковые параметры дают одинаковый паттерн.
// Смещения накопленные, в градусах: X — вправо, Y — вверх. Элемент [0] всегда (0, 0).
public static class RecoilPattern
{
	public static List<Vector2> Generate(
		int shots, float climb, float climbShots, float sway, float period, float jitter, int seed)
	{
		shots = Mathf.Clamp(shots, 1, 200);
		var list = new List<Vector2>(shots) { Vector2.Zero };
		if (shots < 2)
		{
			return list;
		}

		var rnd = new System.Random(seed);
		float phaseA = (float)rnd.NextDouble() * Mathf.Tau;
		float phaseB = (float)rnd.NextDouble() * Mathf.Tau;
		float p = Mathf.Max(2f, period);
		float k = Mathf.Max(0.5f, climbShots) / 2.3f;
		float rampLength = Mathf.Max(2f, climbShots * 0.8f);
		float driftLimit = Mathf.Abs(sway) * 0.5f;
		float drift = 0f;

		for (int i = 1; i < shots; i++)
		{
			// Быстрый подъём, затем плато с лёгким ползучим ростом.
			float y = climb * (1f - Mathf.Exp(-i / k)) + climb * 0.015f * (i / (float)shots);

			float wave = Mathf.Sin(Mathf.Tau * i / p + phaseA)
				+ 0.45f * Mathf.Sin(Mathf.Tau * i / (p * 0.43f) + phaseB);

			drift += ((float)rnd.NextDouble() * 2f - 1f) * jitter;
			drift = Mathf.Clamp(drift, -driftLimit, driftLimit);

			float ramp = Mathf.Clamp(i / rampLength, 0f, 1f);
			float x = (sway * wave / 1.45f + drift) * ramp;

			list.Add(new Vector2(x, y));
		}

		return list;
	}
}
