using System.Collections.Generic;
using Godot;
using Tactical5v5.Player;

namespace Tactical5v5.Weapons;

// Hitscan-трассировка с затуханием урона, зонами попадания и пробитием стен.
public static class Ballistics
{
	// Физические слои: 1 — world, 4 — hitbox.
	public const uint WorldMask = 1;
	public const uint HitboxMask = 8;

	public const int MaxWallPenetrations = 4;
	// 500 юнитов CS ≈ 12.7 м.
	public const float FalloffUnit = 12.7f;
	public const float PlayerPenetrationMul = 0.9f;

	// Возвращает точку, где закончился путь пули (для трассера).
	public static Vector3 Trace(
		PhysicsDirectSpaceState3D space,
		Vector3 origin,
		Vector3 dir,
		WeaponData weapon,
		Node attacker,
		Godot.Collections.Array<Rid> exclude,
		List<HitReport> reports,
		List<Vector3> wallImpacts)
	{
		var excl = exclude.Duplicate();

		float damage = weapon.Damage;
		float travelled = 0f;
		Vector3 from = origin;
		Vector3 end = origin + dir * weapon.Range;
		int penetrations = 0;

		for (int iteration = 0; iteration < 16; iteration++)
		{
			float remaining = weapon.Range - travelled;
			if (remaining <= 0.01f)
			{
				break;
			}

			var query = PhysicsRayQueryParameters3D.Create(from, from + dir * remaining, WorldMask | HitboxMask);
			query.CollideWithAreas = true;
			query.CollideWithBodies = true;
			query.Exclude = excl;

			var hit = space.IntersectRay(query);
			if (hit.Count == 0)
			{
				end = from + dir * remaining;
				break;
			}

			Vector3 point = hit["position"].AsVector3();
			travelled += from.DistanceTo(point);
			end = point;
			GodotObject collider = hit["collider"].AsGodotObject();

			if (collider is Hitbox hitbox)
			{
				if (hitbox.Health == null)
				{
					excl.Add(hitbox.GetRid());
					from = point + dir * 0.02f;
					continue;
				}

				float falloff = Mathf.Pow(weapon.RangeModifier, travelled / FalloffUnit);
				float dealt = damage * falloff * HitZones.Multiplier(hitbox.Zone);

				HitReport report = hitbox.Health.ApplyHit(dealt, hitbox.Zone, weapon.ArmorRatio, attacker, weapon.Id);
				report.Point = point;
				if (report.Damage > 0 || report.Killed)
				{
					reports.Add(report);
				}

				if (hitbox.Health.Rig != null)
				{
					foreach (Rid rid in hitbox.Health.Rig.GetRids())
					{
						excl.Add(rid);
					}
				}
				else
				{
					excl.Add(hitbox.GetRid());
				}

				damage *= PlayerPenetrationMul;
				from = point + dir * 0.02f;
				continue;
			}

			// Стена.
			wallImpacts.Add(point);
			if (penetrations >= MaxWallPenetrations || weapon.PenetrationDepth <= 0.01f)
			{
				break;
			}

			float thickness = MeasureThickness(space, point, dir, weapon.PenetrationDepth, excl);
			if (thickness < 0f)
			{
				break;
			}

			penetrations++;
			damage *= weapon.WallDamageMul * (1f - 0.5f * thickness / weapon.PenetrationDepth);
			travelled += thickness;
			if (damage < 1f)
			{
				break;
			}

			from = point + dir * (thickness + 0.03f);
			end = from;
		}

		return end;
	}

	// Толщина стены: обратный луч из точки за стеной находит выходную грань.
	// Возвращает -1, если стена толще maxDepth (или выхода нет).
	private static float MeasureThickness(
		PhysicsDirectSpaceState3D space,
		Vector3 entry,
		Vector3 dir,
		float maxDepth,
		Godot.Collections.Array<Rid> excl)
	{
		Vector3 far = entry + dir * maxDepth;
		var query = PhysicsRayQueryParameters3D.Create(far, entry + dir * 0.005f, WorldMask);
		query.CollideWithAreas = false;
		query.CollideWithBodies = true;
		query.Exclude = excl;

		var hit = space.IntersectRay(query);
		if (hit.Count == 0)
		{
			return -1f;
		}

		Vector3 exit = hit["position"].AsVector3();
		return entry.DistanceTo(exit);
	}
}
