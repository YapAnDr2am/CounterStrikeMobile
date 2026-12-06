using Godot;
using Tactical5v5.Core;
using Tactical5v5.Models;
using Tactical5v5.Player;

namespace Tactical5v5.Weapons;

public enum ZoneKind
{
	Smoke,
	Fire,
	Decoy
}

// Зона после гранаты: дымовая завеса, огонь или обманка (звуки выстрелов).
public partial class GrenadeZone : Node3D
{
	private MatchManager _match;
	private Node3D _thrower;
	private GrenadeData _data;
	private ZoneKind _kind;
	private bool _setup;
	private float _life;
	private float _tick;
	private object _smokeToken;
	private Node3D _mesh;
	private AudioStreamPlayer3D _sfx;
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();

	public static GrenadeZone Create(
		Node parent, MatchManager match, Node3D thrower, GrenadeData data, ZoneKind kind, Vector3 position)
	{
		var zone = new GrenadeZone { _match = match, _thrower = thrower, _data = data, _kind = kind };
		parent.AddChild(zone);
		zone.GlobalPosition = position;
		return zone;
	}

	public override void _Ready()
	{
		AddToGroup(GrenadeEffects.LiveGroup);
		_rng.Randomize();
	}

	public override void _ExitTree()
	{
		GrenadeEffects.RemoveSmoke(_smokeToken);
	}

	// Позиция выставляется после AddChild, поэтому построение откладывается до первого кадра.
	private void Setup()
	{
		_setup = true;
		float r = Mathf.Max(0.5f, _data.Radius);

		switch (_kind)
		{
			case ZoneKind.Smoke:
				_mesh = EffectModels.Smoke(r, _data.Duration);
				AddChild(_mesh);
				_smokeToken = GrenadeEffects.AddSmoke(GlobalPosition, r);
				break;

			case ZoneKind.Fire:
				_mesh = EffectModels.Fire(r, _data.Duration);
				AddChild(_mesh);
				break;

			case ZoneKind.Decoy:
				_mesh = EquipmentModels.Grenade(_data);
				_mesh.Position = new Vector3(0f, 0.02f, 0f);
				AddChild(_mesh);
				_sfx = new AudioStreamPlayer3D
				{
					UnitSize = 10f,
					MaxDistance = Mathf.Max(10f, _data.SoundRadius),
					VolumeDb = -3f
				};
				AddChild(_sfx);
				break;
		}
	}

	public override void _Process(double delta)
	{
		if (!_setup)
		{
			Setup();
		}

		float dt = (float)delta;
		_life += dt;
		if (_life >= Mathf.Max(0.5f, _data.Duration))
		{
			QueueFree();
			return;
		}

		switch (_kind)
		{
			case ZoneKind.Smoke:
				break;

			case ZoneKind.Fire:
				_tick -= dt;
				if (_tick <= 0f)
				{
					_tick = 0.5f;
					BurnTick();
				}

				break;

			case ZoneKind.Decoy:
				_tick -= dt;
				if (_tick <= 0f)
				{
					_tick = _rng.RandfRange(0.25f, 0.6f);
					_sfx.Stream = ProceduralSfx.Shot(0.6f);
					_sfx.PitchScale = _rng.RandfRange(0.9f, 1.05f);
					_sfx.Play();
					SoundBus.Emit(GlobalPosition, _data.SoundRadius, SoundKind.Shot, _thrower);
				}

				break;
		}
	}

	private void BurnTick()
	{
		if (_match == null)
		{
			return;
		}

		float damage = _data.DamagePerSecond * 0.5f;
		foreach (PlayerSlot p in _match.Players)
		{
			if (!p.Alive)
			{
				continue;
			}

			Vector3 d = p.Position - GlobalPosition;
			if (new Vector2(d.X, d.Z).Length() > _data.Radius || Mathf.Abs(d.Y) > 2.5f)
			{
				continue;
			}

			p.Actor.Health.ApplyHit(damage, HitZone.Legs, _data.ArmorRatio, _thrower, _data.Id);
		}
	}
}
