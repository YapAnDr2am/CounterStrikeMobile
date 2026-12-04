using System;
using System.Collections.Generic;
using Godot;

namespace Tactical5v5.Weapons;

// Тот, кого можно ослепить светошумовой (игрок, бот).
public interface IBlindable
{
	void Blind(float seconds);
}

// Общее состояние эффектов гранат: дымы (закрывают обзор ботам) и ослепление игрока.
public static class GrenadeEffects
{
	public const string LiveGroup = "grenade_live";

	private sealed class Smoke
	{
		public Vector3 Center;
		public float Radius;
	}

	private static readonly List<Smoke> Smokes = new List<Smoke>();

	public static event Action<float> LocalFlashed;

	public static void RaiseLocalFlashed(float seconds)
	{
		LocalFlashed?.Invoke(seconds);
	}

	public static object AddSmoke(Vector3 center, float radius)
	{
		var smoke = new Smoke { Center = center, Radius = radius };
		Smokes.Add(smoke);
		return smoke;
	}

	public static void RemoveSmoke(object token)
	{
		if (token is Smoke smoke)
		{
			Smokes.Remove(smoke);
		}
	}

	// Пересекает ли отрезок a-b облако дыма.
	public static bool SmokeBlocks(Vector3 a, Vector3 b)
	{
		Vector3 ab = b - a;
		float len2 = ab.LengthSquared();

		foreach (Smoke s in Smokes)
		{
			float t = len2 < 0.0001f ? 0f : Mathf.Clamp((s.Center - a).Dot(ab) / len2, 0f, 1f);
			Vector3 p = a + ab * t;
			if (p.DistanceTo(s.Center) < s.Radius * 0.9f)
			{
				return true;
			}
		}

		return false;
	}

	// Убрать все летящие гранаты и зоны (начало раунда).
	public static void ClearAll(SceneTree tree)
	{
		if (tree == null)
		{
			return;
		}

		foreach (Node n in tree.GetNodesInGroup(LiveGroup))
		{
			n.QueueFree();
		}

		Smokes.Clear();
	}
}
