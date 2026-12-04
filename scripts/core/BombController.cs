using System;
using Godot;
using Tactical5v5.Economy;

namespace Tactical5v5.Core;

public enum BombState
{
	Inactive,
	Carried,
	Dropped,
	Planting,
	Planted,
	Defused,
	Exploded
}

// Бомба: ношение, выпадение, закладка на точке, таймер, обезвреживание, взрыв.
// Игрок и бот управляют ей одинаково: через IMatchActor.WantsUse и IMatchActor.IsStill.
public partial class BombController : Node3D
{
	public event Action<PlayerSlot, BombSite> PlantCompleted;
	public event Action<PlayerSlot> DefuseCompleted;
	public event Action Detonated;

	private MatchManager _match;
	private MeshInstance3D _mesh;
	private StandardMaterial3D _material;
	private AudioStreamPlayer3D _beep;
	private float _time;
	private float _beepTimer;
	private float _dropGrace;

	public BombState State { get; private set; } = BombState.Inactive;
	public PlayerSlot Carrier { get; private set; }
	public PlayerSlot Planter { get; private set; }
	public PlayerSlot Defuser { get; private set; }
	public BombSite Site { get; private set; }
	// Секунды, прошедшие с начала закладки или обезвреживания.
	public float Progress { get; private set; }
	public float TimeLeft { get; private set; } = 40f;

	public bool IsPlanted => State == BombState.Planted;
	public bool IsPlanting => State == BombState.Planting;
	public bool IsDefusing => State == BombState.Planted && Defuser != null;

	public float Progress01
	{
		get
		{
			if (State == BombState.Planting)
			{
				return Mathf.Clamp(Progress / EconomyConfig.PlantTime, 0f, 1f);
			}

			if (IsDefusing)
			{
				return Mathf.Clamp(Progress / DefuseDuration(Defuser), 0f, 1f);
			}

			return 0f;
		}
	}

	public void Setup(MatchManager match)
	{
		_match = match;
	}

