using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>What happens when a part of a launch fails. Fixed after 3.0.2.</summary>
public sealed class LaunchSafetyTests : IDisposable
{
    private const string Xiv = @"Characters\1\AppData\Roaming\XIVLauncher\";
    private const string GameDir = @"Characters\1\Documents\My Games\FINAL FANTASY XIV - A Realm Reborn\";
    private const string Boot = @"\AppData\Roaming\XIVLauncher\addon\Hooks\15.0.0.0\Dalamud.Boot.dll";

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    /// <summary>Cannot link "addon": leaves nothing, or a link that leads elsewhere.</summary>
    private sealed class FailingLinker(string? elsewhere = null) : IDirectoryLinker
    {
        public void Create(string linkPath, string targetPath)
        {
            if (!linkPath.EndsWith("addon"))
            {
                new JunctionLinker().Create(linkPath, targetPath);
                return;
            }
            if (elsewhere != null)
                new JunctionLinker().Create(linkPath, elsewhere);
            throw new IOException("refused");
        }
    }

    [Fact]
    public void A_folder_that_cannot_be_linked_does_not_stop_the_others()
    {
        var results = new SharedStore(_root.Layout, new FailingLinker()).EnsureLinks(["addon", "runtime"], 1);

        Assert.Equal([new("addon", LinkState.Failed, "refused"), new("runtime", LinkState.Linked)], results);
        Assert.True(FsUtil.IsLink(_root.At(Xiv + "runtime")));
    }

    [Fact]
    public void A_link_that_still_leads_elsewhere_is_told_apart()
    {
        string elsewhere = _root.Folder(@"old\addon");

        var results = new SharedStore(_root.Layout, new FailingLinker(elsewhere)).EnsureLinks(["addon", "runtime"], 1);

        Assert.Equal([LinkState.LeadsElsewhere, LinkState.Linked], results.Select(r => r.State));
    }

    [Fact]
    public void A_merge_whose_links_fail_is_not_reported_as_done()
    {
        _root.Write(Xiv + @"addon\a.txt", "a");

        Assert.Throws<IOException>(() => new SharedStore(_root.Layout, new FailingLinker()).Migrate(["addon"], 1));
        Assert.Equal("a", _root.Read(@"Shared\XIVLauncher\addon\a.txt"));
    }

