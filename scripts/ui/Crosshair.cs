using Godot;
using Tactical5v5.Player;

namespace Tactical5v5.UI;

// Динамический прицел: расстояние между рисками равно текущему разбросу. Плюс маркер попадания.
public partial class Crosshair : Control
{
	private PlayerController _player;
	private float _hitTimer;
	private bool _hitStrong;

	public void Init(PlayerController player)
	{
		_player = player;
		player.Gun.HitConfirmed += OnHit;
	}

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public override void _ExitTree()
	{
		if (_player != null && GodotObject.IsInstanceValid(_player) && _player.Gun != null)
		{
			_player.Gun.HitConfirmed -= OnHit;
		}
	}

	public override void _Process(double delta)
	{
		_hitTimer = Mathf.Max(0f, _hitTimer - (float)delta);
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_player == null || !GodotObject.IsInstanceValid(_player) || _player.Gun == null)
		{
			return;
		}

		Vector2 c = Size * 0.5f;
		var gun = _player.Gun;
		var white = new Color(1f, 1f, 1f, 0.9f);

		if (gun.IsZoomed)
		{
			var black = new Color(0f, 0f, 0f, 0.85f);
			DrawLine(new Vector2(0f, c.Y), new Vector2(c.X - 8f, c.Y), black, 2f);
			DrawLine(new Vector2(c.X + 8f, c.Y), new Vector2(Size.X, c.Y), black, 2f);
			DrawLine(new Vector2(c.X, 0f), new Vector2(c.X, c.Y - 8f), black, 2f);
			DrawLine(new Vector2(c.X, c.Y + 8f), new Vector2(c.X, Size.Y), black, 2f);
			DrawCircle(c, 2f, new Color(1f, 0.2f, 0.2f, 0.9f));
		}
		else
		{
			// Камера с KeepAspect.Width: Fov горизонтальный.
			float fovH = Mathf.DegToRad(Mathf.Clamp(_player.Cam.Fov, 10f, 150f));
			float pxPerUnit = Size.X * 0.5f / Mathf.Tan(fovH * 0.5f);
			float gap = Mathf.Tan(Mathf.DegToRad(gun.CurrentSpreadDeg)) * pxPerUnit;
			gap = Mathf.Clamp(gap, 5f, Size.Y * 0.4f);
			float len = Mathf.Max(10f, Size.Y * 0.02f);

			DrawLine(new Vector2(c.X - gap - len, c.Y), new Vector2(c.X - gap, c.Y), white, 2.5f);
			DrawLine(new Vector2(c.X + gap, c.Y), new Vector2(c.X + gap + len, c.Y), white, 2.5f);
			DrawLine(new Vector2(c.X, c.Y - gap - len), new Vector2(c.X, c.Y - gap), white, 2.5f);
			DrawLine(new Vector2(c.X, c.Y + gap), new Vector2(c.X, c.Y + gap + len), white, 2.5f);
			DrawCircle(c, 1.5f, white);
		}

		if (_hitTimer > 0f)
		{
			Color hitColor = _hitStrong ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 1f, 1f);
			hitColor.A = Mathf.Clamp(_hitTimer * 5f, 0f, 1f);
			float near = 9f;
			float far = 19f;
			DrawLine(c + new Vector2(-near, -near), c + new Vector2(-far, -far), hitColor, 3f);
			DrawLine(c + new Vector2(near, -near), c + new Vector2(far, -far), hitColor, 3f);
			DrawLine(c + new Vector2(-near, near), c + new Vector2(-far, far), hitColor, 3f);
			DrawLine(c + new Vector2(near, near), c + new Vector2(far, far), hitColor, 3f);
		}
	}

	private void OnHit(HitReport report)
	{
		_hitTimer = 0.25f;
		_hitStrong = report.Zone == HitZone.Head || report.Killed;
	}
}
