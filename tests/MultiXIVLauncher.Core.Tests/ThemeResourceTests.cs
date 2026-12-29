using System.Text.RegularExpressions;
using MultiXIVLauncher.Core.Themes;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>
/// Every colour on screen must come from the theme, and change with it. These tests read the source of the pages.
/// </summary>
public partial class ThemeResourceTests
{
    private static readonly string StyleFile = Path.Combine("Themes", "LauncherStyle.xaml");

    /// <summary>Made of several colours, or not a brush: written in ThemeService.</summary>
    private static readonly string[] MadeByTheLauncher = ["BgGradient", "ClrBgOverlay", "ColorTitle", "GlowEffect"];

    private static readonly Dictionary<string, string> Pages = Sources("*.xaml");

    private static readonly Dictionary<string, string> Code = Sources("*.cs");

    private static Dictionary<string, string> Sources(string pattern) => Directory
        .EnumerateFiles(InterfaceTextTests.LauncherDir, pattern, SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(InterfaceTextTests.LauncherDir, path))
        .Where(path => !path.StartsWith("obj") && !path.StartsWith("bin"))
        .ToDictionary(path => path, path => File.ReadAllText(Path.Combine(InterfaceTextTests.LauncherDir, path)));

    [GeneratedRegex(@"\{StaticResource (Clr\w+|Color\w+|BgGradient|GlowEffect)\}")]
    private static partial Regex FixedReference();

    [GeneratedRegex(@"\{DynamicResource (\w+)\}")]
    private static partial Regex DynamicReference();

    [GeneratedRegex(""""(?:\b(?:Background|Foreground|BorderBrush|Fill|Stroke|CaretBrush|SelectionBrush)=|Property="(?:Background|Foreground|BorderBrush|Fill|Stroke|CaretBrush|SelectionBrush)" Value=)"(?!\{|Transparent")[^"]*"""")]
    private static partial Regex WrittenColor();

    [GeneratedRegex("""<SolidColorBrush x:Key="(\w+)" Color="([^"]+)"/>""")]
    private static partial Regex Brush();

    private static IEnumerable<string> Matches(Dictionary<string, string> sources, Regex regex) =>
        sources.SelectMany(source => regex.Matches(source.Value).Select(match => $"{source.Key}: {match.Value}"));

    [Fact]
    public void The_pages_are_found()
    {
        Assert.Contains(StyleFile, Pages.Keys);
        Assert.InRange(Pages.Count, 20, 100);
        Assert.InRange(Code.Count, 20, 200);
    }

    [Fact]
    public void Pages_follow_the_theme()
    {
        Assert.Empty(Matches(Pages, FixedReference()));
        Assert.Empty(Matches(Code, new Regex(@"FindResource\(""(Clr|Color|BgGradient|GlowEffect)\w*""\)")));
    }

    [Fact]
    public void No_color_is_written_in_a_page()
    {
        Assert.Empty(Matches(Pages, WrittenColor()));
        Assert.Empty(Matches(Code, new Regex(@"\b(Brushes\.(?!Transparent)|Colors\.(?!Transparent)|Color\.From(Rgb|Argb)\(\s*[0-9])\w*")));
    }

    [Fact]
    public void Every_color_used_is_defined()
    {
        HashSet<string> defined = [.. ThemeResources.Brushes(BuiltInThemes.Default.Colors).Keys, .. MadeByTheLauncher];
        IEnumerable<string> used = Pages.Values.SelectMany(page => DynamicReference().Matches(page))
            .Concat(Code.Values.SelectMany(code => Regex.Matches(code, @"SetResourceReference\([^,]+, ""(\w+)""\)")))
            .Select(match => match.Groups[1].Value).Distinct();

        Assert.NotEmpty(used);
        Assert.Empty(used.Except(defined));

        string service = Code[Path.Combine("Services", "ThemeService.cs")], style = Pages[StyleFile];
        Assert.All(MadeByTheLauncher, name => Assert.Contains($"\"{name}\"", service));
        Assert.All(defined, name => Assert.Contains($"x:Key=\"{name}\"", style));
    }

    [Fact]
    public void The_style_file_has_the_colors_of_the_default_theme()
    {
        IReadOnlyDictionary<string, Rgb> theme = ThemeResources.Brushes(BuiltInThemes.Default.Colors);
        Dictionary<string, string> written = Brush().Matches(Pages[StyleFile]).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        Assert.All(theme, color => Assert.Equal(color.Value.ToString(), written[color.Key]));
    }

    [Fact]
    public void A_theme_reaches_the_names_the_pages_use()
    {
        Rgb Color(int value) => new((byte)value, (byte)value, (byte)value);
        ThemePalette palette = new(Color(1), Color(2), Color(250), Color(4), Color(5), Color(6));

        IReadOnlyDictionary<string, Rgb> brushes = ThemeResources.Brushes(palette);

        Assert.Equal(palette.Card, brushes["ClrBgCard"]);
        Assert.Equal(palette.Text, brushes["ClrTextPrimary"]);
        Assert.Equal(palette.Button, brushes["ClrAccent"]);
        Assert.Equal(palette.Hover, brushes["ClrHover"]);
        Assert.Equal(palette.Title, brushes["ClrTitle"]);
        ThemeColors computed = ThemeColors.From(palette);
        Assert.Equal(computed.Input, brushes["ClrBgInput"]);
        Assert.Equal(computed.TitleBar, brushes["ClrBgTitleBar"]);
        Assert.Equal(computed.Progress, brushes["ClrBgProgress"]);
        Assert.Equal(computed.Border, brushes["ClrBorder"]);
        Assert.Equal(computed.Scroll, brushes["ClrScroll"]);
        Assert.Equal(computed.TextSecondary, brushes["ClrTextSecondary"]);
        Assert.Equal(computed.TextMuted, brushes["ClrTextMuted"]);
        Assert.Equal(computed.TextOnButton, brushes["ClrTextOnAccent"]);
        Assert.Equal(computed.TextOnHover, brushes["ClrTextOnHover"]);
        Assert.Equal(computed.TextOnCard, brushes["ClrTextOnCard"]);
    }
}
