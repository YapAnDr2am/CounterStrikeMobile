using Godot;
using Tactical5v5.Core;
using Tactical5v5.Weapons;

namespace Tactical5v5.Models;

// Процедурные модели оружия. Начало координат у рукояти, ствол смотрит в -Z.
// view = true: детальная модель с руками, false: упрощённая (земля, спина бота).
public static class WeaponModels
{
	private static readonly Color[] Accents =
	{
		new Color(0.95f, 0.55f, 0.10f), new Color(0.20f, 0.75f, 0.70f), new Color(0.85f, 0.20f, 0.20f),
		new Color(0.95f, 0.85f, 0.20f), new Color(0.90f, 0.90f, 0.90f)
	};

	private static readonly Color Wood = new Color(0.42f, 0.27f, 0.15f);
	private static readonly Color Brass = new Color(0.82f, 0.62f, 0.20f);

	private sealed class Gb
	{
		public readonly Node3D Root = new Node3D();
		public readonly bool View;

		public Gb(bool view)
		{
			View = view;
		}

		// fine = мелкая деталь, в упрощённой модели пропускается.
		public void Box(float x, float y, float z, float sx, float sy, float sz, Color c, float rx = 0f, bool fine = false)
		{
			if (fine && !View)
			{
				return;
			}

			ModelFactory.Box(Root, new Vector3(x, y, z), new Vector3(sx, sy, sz), c, new Vector3(rx, 0f, 0f));
		}

		public void Cyl(float x, float y, float z, float r, float len, Color c, Ax axis = Ax.Z, bool fine = false)
		{
			if (fine && !View)
			{
				return;
			}

			ModelFactory.Cyl(Root, new Vector3(x, y, z), r, len, c, axis);
		}

		public void Lit(float x, float y, float z, float sx, float sy, float sz, Color c)
		{
			ModelFactory.Lit(Root, new Vector3(x, y, z), new Vector3(sx, sy, sz), c);
		}
	}

	private readonly struct Anch
	{
		public readonly Vector3 Grip;
		public readonly Vector3 Fore;
		public readonly Vector3 Muzzle;

		public Anch(Vector3 grip, Vector3 fore, Vector3 muzzle)
		{
			Grip = grip;
			Fore = fore;
			Muzzle = muzzle;
		}
	}

	public static Node3D Build(WeaponData w, bool view, TeamSide side = TeamSide.Any)
	{
		Node3D glb = ModelFactory.TryLoadGlb(view ? w.Id + "_view" : w.Id);
		if (glb == null && view)
		{
			glb = ModelFactory.TryLoadGlb(w.Id);
		}

		if (glb != null)
		{
			ModelFactory.EnsureMarker(glb, "Muzzle", new Vector3(0f, 0.03f, -w.ViewSize.Z));
			return glb;
		}

		var b = new Gb(view);
		uint seed = ModelFactory.Hash(w.Id);
		Color body = w.ViewColor;
		Color dark = body.Darkened(0.4f);
		Color metal = new Color(0.17f, 0.18f, 0.21f).Lerp(body, 0.2f);
		Color accent = Accents[seed % (uint)Accents.Length];

		Anch a;
		switch (w.Category)
		{
			case "pistol":
				a = Pistol(b, w, seed, body, dark, metal, accent);
				break;
			case "smg":
				a = Smg(b, w, seed, body, dark, metal, accent);
				break;
			case "sniper":
				a = Sniper(b, w, seed, body, dark, metal, accent);
				break;
			case "shotgun":
				a = Shotgun(b, w, seed, body, dark, metal, accent);
				break;
			case "machinegun":
				a = MachineGun(b, w, seed, body, dark, metal, accent);
				break;
			case "taser":
				a = Taser(b, body, dark, metal);
				break;
			case "knife":
				a = Knife(b, metal, accent);
				break;
			default:
				a = Rifle(b, w, seed, body, dark, metal, accent);
				break;
		}

		ModelFactory.Marker(b.Root, "Muzzle", a.Muzzle);
		ModelFactory.Marker(b.Root, "Eject", a.Grip + new Vector3(0.04f, 0.09f, -0.12f));

		if (view)
		{
			Hands(b, side, w, a);
		}

		ModelFactory.Check(b.Root, w.Id, 1500);
		return b.Root;
	}

	// ---------- Руки ----------

