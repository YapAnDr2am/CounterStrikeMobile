using System.Collections.Generic;
using Godot;
using Tactical5v5.Core;
using Tactical5v5.Economy;
using Tactical5v5.Weapons;

namespace Tactical5v5.Bots;

public enum BotState
{
	Idle,
	Objective,
	Investigate,
	Combat,
	Hunt,
	Plant,
	Defuse,
	Pickup,
	Cover,
	Save,
	Throw
}

// Принятие решений бота: бой, цели раунда (закладка, обезвреживание, удержание точки),
// реакция на звук, гранаты, реплики рации. Вызывается из BotController каждый физический тик.
public sealed class BotBrain
{
	private static readonly Dictionary<string, double> TeamSayUntil = new Dictionary<string, double>();
	private static double Now => Time.GetTicksMsec() / 1000.0;

	private readonly BotController _c;
	private readonly MatchManager _m;
	private readonly PlayerSlot _slot;
	private readonly RandomNumberGenerator _rng = new RandomNumberGenerator();
	private readonly List<BombSite> _sites = new List<BombSite>();
	private readonly Dictionary<string, double> _sayUntil = new Dictionary<string, double>();

	private BotSkill S => _c.Skill;

	public BotState State { get; private set; } = BotState.Idle;

	private float _time;
	private float _thinkTimer;

	// Бой.
	private PlayerSlot _target;
	private bool _seenNow;
	private float _acquire;
	private bool _headRoll;
	private float _lostFor;
	private Vector3 _lastSeenPos;
	private float _strafeTimer;
	private float _strafeDir = 1f;
	private bool _moving;
	private int _burstCount;
	private int _lastShots;
	private float _burstPause;

	// Звук.
	private bool _investigate;
	private Vector3 _investPos;
	private float _investTimer;
	private bool _hasHeard;
	private Vector3 _heardPos;
	private float _heardAt;

	// Цели раунда.
	private BombSite _assigned;
	private Vector3 _spawn;
	private bool _hasHold;
	private Vector3 _hold;
	private Vector3 _holdCenter;
	private float _holdTimer;
	private float _sweepPhase;
	private bool _hasPlantSpot;
	private Vector3 _plantSpot;

	// Гранаты.
	private GrenadeData _pending;
	private Vector3 _pendingPoint;
	private float _throwTimer;
	private float _nextNade;
	private float _nadeCheck;
	private bool _rushAfterFlash;
	private bool _usedSmoke;

	public BotBrain(BotController controller, MatchManager match, PlayerSlot slot)
	{
		_c = controller;
		_m = match;
		_slot = slot;
		_rng.Randomize();
	}

	public void Plan(BombSite site)
	{
		_assigned = site;
	}

	public void OnRespawn()
	{
		_target = null;
		_seenNow = false;
		_acquire = 0f;
		_lostFor = 0f;
		_investigate = false;
		_hasHeard = false;
		_hasHold = false;
		_hasPlantSpot = false;
		_usedSmoke = false;
		_throwTimer = 0f;
		_nextNade = _time + _rng.RandfRange(4f, 10f);
		_burstCount = 0;
		_burstPause = 0f;
		_lastShots = _c.ShotCounter;
		_spawn = _c.GlobalPosition;
		_sweepPhase = _rng.Randf() * Mathf.Tau;
		State = BotState.Idle;

		_sites.Clear();
		foreach (Node n in _c.GetTree().GetNodesInGroup(BombSite.Group))
		{
			if (n is BombSite site)
			{
				_sites.Add(site);
			}
		}
	}

	public void OnBlinded()
	{
		_seenNow = false;
	}

	public void OnDeath()
	{
		Say("died", _c.GlobalPosition, 5f, true);
		_target = null;
		_seenNow = false;
		State = BotState.Idle;
	}

	// ---------- Главный тик ----------

	public void Tick(float dt)
	{
		if (_m.Phase != MatchPhase.Live)
		{
			State = BotState.Idle;
			return;
		}

		_time += dt;
		Perceive(dt);

		if (UpdateCombat(dt))
		{
			return;
		}

		if (HandleGrenades(dt))
		{
			return;
		}

		if (HandleInvestigate(dt))
		{
			return;
		}

		if (_m.SideOf(_slot.Team) == TeamSide.T)
		{
			ObjectiveT(dt);
		}
		else
		{
			ObjectiveCT(dt);
		}
	}

