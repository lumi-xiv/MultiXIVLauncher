using System.Collections.Generic;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// The names the pages of the launcher give to the colours of a theme, the same as in LauncherStyle.xaml.
/// </summary>
public static class ThemeResources
{
	public static IReadOnlyDictionary<string, Rgb> Brushes(ThemePalette p)
	{
		ThemeColors computed = ThemeColors.From(p);
		return new Dictionary<string, Rgb>
		{
			["ClrBgCard"] = p.Card,
			["ClrBgInput"] = computed.Input,
			["ClrBgTitleBar"] = computed.TitleBar,
			["ClrBgProgress"] = computed.Progress,
			["ClrBorder"] = computed.Border,
			["ClrScroll"] = computed.Scroll,
			["ClrAccent"] = p.Button,
			["ClrHover"] = p.Hover,
			["ClrTitle"] = p.Title,
			["ClrTextPrimary"] = p.Text,
			["ClrTextSecondary"] = computed.TextSecondary,
			["ClrTextMuted"] = computed.TextMuted,
			["ClrTextOnAccent"] = computed.TextOnButton,
			["ClrTextOnHover"] = computed.TextOnHover,
			["ClrTextOnCard"] = computed.TextOnCard,
		};
	}
}
