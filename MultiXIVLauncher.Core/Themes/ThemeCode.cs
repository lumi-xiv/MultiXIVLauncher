using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// The text players send each other to share a theme: "MXT1", then a name and six colours as JSON in base64.
/// A Dalamud style ("DS1") is read too. A code comes from anyone: nothing in it is trusted.
/// </summary>
public static class ThemeCode
{
	private const string Prefix = "MXT1";

	private const string DalamudPrefix = "DS1";

	/// <summary>A code of the launcher has about 200 characters, a Dalamud style about 2,000.</summary>
	private const int MaxLength = 65_536;

	public static string Write(Theme theme)
	{
		return Prefix + Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new { n = theme.Name, c = theme.Colors.ToTexts() }));
	}

	/// <summary>
	/// Reads a code, even with the spaces, line breaks and backquotes a chat adds. Never throws.
	/// </summary>
	public static bool TryRead(string? text, out Theme? theme)
	{
		theme = null;
		if (text == null || text.Length > MaxLength)
			return false;

		string code = string.Concat(text.Where(c => c != '`' && !char.IsWhiteSpace(c)));
		try
		{
			theme = code.StartsWith(Prefix, StringComparison.Ordinal) ? ReadOwn(Convert.FromBase64String(code[Prefix.Length..]))
				: code.StartsWith(DalamudPrefix, StringComparison.Ordinal) ? DalamudStyle.Read(Convert.FromBase64String(code[DalamudPrefix.Length..]))
				: null;
		}
		// Not base64, not gzip, not JSON, or not the JSON of a theme.
		catch (Exception ex) when (ex is FormatException or InvalidDataException or JsonException or InvalidOperationException)
		{
			theme = null;
		}
		return theme != null;
	}

	private static Theme? ReadOwn(byte[] json)
	{
		using JsonDocument document = JsonDocument.Parse(json);
		if (!document.RootElement.TryGetProperty("n", out JsonElement name) || !document.RootElement.TryGetProperty("c", out JsonElement colors))
			return null;

		return ThemeList.CleanName(name.GetString()) is { } clean
			&& ThemePalette.TryParse(colors.EnumerateArray().Take(ThemePalette.Count + 1).Select(color => color.GetString()).ToList(), out ThemePalette? palette)
				? new Theme(clean, palette!)
				: null;
	}
}