	private void SetState(BotState state)
	{
		State = state;
	}

	private static float Flat(Vector3 a, Vector3 b)
	{
		return new Vector2(a.X - b.X, a.Z - b.Z).Length();
	}

	// ---------- Восприятие ----------

	private void Perceive(float dt)
	{
		_thinkTimer -= dt;
		if (_thinkTimer > 0f)
		{
			return;
		}

		_thinkTimer = S.ThinkInterval * _rng.RandfRange(0.8f, 1.2f);

		PlayerSlot best = null;
		float bestDist = float.MaxValue;
		foreach (PlayerSlot p in _m.Players)
		{
			if (p.Team == _slot.Team || !p.Alive)
			{
				continue;
			}

			if (!_c.CanSee(p, out Vector3 _))
			{
				continue;
			}

			float d = _c.GlobalPosition.DistanceTo(p.Position);
			if (d < bestDist)
			{
				bestDist = d;
				best = p;
			}
		}

		if (best == null)
		{
			_seenNow = false;
			return;
		}

		bool fresh = _target != best || !_seenNow;
		if (_target != best)
		{
			_target = best;
			_acquire = Mathf.Max(0.05f, S.Reaction + _rng.RandfRange(-S.ReactionJitter, S.ReactionJitter));
			_headRoll = _rng.Randf() < S.HeadChance;
			_burstCount = 0;
		}
		else if (!_seenNow)
		{
			_acquire = Mathf.Max(_acquire, S.Reaction * 0.5f);
		}

		_seenNow = true;
		_lastSeenPos = best.Position;
		_lostFor = 0f;

		if (fresh)
		{
			Say("enemy_spotted", _lastSeenPos, 8f);
			BroadcastEnemy(_lastSeenPos);
		}
	}

	// ---------- Бой ----------

	private bool Committed()
	{
		BombController b = _m.Bomb;
		if (State != BotState.Defuse || !b.IsDefusing || b.Defuser != _slot)
		{
			return false;
		}

		float remaining = DefuseNeeded(_slot) * (1f - b.Progress01);
		return b.TimeLeft - remaining < 3f;
	}

	private bool UpdateCombat(float dt)
	{
		if (_target != null && !_target.Alive)
		{
			Say("enemy_down", _target.Position, 10f);
			_target = null;
			_seenNow = false;
			_lostFor = 0f;
			_burstCount = 0;
		}

		if (_target == null || Committed())
		{
			return false;
		}

		if (_seenNow)
		{
			SetState(BotState.Combat);
			_throwTimer = 0f;

			Vector3 aim = _target.Position + Vector3.Up * (_headRoll ? 1.62f : 1.1f);
			_c.AimAt(aim);

			if (_acquire > 0f)
			{
				_acquire -= dt;
				return true;
			}

			StrafeLogic(dt);
			FireLogic(dt);
			return true;
		}

		_lostFor += dt;
		if (_lostFor >= S.LoseTrack)
		{
			_target = null;
			return false;
		}

		SetState(BotState.Hunt);
		if (HandleGrenades(dt))
		{
			return true;
		}

		if (Flat(_c.GlobalPosition, _lastSeenPos) > 2.5f)
		{
			_c.GoTo(_lastSeenPos, S.StrafeMode == 2 ? 0.52f : 1f, 2f);
		}

		_c.Face(_lastSeenPos + Vector3.Up * 1.4f);
		return true;
	}

	private void FireLogic(float dt)
	{
		int shots = _c.ShotCounter;
		if (shots != _lastShots)
		{
			_burstCount += shots - _lastShots;
			_lastShots = shots;
		}

		WeaponData w = _c.CurrentWeapon;
		if (w != null && w.Auto && _burstCount >= S.Burst)
		{
			_burstCount = 0;
			_burstPause = S.BurstPause * _rng.RandfRange(0.7f, 1.3f);
		}

		if (_burstPause > 0f)
		{
			_burstPause -= dt;
			return;
		}

		// Сложные боты останавливаются, чтобы стрелять точно.
		if (S.StrafeMode == 2 && _moving)
		{
			return;
		}

		_c.WantFire = true;
	}

