using Godot;
using Tactical5v5.Core;

namespace Tactical5v5.Maps;

// Строит карту из MapData: пол, стены, коллизии укрытий, реквизит, зоны закладки, свет и навмеш.
// Порядок: MapInstance.Create → AddChild → Build → ApplySpawns.
public partial class MapInstance : Node3D
{
	private const float PerimeterThickness = 1f;
	private const float PerimeterHeight = 8f;

	public MapData Data { get; private set; }
	// Отладка: названия позиций над картой.
	public bool ShowCalloutLabels { get; set; }

	private NavigationRegion3D _nav;
	private StandardMaterial3D _floorMat;
	private StandardMaterial3D _wallMat;

	public static MapInstance Create(MapData data)
	{
		return new MapInstance { Data = data };
	}

	public override void _ExitTree()
	{
		if (MapRegistry.Current == Data)
		{
			MapRegistry.Current = null;
		}
	}

	public void Build()
	{
		if (Data == null)
		{
			return;
		}

		BuildEnvironment();

		_floorMat = Mat(Data.Floor);
		_wallMat = Mat(Data.Wall);

		// Всё, что влияет на навигацию, лежит внутри региона.
		_nav = new NavigationRegion3D
		{
			NavigationMesh = new NavigationMesh { AgentRadius = 0.5f, AgentHeight = 1.8f }
		};
		AddChild(_nav);

		Rect2 b = Data.Bounds;
		Vector2 c = Data.Center;

		AddSolid(
			new Vector3(c.X, -0.5f, c.Y),
			new Vector3(b.Size.X + 6f, 1f, b.Size.Y + 6f),
			_floorMat);

		float t = PerimeterThickness;
		AddFootprint(b.Position.X - t, b.Position.Y - t, b.End.X + t, b.Position.Y, PerimeterHeight, _wallMat);
		AddFootprint(b.Position.X - t, b.End.Y, b.End.X + t, b.End.Y + t, PerimeterHeight, _wallMat);
		AddFootprint(b.Position.X - t, b.Position.Y, b.Position.X, b.End.Y, PerimeterHeight, _wallMat);
		AddFootprint(b.End.X, b.Position.Y, b.End.X + t, b.End.Y, PerimeterHeight, _wallMat);

		foreach (MapBox box in Data.Boxes)
		{
			if (box.IsCrate)
			{
				// Вид ящиков рисует MapDecor одним MultiMesh, здесь только коллизия.
				AddCollision(box.Center, box.Size);
			}
			else
			{
				AddSolid(box.Center, box.Size, _wallMat);
			}
		}

		// Реквизит: визуал в корне, коллизии внутри региона (попадут в навмеш).
		MapDecor.Build(this, _nav, Data);

		// Зоны закладки лежат вне региона и не попадают в навмеш.
		foreach (MapSite site in Data.Sites)
		{
			AddChild(new BombSite
			{
				SiteName = site.Name,
				Radius = site.Radius,
				Position = new Vector3(site.Position.X, 0f, site.Position.Y)
			});
		}

		if (ShowCalloutLabels)
		{
			foreach (MapCallout callout in Data.Callouts)
			{
				AddChild(new Label3D
				{
					Text = callout.Name,
					Position = new Vector3(callout.Position.X, 3.5f, callout.Position.Y),
					Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
					PixelSize = 0.02f,
					FontSize = 40,
					OutlineSize = 8,
					NoDepthTest = true
				});
			}
		}

		// Запекаем сразу: карта небольшая.
		_nav.BakeNavigationMesh(false);

		MapRegistry.Current = Data;
	}

	public void ApplySpawns(MatchManager match)
	{
		if (Data == null || match == null)
		{
			return;
		}

		match.SetSpawns(TeamSide.T, Data.SpawnsT);
		match.SetSpawns(TeamSide.CT, Data.SpawnsCT);
	}

	public Vector3 SitePosition(int index)
	{
		if (Data == null || Data.Sites.Count == 0)
		{
			return Vector3.Zero;
		}

		MapSite site = Data.Sites[Mathf.Clamp(index, 0, Data.Sites.Count - 1)];
		return new Vector3(site.Position.X, 0f, site.Position.Y);
	}

	private void BuildEnvironment()
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Color,
			BackgroundColor = Data.Sky,
			AmbientLightSource = Godot.Environment.AmbientSource.Color,
			AmbientLightColor = Colors.White,
			AmbientLightEnergy = 0.55f
		};
		AddChild(new WorldEnvironment { Environment = env });
		AddChild(new DirectionalLight3D
		{
			RotationDegrees = new Vector3(-55f, 35f, 0f),
			ShadowEnabled = false
		});
	}

	private void AddFootprint(float x1, float z1, float x2, float z2, float height, StandardMaterial3D material)
	{
		var box = new MapBox { X1 = x1, Z1 = z1, X2 = x2, Z2 = z2, Height = height };
		AddSolid(box.Center, box.Size, material);
	}

	private void AddSolid(Vector3 center, Vector3 size, StandardMaterial3D material)
	{
		var body = new StaticBody3D { Position = center };
		body.AddChild(new MeshInstance3D
		{
			Mesh = new BoxMesh { Size = size },
			MaterialOverride = material,
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
		});
		body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
		_nav.AddChild(body);
	}

	private void AddCollision(Vector3 center, Vector3 size)
	{
		var body = new StaticBody3D { Position = center };
		body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
		_nav.AddChild(body);
	}

	private static StandardMaterial3D Mat(Color color)
	{
		return new StandardMaterial3D { AlbedoColor = color, Roughness = 0.9f };
	}
}
