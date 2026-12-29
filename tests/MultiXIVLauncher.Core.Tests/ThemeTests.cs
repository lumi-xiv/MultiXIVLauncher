using MultiXIVLauncher.Core.Themes;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>The colours of a theme, those computed from them, and the themes kept in the configuration.</summary>
public class ThemeTests
{
    private static readonly ThemePalette Default = BuiltInThemes.Default.Colors;

    public static TheoryData<string> BuiltInNames => [.. BuiltInThemes.All.Select(theme => theme.Name)];

    private static Rgb Color(string text)
    {
        Assert.True(Rgb.TryParse(text, out Rgb color), text);
        return color;
    }

    private static SavedTheme Saved(string? name, params string[] colors) => new()
    {
        Name = name,
        Colors = colors.Length > 0 ? colors : ["#0F0F0F", "#1C1C1C", "#EDEDED", "#FF7358", "#FF9A85", "#FF7358"],
    };

    private static Theme Own(string name) => new(name, BuiltInThemes.All[2].Colors);

    [Theory]
    [InlineData("#4a90e2")]
    [InlineData("4A90E2")]
    [InlineData(" #4A90E2 ")]
    public void Reads_a_color_as_people_type_it(string text)
    {
        Assert.True(Rgb.TryParse(text, out Rgb color));
        Assert.Equal(new Rgb(0x4A, 0x90, 0xE2), color);
        Assert.Equal("#4A90E2", color.ToString());
    }

    [Theory]
    [InlineData("#FFF")]
    [InlineData("#12345G")]
    [InlineData("##12345")]
    [InlineData("# 12345")]
    [InlineData("#+12345")]
    [InlineData("#FF4A90E2")]
    [InlineData("")]
    [InlineData(null)]
    public void Refuses_what_is_not_a_color(string? text)
    {
        Assert.False(Rgb.TryParse(text, out _));
    }

    [Fact]
    public void Contrast_goes_from_1_to_21()
    {
        Rgb black = new(0, 0, 0), white = new(255, 255, 255);
        Assert.Equal(1, Rgb.Contrast(white, white), 6);
        Assert.Equal(21, Rgb.Contrast(white, black), 6);
        Assert.Equal(21, Rgb.Contrast(black, white), 6);
    }

    [Theory]
    [MemberData(nameof(BuiltInNames))]
    public void Hue_saturation_lightness_come_back_to_the_same_color(string name)
    {
        ThemePalette colors = BuiltInThemes.All.Single(theme => theme.Name == name).Colors;
        Assert.All([colors.Background, colors.Card, colors.Text, colors.Button, colors.Hover, colors.Title], color =>
        {
            (double hue, double saturation, double lightness) = color.ToHsl();
            Assert.InRange(hue, 0, 360);
            Assert.InRange(saturation, 0, 1);
            Assert.InRange(lightness, 0, 1);
            Assert.Equal(color, Rgb.FromHsl(hue, saturation, lightness));
        });
    }

    [Theory]
    [InlineData(0, 1, 0.5, "#FF0000")]
    [InlineData(120, 1, 0.5, "#00FF00")]
    [InlineData(240, 1, 0.5, "#0000FF")]
    [InlineData(360, 1, 0.5, "#FF0000")]
    [InlineData(200, 0, 0, "#000000")]
    [InlineData(200, 1, 1, "#FFFFFF")]
    public void Makes_a_color_from_the_three_sliders(double hue, double saturation, double lightness, string expected)
    {
        Assert.Equal(expected, Rgb.FromHsl(hue, saturation, lightness).ToString());
    }

    [Fact]
    public void The_built_in_themes_are_the_six_of_the_design()
    {
        Assert.Equal(["MultiXIVLauncher", "Broken Mountain", "Coral", "Daylight", "Gridania", "Thavnair"], BuiltInThemes.All.Select(theme => theme.Name));
        Assert.Same(BuiltInThemes.All[0], BuiltInThemes.Default);
        Assert.Equal(new ThemePalette(Color("#101424"), Color("#1E1E2A"), Color("#E6E6E6"), Color("#4A90E2"), Color("#B993FF"), Color("#B993FF")), Default);
    }