	public override void _Ready()
	{
		_material = new StandardMaterial3D { AlbedoColor = new Color(0.2f, 0.2f, 0.22f), Roughness = 0.7f };
		_mesh = new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = new Vector3(0.32f, 0.14f, 0.22f) },
			MaterialOverride = _material,
			Position = new Vector3(0f, 0.07f, 0f),
			Visible = false
		};
		AddChild(_mesh);

		_beep = new AudioStreamPlayer3D
		{
			Stream = ProceduralSfx.Click(),
			MaxDistance = 60f,
			UnitSize = 10f,
			PitchScale = 1.8f,
			VolumeDb = 0f
		};
		AddChild(_beep);
	}

	public void Reset()
	{
		State = BombState.Inactive;
		Carrier = null;
		Planter = null;
		Defuser = null;
		Site = null;
		Progress = 0f;
		TimeLeft = EconomyConfig.BombTimer;
		_beepTimer = 0f;
		if (_mesh != null)
		{
			_mesh.Visible = false;
		}
	}

	public void GiveTo(PlayerSlot slot)
	{
		Carrier = slot;
		Planter = null;
		State = BombState.Carried;
		Progress = 0f;
	}

	public void Drop(Vector3 position)
	{
		if (State != BombState.Carried && State != BombState.Planting)
		{
			return;
		}

		Carrier = null;
		Planter = null;
		Progress = 0f;
		State = BombState.Dropped;
		GlobalPosition = position;
		_dropGrace = 0.8f;
		_match?.Say("Бомба выпала");
	}

	// Подсказка для HUD: что можно сделать игроку прямо сейчас.
	public string HintFor(PlayerSlot slot)
	{
		if (_match == null || slot == null || !slot.Alive || _match.Phase != MatchPhase.Live)
		{
			return "";
		}

		TeamSide side = _match.SideOf(slot.Team);

		if (side == TeamSide.T && Carrier == slot && (State == BombState.Carried || State == BombState.Planting))
		{
			BombSite site = FindSite(slot.Position);
			return site != null
				? $"Удерживайте USE: установить бомбу ({site.SiteName})"
				: "У вас бомба: идите на точку";
		}

		if (side == TeamSide.CT && State == BombState.Planted
			&& Near(slot.Position, EconomyConfig.DefuseReach * 1.6f))
		{
			return Defuser == slot ? "Обезвреживание..." : "Удерживайте USE: обезвредить";
		}

		return "";
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		UpdateVisual(dt);

		if (_match == null || _match.Phase != MatchPhase.Live)
		{
			return;
		}

		switch (State)
		{
			case BombState.Carried:
				TickCarried();
				break;
			case BombState.Planting:
				TickPlanting(dt);
				break;
			case BombState.Dropped:
				TickDropped(dt);
				break;
			case BombState.Planted:
				TickPlanted(dt);
				break;
		}
	}

	// ---------- Состояния ----------

	private void TickCarried()
	{
		PlayerSlot c = Carrier;
		if (c == null || !c.Alive || !c.Actor.WantsUse || !c.Actor.IsStill)
		{
			return;
		}

		BombSite site = FindSite(c.Position);
		if (site == null)
		{
			return;
		}

		State = BombState.Planting;
		Planter = c;
		Site = site;
		Progress = 0f;
		SoundBus.Emit(c.Position, 22f, SoundKind.BombPlant, c.Actor.Body);
	}

	private void TickPlanting(float dt)
	{
		PlayerSlot p = Planter;
		bool ok = p != null && p.Alive && p.Actor.WantsUse && p.Actor.IsStill
			&& Site != null && Site.Contains(p.Position);

		if (!ok)
		{
			State = BombState.Carried;
			Planter = null;
			Progress = 0f;
			return;
		}

		Progress += dt;
		if (Progress >= EconomyConfig.PlantTime)
		{
			CompletePlant();
		}
	}

	private void CompletePlant()
	{
		PlayerSlot planter = Planter;
		GlobalPosition = planter.Position;
		State = BombState.Planted;
		Carrier = null;
		Defuser = null;
		Progress = 0f;
		TimeLeft = EconomyConfig.BombTimer;
		_beepTimer = 0.5f;
		PlantCompleted?.Invoke(planter, Site);
	}

	private void TickDropped(float dt)
	{
		_dropGrace = Mathf.Max(0f, _dropGrace - dt);
		if (_dropGrace > 0f)
		{
			return;
		}

		foreach (PlayerSlot s in _match.Players)
		{
			if (s.Alive && _match.SideOf(s.Team) == TeamSide.T && Near(s.Position, EconomyConfig.PickupRadius))
			{
				GiveTo(s);
				_match.Say("Бомба поднята");
				return;
			}
		}
	}

	private void TickPlanted(float dt)
	{
		TimeLeft -= dt;
		if (TimeLeft <= 0f)
		{
			TimeLeft = 0f;
			State = BombState.Exploded;
			Defuser = null;
			Progress = 0f;
			Detonated?.Invoke();
			return;
		}

		if (Defuser != null)
		{
			if (!CanDefuse(Defuser))
			{
				Defuser = null;
				Progress = 0f;
			}
			else
			{
				Progress += dt;
				if (Progress >= DefuseDuration(Defuser))
				{
					PlayerSlot done = Defuser;
					State = BombState.Defused;
					Defuser = null;
					Progress = 0f;
					DefuseCompleted?.Invoke(done);
					return;
				}
			}
		}

		if (Defuser == null)
		{
			foreach (PlayerSlot s in _match.Players)
			{
				if (CanDefuse(s))
				{
					Defuser = s;
					Progress = 0f;
					SoundBus.Emit(GlobalPosition, 18f, SoundKind.BombDefuse, s.Actor.Body);
					break;
				}
			}
		}

		TickBeep(dt);
	}

	private void TickBeep(float dt)
	{
		_beepTimer -= dt;
		if (_beepTimer > 0f)
		{
			return;
		}

		float fraction = 1f - TimeLeft / EconomyConfig.BombTimer;
		_beepTimer = Mathf.Lerp(1.0f, 0.12f, fraction * fraction);
		_beep.Play();
		SoundBus.Emit(GlobalPosition, 30f, SoundKind.BombBeep, this);
	}

	// ---------- Вспомогательное ----------

	private bool CanDefuse(PlayerSlot s)
	{
		return s != null && s.Alive
			&& _match.SideOf(s.Team) == TeamSide.CT
			&& s.Actor.WantsUse
			&& s.Actor.IsStill
			&& Near(s.Position, EconomyConfig.DefuseReach);
	}

	private bool Near(Vector3 p, float radius)
	{
		Vector3 b = GlobalPosition;
		float dx = p.X - b.X;
		float dz = p.Z - b.Z;
		return dx * dx + dz * dz <= radius * radius && Mathf.Abs(p.Y - b.Y) < 1.5f;
	}

	private BombSite FindSite(Vector3 point)
	{
		foreach (Node n in GetTree().GetNodesInGroup(BombSite.Group))
		{
			if (n is BombSite site && site.Contains(point))
			{
				return site;
			}
		}

		return null;
	}

	private static float DefuseDuration(PlayerSlot slot)
	{
		if (slot != null && slot.Loadout.DefuseKit)
		{
			return KitTime();
		}

		return WeaponDb.DefuseTimeBase;
	}

	private static float KitTime()
	{
		foreach (GearData g in WeaponDb.Gear)
		{
			if (g.Kind == GearData.KindDefuseKit && g.DefuseTime > 0f)
			{
				return g.DefuseTime;
			}
		}

		return 5f;
	}

	private void UpdateVisual(float dt)
	{
		_time += dt;

		bool show = State == BombState.Dropped || State == BombState.Planting
			|| State == BombState.Planted || State == BombState.Defused;
		_mesh.Visible = show;

		if (State == BombState.Planting && Planter != null)
		{
			GlobalPosition = Planter.Position;
		}

		if (State == BombState.Planted)
		{
			float fraction = 1f - TimeLeft / EconomyConfig.BombTimer;
			bool on = Mathf.Sin(_time * (6f + 14f * fraction)) > 0.3f;
			_material.AlbedoColor = on ? new Color(1f, 0.15f, 0.1f) : new Color(0.2f, 0.2f, 0.22f);
		}
		else if (State == BombState.Defused)
		{
			_material.AlbedoColor = new Color(0.3f, 0.7f, 0.3f);
		}
		else
		{
			_material.AlbedoColor = new Color(0.2f, 0.2f, 0.22f);
		}
	}
}