	private static void Hands(Gb b, TeamSide side, WeaponData w, Anch a)
	{
		Color sleeve = ModelFactory.TeamColor(side);
		Color cuff = sleeve.Darkened(0.35f);
		Color skin = ModelFactory.Skin;

		Vector3 g = a.Grip;
		b.Box(g.X, g.Y, g.Z, 0.075f, 0.085f, 0.095f, skin);
		b.Box(g.X + 0.01f, g.Y - 0.075f, g.Z + 0.2f, 0.085f, 0.085f, 0.36f, sleeve, 28f);
		b.Box(g.X + 0.005f, g.Y - 0.02f, g.Z + 0.045f, 0.088f, 0.09f, 0.03f, cuff, 10f);

		if (w.Category == "knife" || w.Category == "taser")
		{
			return;
		}

		Vector3 f = a.Fore;
		b.Box(f.X, f.Y, f.Z, 0.075f, 0.075f, 0.1f, skin);
		b.Box(f.X - 0.05f, f.Y - 0.07f, f.Z + 0.24f, 0.085f, 0.085f, 0.4f, sleeve, 24f);
		b.Box(f.X - 0.01f, f.Y - 0.015f, f.Z + 0.06f, 0.088f, 0.088f, 0.03f, cuff, 8f);
	}

	// ---------- Пистолеты ----------

	private static Anch Pistol(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.2f, 0.42f);
		float W = Mathf.Clamp(w.ViewSize.X, 0.035f, 0.065f);

		if (w.Rpm <= 130f && w.MagSize <= 8)
		{
			// Револьвер.
			b.Box(0f, 0.005f, -L * 0.3f, W * 0.8f, 0.075f, L * 0.45f, metal);
			b.Cyl(0f, 0.012f, -L * 0.3f, 0.037f, 0.075f, dark);
			b.Cyl(0f, 0.032f, -L * 0.72f, 0.011f, L * 0.55f, metal);
			b.Box(0f, 0.008f, -L * 0.72f, 0.022f, 0.028f, L * 0.5f, metal);
			b.Box(0f, 0.055f, -L * 0.96f, 0.007f, 0.014f, 0.01f, accent, 0f, true);
			b.Box(0f, 0.05f, 0.02f, 0.012f, 0.03f, 0.022f, metal, -25f, true);
			b.Box(0f, -0.065f, 0.01f, W * 0.9f, 0.125f, 0.058f, Wood, -18f);
			return new Anch(new Vector3(0f, -0.045f, 0.01f), new Vector3(-0.035f, -0.095f, -0.01f), new Vector3(0f, 0.032f, -L));
		}

		bool heavy = w.Damage >= 50f;
		float th = heavy ? 1.25f : 1f;
		bool comp = ModelFactory.Rand01(seed, 1) > 0.5f;

		b.Box(0f, -0.005f, -L * 0.4f, W * 0.8f, 0.04f, L * 0.8f, dark);
		b.Box(0f, 0.03f, -L * 0.47f, W * th, 0.05f * th, L * 0.94f, body);
		b.Box(0f, 0.03f, -L * 0.1f, W * th * 1.03f, 0.045f * th, 0.05f, accent, 0f, true);
		b.Cyl(0f, 0.03f, -L * 0.97f, 0.011f, 0.03f, metal);
		b.Box(0f, 0.062f * th, -0.012f, 0.012f, 0.014f, 0.016f, metal, 0f, true);
		b.Box(0f, 0.062f * th, -L * 0.9f, 0.008f, 0.014f, 0.012f, accent, 0f, true);
		b.Box(0f, -0.065f, 0.005f, W * 0.85f, 0.13f, 0.055f, dark, -15f);
		b.Box(0f, -0.034f, -L * 0.28f, 0.01f, 0.012f, 0.07f, dark, 0f, true);

		float magH = w.MagSize > 20 ? 0.09f : 0.04f;
		b.Box(0f, -0.13f - magH * 0.5f, 0.02f, W * 0.8f, 0.03f + magH, 0.05f, metal, -15f);

		float tip = L;
		if (comp)
		{
			b.Box(0f, 0.03f, -L * 1.02f, W * 0.6f, 0.05f, 0.04f, metal, 0f, true);
			tip = L * 1.04f;
		}