    [Fact]
    public void Computes_the_other_colors_of_the_default_theme()
    {
        ThemeColors colors = ThemeColors.From(Default);

        Assert.Equal("#1B1F2E", colors.BackgroundEnd.ToString());
        Assert.Equal("#191B28", colors.Input.ToString());
        Assert.Equal("#141726", colors.TitleBar.ToString());
        Assert.Equal("#1F2332", colors.Border.ToString());
        Assert.Equal("#32323D", colors.Progress.ToString());
        Assert.Equal("#64646C", colors.Scroll.ToString());
        Assert.Equal("#A4A4A8", colors.TextSecondary.ToString());
        Assert.Equal("#828288", colors.TextMuted.ToString());
        Assert.Equal("#FFFFFF", colors.TextOnButton.ToString());
        Assert.Equal("#1A1A1A", colors.TextOnHover.ToString());
        Assert.Equal("#FFFFFF", colors.TextOnCard.ToString());
    }

    [Fact]
    public void Text_on_a_light_card_is_dark()
    {
        ThemePalette daylight = BuiltInThemes.All.Single(theme => theme.Name == "Daylight").Colors;
        Assert.Equal("#1A1A1A", ThemeColors.From(daylight).TextOnCard.ToString());
    }

    [Fact]
    public void The_default_theme_stays_close_to_the_former_colors()
    {
        ThemeColors colors = ThemeColors.From(Default);

        AssertClose("#191E33", colors.BackgroundEnd, 5);
        AssertClose("#191B2A", colors.Input, 5);
        AssertClose("#141622", colors.TitleBar, 5);
        AssertClose("#1F2235", colors.Border, 5);
        AssertClose("#333333", colors.Progress, 10);
        AssertClose("#808080", colors.TextMuted, 10);

        static void AssertClose(string former, Rgb now, int most)
        {
            Rgb before = Color(former);
            int gap = new[] { before.R - now.R, before.G - now.G, before.B - now.B }.Max(Math.Abs);
            Assert.True(gap <= most, $"{former} is now {now}: {gap} apart");
        }
    }

    [Theory]
    [MemberData(nameof(BuiltInNames))]
    public void Every_built_in_theme_is_readable(string name)
    {
        ThemePalette colors = BuiltInThemes.All.Single(theme => theme.Name == name).Colors;
        Assert.Empty(ThemeReadability.Check(colors));
        Assert.False(ThemeReadability.IsUnusable(colors));
    }

    [Theory]
    [InlineData(ReadabilityPair.TextOnBackground, 4.5, "#FFFFFF", "#000000", "#808080", "#808080", "#808080")]
    [InlineData(ReadabilityPair.TextOnCard, 4.5, "#000000", "#FFFFFF", "#808080", "#808080", "#808080")]
    [InlineData(ReadabilityPair.TitleOnBackground, 3, "#FFFFFF", "#000000", "#757575", "#808080", "#A0A0A0")]
    [InlineData(ReadabilityPair.TitleOnCard, 3, "#000000", "#FFFFFF", "#757575", "#808080", "#A0A0A0")]
    [InlineData(ReadabilityPair.ButtonOnCard, 1.5, "#000000", "#000000", "#FFFFFF", "#101010", "#FFFFFF")]
    public void Warns_about_each_unreadable_pair(ReadabilityPair pair, double needed, string background, string card, string text, string button, string title)
    {
        ThemePalette colors = new(Color(background), Color(card), Color(text), Color(button), Color("#808080"), Color(title));

        ReadabilityWarning warning = Assert.Single(ThemeReadability.Check(colors));
        Assert.Equal(pair, warning.Pair);
        Assert.Equal(needed, warning.Needed);
        Assert.InRange(warning.Contrast, 1, needed);
    }

    [Fact]
    public void Unusable_means_text_that_cannot_be_seen()
    {
        Assert.True(ThemeReadability.IsUnusable(Default with { Text = Default.Card, Background = Color("#FFFFFF") }));
        Assert.True(ThemeReadability.IsUnusable(Default with { Text = Default.Background, Card = Color("#FFFFFF") }));
        // The titles are also the text of most buttons, those of the menu included.
        Assert.True(ThemeReadability.IsUnusable(Default with { Title = Default.Card, Background = Color("#FFFFFF") }));
        Assert.True(ThemeReadability.IsUnusable(Default with { Title = Default.Background, Card = Color("#FFFFFF"), Text = Color("#808080") }));
        // Hard to read, but still there: contrast of 2.3 on the cards.
        Assert.False(ThemeReadability.IsUnusable(Default with { Text = Color("#555560") }));
    }

