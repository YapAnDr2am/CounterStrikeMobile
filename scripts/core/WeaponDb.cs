using Godot;

namespace Tactical5v5.Core;

public partial class WeaponDb : Node
{
	public const string DataPath = "res://data/weapons.json";

	public bool Loaded { get; private set; }

	private Godot.Collections.Dictionary _raw = new();

	public Godot.Collections.Dictionary Raw => _raw;

	public override void _Ready()
	{
		Reload();
	}

	public bool Reload()
	{
		Loaded = false;

		if (!Godot.FileAccess.FileExists(DataPath))
		{
			GD.PushWarning($"WeaponDb: file not found: {DataPath}");
			return false;
		}

		using var file = Godot.FileAccess.Open(DataPath, Godot.FileAccess.ModeFlags.Read);
		if (file == null)
		{
			GD.PushWarning($"WeaponDb: cannot open {DataPath}");
			return false;
		}

		Variant parsed = Json.ParseString(file.GetAsText());
		if (parsed.VariantType != Variant.Type.Dictionary)
		{
			GD.PushWarning($"WeaponDb: invalid JSON in {DataPath}");
			return false;
		}

		_raw = parsed.AsGodotDictionary();
		Loaded = true;
		return true;
	}
}