	private void StrafeLogic(float dt)
	{
		WeaponData w = _c.CurrentWeapon;
		if (S.StrafeMode == 0 || (w != null && w.ZoomFov > 0f))
		{
			_moving = false;
			return;
		}

		_strafeTimer -= dt;
		if (_strafeTimer <= 0f)
		{
			_strafeDir = _rng.Randf() < 0.5f ? -1f : 1f;
			if (S.StrafeMode == 2)
			{
				_moving = !_moving;
				_strafeTimer = _moving ? _rng.RandfRange(0.35f, 0.6f) : _rng.RandfRange(0.25f, 0.5f);
			}
			else
			{
				_moving = true;
				_strafeTimer = _rng.RandfRange(0.5f, 1.2f);
			}
		}

		_c.SetStrafe(_moving ? _strafeDir : 0f);
	}

	// ---------- Звук ----------

	public void OnSound(Vector3 pos, float radius, SoundKind kind, Node source)
	{
		if (!_c.Alive || _m.Phase != MatchPhase.Live || kind == SoundKind.BombBeep)
		{
			return;
		}

		PlayerSlot src = _m.SlotOfBody(source);
		if (src == _slot || (src != null && src.Team == _slot.Team))
		{
			return;
		}

		float dist = _c.GlobalPosition.DistanceTo(pos);
		if (dist > radius * S.Hearing)
		{
			return;
		}

		_heardPos = pos;
		_heardAt = _time;
		_hasHeard = true;

		if ((_target != null && _seenNow) || !ShouldInvestigate(pos) || _rng.Randf() > S.Investigate)
		{
			return;
		}

		_investigate = true;
		_investPos = pos;
		_investTimer = 8f;
		Say("heard", pos, 12f);
	}

	public void OnCallout(Vector3 pos)
	{
		if (!_c.Alive || _m.Phase != MatchPhase.Live || _target != null)
		{
			return;
		}

		if (_c.GlobalPosition.DistanceTo(pos) > 45f)
		{
			return;
		}

		_heardPos = pos;
		_heardAt = _time;
		_hasHeard = true;

		if (ShouldInvestigate(pos) && _rng.Randf() < S.Investigate * 0.7f)
		{
			_investigate = true;
			_investPos = pos;
			_investTimer = 8f;
		}
	}

	private bool ShouldInvestigate(Vector3 pos)
	{
		if (State == BotState.Plant || State == BotState.Defuse)
		{
			return false;
		}

		BombController b = _m.Bomb;
		if (_m.SideOf(_slot.Team) == TeamSide.T)
		{
			if (b.Carrier == _slot)
			{
				return false;
			}

			return !b.IsPlanted || Flat(_c.GlobalPosition, pos) < 14f;
		}

		if (b.IsPlanted)
		{
			return false;
		}

		BombSite site = ChooseSite();
		return site == null || Flat(site.GlobalPosition, pos) < site.Radius * 3.5f;
	}

	private bool HandleInvestigate(float dt)
	{
		if (!_investigate)
		{
			return false;
		}

		_investTimer -= dt;
		float dist = Flat(_c.GlobalPosition, _investPos);
		if (_investTimer <= 0f || dist < 2f)
		{
			_investigate = false;
			return false;
		}

		SetState(BotState.Investigate);
		_c.GoTo(_investPos, dist < 14f && S.StrafeMode > 0 ? 0.5f : 1f, 1.5f);
		return true;
	}

	private void BroadcastEnemy(Vector3 pos)
	{
		foreach (PlayerSlot p in _m.Players)
		{
			if (p != _slot && p.Team == _slot.Team && p.Alive && p.Actor is BotController b && b.Brain != null)
			{
				b.Brain.OnCallout(pos);
			}
		}
	}

	// ---------- Гранаты ----------

