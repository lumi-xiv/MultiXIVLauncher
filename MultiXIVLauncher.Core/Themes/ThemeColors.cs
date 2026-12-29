using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// The colours computed from the six of a theme.
/// </summary>
/// <param name="BackgroundEnd">Where the gradient of the background ends.</param>
/// <param name="TextOnCard">Black or white, never a colour of the theme: always readable, even when the theme is not.</param>
public sealed record ThemeColors(Rgb BackgroundEnd, Rgb Input, Rgb TitleBar, Rgb Border, Rgb Progress, Rgb Scroll,
	Rgb TextSecondary, Rgb TextMuted, Rgb TextOnButton, Rgb TextOnHover, Rgb TextOnCard)
{
	internal static readonly Rgb Light = new(0xFF, 0xFF, 0xFF);

	internal static readonly Rgb Dark = new(0x1A, 0x1A, 0x1A);

	public static ThemeColors From(ThemePalette p)
	{
		return new ThemeColors(
			BackgroundEnd: p.Background.Mix(p.Text, 0.05),
			Input: p.Card.Mix(p.Background, 0.35),
			TitleBar: p.Card.Mix(p.Background, 0.7),
			Border: p.Background.Mix(p.Text, 0.07),
			Progress: p.Card.Mix(p.Text, 0.1),
			Scroll: p.Card.Mix(p.Text, 0.35),
			TextSecondary: p.Card.Mix(p.Text, 0.67),
			TextMuted: p.Card.Mix(p.Text, 0.5),
			TextOnButton: OnButton(p.Button),
			TextOnHover: OnButton(p.Hover),
			TextOnCard: MostReadableOn(p.Card));
	}

	/// <summary>White as long as it can be read: the blue buttons of the default theme keep it.</summary>
	private static Rgb OnButton(Rgb button)
	{
		return Rgb.Contrast(Light, button) >= 3 ? Light : Dark;
	}

	internal static Rgb MostReadableOn(Rgb color)
	{
		return Rgb.Contrast(Light, color) >= Rgb.Contrast(Dark, color) ? Light : Dark;
	}
}

public enum ReadabilityPair
{
	TextOnBackground,
	TextOnCard,
	TitleOnBackground,
	TitleOnCard,
	ButtonOnCard,
}

public sealed record ReadabilityWarning(ReadabilityPair Pair, double Contrast, double Needed);

/// <summary>
/// Tells when a theme is hard to read. It only warns: a player is free to keep the theme.
/// </summary>
public static class ThemeReadability
{
	internal const double TextNeeds = 4.5;

	internal const double TitleNeeds = 3;

	private const double ButtonNeeds = 1.5;

	private const double Unusable = 2;

	public static IReadOnlyList<ReadabilityWarning> Check(ThemePalette p)
	{
		ReadabilityWarning[] pairs =
		[
			new(ReadabilityPair.TextOnBackground, Rgb.Contrast(p.Text, p.Background), TextNeeds),
			new(ReadabilityPair.TextOnCard, Rgb.Contrast(p.Text, p.Card), TextNeeds),
			new(ReadabilityPair.TitleOnBackground, Rgb.Contrast(p.Title, p.Background), TitleNeeds),
			new(ReadabilityPair.TitleOnCard, Rgb.Contrast(p.Title, p.Card), TitleNeeds),
			new(ReadabilityPair.ButtonOnCard, Rgb.Contrast(p.Button, p.Card), ButtonNeeds),
		];
		return pairs.Where(pair => pair.Contrast < pair.Needed).ToList();
	}

	/// <summary>
	/// True when the text can hardly be seen at all: a player who saves such a theme may not find the way back.
	/// The titles count too, since most buttons write in their colour.
	/// </summary>
	public static bool IsUnusable(ThemePalette p)
	{
		return new[] { p.Text, p.Title }.Any(text => Rgb.Contrast(text, p.Background) < Unusable || Rgb.Contrast(text, p.Card) < Unusable);
	}
}
