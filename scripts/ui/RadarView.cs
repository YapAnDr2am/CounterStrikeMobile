using Godot;
using Tactical5v5.Core;
using Tactical5v5.Maps;
using Tactical5v5.Player;

namespace Tactical5v5.UI;

// Рисует радар: маленький вращающийся (Full = false) или полную карту с севером наверху (Full = true).
public partial class RadarView : Control
{
	private const float MiniRange = 30f;

	public event System.Action Tapped;

	public bool Full { get; set; }

	private MatchManager _match;
	private PlayerSlot _local;
	private PlayerController _player;
	private RadarTracker _tracker;

	private Vector2 _origin;
	private Vector2 _center;
	private float _scale = 1f;
	private float _cos = 1f;
	private float _sin;

	public void Setup(MatchManager match, PlayerSlot local, PlayerController player, RadarTracker tracker)
	{
		_match = match;
		_local = local;
		_player = player;
		_tracker = tracker;
	}

	public override void _Ready()
	{
		ClipContents = true;
		MouseFilter = MouseFilterEnum.Stop;
		FocusMode = FocusModeEnum.None;
	}

	public override void _Process(double delta)
	{
		if (IsVisibleInTree())
		{
			QueueRedraw();
		}
	}

	public override void _GuiInput(InputEvent @event)
	{
		if (@event is InputEventMouseButton button
			&& button.ButtonIndex == MouseButton.Left
			&& button.Pressed)
		{
			Tapped?.Invoke();
			AcceptEvent();
		}
	}