	private bool HandleGrenades(float dt)
	{
		if (_throwTimer > 0f)
		{
			SetState(BotState.Throw);
			_c.Face(_pendingPoint);
			_throwTimer -= dt;
			if (_throwTimer <= 0f)
			{
				_c.ThrowGrenade(_pending, _pendingPoint);
				_nextNade = _time + _rng.RandfRange(2.5f, 5f);
				if (_pending != null && _pending.Type == GrenadeData.Flash && _rushAfterFlash)
				{
					_investigate = true;
					_investPos = _pendingPoint;
					_investTimer = 6f;
				}

				_rushAfterFlash = false;
			}

			return true;
		}

		if (_time < _nextNade || S.Grenade <= 0.01f || _slot.Loadout.Grenades.Count == 0)
		{
			return false;
		}

		_nadeCheck -= dt;
		if (_nadeCheck > 0f)
		{
			return false;
		}

		_nadeCheck = 0.5f;
		if (_rng.Randf() > S.Grenade)
		{
			return false;
		}

		if (!PickGrenade(out GrenadeData g, out Vector3 point))
		{
			return false;
		}

		_pending = g;
		_pendingPoint = point;
		_throwTimer = 0.45f;

		switch (g.Type)
		{
			case GrenadeData.Flash:
				Say("flash_out", point, 6f);
				break;
			case GrenadeData.Smoke:
				Say("smoke_out", point, 6f);
				break;
			case GrenadeData.Decoy:
				Say("decoy_out", point, 8f);
				break;
			default:
				Say("grenade_out", point, 6f);
				break;
		}

		return true;
	}

	private GrenadeData Have(string type)
	{
		foreach (string id in _slot.Loadout.Grenades)
		{
			GrenadeData g = WeaponDb.GetGrenade(id);
			if (g != null && g.Type == type)
			{
				return g;
			}
		}

		return null;
	}

	private bool PickGrenade(out GrenadeData grenade, out Vector3 point)
	{
		grenade = null;
		point = Vector3.Zero;

		if (State == BotState.Plant || State == BotState.Defuse)
		{
			return false;
		}

		BombController bomb = _m.Bomb;
		TeamSide side = _m.SideOf(_slot.Team);
		Vector3 me = _c.GlobalPosition;

		// Атака: огонь на бомбу, пока её обезвреживают.
		if (side == TeamSide.T && bomb.IsDefusing)
		{
			GrenadeData fire = Have(GrenadeData.Fire);
			if (fire != null && Flat(me, bomb.GlobalPosition) < 26f)
			{
				grenade = fire;
				point = bomb.GlobalPosition;
				return true;
			}
		}

		// Дым: на точку перед закладкой или на бомбу перед обезвреживанием.
		GrenadeData smoke = Have(GrenadeData.Smoke);
		if (smoke != null && !_usedSmoke)
		{
			if (side == TeamSide.T && !bomb.IsPlanted)
			{
				BombSite site = ChooseSite();
				if (site != null)
				{
					float d = Flat(me, site.GlobalPosition);
					if (d >= 13f && d <= 24f)
					{
						_usedSmoke = true;
						grenade = smoke;
						point = site.GlobalPosition + Vector3.Up * 0.5f;
						return true;
					}
				}
			}
			else if (side == TeamSide.CT && bomb.IsPlanted && !bomb.IsDefusing && _m.AliveCount(TeamSide.T) > 0)
			{
				float d = Flat(me, bomb.GlobalPosition);
				if (d >= 12f && d <= 22f)
				{
					_usedSmoke = true;
					grenade = smoke;
					point = bomb.GlobalPosition + Vector3.Up * 0.5f;
					return true;
				}
			}
		}

		// По известной позиции врага: светошумовая, осколочная, огонь.
		bool hasEnemyPos = false;
		Vector3 enemyPos = Vector3.Zero;
		if (_target != null && !_seenNow && _lostFor < 4f)
		{
			enemyPos = _lastSeenPos;
			hasEnemyPos = true;
		}
		else if (_hasHeard && _time - _heardAt < 4f)
		{
			enemyPos = _heardPos;
			hasEnemyPos = true;
		}

		if (hasEnemyPos)
		{
			float d = Flat(me, enemyPos);
			GrenadeData flash = Have(GrenadeData.Flash);
			if (flash != null && d >= 6f && d <= 22f && S.Grenade > 0.4f)
			{
				_rushAfterFlash = true;
				grenade = flash;
				point = enemyPos + Vector3.Up * 1.2f;
				return true;
			}

			GrenadeData frag = Have(GrenadeData.Frag);
			if (frag != null && d >= 8f && d <= 26f)
			{
				grenade = frag;
				point = enemyPos;
				return true;
			}

			GrenadeData fire = Have(GrenadeData.Fire);
			if (fire != null && side == TeamSide.CT && d >= 8f && d <= 24f)
			{
				grenade = fire;
				point = enemyPos;
				return true;
			}
		}

		// Обманка на другую точку в начале раунда.
		GrenadeData decoy = Have(GrenadeData.Decoy);
		if (decoy != null && side == TeamSide.T && bomb.Carrier != _slot
			&& _m.LiveElapsed > 4f && _m.LiveElapsed < 25f)
		{
			BombSite mine = ChooseSite();
			foreach (BombSite other in _sites)
			{
				if (other != mine && Flat(me, other.GlobalPosition) <= 45f)
				{
					grenade = decoy;
					point = other.GlobalPosition;
					return true;
				}
			}
		}

		return false;
	}