    [Fact]
    public void Gives_a_free_name()
    {
        Assert.Equal("Mine", ThemeList.FreeName(" Mine ", []));
        Assert.Equal("Mine (2)", ThemeList.FreeName("Mine", ["mine"]));
        Assert.Equal("Mine (3)", ThemeList.FreeName("Mine", ["Mine", "Mine (2)"]));
        Assert.Equal("Mine (3)", ThemeList.FreeName("Mine (2)", ["Mine", "Mine (2)"]));
    }

    [Fact]
    public void The_name_of_a_built_in_theme_is_never_free()
    {
        Assert.Equal("Coral (2)", ThemeList.FreeName("Coral", []));
        Assert.Equal("coral (3)", ThemeList.FreeName("coral", ["Coral (2)"]));
    }

    [Fact]
    public void A_long_name_keeps_room_for_its_number()
    {
        string name = new('a', ThemeList.MaxNameLength);

        string second = ThemeList.FreeName(name, [name]);
        Assert.Equal(new string('a', 36) + " (2)", second);
        Assert.Equal(new string('a', 36) + " (3)", ThemeList.FreeName(name, [name, second]));
    }

    [Theory]
    [InlineData("  Coral  ", "Coral")]
    [InlineData("Co\r\nral\u0007\u2028", "Coral")]
    [InlineData("Montagne brisée", "Montagne brisée")]
    // Turns the text around, or cannot be seen at all.
    [InlineData("\u202EReef\u202C", "Reef")]
    [InlineData("\u200B", null)]
    [InlineData("\u200D \u200D", null)]
    // Holds together the parts of an emoji, or of a Persian word.
    [InlineData("\U0001F469\u200D\U0001F3A4", "\U0001F469\u200D\U0001F3A4")]
    [InlineData("\u0645\u06CC\u200C\u062E", "\u0645\u06CC\u200C\u062E")]
    [InlineData("\t \n", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Cleans_a_name(string? name, string? expected)
    {
        Assert.Equal(expected, ThemeList.CleanName(name));
    }

    [Fact]
    public void Cuts_a_long_name_without_breaking_a_character()
    {
        Assert.Equal(new string('a', 40), ThemeList.CleanName(new string('a', 100)));
        Assert.Equal(new string('a', 39), ThemeList.CleanName(new string('a', 39) + "\U0001F3B5"));
    }

    [Fact]
    public void Survives_a_damaged_list()
    {
        SavedTheme?[] saved =
        [
            null,
            Saved(" "),
            new SavedTheme { Name = "No colors" },
            Saved("Five colors", "#0F0F0F", "#1C1C1C", "#EDEDED", "#FF7358", "#FF9A85"),
            Saved("Bad color", "#0F0F0F", "#1C1C1C", "#EDEDED", "#FF7358", "#FF9A85", "red"),
            new SavedTheme { Name = "Null color", Colors = ["#0F0F0F", null!, "#EDEDED", "#FF7358", "#FF9A85", "#FF7358"] },
            Saved("Mine"),
            Saved("MINE"),
            Saved("Coral"),
            Saved("Other"),
        ];

        IReadOnlyList<Theme> themes = ThemeList.Read(saved, out int ignored);

        Assert.Equal(["Mine", "Other"], themes.Select(theme => theme.Name));
        Assert.Equal(8, ignored);
        Assert.Empty(ThemeList.Read(null, out ignored));
        Assert.Equal(0, ignored);
    }

    [Fact]
    public void A_saved_theme_comes_back_the_same()
    {
        Theme theme = new("Mine", BuiltInThemes.All[4].Colors);

        SavedTheme saved = ThemeList.ToSaved(theme);

        Assert.Equal(["#0E1A14", "#16261D", "#E4EFE6", "#2F8F5B", "#D9B44A", "#8FD694"], saved.Colors!);
        Assert.Equal(theme, Assert.Single(ThemeList.Read([saved], out _)));
    }

    [Fact]
    public void Finds_the_active_theme()
    {
        Assert.Equal("Mine", ThemeList.Active("mine", [Own("Mine")]).Name);
        Assert.Equal("Gridania", ThemeList.Active("Gridania", [Own("Mine")]).Name);
    }

    [Theory]
    [InlineData("Gone")]
    [InlineData("")]
    [InlineData(null)]
    public void An_unknown_active_theme_is_the_default_one(string? name)
    {
        Assert.Same(BuiltInThemes.Default, ThemeList.Active(name, [Own("Mine")]));
    }
}
