using Godot;

namespace Tactical5v5.Player;

// Три зоны попадания (голова, тело, ноги), собираемые из кода. Подходит и игроку, и ботам.
public partial class HitboxRig : Node3D
{
	// Физический слой 4 → значение маски 8.
	public const uint HitboxLayer = 8;

	private readonly Hitbox[] _boxes = new Hitbox[3];
	private readonly BoxShape3D[] _shapes = new BoxShape3D[3];

	public void Setup(PlayerHealth health, float height)
	{
		for (int i = 0; i < 3; i++)
		{
			var box = new Hitbox
			{
				Zone = (HitZone)i,
				Health = health,
				CollisionLayer = HitboxLayer,
				CollisionMask = 0,
				Monitoring = false,
				Monitorable = true
			};

			var shape = new BoxShape3D();
			box.AddChild(new CollisionShape3D { Shape = shape });
			AddChild(box);

			_boxes[i] = box;
			_shapes[i] = shape;
		}

		SetHeight(height);
	}

	// Пропорции: ноги 41%, тело 41%, голова 18% от роста.
	public void SetHeight(float height)
	{
		float legs = height * 0.41f;
		float body = height * 0.41f;
		float head = height * 0.18f;

		Place(HitZone.Legs, new Vector3(0.62f, legs, 0.42f), legs * 0.5f);
		Place(HitZone.Body, new Vector3(0.72f, body, 0.46f), legs + body * 0.5f);
		Place(HitZone.Head, new Vector3(0.34f, head, 0.34f), legs + body + head * 0.5f);
	}

	public void SetEnabled(bool enabled)
	{
		foreach (Hitbox box in _boxes)
		{
			if (box != null)
			{
				box.CollisionLayer = enabled ? HitboxLayer : 0u;
			}
		}
	}

	public Godot.Collections.Array<Rid> GetRids()
	{
		var rids = new Godot.Collections.Array<Rid>();
		foreach (Hitbox box in _boxes)
		{
			if (box != null)
			{
				rids.Add(box.GetRid());
			}
		}

		return rids;
	}

	private void Place(HitZone zone, Vector3 size, float centerY)
	{
		int i = (int)zone;
		if (_boxes[i] == null)
		{
			return;
		}

		_shapes[i].Size = size;
		_boxes[i].Position = new Vector3(0f, centerY, 0f);
	}
}