    private IReadOnlyList<string> Prepare(List<string> errors) =>
        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), new(1, null, false, false, [new(2, ["A"], true, true)]), null, errors.Add);

    private void Plugin() =>
        _root.Write(@"Shared\XIVLauncher\installedPlugins\A\1.0.0.0\A.json", """{ "InternalName": "A", "WorkingPluginId": "11111111-1111-1111-1111-111111111111" }""");

    [Fact]
    public void The_backup_is_the_Dalamud_settings_from_before_those_of_the_group()
    {
        _root.Write(Xiv + "dalamudConfig.json", """{ "GlobalUiScale": 1 }""");
        _root.Write(@"Groups\2\dalamudConfig.json", """{ "GlobalUiScale": 2 }""");
        Plugin();

        Assert.Equal(2, Prepare([]).Count);

        Assert.Equal(2, (int)JsonNode.Parse(_root.Read(Xiv + "dalamudConfig.json"))!["GlobalUiScale"]!);
        Assert.Equal("""{ "GlobalUiScale": 1 }""", _root.Read(Xiv + "dalamudConfig.json.mxl.bak"));
    }

    [Fact]
    public void Game_settings_that_cannot_be_copied_do_not_stop_the_plugins()
    {
        _root.Write(@"Groups\2\GameConfig\FFXIV.cfg", "group");
        _root.Write(@"Groups\2\dalamudConfig.json", """{ "GlobalUiScale": 2 }""");
        _root.Write(GameDir + "FFXIV.cfg", "in use");
        Plugin();
        List<string> errors = [];

        using (File.Open(_root.At(GameDir + "FFXIV.cfg"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(2, Prepare(errors).Count);

        Assert.Contains("FFXIV.cfg", Assert.Single(errors));
        Assert.Contains("\"A\"", _root.Read(Xiv + "dalamudConfig.json"));
    }

    [Fact]
    public void Read_only_game_settings_are_replaced()
    {
        _root.Write(@"Groups\2\GameConfig\FFXIV.cfg", "group settings");
        File.SetAttributes(_root.Write(GameDir + "FFXIV.cfg", "own"), FileAttributes.ReadOnly);
        List<string> errors = [];

        Prepare(errors);

        Assert.Empty(errors);
        Assert.Equal("group settings", _root.Read(GameDir + "FFXIV.cfg"));
    }

    [Fact]
    public void A_port_already_open_before_the_launch_is_not_XIVLauncher_waiting_for_a_code()
    {
        var watch = new CodeWatch(openBeforeLaunch: true);

        Assert.False(watch.IsAwaited(open: true));
        Assert.False(watch.IsAwaited(open: false));
        Assert.True(watch.IsAwaited(open: true));
    }

    [Fact]
    public void A_port_opened_after_the_launch_is()
    {
        var watch = new CodeWatch(openBeforeLaunch: false);

        Assert.False(watch.IsAwaited(open: false));
        Assert.True(watch.IsAwaited(open: true));
        Assert.False(watch.IsAwaited(open: false));
    }

    [Theory]
    [InlineData(GameOwnership.Mine, @"{root}\Characters\1" + Boot)]
    [InlineData(GameOwnership.Other, @"{root}\Characters\12" + Boot)]
    [InlineData(GameOwnership.Other, @"C:\Users\someone" + Boot)]
    [InlineData(GameOwnership.Unknown, @"{root}\Shared\XIVLauncher\addon\Hooks\15.0.0.0\Dalamud.Boot.dll")]
    [InlineData(GameOwnership.Unknown, @"C:\Windows\System32\user32.dll")]
    [InlineData(GameOwnership.Unknown, null)]
    public void A_game_is_recognized_by_its_Dalamud(GameOwnership expected, string? module)
    {
        string[]? modules = module == null ? null : [@"C:\game\ffxiv_dx11.exe", module.Replace("{root}", _root.Dir)];

        Assert.Equal(expected, GameOwner.Of(_root.Layout, 1, modules));
    }

    [Theory]
    [InlineData(GameOwnership.Mine, 0, true)]
    [InlineData(GameOwnership.Other, 0, false)]
    [InlineData(GameOwnership.Other, 600, false)]
    [InlineData(GameOwnership.Unknown, 0, false)]
    [InlineData(GameOwnership.Unknown, 6, true)] // a game without Dalamud, or that Windows does not let us look into
    public void An_unknown_game_is_taken_only_once_Dalamud_had_time_to_load(GameOwnership owner, int seconds, bool taken)
    {
        Assert.Equal(taken, GameOwner.CanTake(owner, TimeSpan.FromSeconds(seconds)));
    }

    private static async Task<(bool All, List<string> Asked)> Launch(params LaunchOutcome[] outcomes)
    {
        List<string> asked = [];
        bool all = await GroupLaunch.RunAsync(outcomes, (outcome, left) =>
        {
            asked.Add($"{outcome} {left}");
            return Task.FromResult(outcome);
        });
        return (all, asked);
    }

    [Fact]
    public async Task A_group_is_launched_in_order_and_knows_how_many_are_left()
    {
        var (all, asked) = await Launch(LaunchOutcome.Started, LaunchOutcome.Started);

        Assert.True(all);
        Assert.Equal(["Started 1", "Started 0"], asked);
    }

    [Fact]
    public async Task Stopping_a_launch_stops_the_rest_of_the_group()
    {
        var (all, asked) = await Launch(LaunchOutcome.Started, LaunchOutcome.Stopped, LaunchOutcome.Started);

        Assert.False(all);
        Assert.Equal(2, asked.Count);
    }

    [Fact]
    public async Task A_failure_lets_the_others_start_but_not_everything_is_started()
    {
        var (all, asked) = await Launch(LaunchOutcome.Failed, LaunchOutcome.Started);

        Assert.False(all);
        Assert.Equal(2, asked.Count);
    }
}
