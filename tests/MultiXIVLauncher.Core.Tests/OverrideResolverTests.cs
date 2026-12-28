using MultiXIVLauncher.Core.Overrides;

namespace MultiXIVLauncher.Core.Tests;

public class OverrideResolverTests
{
    private static GroupSettings Group(int id, string[]? plugins = null, bool game = false, bool dalamud = false) =>
        new(id, plugins, game, dalamud);

    private static CharacterSettings Character(string[]? plugins, params GroupSettings[] groups) =>
        new(1, plugins, false, false, groups);

    [Fact]
    public void The_plugin_list_of_the_character_wins_over_its_groups()
    {
        Assert.Equal(["A"], OverrideResolver.ResolvePlugins(Character(["A"], Group(1, ["B"])))!);
    }

    [Fact]
    public void An_empty_list_on_the_character_means_no_plugin()
    {
        ISet<string>? plugins = OverrideResolver.ResolvePlugins(Character([], Group(1, ["B"])));

        Assert.NotNull(plugins);
        Assert.Empty(plugins);
    }

    [Fact]
    public void The_lists_of_the_groups_add_up()
    {
        ISet<string>? plugins = OverrideResolver.ResolvePlugins(Character(null, Group(1, ["A", "B"]), Group(2), Group(3, ["B", "C"])));

        Assert.Equal(["A", "B", "C"], plugins!.Order());
    }

    [Fact]
    public void Plugins_are_not_managed_when_nobody_has_a_list()
    {
        Assert.Null(OverrideResolver.ResolvePlugins(Character(null, Group(1))));
    }

    [Fact]
    public void Each_config_comes_from_the_first_group_that_shares_it()
    {
        CharacterSettings character = Character(null, Group(1), Group(2, dalamud: true), Group(3, game: true, dalamud: true), Group(4, game: true));

        Assert.Equal(3, OverrideResolver.GameConfigSource(character)!.Id);
        Assert.Equal(2, OverrideResolver.DalamudConfigSource(character)!.Id);
    }

    [Fact]
    public void A_character_with_its_own_config_ignores_the_groups()
    {
        GroupSettings[] groups = [Group(1, game: true, dalamud: true)];

        CharacterSettings ownGame = new(1, null, OwnGameConfig: true, OwnDalamudConfig: false, groups);
        Assert.Null(OverrideResolver.GameConfigSource(ownGame));
        Assert.NotNull(OverrideResolver.DalamudConfigSource(ownGame));

        CharacterSettings ownDalamud = new(1, null, OwnGameConfig: false, OwnDalamudConfig: true, groups);
        Assert.NotNull(OverrideResolver.GameConfigSource(ownDalamud));
        Assert.Null(OverrideResolver.DalamudConfigSource(ownDalamud));
    }
}