		return new Anch(new Vector3(0f, -0.045f, 0f), new Vector3(-0.035f, -0.095f, -0.02f), new Vector3(0f, 0.03f, -tip));
	}

	// ---------- ПП ----------

	private static Anch Smg(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.34f, 0.55f);
		float W = Mathf.Clamp(w.ViewSize.X, 0.045f, 0.075f);
		float H = Mathf.Clamp(w.ViewSize.Y, 0.08f, 0.13f);
		float r1 = ModelFactory.Rand01(seed, 1);
		float r2 = ModelFactory.Rand01(seed, 2);

		b.Box(0f, 0f, -L * 0.38f, W, H * 0.75f, L * 0.7f, body);
		b.Box(0f, H * 0.42f, -L * 0.4f, W * 0.5f, 0.014f, L * 0.62f, dark, 0f, true);
		b.Box(0f, 0.005f, -L * 0.88f, W * 0.7f, H * 0.55f, L * 0.26f, dark);
		b.Cyl(0f, 0.012f, -L * 1.04f, 0.011f, 0.05f, metal);
		float tip = L * 1.07f;
		if (w.Suppressed)
		{
			b.Cyl(0f, 0.012f, -L * 1.04f - 0.1f, 0.026f, 0.2f, dark);
			tip += 0.2f;
		}

		b.Box(0f, -H * 0.85f, -L * 0.08f, W * 0.75f, H * 1.25f, 0.05f, dark, -14f);

		if (w.MagSize >= 60)
		{
			b.Cyl(0f, -H * 0.95f, -L * 0.48f, 0.075f, W * 1.1f, dark, Ax.X);
		}
		else if (r1 > 0.5f)
		{
			b.Box(0f, -H * 1.0f, -L * 0.46f, W * 0.55f, H * 1.1f, 0.04f, dark, 6f);
			b.Box(0f, -H * 1.7f, -L * 0.43f, W * 0.55f, H * 0.9f, 0.04f, dark, 16f);
		}
		else
		{
			float len = w.MagSize >= 45 ? H * 2.6f : H * 1.7f;
			b.Box(0f, -H * 0.4f - len * 0.5f, -L * 0.46f, W * 0.55f, len, 0.04f, dark);
		}

		if (r2 > 0.4f)
		{
			b.Box(0f, 0f, 0.12f, W * 0.35f, 0.02f, 0.26f, metal);
			b.Box(0f, -H * 0.3f, 0.26f, W * 0.5f, H * 0.9f, 0.02f, dark);
		}

		b.Box(0f, H * 0.5f, -L * 0.95f, 0.008f, 0.03f, 0.01f, accent, 0f, true);
		b.Box(0f, H * 0.5f, -0.02f, 0.014f, 0.022f, 0.016f, metal, 0f, true);

		return new Anch(new Vector3(0f, -H * 0.85f, -L * 0.08f), new Vector3(0f, -H * 0.5f, -L * 0.78f), new Vector3(0f, 0.012f, -tip));
	}

	// ---------- Винтовки ----------

	private static Anch Rifle(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.45f, 0.8f);
		float W = Mathf.Clamp(w.ViewSize.X, 0.045f, 0.08f);
		float H = Mathf.Clamp(w.ViewSize.Y, 0.08f, 0.14f);
		float r1 = ModelFactory.Rand01(seed, 1);
		float r2 = ModelFactory.Rand01(seed, 2);
		float r3 = ModelFactory.Rand01(seed, 3);
		bool wood = r1 > 0.72f;
		Color stockCol = wood ? Wood : dark;

		float hgEnd = L * (0.78f + 0.08f * r2);
		float hgLen = hgEnd - L * 0.45f;
		float barLen = L - hgEnd + 0.03f;

		b.Box(0f, 0f, -L * 0.225f, W, H * 0.8f, L * 0.45f, body);
		b.Box(0f, -0.005f, -(L * 0.45f + hgLen * 0.5f), W * 0.85f, H * 0.7f, hgLen, wood ? stockCol : dark);
		b.Cyl(0f, 0.012f, -(hgEnd + barLen * 0.5f), 0.011f, barLen, metal);
		b.Box(0f, H * 0.5f, -hgEnd, 0.01f, 0.04f, 0.012f, metal, 0f, true);
		b.Box(0f, H * 0.5f, -L * 0.3f, W * 0.35f, 0.018f, L * 0.4f, dark, 0f, true);

		if (r3 > 0.5f)
		{
			b.Box(0f, -H * 0.1f, 0.14f, W * 0.75f, H * 1.0f, 0.28f, stockCol);
			b.Box(0f, -H * 0.15f, 0.29f, W * 0.8f, H * 1.3f, 0.03f, dark);
		}
		else
		{
			b.Box(0f, H * 0.2f, 0.14f, W * 0.4f, 0.02f, 0.28f, stockCol);
			b.Box(0f, -H * 0.45f, 0.14f, W * 0.4f, 0.02f, 0.28f, stockCol);
			b.Box(0f, -H * 0.1f, 0.29f, W * 0.8f, H * 1.3f, 0.03f, dark);
		}

		b.Box(0f, -H * 0.9f, -L * 0.07f, W * 0.75f, H * 1.25f, 0.05f, dark, -15f);

		float extra = w.MagSize >= 35 ? 1.3f : 1f;
		b.Box(0f, -H * 1.05f, -L * 0.33f, W * 0.55f, H * 1.1f, 0.045f, dark, 8f);
		b.Box(0f, -H * 1.75f * extra, -L * 0.3f, W * 0.55f, H * 0.9f * extra, 0.045f, dark, 18f);

		if (w.ZoomFov > 0f)
		{
			Scope(b, 0f, H * 0.78f, -L * 0.28f, 0.2f, dark, accent);
		}
		else
		{
			b.Box(0f, H * 0.65f, -L * 0.25f, 0.03f, 0.035f, 0.05f, dark, 0f, true);
			b.Lit(0f, H * 0.68f, -L * 0.25f - 0.026f, 0.014f, 0.014f, 0.003f, new Color(1f, 0.2f, 0.2f));
		}

		float tip = L;
		if (w.Suppressed)
		{
			b.Cyl(0f, 0.012f, -L - 0.09f, 0.026f, 0.24f, dark);
			tip = L + 0.2f;
		}
		else
		{
			b.Box(0f, 0.012f, -L, 0.035f, 0.035f, 0.05f, metal, 0f, true);
		}

		return new Anch(new Vector3(0f, -H * 0.9f, -L * 0.07f), new Vector3(0f, -H * 0.5f, -L * 0.62f), new Vector3(0f, 0.012f, -tip));
	}

	private static void Scope(Gb b, float x, float y, float z, float len, Color tube, Color accent)
	{
		b.Cyl(x, y, z, 0.021f, len, tube);
		b.Cyl(x, y, z - len * 0.5f - 0.015f, 0.03f, 0.04f, tube);
		b.Cyl(x, y, z + len * 0.5f + 0.01f, 0.026f, 0.03f, tube);
		b.Box(x, y - 0.03f, z - len * 0.25f, 0.015f, 0.04f, 0.02f, tube, 0f, true);
		b.Box(x, y - 0.03f, z + len * 0.25f, 0.015f, 0.04f, 0.02f, tube, 0f, true);
		b.Box(x, y + 0.016f, z, 0.012f, 0.012f, 0.03f, accent, 0f, true);
		b.Lit(x, y, z - len * 0.5f - 0.036f, 0.034f, 0.034f, 0.003f, new Color(0.3f, 0.5f, 1f));
	}

	// ---------- Снайперские ----------

	private static Anch Sniper(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.6f, 0.95f);
		float W = Mathf.Clamp(w.ViewSize.X, 0.045f, 0.075f);
		float H = Mathf.Clamp(w.ViewSize.Y, 0.08f, 0.13f);
		bool bolt = w.Rpm < 100f;
		bool bipod = ModelFactory.Rand01(seed, 4) > 0.5f;
		Color stockCol = ModelFactory.Rand01(seed, 5) > 0.6f ? Wood : dark;

		b.Box(0f, 0f, -L * 0.22f, W, H * 0.8f, L * 0.4f, body);
		b.Box(0f, -0.005f, -L * 0.5f, W * (bolt ? 0.7f : 0.85f), H * 0.55f, L * 0.2f, dark);
		b.Cyl(0f, 0.012f, -L * 0.8f, 0.013f, L * 0.45f, metal);
		b.Box(0f, 0.012f, -L * 1.01f, 0.04f, 0.035f, 0.07f, dark);
		b.Box(0f, -H * 0.15f, 0.2f, W * 0.9f, H * 1.15f, 0.4f, stockCol);
		b.Box(0f, H * 0.5f, 0.22f, 0.04f, 0.03f, 0.18f, dark, 0f, true);
		b.Box(0f, -H * 0.9f, -L * 0.04f, W * 0.7f, H * 1.2f, 0.05f, dark, -15f);

		if (bolt)
		{
			b.Box(0.05f, 0.015f, -L * 0.12f, 0.07f, 0.012f, 0.012f, metal);
			b.Box(0.088f, 0.015f, -L * 0.12f, 0.02f, 0.02f, 0.02f, dark, 0f, true);
			b.Box(0f, -H * 0.6f, -L * 0.22f, W * 0.6f, H * 0.5f, 0.06f, dark);
		}
		else
		{
			b.Box(0f, -H * 1.3f, -L * 0.24f, W * 0.55f, H * 1.6f, 0.05f, dark, 6f);
		}

		Scope(b, 0f, H * 0.85f, -L * 0.25f, 0.26f, dark, accent);

		if (bipod)
		{
			b.Box(0.03f, -0.05f, -L * 0.62f, 0.008f, 0.08f, 0.008f, metal, -20f, true);
			b.Box(-0.03f, -0.05f, -L * 0.62f, 0.008f, 0.08f, 0.008f, metal, -20f, true);
		}

		return new Anch(new Vector3(0f, -H * 0.9f, -L * 0.04f), new Vector3(0f, -H * 0.5f, -L * 0.5f), new Vector3(0f, 0.012f, -L * 1.05f));
	}

	// ---------- Дробовики ----------

	private static Anch Shotgun(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.45f, 0.8f);
		bool sawn = w.Id.Contains("sawn");
		float th = ModelFactory.Rand01(seed, 1) > 0.5f ? 1.15f : 1f;

		if (sawn)
		{
			// Обрез: два параллельных ствола, короткая рукоять.
			b.Box(0f, 0f, -0.07f, 0.055f, 0.1f, 0.18f, metal);
			b.Cyl(-0.017f, 0.025f, -L * 0.55f, 0.017f, L * 0.9f, dark);
			b.Cyl(0.017f, 0.025f, -L * 0.55f, 0.017f, L * 0.9f, dark);
			b.Box(0f, 0.045f, -L * 0.45f, 0.01f, 0.01f, L * 0.6f, metal, 0f, true);
			b.Box(0f, -0.01f, -L * 0.42f, 0.06f, 0.04f, 0.18f, Wood);
			b.Box(0f, -0.06f, 0.02f, 0.05f, 0.12f, 0.06f, Wood, -20f);
			return new Anch(new Vector3(0f, -0.04f, 0.02f), new Vector3(0f, -0.04f, -L * 0.42f), new Vector3(0f, 0.025f, -L));
		}

		b.Box(0f, 0f, -0.1f, 0.06f * th, 0.1f * th, 0.26f, body);
		b.Cyl(0f, 0.025f, -L * 0.6f, 0.017f * th, L * 0.9f, dark);
		b.Box(0f, -0.008f, 0.17f, 0.05f, 0.1f, 0.3f, dark);
		b.Box(0f, -0.06f, -0.01f, 0.045f, 0.12f, 0.05f, dark, -16f);
		b.Cyl(0f, 0f, -L * 0.1f - 0.0f, 0.001f, 0.001f, dark, Ax.Z, true);

		if (w.Auto)
		{
			// Самозарядный: коробчатый магазин, рейка.
			b.Box(0f, -0.1f, -0.16f, 0.05f, 0.14f, 0.07f, dark, 8f);
			b.Box(0f, 0.058f, -L * 0.35f, 0.02f, 0.014f, L * 0.4f, metal, 0f, true);
			b.Box(0f, -0.01f, -L * 0.62f, 0.07f, 0.05f, 0.2f, metal);
		}
		else
		{
			// Помповый: трубчатый магазин и подвижное цевьё.
			b.Cyl(0f, -0.02f, -L * 0.55f, 0.015f, L * 0.7f, metal);
			b.Box(0f, -0.018f, -L * 0.45f, 0.07f, 0.055f, 0.2f, Wood);
			b.Box(0f, -0.018f, -L * 0.45f, 0.072f, 0.01f, 0.02f, accent, 0f, true);
		}

		b.Box(0f, 0.05f, -L * 0.95f, 0.008f, 0.014f, 0.01f, accent, 0f, true);

		return new Anch(new Vector3(0f, -0.05f, -0.01f), new Vector3(0f, -0.03f, -L * 0.45f), new Vector3(0f, 0.025f, -L * 1.0f));
	}

	// ---------- Пулемёты ----------

	private static Anch MachineGun(Gb b, WeaponData w, uint seed, Color body, Color dark, Color metal, Color accent)
	{
		float L = Mathf.Clamp(w.ViewSize.Z, 0.55f, 0.9f);
		float W = Mathf.Clamp(w.ViewSize.X, 0.06f, 0.1f);
		float H = Mathf.Clamp(w.ViewSize.Y, 0.1f, 0.16f);
		float big = Mathf.Clamp(w.MagSize / 100f, 0.8f, 1.6f);

		b.Box(0f, 0f, -L * 0.28f, W * 1.1f, H * 0.75f, L * 0.52f, body);
		b.Box(0f, H * 0.45f, -L * 0.28f, W * 0.9f, 0.02f, L * 0.38f, dark);
		b.Box(0f, 0.005f, -L * 0.72f, W * 0.8f, H * 0.7f, L * 0.3f, dark);

		for (int i = 0; i < 3; i++)
		{
			b.Box(0f, H * 0.38f, -L * (0.64f + 0.07f * i), W * 0.6f, 0.012f, 0.02f, accent, 0f, true);
		}

		b.Cyl(0f, 0.012f, -L * 0.95f, 0.013f, L * 0.2f, metal);
		b.Box(0f, H * 0.7f, -L * 0.4f, 0.02f, 0.045f, 0.16f, metal, 0f, true);

		// Короб с лентой.
		b.Box(-0.085f, -H * 0.7f, -L * 0.3f, 0.1f * big, 0.11f * big, 0.14f * big, dark);
		b.Box(-0.05f, -H * 0.2f, -L * 0.3f, 0.02f, 0.03f, 0.05f, Brass, 0f, true);
		b.Box(-0.03f, 0f, -L * 0.3f, 0.03f, 0.02f, 0.04f, Brass, 0f, true);

		b.Box(0.03f, -H * 0.5f, -L * 0.8f, 0.01f, 0.012f, 0.14f, metal, 0f, true);
		b.Box(-0.03f, -H * 0.5f, -L * 0.8f, 0.01f, 0.012f, 0.14f, metal, 0f, true);

		b.Box(0f, -H * 0.1f, 0.15f, W * 0.8f, H * 1.0f, 0.3f, dark);
		b.Box(0f, -H * 0.9f, -L * 0.06f, W * 0.7f, H * 1.3f, 0.055f, dark, -15f);

		return new Anch(new Vector3(0f, -H * 0.9f, -L * 0.06f), new Vector3(0f, -H * 0.55f, -L * 0.62f), new Vector3(0f, 0.012f, -L * 1.05f));
	}

	// ---------- Электрошокер и нож ----------

	private static Anch Taser(Gb b, Color body, Color dark, Color metal)
	{
		b.Box(0f, 0f, -0.09f, 0.06f, 0.085f, 0.17f, body);
		b.Box(0f, -0.075f, -0.01f, 0.045f, 0.12f, 0.05f, dark, -12f);
		b.Box(0f, 0.012f, -0.2f, 0.05f, 0.05f, 0.04f, dark);
		b.Cyl(-0.016f, 0.012f, -0.235f, 0.005f, 0.06f, metal);
		b.Cyl(0.016f, 0.012f, -0.235f, 0.005f, 0.06f, metal);
		b.Lit(0f, 0.045f, -0.1f, 0.04f, 0.01f, 0.05f, new Color(0.3f, 0.7f, 1f));
		return new Anch(new Vector3(0f, -0.05f, 0f), new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.012f, -0.265f));
	}

	private static Anch Knife(Gb b, Color metal, Color accent)
	{
		Color steel = new Color(0.78f, 0.8f, 0.84f);
		b.Box(0f, 0.015f, -0.17f, 0.008f, 0.04f, 0.22f, steel);
		b.Box(0f, 0.038f, -0.15f, 0.012f, 0.008f, 0.2f, metal);
		b.Box(0f, 0.015f, -0.285f, 0.008f, 0.028f, 0.028f, steel, 45f);
		b.Box(0f, -0.004f, -0.17f, 0.004f, 0.006f, 0.21f, new Color(0.95f, 0.96f, 0.98f), 0f, true);
		b.Box(0f, 0f, -0.055f, 0.022f, 0.07f, 0.014f, accent);
		b.Cyl(0f, 0f, 0f, 0.016f, 0.11f, new Color(0.14f, 0.14f, 0.16f));
		b.Box(0f, 0f, 0.06f, 0.03f, 0.03f, 0.02f, metal, 0f, true);
		return new Anch(new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f), new Vector3(0f, 0.015f, -0.3f));
	}
}
