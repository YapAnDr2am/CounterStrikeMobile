using Godot;
using Tactical5v5.Core;
using Tactical5v5.Models;

namespace Tactical5v5.Maps;

// Оформляет карту: ящики, бочки и колонны одним MultiMesh, остальной реквизит из data/maps/<id>_props.json.
// Коллизии добавляются в collisionParent (внутри NavigationRegion3D), визуал в отдельный узел Decor.
public static class MapDecor
{
	public static void Build(Node3D root, Node3D collisionParent, MapData data)
	{
		var boxes = new PropBatch(ModelFactory.UnitBox);
		var cyls = new PropBatch(ModelFactory.UnitCylinder);
		var decor = new Node3D { Name = "Decor" };
		root.AddChild(decor);

		foreach (MapBox b in data.Boxes)
		{
			if (b.IsCrate)
			{
				AddCrate(boxes, data, b);
			}
		}

		ReadProps(decor, collisionParent, data, boxes, cyls);

		foreach (MapSite site in data.Sites)
		{
			Node3D marker = PropModels.SiteMarker(site.Name, site.Radius);
			marker.Position = new Vector3(site.Position.X, 0f, site.Position.Y);
			decor.AddChild(marker);
		}

		MultiMeshInstance3D boxInstance = boxes.Build();
		if (boxInstance != null)
		{
			decor.AddChild(boxInstance);
		}

		MultiMeshInstance3D cylInstance = cyls.Build();
		if (cylInstance != null)
		{
			decor.AddChild(cylInstance);
		}
	}

	private static void AddCrate(PropBatch boxes, MapData data, MapBox b)
	{
		uint h = ModelFactory.Hash($"{data.Id}{(int)(b.X1 * 10f)}{(int)(b.Z1 * 10f)}");
		float tone = 0.85f + 0.3f * ModelFactory.Rand01(h, 1);
		var color = new Color(data.Crate.R * tone, data.Crate.G * tone, data.Crate.B * tone);
		Vector3 center = b.Center;
		Vector3 size = b.Size;

		boxes.Add(center, size, 0f, color);

		Color band = color.Darkened(0.45f);
		var bandSize = new Vector3(size.X + 0.04f, 0.1f, size.Z + 0.04f);
		boxes.Add(new Vector3(center.X, center.Y + size.Y * 0.32f, center.Z), bandSize, 0f, band);
		boxes.Add(new Vector3(center.X, center.Y - size.Y * 0.32f, center.Z), bandSize, 0f, band);
	}

	private static void ReadProps(Node3D decor, Node3D collision, MapData data, PropBatch boxes, PropBatch cyls)
	{
		string path = $"res://data/maps/{data.Id}_props.json";
		if (!Godot.FileAccess.FileExists(path))
		{
			return;
		}

		using var file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			return;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"MapDecor: invalid JSON in {path}");
			return;
		}

		foreach (Variant v in DataReader.A(parsed.AsGodotDictionary(), "props"))
		{
			if (v.VariantType != Variant.Type.Array)
			{
				continue;
			}

			var a = v.AsGodotArray();
			if (a.Count < 4)
			{
				continue;
			}

			string kind = a[0].AsString();
			float x = (float)a[1].AsDouble();
			float z = (float)a[2].AsDouble();
			float yaw = Mathf.DegToRad((float)a[3].AsDouble());
			float size = a.Count > 4 ? (float)a[4].AsDouble() : 0f;
			uint seed = ModelFactory.Hash($"{kind}{(int)(x * 10f)}{(int)(z * 10f)}");

			PlaceProp(decor, collision, boxes, cyls, kind, new Vector3(x, 0f, z), yaw, size, seed);
		}
	}

	private static void PlaceProp(Node3D decor, Node3D collision, PropBatch boxes, PropBatch cyls,
		string kind, Vector3 pos, float yaw, float size, uint seed)
	{
		switch (kind)
		{
			case "barrel":
			{
				Color[] palette =
				{
					new Color(0.65f, 0.2f, 0.15f), new Color(0.2f, 0.35f, 0.6f),
					new Color(0.35f, 0.45f, 0.25f), new Color(0.75f, 0.6f, 0.2f)
				};
				Color c = palette[seed % (uint)palette.Length];
				cyls.Add(pos + new Vector3(0f, 0.5f, 0f), new Vector3(0.9f, 1f, 0.9f), 0f, c);
				cyls.Add(pos + new Vector3(0f, 0.25f, 0f), new Vector3(0.94f, 0.07f, 0.94f), 0f, c.Darkened(0.5f));
				cyls.Add(pos + new Vector3(0f, 0.75f, 0f), new Vector3(0.94f, 0.07f, 0.94f), 0f, c.Darkened(0.5f));
				Solid(collision, new CylinderShape3D { Radius = 0.45f, Height = 1f }, pos + new Vector3(0f, 0.5f, 0f), 0f);
				break;
			}

			case "column":
			{
				Color stone = new Color(0.62f, 0.60f, 0.56f);
				cyls.Add(pos + new Vector3(0f, 2.25f, 0f), new Vector3(0.8f, 4.5f, 0.8f), 0f, stone);
				boxes.Add(pos + new Vector3(0f, 0.15f, 0f), new Vector3(1.05f, 0.3f, 1.05f), 0f, stone.Darkened(0.15f));
				boxes.Add(pos + new Vector3(0f, 4.35f, 0f), new Vector3(1.05f, 0.3f, 1.05f), 0f, stone.Lightened(0.1f));
				Solid(collision, new CylinderShape3D { Radius = 0.4f, Height = 4.5f }, pos + new Vector3(0f, 2.25f, 0f), 0f);
				break;
			}

			case "car":
			{
				Node3D car = PropModels.Car(seed);
				car.Position = pos;
				car.Rotation = new Vector3(0f, yaw, 0f);
				decor.AddChild(car);
				Solid(collision, new BoxShape3D { Size = new Vector3(1.9f, 1.5f, 4.3f) }, pos + new Vector3(0f, 0.75f, 0f), yaw);
				break;
			}

			case "fence":
			{
				float len = size > 0f ? size : 6f;
				Node3D fence = PropModels.Fence(len);
				fence.Position = pos;
				fence.Rotation = new Vector3(0f, yaw, 0f);
				decor.AddChild(fence);
				Solid(collision, new BoxShape3D { Size = new Vector3(len, 1.8f, 0.15f) }, pos + new Vector3(0f, 0.9f, 0f), yaw);
				break;
			}

			case "arch":
				AddVisual(decor, PropModels.Arch(size > 0f ? size : 6f), pos, yaw);
				break;
			case "door":
				AddVisual(decor, PropModels.Door(), pos, yaw);
				break;
			case "ladder":
				AddVisual(decor, PropModels.Ladder(), pos, yaw);
				break;
			case "window":
				AddVisual(decor, PropModels.Window(), pos, yaw);
				break;
			default:
				GD.PushWarning($"MapDecor: unknown prop '{kind}'");
				break;
		}
	}

	private static void AddVisual(Node3D decor, Node3D node, Vector3 pos, float yaw)
	{
		node.Position = pos;
		node.Rotation = new Vector3(0f, yaw, 0f);
		decor.AddChild(node);
	}

	private static void Solid(Node3D parent, Shape3D shape, Vector3 pos, float yaw)
	{
		var body = new StaticBody3D { Position = pos, Rotation = new Vector3(0f, yaw, 0f) };
		body.AddChild(new CollisionShape3D { Shape = shape });
		parent.AddChild(body);
	}
}
