using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// A theme of the player, as written in config.json: its name and its six colours, "#RRGGBB".
/// </summary>
public sealed class SavedTheme
{
	public string? Name { get; set; }

	public string[]? Colors { get; set; }
}

/// <summary>
/// The themes of the player and their names. Case does not matter in a name, and a built-in theme always wins over
/// one of the player with the same name.
/// </summary>
public static class ThemeList
{
	public const int MaxNameLength = 40;

	/// <summary>
	/// Removes what cannot be shown on one line, and cuts a long name. Returns null when nothing is left.
	/// </summary>
	public static string? CleanName(string? name)
	{
		string clean = Cut(string.Concat((name ?? "").Where(CanBeShown)).Trim(), MaxNameLength);
		return clean.All(c => Joiners.Contains(c) || char.IsWhiteSpace(c)) ? null : clean;
	}

	/// <summary>Invisible, but they hold together the parts of an emoji, or of a word in some languages.</summary>
	private const string Joiners = "\u200C\u200D";

	/// <summary>
	/// False for line breaks, and for the invisible characters that can turn a text around or hide a name.
	/// </summary>
	private static bool CanBeShown(char c)
	{
		return Joiners.Contains(c) || char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format
			or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator);
	}

	/// <summary>
	/// Returns the name itself, or with the first free number: "Coral (2)". The names of the built-in themes are
	/// always taken.
	/// </summary>
	public static string FreeName(string name, IEnumerable<string> taken)
	{
		HashSet<string> used = new(taken.Concat(BuiltInThemes.All.Select(theme => theme.Name)), StringComparer.OrdinalIgnoreCase);
		string clean = CleanName(name) ?? BuiltInThemes.Default.Name;
		if (!used.Contains(clean))
			return clean;

		// A copy of "Coral (2)" is "Coral (3)", not "Coral (2) (2)".
		string root = Regex.Replace(clean, @"(?<=.) \([0-9]+\)$", "");
		for (int number = 2; ; number++)
		{
			string suffix = $" ({number})";
			string candidate = Cut(root, MaxNameLength - suffix.Length) + suffix;
			if (!used.Contains(candidate))
				return candidate;
		}
	}

	/// <summary>
	/// Reads the themes of the configuration, which may have been edited by hand.
	/// </summary>
	/// <param name="ignored">How many were left out: damaged, or with a name already taken.</param>
	public static IReadOnlyList<Theme> Read(IEnumerable<SavedTheme?>? saved, out int ignored)
	{
		ignored = 0;
		List<Theme> themes = [];
		HashSet<string> used = new(BuiltInThemes.All.Select(theme => theme.Name), StringComparer.OrdinalIgnoreCase);
		foreach (SavedTheme? entry in saved ?? [])
		{
			if (CleanName(entry?.Name) is { } name && ThemePalette.TryParse(entry!.Colors, out ThemePalette? colors) && used.Add(name))
				themes.Add(new Theme(name, colors!));
			else
				ignored++;
		}
		return themes;
	}

	/// <summary>
	/// Finds a theme by its name, or returns the default one.
	/// </summary>
	public static Theme Active(string? name, IReadOnlyList<Theme> own)
	{
		return BuiltInThemes.All.Concat(own).FirstOrDefault(theme => theme.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
			?? BuiltInThemes.Default;
	}

	public static SavedTheme ToSaved(Theme theme)
	{
		return new SavedTheme { Name = theme.Name, Colors = theme.Colors.ToTexts() };
	}

	/// <summary>Never cuts between the two halves of a character such as an emoji.</summary>
	private static string Cut(string text, int length)
	{
		if (text.Length <= length)
			return text;
		return text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)].TrimEnd();
	}
}
