using MultiXIVLauncher.Core.Themes;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>What the page of the themes does, on a copy: nothing here writes anything.</summary>
public class ThemeEditorTests
{
    private static readonly ThemePalette Coral = BuiltInThemes.All[2].Colors;
    private static readonly ThemePalette Changed = Coral with { Text = new Rgb(1, 2, 3) };

    private static ThemeEditor Editor(string active, params string[] own) => new([.. own.Select(name => new Theme(name, Coral))], active);

    private static IEnumerable<string> OwnNames(ThemeEditor editor) => editor.Own.Select(theme => theme.Name);

    [Fact]
    public void Lists_the_built_in_themes_then_those_of_the_player()
    {
        ThemeEditor editor = Editor("Mine", "Mine", "Other");

        Assert.Equal([.. BuiltInThemes.All.Select(theme => theme.Name), "Mine", "Other"], editor.All.Select(theme => theme.Name));
        Assert.Equal("Mine", editor.Current.Name);
        Assert.True(editor.IsOwn);
    }

    [Fact]
    public void Starts_with_the_default_theme_when_the_active_one_is_gone()
    {
        ThemeEditor editor = Editor("Gone");

        Assert.Same(BuiltInThemes.Default, editor.Current);
        Assert.False(editor.IsOwn);
    }

    [Fact]
    public void Changing_a_theme_of_the_player_keeps_its_name_and_place()
    {
        ThemeEditor editor = Editor("Mine", "First", "Mine", "Last");

        editor.ChangeColors(Changed);

        Assert.Equal(new Theme("Mine", Changed), editor.Current);
        Assert.Equal(["First", "Mine", "Last"], OwnNames(editor));
        Assert.Equal(Changed, editor.Own[1].Colors);
    }

    [Fact]
    public void Changing_a_built_in_theme_makes_one_copy()
    {
        ThemeEditor editor = Editor("Coral", "Coral (2)");

        editor.ChangeColors(Changed);
        editor.ChangeColors(Changed with { Title = new Rgb(4, 5, 6) });

        Assert.Equal("Coral (3)", editor.Current.Name);
        Assert.Equal(["Coral (2)", "Coral (3)"], OwnNames(editor));
        Assert.Equal(Coral, BuiltInThemes.All[2].Colors);
    }

    [Fact]
    public void The_same_colors_are_not_a_change()
    {
        ThemeEditor editor = Editor("Coral");

        editor.ChangeColors(Coral with { });

        Assert.Empty(editor.Own);
        Assert.Equal("Coral", editor.Current.Name);
    }

    [Fact]
    public void Duplicates_the_current_theme_and_chooses_the_copy()
    {
        ThemeEditor editor = Editor("Mine", "Mine");

        editor.Duplicate();

        Assert.Equal(new Theme("Mine (2)", Coral), editor.Current);
        Assert.Equal(["Mine", "Mine (2)"], OwnNames(editor));
    }

    [Theory]
    [InlineData(" New ", "New")]
    [InlineData("MINE", "MINE")]
    [InlineData("Mine", "Mine")]
    [InlineData("other", "other (2)")]
    [InlineData("Coral", "Coral (2)")]
    public void Renames_with_a_free_name(string typed, string expected)
    {
        ThemeEditor editor = Editor("Mine", "Mine", "Other");

        Assert.True(editor.Rename(typed));

        Assert.Equal(expected, editor.Current.Name);
        Assert.Equal([expected, "Other"], OwnNames(editor));
    }

    [Fact]
    public void Refuses_an_empty_name()
    {
        ThemeEditor editor = Editor("Mine", "Mine");

        Assert.False(editor.Rename(" \n "));
        Assert.Equal("Mine", editor.Current.Name);
    }

    [Fact]
    public void Deleting_goes_back_to_the_default_theme()
    {
        ThemeEditor editor = Editor("Mine", "Mine", "Other");

        editor.Delete();

        Assert.Same(BuiltInThemes.Default, editor.Current);
        Assert.Equal(["Other"], OwnNames(editor));
    }

    [Fact]
    public void A_built_in_theme_is_neither_renamed_nor_deleted()
    {
        ThemeEditor editor = Editor("Coral", "Mine");

        Assert.False(editor.Rename("Reef"));
        editor.Delete();

        Assert.Equal("Coral", editor.Current.Name);
        Assert.Equal(["Mine"], OwnNames(editor));
    }

    [Fact]
    public void An_added_theme_never_replaces_another()
    {
        ThemeEditor editor = Editor("Coral", "Mine");

        editor.Add(new Theme("mine", Changed));

        Assert.Equal(new Theme("mine (2)", Changed), editor.Current);
        Assert.Equal(["Mine", "mine (2)"], OwnNames(editor));
    }

    [Fact]
    public void The_list_it_was_given_is_left_alone()
    {
        List<Theme> given = [new Theme("Mine", Coral)];
        ThemeEditor editor = new(given, "Mine");

        editor.ChangeColors(Changed);
        editor.Delete();

        Assert.Equal([new Theme("Mine", Coral)], given);
    }
}
