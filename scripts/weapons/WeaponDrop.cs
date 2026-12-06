using Godot;
using Tactical5v5.Models;

namespace Tactical5v5.Weapons;

// Оружие на земле: слабое свечение по цене и подсветка, когда игрок рядом.
public partial class WeaponDrop : Node3D
{
	public WeaponData Data { get; private set; }
	public bool Highlight { get; set; }

	private Node3D _holder;
	private StandardMaterial3D _glowMat;
	private Label3D _label;
	private Color _glowColor;
	private float _t;
	private float _scale = 1f;

	public static WeaponDrop Spawn(Node parent, WeaponData data, Vector3 position)
	{
		var drop = new WeaponDrop { Data = data };
		parent.AddChild(drop);
		drop.GlobalPosition = position;
		return drop;
	}

	public override void _Ready()
	{
		_glowColor = Data.Price switch
		{
			< 1000 => new Color(0.7f, 0.85f, 1f),
			< 2500 => new Color(0.4f, 1f, 0.5f),
			< 4000 => new Color(0.75f, 0.45f, 1f),
			_ => new Color(1f, 0.8f, 0.25f)
		};

		_glowMat = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			AlbedoColor = new Color(_glowColor.R, _glowColor.G, _glowColor.B, 0.3f),
			CullMode = BaseMaterial3D.CullModeEnum.Disabled
		};
		AddChild(new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = 0.55f, BottomRadius = 0.55f, Height = 0.02f, RadialSegments = 16, Rings = 0 },
			MaterialOverride = _glowMat,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Position = new Vector3(0f, 0.03f, 0f)
		});

		_holder = new Node3D { Position = new Vector3(0f, 0.14f, 0f) };
		AddChild(_holder);

		Node3D model = WeaponModels.Build(Data, false);
		model.Rotation = new Vector3(0f, 0f, Mathf.Pi * 0.5f);
		model.Position = new Vector3(0f, 0f, Data.ViewSize.Z * 0.45f);
		_holder.AddChild(model);
		_holder.Rotation = new Vector3(0f, GD.Randf() * Mathf.Tau, 0f);

		_label = new Label3D
		{
			Text = $"{Data.Name}  ${Data.Price}",
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.004f,
			FontSize = 40,
			OutlineSize = 8,
			NoDepthTest = true,
			Modulate = _glowColor,
			Position = new Vector3(0f, 0.9f, 0f),
			Visible = false
		};
		AddChild(_label);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_t += dt;

		_holder.RotateY(dt * 0.8f);
		_scale = Mathf.Lerp(_scale, Highlight ? 1.2f : 1f, Mathf.Min(1f, 8f * dt));
		_holder.Scale = Vector3.One * _scale;
		_holder.Position = new Vector3(0f, 0.14f + Mathf.Sin(_t * 2f) * 0.02f, 0f);

		float alpha = Highlight ? 0.6f : 0.25f + 0.1f * Mathf.Sin(_t * 2.5f);
		_glowMat.AlbedoColor = new Color(_glowColor.R, _glowColor.G, _glowColor.B, alpha);
		_label.Visible = Highlight;
	}
}