	// ---------- Цели раунда ----------

	private BombSite ChooseSite()
	{
		if (_assigned != null && GodotObject.IsInstanceValid(_assigned))
		{
			return _assigned;
		}

		BombSite best = null;
		float bestDist = float.MaxValue;
		foreach (BombSite s in _sites)
		{
			float d = Flat(_c.GlobalPosition, s.GlobalPosition);
			if (d < bestDist)
			{
				bestDist = d;
				best = s;
			}
		}

		return best;
	}

	private Vector3 PlantSpot(BombSite site)
	{
		if (!_hasPlantSpot)
		{
			_hasPlantSpot = true;
			float a = _rng.Randf() * Mathf.Tau;
			float r = _rng.RandfRange(0f, site.Radius * 0.35f);
			_plantSpot = _c.SnapToNav(site.GlobalPosition + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
		}

		return _plantSpot;
	}

	// Идёт на позицию вокруг center и осматривает угол. lookAway: смотреть от lookTarget, иначе на него.
	private void HoldAt(float dt, Vector3 center, float minR, float maxR, Vector3 lookTarget, bool lookAway)
	{
		if (!_hasHold || _holdCenter.DistanceTo(center) > 0.5f)
		{
			_hasHold = true;
			_holdCenter = center;
			float a = _rng.Randf() * Mathf.Tau;
			float r = _rng.RandfRange(minR, maxR);
			_hold = _c.SnapToNav(center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
			_holdTimer = _rng.RandfRange(14f, 26f);
		}

		float dist = Flat(_c.GlobalPosition, _hold);
		if (dist > 1.2f)
		{
			bool quiet = dist < 9f && S.StrafeMode > 0 && _m.RoundTimeLeft > 25f;
			_c.GoTo(_hold, quiet ? 0.5f : 1f, 1.0f);
			return;
		}

		Vector3 dir = lookAway ? _hold - lookTarget : lookTarget - _hold;
		dir.Y = 0f;
		dir = dir.LengthSquared() < 0.01f ? Vector3.Forward : dir.Normalized();
		dir = dir.Rotated(Vector3.Up, Mathf.Sin(_time * 0.6f + _sweepPhase) * 0.6f);
		_c.Face(_hold + dir * 12f + Vector3.Up * 1.5f);

		_holdTimer -= dt;
		if (_holdTimer <= 0f && S.StrafeMode > 0)
		{
			_hasHold = false;
		}
	}

	private void ObjectiveT(float dt)
	{
		BombController bomb = _m.Bomb;
		BombSite site = ChooseSite();
		Vector3 me = _c.GlobalPosition;

		if (bomb.IsPlanted)
		{
			Vector3 bp = bomb.GlobalPosition;
			SetState(BotState.Objective);
			if (bomb.IsDefusing)
			{
				Say("defuse_alert", bp, 8f);
				_c.GoTo(bp, 1f, 5f);
				_c.Face(bp + Vector3.Up);
				return;
			}

			HoldAt(dt, bp, 4f, 9f, bp, false);
			return;
		}

		if (bomb.Carrier == _slot && (bomb.State == BombState.Carried || bomb.State == BombState.Planting))
		{
			if (site == null)
			{
				return;
			}

			if (Flat(me, site.GlobalPosition) <= site.Radius * 0.75f && site.Contains(me))
			{
				SetState(BotState.Plant);
				Say("planting", null, 20f);
				_c.UseHeld = true;
				_c.Face(site.GlobalPosition + Vector3.Up * 1.4f);
				return;
			}

			SetState(BotState.Objective);
			Say("going_plant", null, 25f);
			_c.GoTo(PlantSpot(site), 1f, 0.8f);
			return;
		}

		if (bomb.State == BombState.Dropped && IsClosestAttacker(bomb.GlobalPosition))
		{
			SetState(BotState.Pickup);
			Say("bomb_dropped", bomb.GlobalPosition, 15f);
			_c.GoTo(bomb.GlobalPosition, 1f, 0.5f);
			return;
		}

		if (site == null)
		{
			return;
		}

		SetState(BotState.Objective);
		HoldAt(dt, site.GlobalPosition, 1.5f, site.Radius * 0.8f, site.GlobalPosition, false);
	}

	private void ObjectiveCT(float dt)
	{
		BombController bomb = _m.Bomb;
		Vector3 me = _c.GlobalPosition;

		if (bomb.IsPlanted)
		{
			Vector3 bp = bomb.GlobalPosition;
			bool iDefuse = bomb.IsDefusing && bomb.Defuser == _slot;
			float travel = Flat(me, bp) / 5f;

			if (!iDefuse && bomb.TimeLeft < DefuseNeeded(_slot) + travel * 0.8f)
			{
				SetState(BotState.Save);
				Say("cant_defuse", null, 15f);
				HoldAt(dt, _spawn, 2f, 8f, bp, true);
				return;
			}

			if (bomb.IsDefusing && !iDefuse)
			{
				SetState(BotState.Cover);
				Say("cover_me", bp, 15f);
				HoldAt(dt, bp, 3f, 6f, bp, false);
				return;
			}

			SetState(BotState.Defuse);
			if (Flat(me, bp) <= EconomyConfig.DefuseReach * 0.7f)
			{
				Say("defusing", bp, 15f);
				_c.UseHeld = true;
				_c.Face(bp + Vector3.Up * 0.3f);
				return;
			}

			_c.GoTo(bp, 1f, EconomyConfig.DefuseReach * 0.5f);
			return;
		}

		BombSite site = ChooseSite();
		if (site == null)
		{
			return;
		}

		SetState(BotState.Objective);
		HoldAt(dt, site.GlobalPosition, 2f, site.Radius * 1.3f, _spawn, true);
	}

	private bool IsClosestAttacker(Vector3 point)
	{
		float mine = Flat(_c.GlobalPosition, point);
		foreach (PlayerSlot p in _m.Players)
		{
			if (p == _slot || p.Team != _slot.Team || !p.Alive || p.Actor is not BotController)
			{
				continue;
			}

			if (Flat(p.Position, point) < mine)
			{
				return false;
			}
		}

		return true;
	}

	private static float DefuseNeeded(PlayerSlot slot)
	{
		if (!slot.Loadout.DefuseKit)
		{
			return WeaponDb.DefuseTimeBase;
		}

		foreach (GearData g in WeaponDb.Gear)
		{
			if (g.Kind == GearData.KindDefuseKit && g.DefuseTime > 0f)
			{
				return g.DefuseTime;
			}
		}

		return 5f;
	}

	// ---------- Рация ----------

	public void Say(string category, Vector3? pos = null, float cooldown = 6f, bool force = false)
	{
		if (!force && !_c.Alive)
		{
			return;
		}

		double now = Now;
		if (_sayUntil.TryGetValue(category, out double until) && now < until)
		{
			return;
		}

		string key = (int)_slot.Team + category;
		if (TeamSayUntil.TryGetValue(key, out double teamUntil) && now < teamUntil)
		{
			return;
		}

		if (_rng.Randf() > S.Radio)
		{
			return;
		}

		string line = BotConfig.RadioLine(category, _rng);
		if (string.IsNullOrEmpty(line))
		{
			return;
		}

		if (line.Contains("{loc}"))
		{
			line = line.Replace("{loc}", _c.Describe(pos ?? _c.GlobalPosition));
		}

		_sayUntil[category] = now + cooldown;
		TeamSayUntil[key] = now + cooldown * 0.5;
		RadioChat.Send(_slot, line);
	}
}
