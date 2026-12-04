using Godot;
using Tactical5v5.Core;
using Tactical5v5.Player;

namespace Tactical5v5.Weapons;

// Летящая граната. Физика через RigidBody3D, эффект срабатывает по таймеру или (огонь) при ударе.
public partial class GrenadeProjectile : RigidBody3D
{
	private MatchManager _match;
	private Node3D _thrower;
	private GrenadeData _data;
	private float _fuse;
	private bool _done;
	private bool _pending;

	public static GrenadeProjectile Spawn(
		MatchManager match, Node3D thrower, GrenadeData data, Vector3 origin, Vector3 velocity)
	{
		var g = new GrenadeProjectile { _match = match, _thrower = thrower, _data = data, _fuse = data.Fuse };
		Node parent = thrower.GetParent() ?? thrower;
		parent.AddChild(g);
		g.GlobalPosition = origin;
		g.LinearVelocity = velocity;
		return g;
	}

	public override void _Ready()
	{
		AddToGroup(GrenadeEffects.LiveGroup);

		CollisionLayer = 16;
		CollisionMask = 1;
		Mass = 0.4f;
		LinearDamp = 0.05f;
		AngularDamp = 1.5f;
		PhysicsMaterialOverride = new PhysicsMaterial { Bounce = _data.Bounce, Friction = 0.7f };
		ContactMonitor = true;
		MaxContactsReported = 4;

		AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = 0.1f } });
		AddChild(new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = 0.1f, Height = 0.2f },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = ColorFor(_data.Type) },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});

		BodyEntered += OnBodyEntered;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_done || _data.Fuse <= 0f)
		{
			return;
		}

		_fuse -= (float)delta;
		if (_fuse <= 0f)
		{
			Detonate();
		}
	}

	private void OnBodyEntered(Node body)
	{
		// Зажигательная срабатывает при первом ударе.
		if (_data.Fuse > 0f || _done || _pending)
		{
			return;
		}

		_pending = true;
		CallDeferred(MethodName.Detonate);
	}

	public void Detonate()
	{
		if (_done)
		{
			return;
		}

		_done = true;
		Vector3 pos = GlobalPosition;
		Node parent = GetParent();
		SceneTree tree = GetTree();

		switch (_data.Type)
		{
			case GrenadeData.Frag:
				Explode(pos);
				Flash(parent, tree, pos, 1.2f, new Color(1f, 0.7f, 0.3f), 0.15f);
				PlayAt(parent, pos, ProceduralSfx.Shot(1f), 60f);
				SoundBus.Emit(pos, 60f, SoundKind.Shot, _thrower);
				break;

			case GrenadeData.Flash:
				BlindAll(pos);
				Flash(parent, tree, pos, 0.8f, Colors.White, 0.12f);
				PlayAt(parent, pos, ProceduralSfx.Shot(0.5f), 45f);
				SoundBus.Emit(pos, 45f, SoundKind.Shot, _thrower);
				break;

			case GrenadeData.Smoke:
				GrenadeZone.Create(parent, _match, _thrower, _data, ZoneKind.Smoke, pos + Vector3.Up * 1.2f);
				PlayAt(parent, pos, ProceduralSfx.Landing(), 25f);
				break;

			case GrenadeData.Fire:
				GrenadeZone.Create(parent, _match, _thrower, _data, ZoneKind.Fire, pos);
				PlayAt(parent, pos, ProceduralSfx.Landing(), 25f);
				break;

			case GrenadeData.Decoy:
				GrenadeZone.Create(parent, _match, _thrower, _data, ZoneKind.Decoy, pos);
				break;
		}

		QueueFree();
	}

	private void Explode(Vector3 pos)
	{
		Vector3 center = pos + Vector3.Up * 0.2f;
		foreach (PlayerSlot p in _match.Players)
		{
			if (!p.Alive)
			{
				continue;
			}

			Vector3 chest = p.Position + Vector3.Up * 1.0f;
			float dist = center.DistanceTo(chest);
			if (dist >= _data.Radius || !ClearLine(center, chest))
			{
				continue;
			}

			float damage = _data.DamageAt(dist);
			p.Actor.Health.ApplyHit(damage, HitZone.Body, _data.ArmorRatio, _thrower, _data.Id);
		}
	}

	private void BlindAll(Vector3 pos)
	{
		Vector3 center = pos + Vector3.Up * 0.2f;
		foreach (PlayerSlot p in _match.Players)
		{
			if (!p.Alive || p.Actor is not IBlindable blindable)
			{
				continue;
			}

			Vector3 eye = p.Position + Vector3.Up * 1.6f;
			float dist = center.DistanceTo(eye);
			if (dist > _data.EffectRadius || !ClearLine(center, eye))
			{
				continue;
			}

			Vector3 facing = -p.Actor.Body.GlobalTransform.Basis.Z;
			Vector3 toFlash = (center - eye).Normalized();
			// 1 — смотрит на вспышку, 0 — спиной.
			float look = Mathf.Clamp((facing.Dot(toFlash) + 1f) * 0.5f, 0f, 1f);
			float distFactor = 1f - dist / Mathf.Max(1f, _data.EffectRadius) * 0.6f;
			float seconds = Mathf.Lerp(_data.BlindMin, _data.BlindMax, look) * distFactor;
			blindable.Blind(seconds);
		}
	}

	private bool ClearLine(Vector3 a, Vector3 b)
	{
		PhysicsDirectSpaceState3D space = GetWorld3D().DirectSpaceState;
		var query = PhysicsRayQueryParameters3D.Create(a, b, 1);
		query.CollideWithAreas = false;
		return space.IntersectRay(query).Count == 0;
	}

	private static void Flash(Node parent, SceneTree tree, Vector3 pos, float radius, Color color, float seconds)
	{
		if (parent == null)
		{
			return;
		}

		var mesh = new MeshInstance3D
		{
			Mesh = new SphereMesh { Radius = radius, Height = radius * 2f },
			MaterialOverride = new StandardMaterial3D
			{
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
				AlbedoColor = color
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		};
		parent.AddChild(mesh);
		mesh.GlobalPosition = pos;

		tree.CreateTimer(seconds).Timeout += () =>
		{
			if (GodotObject.IsInstanceValid(mesh))
			{
				mesh.QueueFree();
			}
		};
	}

	private static void PlayAt(Node parent, Vector3 pos, AudioStreamWav stream, float maxDistance)
	{
		if (parent == null)
		{
			return;
		}

		var player = new AudioStreamPlayer3D
		{
			Stream = stream,
			MaxDistance = maxDistance,
			UnitSize = 10f,
			VolumeDb = -2f
		};
		parent.AddChild(player);
		player.GlobalPosition = pos;
		player.Finished += player.QueueFree;
		player.Play();
	}

	private static Color ColorFor(string type)
	{
		return type switch
		{
			GrenadeData.Frag => new Color(0.3f, 0.45f, 0.25f),
			GrenadeData.Flash => new Color(0.9f, 0.9f, 0.6f),
			GrenadeData.Smoke => new Color(0.6f, 0.65f, 0.7f),
			GrenadeData.Fire => new Color(0.9f, 0.4f, 0.15f),
			_ => new Color(0.4f, 0.4f, 0.45f)
		};
	}
}
