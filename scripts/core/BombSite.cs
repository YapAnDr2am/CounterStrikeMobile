using Godot;

namespace Tactical5v5.Core;

// Зона закладки бомбы. Размещается на карте, регистрируется в группе bomb_sites.
public partial class BombSite : Node3D
{
	public const string Group = "bomb_sites";

	public string SiteName = "A";
	public float Radius = 6f;

	public override void _Ready()
	{
		AddToGroup(Group);

		AddChild(new MeshInstance3D
		{
			Mesh = new CylinderMesh { TopRadius = Radius, BottomRadius = Radius, Height = 0.06f },
			MaterialOverride = new StandardMaterial3D
			{
				AlbedoColor = new Color(1f, 0.8f, 0.1f, 0.25f),
				Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
			},
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Position = new Vector3(0f, 0.03f, 0f)
		});

		AddChild(new Label3D
		{
			Text = SiteName,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			PixelSize = 0.02f,
			FontSize = 96,
			OutlineSize = 12,
			NoDepthTest = true,
			Position = new Vector3(0f, 2.5f, 0f)
		});
	}

	public bool Contains(Vector3 point)
	{
		Vector3 c = GlobalPosition;
		float dx = point.X - c.X;
		float dz = point.Z - c.Z;
		return dx * dx + dz * dz <= Radius * Radius && Mathf.Abs(point.Y - c.Y) < 3f;
	}
}
