using System.IO;
using System.IO.Compression;
using System.Text.Json;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// Reads the style a player exports from Dalamud: JSON packed with gzip, where the interface of the plugins has about
/// fifty colours. Six are kept. Written from the format alone, without any code of Dalamud.
/// </summary>
internal static class DalamudStyle
{
	/// <summary>A style is about 5,000 bytes long.</summary>
	private const int MaxSize = 262_144;

	/// <summary>
	/// Returns null, or throws one of the exceptions caught by <see cref="ThemeCode.TryRead"/>, when it is not a style.
	/// </summary>
	internal static Theme? Read(byte[] packed)
	{
		if (Unpack(packed) is not { } json)
			return null;

		using JsonDocument document = JsonDocument.Parse(json);
		JsonElement root = document.RootElement;
		if (!root.TryGetProperty("col", out JsonElement colors)
			|| !TryColor(colors, "WindowBg", out Rgb background, out _)
			|| !TryColor(colors, "FrameBg", out Rgb frame, out double frameShare)
			|| !TryColor(colors, "Text", out Rgb text, out _)
			|| !TryColor(colors, "Button", out Rgb button, out double buttonShare)
			|| !TryColor(colors, "ButtonHovered", out Rgb hover, out double hoverShare)
			|| !TryColor(colors, "CheckMark", out Rgb mark, out _))
		{
			return null;
		}

		// The launcher has no transparent colour: each one is blended with what it covers.
		Rgb card = background.Mix(frame, frameShare);
		Rgb readable = MakeReadable(text, ThemeColors.MostReadableOn(background), ThemeReadability.TextNeeds);
		ThemePalette palette = new(background, card, readable, card.Mix(button, buttonShare), card.Mix(hover, hoverShare),
			MakeReadable(mark, readable, ThemeReadability.TitleNeeds));

		string? name = root.TryGetProperty("name", out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
		return new Theme(ThemeList.CleanName(name) ?? "Dalamud", palette);

		Rgb MakeReadable(Rgb color, Rgb towards, double needed)
		{
			for (int step = 0; step < 20; step++)
			{
				Rgb mixed = color.Mix(towards, step / 20.0);
				if (Rgb.Contrast(mixed, background) >= needed && Rgb.Contrast(mixed, card) >= needed)
					return mixed;
			}
			return towards;
		}
	}

	/// <summary>
	/// Stops at the first byte too many: a small code can hold gigabytes.
	/// </summary>
	private static byte[]? Unpack(byte[] packed)
	{
		using GZipStream gzip = new(new MemoryStream(packed), CompressionMode.Decompress);
		byte[] buffer = new byte[MaxSize + 1];
		int size = gzip.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
		return size > MaxSize ? null : buffer[..size];
	}

	private static bool TryColor(JsonElement colors, string name, out Rgb color, out double opacity)
	{
		color = default;
		opacity = 0;
		if (!colors.TryGetProperty(name, out JsonElement parts)
			|| !TryPart("X", out double red) || !TryPart("Y", out double green) || !TryPart("Z", out double blue) || !TryPart("W", out opacity))
		{
			return false;
		}
		color = Rgb.FromParts(red, green, blue);
		return true;

		bool TryPart(string part, out double value)
		{
			value = 0;
			if (!parts.TryGetProperty(part, out JsonElement number) || !number.TryGetDouble(out value) || !double.IsFinite(value))
				return false;

			value = double.Clamp(value, 0, 1);
			return true;
		}
	}
}
