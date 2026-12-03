using System;
using System.Text.Json;
using Godot;

namespace Tactical5v5.Player;

public static class ControlSettingsStore
{
	public const string FilePath = "user://controls_layout.json";

	private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNameCaseInsensitive = true
	};

	public static ControlSettings Load()
	{
		var settings = ControlSettings.CreateDefault();

		if (!Godot.FileAccess.FileExists(FilePath))
		{
			settings.Normalize();
			return settings;
		}

		try
		{
			using var file = Godot.FileAccess.Open(FilePath, Godot.FileAccess.ModeFlags.Read);
			if (file == null)
			{
				settings.Normalize();
				return settings;
			}

			var loaded = JsonSerializer.Deserialize<ControlSettings>(file.GetAsText(), Options);
			if (loaded == null)
			{
				settings.Normalize();
				return settings;
			}

			loaded.Normalize();
			return loaded;
		}
		catch (Exception e)
		{
			GD.PushWarning($"ControlSettingsStore: failed to load, using defaults: {e.Message}");
			settings.Normalize();
			return settings;
		}
	}

	public static bool Save(ControlSettings settings)
	{
		if (settings == null)
		{
			return false;
		}

		try
		{
			string json = JsonSerializer.Serialize(settings, Options);
			using var file = Godot.FileAccess.Open(FilePath, Godot.FileAccess.ModeFlags.Write);
			if (file == null)
			{
				GD.PushWarning($"ControlSettingsStore: cannot open {FilePath} for writing");
				return false;
			}

			file.StoreString(json);
			return true;
		}
		catch (Exception e)
		{
			GD.PushWarning($"ControlSettingsStore: failed to save: {e.Message}");
			return false;
		}
	}
}
