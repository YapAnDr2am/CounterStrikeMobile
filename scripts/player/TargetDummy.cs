using Godot;

namespace Tactical5v5.Player;

// Тренировочная мишень с зонами попадания, бронёй и респауном. Для проверки стрельбы.
public partial class TargetDummy : Node3D
{
	public int StartArmor;
	public bool StartHelmet;
	public float StrafeAmplitude;
	public float StrafeSpeed = 1f;

	private PlayerHealth _health;
	private HitboxRig _rig;
	private Node3D _visual;
	private Label3D _label;
	private Vector3 _origin;
	private float _time;

	public override void _Ready()
	{
		_origin = Position;

		_health = new PlayerHealth();
		AddChild(_health);

		_rig = new HitboxRig();
		AddChild(_rig);
		_rig.Setup(_health, PlayerController.StandHeight);
		_health.Rig = _rig;

		BuildVisual();

		_label = new Label3D
		{
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.006f,
			FontSize = 48,
			OutlineSize = 8,
			NoDepthTest = true,
			Position = new Vector3(0f, PlayerController.StandHeight + 0.35f, 0f)
		};
		AddChild(_label);

		_health.Changed += UpdateLabel;
		_health.Died += OnDied;
		_health.Reset(StartArmor, StartHelmet);
		AddToGroup(AimAssist.TargetGroup);
	}

	public override void _Process(double delta)
	{
		if (StrafeAmplitude > 0f && _health.Alive)
		{
			_time += (float)delta;
			Position = _origin + Vector3.Right * (Mathf.Sin(_time * StrafeSpeed) * StrafeAmplitude);
		}
	}

	private void BuildVisual()
	{
		_visual = new Node3D();
		AddChild(_visual);

		float h = PlayerController.StandHeight;
		float legs = h * 0.41f;
		float body = h * 0.41f;
		float head = h * 0.18f;

		AddBox(new Vector3(0f, legs * 0.5f, 0f), new Vector3(0.55f, legs, 0.35f), new Color(0.25f, 0.30f, 0.45f));
		AddBox(new Vector3(0f, legs + body * 0.5f, 0f), new Vector3(0.68f, body, 0.42f), new Color(0.75f, 0.25f, 0.20f));
		AddBox(new Vector3(0f, legs + body + head * 0.5f, 0f), new Vector3(0.30f, head, 0.30f), new Color(0.85f, 0.70f, 0.55f));
	}

	private void AddBox(Vector3 position, Vector3 size, Color color)
	{
		_visual.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = new StandardMaterial3D { AlbedoColor = color },
			Position = position
		});
	}

	private void UpdateLabel()
	{
		if (_label == null)
		{
			return;
		}

		_label.Text = _health.Alive
			? $"HP {_health.Health}  AR {_health.Armor}{(_health.HasHelmet ? "+H" : "")}"
			: "DEAD";
	}

	private void OnDied(Node attacker)
	{
		_rig.SetEnabled(false);
		_visual.Visible = false;
		RemoveFromGroup(AimAssist.TargetGroup);

		GetTree().CreateTimer(3.0).Timeout += () =>
		{
			if (IsInstanceValid(this) && IsInsideTree())
			{
				Respawn();
			}
		};
	}

	private void Respawn()
	{
		Position = _origin;
		_health.Reset(StartArmor, StartHelmet);
		_rig.SetEnabled(true);
		_visual.Visible = true;
		AddToGroup(AimAssist.TargetGroup);
	}
}
