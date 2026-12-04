using Godot;

namespace Tactical5v5.Core;

// Безопасное чтение значений из словарей, полученных из JSON.
public static class DataReader
{
	public static float F(Godot.Collections.Dictionary d, string key, float def)
	{
		return d.TryGetValue(key, out Variant v) && IsNumber(v) ? (float)v.AsDouble() : def;
	}

	public static int I(Godot.Collections.Dictionary d, string key, int def)
	{
		return d.TryGetValue(key, out Variant v) && IsNumber(v) ? (int)System.Math.Round(v.AsDouble()) : def;
	}

	public static bool B(Godot.Collections.Dictionary d, string key, bool def)
	{
		return d.TryGetValue(key, out Variant v) && v.VariantType == Variant.Type.Bool ? v.AsBool() : def;
	}

	public static string S(Godot.Collections.Dictionary d, string key, string def)
	{
		return d.TryGetValue(key, out Variant v) && v.VariantType == Variant.Type.String ? v.AsString() : def;
	}

	public static Godot.Collections.Dictionary D(Godot.Collections.Dictionary d, string key)
	{
		if (d.TryGetValue(key, out Variant v) && v.VariantType == Variant.Type.Dictionary)
		{
			return v.AsGodotDictionary();
		}

		return new Godot.Collections.Dictionary();
	}

	public static Godot.Collections.Array A(Godot.Collections.Dictionary d, string key)
	{
		if (d.TryGetValue(key, out Variant v) && v.VariantType == Variant.Type.Array)
		{
			return v.AsGodotArray();
		}

		return new Godot.Collections.Array();
	}

	private static bool IsNumber(Variant v)
	{
		return v.VariantType == Variant.Type.Float || v.VariantType == Variant.Type.Int;
	}
}
