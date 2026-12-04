using Godot;

namespace Tactical5v5.Core;

// Звуки, синтезируемые в коде. Внешние аудиофайлы не нужны, все звуки оригинальные.
public static class ProceduralSfx
{
	private const int Rate = 22050;

	private static readonly AudioStreamWav[] Steps = new AudioStreamWav[3];
	private static readonly AudioStreamWav[] Shots = new AudioStreamWav[4];
	private static AudioStreamWav _landing;
	private static AudioStreamWav _click;

	public static AudioStreamWav Footstep(int variant)
	{
		int i = Mathf.Abs(variant) % Steps.Length;
		Steps[i] ??= Build(0.11f, 100 + i * 7, 0.12f + 0.02f * i, 38f, 3.0f, 0f, 0f, 1f);
		return Steps[i];
	}

	public static AudioStreamWav Landing()
	{
		_landing ??= Build(0.18f, 777, 0.09f, 22f, 3.6f, 60f, 0.5f, 26f);
		return _landing;
	}

	public static AudioStreamWav Click()
	{
		_click ??= Build(0.05f, 4242, 0.9f, 80f, 0.6f, 0f, 0f, 1f);
		return _click;
	}

	// weight: 0 — лёгкий пистолет, 1 — тяжёлая снайперская.
	public static AudioStreamWav Shot(float weight)
	{
		int b = Mathf.Clamp(Mathf.RoundToInt(weight * 3f), 0, 3);
		Shots[b] ??= Build(
			0.16f + 0.08f * b,
			9000 + b,
			0.70f - 0.12f * b,
			22f - 3f * b,
			1.0f,
			90f - 12f * b,
			0.6f,
			24f - 3f * b);
		return Shots[b];
	}

	private static AudioStreamWav Build(float seconds, int seed, float cutoff, float decay,
		float noiseGain, float toneHz, float toneGain, float toneDecay)
	{
		int n = (int)(seconds * Rate);
		var rnd = new System.Random(seed);
		var data = new byte[n * 2];
		float lp = 0f;

		for (int i = 0; i < n; i++)
		{
			float t = i / (float)Rate;
			float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
			lp += cutoff * (noise - lp);

			float s = lp * noiseGain * Mathf.Exp(-t * decay);
			if (toneHz > 0f)
			{
				s += Mathf.Sin(Mathf.Tau * toneHz * t) * toneGain * Mathf.Exp(-t * toneDecay);
			}

			short v = (short)Mathf.Clamp(s * 32767f, -32767f, 32767f);
			data[i * 2] = (byte)(v & 0xFF);
			data[i * 2 + 1] = (byte)((v >> 8) & 0xFF);
		}

		return new AudioStreamWav
		{
			Format = AudioStreamWav.FormatEnum.Format16Bits,
			MixRate = Rate,
			Stereo = false,
			Data = data
		};
	}
}
