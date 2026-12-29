using System.Collections.Generic;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// The six colours a player chooses. Every other one is computed from them, see <see cref="ThemeColors"/>.
/// </summary>
public sealed record ThemePalette(Rgb Background, Rgb Card, Rgb Text, Rgb Button, Rgb Hover, Rgb Title)
{
	public const int Count = 6;

	/// <summary>
	/// Reads the six colours in their usual order: background, cards, text, buttons, hover, titles.
	/// </summary>
	public static bool TryParse(IReadOnlyList<string?>? texts, out ThemePalette? palette)
	{
		palette = null;
		if (texts?.Count != Count)
			return false;

		Rgb[] colors = new Rgb[Count];
		for (int i = 0; i < Count; i++)
		{
			if (!Rgb.TryParse(texts[i], out colors[i]))
				return false;
		}
		palette = new ThemePalette(colors[0], colors[1], colors[2], colors[3], colors[4], colors[5]);
		return true;
	}

	public string[] ToTexts()
	{
		return [$"{Background}", $"{Card}", $"{Text}", $"{Button}", $"{Hover}", $"{Title}"];
	}
}

public sealed record Theme(string Name, ThemePalette Colors);

/// <summary>
/// The themes that come with the launcher. "Broken Mountain" and "Coral" take colours of the Artisan plugin.
/// </summary>
public static class BuiltInThemes
{
	public static IReadOnlyList<Theme> All { get; } =
	[
		Make("MultiXIVLauncher", 0x101424, 0x1E1E2A, 0xE6E6E6, 0x4A90E2, 0xB993FF, 0xB993FF),
		Make("Broken Mountain", 0x462800, 0x5A2300, 0xFFFFFF, 0xA83C00, 0xFF5A00, 0xFF9900),
		Make("Coral", 0x0F0F0F, 0x1C1C1C, 0xEDEDED, 0xFF7358, 0xFF9A85, 0xFF7358),
		Make("Daylight", 0xF0F0F0, 0xFFFFFF, 0x1A1A1A, 0x2A64C9, 0x1B4A9C, 0x5B3FB5),
		Make("Gridania", 0x0E1A14, 0x16261D, 0xE4EFE6, 0x2F8F5B, 0xD9B44A, 0x8FD694),
		Make("Thavnair", 0x1F0F1E, 0x2C1729, 0xF5E6EF, 0xC2408A, 0xF5A04C, 0xFF8CC6),
	];

	public static Theme Default => All[0];

	private static Theme Make(string name, int background, int card, int text, int button, int hover, int title)
	{
		return new Theme(name, new ThemePalette(Color(background), Color(card), Color(text), Color(button), Color(hover), Color(title)));

		static Rgb Color(int value) => new((byte)(value >> 16), (byte)(value >> 8), (byte)value);
	}
}
