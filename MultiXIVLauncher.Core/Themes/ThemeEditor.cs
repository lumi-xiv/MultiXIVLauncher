using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Themes;

/// <summary>
/// The themes while the player changes them: a copy, which the page shows and then saves, or forgets.
/// </summary>
public sealed class ThemeEditor
{
	private readonly List<Theme> _own;

	public ThemeEditor(IReadOnlyList<Theme> own, string? activeName)
	{
		_own = [.. own];
		Current = ThemeList.Active(activeName, _own);
	}

	/// <summary>The one on screen.</summary>
	public Theme Current { get; private set; }

	/// <summary>Themes of the player.</summary>
	public IReadOnlyList<Theme> Own => _own;

	public IEnumerable<Theme> All => BuiltInThemes.All.Concat(_own);

	/// <summary>False for a built-in theme, which can be neither changed, renamed nor deleted.</summary>
	public bool IsOwn => _own.Contains(Current);

	public void Choose(string name)
	{
		Current = ThemeList.Active(name, _own);
	}

	/// <summary>
	/// Changes the colours of the current theme. For a built-in one, a copy is made and becomes the current theme.
	/// </summary>
	public void ChangeColors(ThemePalette colors)
	{
		if (colors == Current.Colors)
			return;

		if (IsOwn)
			Replace(Current with { Colors = colors });
		else
			Add(Current with { Colors = colors });
	}

	public void Duplicate()
	{
		Add(Current);
	}

	/// <summary>
	/// Renames the current theme. A name already used gets a number.
	/// </summary>
	/// <returns>False when the name is empty, or the theme is a built-in one.</returns>
	public bool Rename(string name)
	{
		if (!IsOwn || ThemeList.CleanName(name) is not { } clean)
			return false;

		Replace(Current with { Name = ThemeList.FreeName(clean, _own.Where(theme => theme != Current).Select(theme => theme.Name)) });
		return true;
	}

	/// <summary>
	/// Deletes the current theme and goes back to the default one.
	/// </summary>
	public void Delete()
	{
		if (_own.Remove(Current))
			Current = BuiltInThemes.Default;
	}

	/// <summary>
	/// Adds a theme under a free name, and makes it the current one.
	/// </summary>
	public void Add(Theme theme)
	{
		Current = theme with { Name = ThemeList.FreeName(theme.Name, _own.Select(own => own.Name)) };
		_own.Add(Current);
	}

	private void Replace(Theme changed)
	{
		_own[_own.IndexOf(Current)] = changed;
		Current = changed;
	}
}