	public override void _Draw()
	{
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.04f, 0.05f, 0.07f, Full ? 0.93f : 0.8f));

		MapData map = MapRegistry.Current;
		if (map == null || _match == null || _local == null || _player == null
			|| !GodotObject.IsInstanceValid(_player))
		{
			DrawBorder();
			return;
		}

		Prepare(map);
		Font font = ThemeDB.FallbackFont;

		// Пол и стены.
		Rect2 b = map.Bounds;
		DrawFootprint(b.Position.X, b.Position.Y, b.End.X, b.End.Y, new Color(0.16f, 0.18f, 0.22f));

		foreach (MapBox box in map.Boxes)
		{
			Color color = box.IsCrate ? new Color(0.36f, 0.34f, 0.3f) : new Color(0.5f, 0.52f, 0.58f);
			DrawFootprint(box.X1, box.Z1, box.X2, box.Z2, color);
		}

		// Точки закладки.
		foreach (MapSite site in map.Sites)
		{
			Vector2 v = ToView(site.Position.X, site.Position.Y);
			float r = site.Radius * _scale;
			DrawCircle(v, r, new Color(1f, 0.8f, 0.1f, 0.2f));
			DrawArc(v, r, 0f, Mathf.Tau, 32, new Color(1f, 0.8f, 0.1f, 0.8f), 2f, true);
			Label(font, v, site.Name, Full ? 34 : 26, new Color(1f, 0.9f, 0.4f));
		}

		if (Full)
		{
			foreach (MapCallout callout in map.Callouts)
			{
				Vector2 v = ToView(callout.Position.X, callout.Position.Y);
				Label(font, v + new Vector2(0f, 6f), callout.Name, 18, new Color(1f, 1f, 1f, 0.8f));
			}
		}

		DrawBomb();
		DrawPlayers();
		DrawLocal();

		if (Full)
		{
			DrawString(font, new Vector2(0f, 34f), map.Name, HorizontalAlignment.Center, Size.X, 28, Colors.White);
		}
		else
		{
			string place = MapRegistry.PlaceName(_player.GlobalPosition);
			if (place != "")
			{
				Label(font, new Vector2(Size.X * 0.5f, Size.Y - 14f), place, 20, new Color(1f, 1f, 1f, 0.9f));
			}
		}

		DrawBorder();
	}

	// ---------- Преобразование координат ----------

	private void Prepare(MapData map)
	{
		_center = Size * 0.5f;

		if (Full)
		{
			_origin = map.Center;
			_scale = Mathf.Min(
				(Size.X - 24f) / Mathf.Max(1f, map.Bounds.Size.X),
				(Size.Y - 24f) / Mathf.Max(1f, map.Bounds.Size.Y));
			_cos = 1f;
			_sin = 0f;
			return;
		}

		Vector3 p = _player.GlobalPosition;
		_origin = new Vector2(p.X, p.Z);
		_scale = Size.X * 0.5f / MiniRange;
		float yaw = _player.GlobalRotation.Y;
		_cos = Mathf.Cos(yaw);
		_sin = Mathf.Sin(yaw);
	}

	// Мини-радар вращается так, чтобы направление взгляда было вверх.
	private Vector2 ToView(float x, float z)
	{
		float dx = x - _origin.X;
		float dz = z - _origin.Y;
		float sx = dx * _cos - dz * _sin;
		float sy = dx * _sin + dz * _cos;
		return _center + new Vector2(sx, sy) * _scale;
	}

	private void DrawFootprint(float x1, float z1, float x2, float z2, Color color)
	{
		var points = new Vector2[]
		{
			ToView(x1, z1),
			ToView(x2, z1),
			ToView(x2, z2),
			ToView(x1, z2)
		};
		DrawColoredPolygon(points, color);
	}

	// ---------- Объекты ----------

	private void DrawBomb()
	{
		BombController bomb = _match.Bomb;
		if (bomb == null)
		{
			return;
		}

		switch (bomb.State)
		{
			case BombState.Dropped:
				DrawBombIcon(bomb.GlobalPosition, new Color(1f, 0.85f, 0.2f));
				break;
			case BombState.Planting:
				DrawBombIcon(bomb.GlobalPosition, new Color(1f, 0.6f, 0.2f));
				break;
			case BombState.Planted:
				bool on = Mathf.Sin(Time.GetTicksMsec() / 1000f * 8f) > 0f;
				DrawBombIcon(bomb.GlobalPosition, on ? new Color(1f, 0.15f, 0.1f) : new Color(0.6f, 0.1f, 0.1f));
				break;
			case BombState.Defused:
				DrawBombIcon(bomb.GlobalPosition, new Color(0.3f, 0.85f, 0.4f));
				break;
			case BombState.Carried:
				// Носителя видит только его команда.
				if (bomb.Carrier != null && bomb.Carrier.Team == _local.Team && bomb.Carrier.Alive)
				{
					Vector3 w = bomb.Carrier.Position;
					Vector2 v = ToView(w.X, w.Z);
					DrawRect(new Rect2(v - new Vector2(11f, 11f), new Vector2(22f, 22f)),
						new Color(1f, 0.6f, 0.15f), false, 3f);
				}

				break;
		}
	}

	private void DrawBombIcon(Vector3 world, Color color)
	{
		Vector2 v = ToView(world.X, world.Z);
		DrawRect(new Rect2(v - new Vector2(8f, 8f), new Vector2(16f, 16f)), color);
	}

	private void DrawPlayers()
	{
		foreach (PlayerSlot p in _match.Players)
		{
			if (p == _local)
			{
				continue;
			}

			bool mate = p.Team == _local.Team;
			if (!mate && !_tracker.IsSpotted(p))
			{
				continue;
			}

			Vector3 w = p.Position;
			Vector2 v = ToView(w.X, w.Z);

			if (!p.Alive)
			{
				var gray = new Color(0.6f, 0.6f, 0.6f, 0.8f);
				DrawLine(v + new Vector2(-6f, -6f), v + new Vector2(6f, 6f), gray, 2f);
				DrawLine(v + new Vector2(6f, -6f), v + new Vector2(-6f, 6f), gray, 2f);
				continue;
			}

			Color color = mate ? new Color(0.3f, 0.7f, 1f) : new Color(1f, 0.25f, 0.22f);
			DrawCircle(v, 8f, color);
			DrawArc(v, 8f, 0f, Mathf.Tau, 16, Colors.White, 1.5f, true);
		}
	}

	private void DrawLocal()
	{
		Vector3 w = _player.GlobalPosition;
		Vector2 v = ToView(w.X, w.Z);

		Vector2 dir = Vector2.Up;
		if (Full)
		{
			float yaw = _player.GlobalRotation.Y;
			dir = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
		}

		Vector2 side = new Vector2(-dir.Y, dir.X);
		var points = new Vector2[]
		{
			v + dir * 14f,
			v - dir * 8f + side * 8f,
			v - dir * 8f - side * 8f
		};

		Color color = _local.Alive ? Colors.White : new Color(0.6f, 0.6f, 0.6f);
		DrawColoredPolygon(points, color);
	}

	private void Label(Font font, Vector2 center, string text, int size, Color color)
	{
		float width = 240f;
		var pos = new Vector2(center.X - width * 0.5f, center.Y + size * 0.35f);
		DrawString(font, pos + new Vector2(1.5f, 1.5f), text, HorizontalAlignment.Center, width, size, Colors.Black);
		DrawString(font, pos, text, HorizontalAlignment.Center, width, size, color);
	}

	private void DrawBorder()
	{
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(1f, 1f, 1f, 0.55f), false, 3f);
	}
}
