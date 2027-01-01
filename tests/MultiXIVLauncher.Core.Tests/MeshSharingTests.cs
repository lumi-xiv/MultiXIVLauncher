using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>MappingTheRealm builds the same meshes in each game, unless its settings name one folder for all. Added in 4.3.0.</summary>
public sealed class MeshSharingTests : IDisposable
{
    private const string Meshes = @"pluginConfigs\MappingTheRealm\Navigation\meshcache";
    private const string Main = @"Main\AppData\Roaming\XIVLauncher\";
    private const string Shared = @"Shared\MappingTheRealm\meshcache";
    private const string Memory = @"Shared\MappingTheRealm.json";

    private readonly TempRoot _root = new();

    private readonly List<string> _errors = [];

    public void Dispose() => _root.Dispose();

    private static string SettingsOf(int id) => $@"Characters\{id}\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm.json";

    private static string SpeedOf(int id) => $@"Characters\{id}\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm\Navigation\config.json";

    private void Character(int id, string folder = "") =>
        _root.Write(SettingsOf(id), new JsonObject { ["SetupPending"] = false, ["MeshFolder"] = folder.Replace("{root}", _root.Dir) }.ToJsonString());

    private void Speed(int id, string payload) => _root.Write(SpeedOf(id), $$"""{"Version":1,"Payload":{{payload}}}""");

    private void MainMeshes() => _root.Write(Main + Meshes + @"\zone.ground", "mesh");

    private IReadOnlyList<string> Launch(int id, int games = 1, bool share = true) =>
        LaunchPreparer.Prepare(_root.Layout, new PluginStore(_root.Layout), new(id, null, false, false, []), null, _errors.Add,
            meshes: new MeshSettings(share, _root.At(Main), games, 48));

    private string Folder(int id) => (string)JsonNode.Parse(_root.Read(SettingsOf(id)))!["MeshFolder"]!;

    private (int? Speed, int? Tasks) Build(int id)
    {
        JsonNode? payload = File.Exists(_root.At(SpeedOf(id))) ? JsonNode.Parse(_root.Read(SpeedOf(id)))!["Payload"] : null;
        return ((int?)payload?["BuildSpeed"], (int?)payload?["GroundBuildThreads"]);
    }

    [Theory]
    [InlineData(1, 24, 6)]
    [InlineData(2, 24, 3)]
    [InlineData(4, 24, 1)]
    [InlineData(5, 24, 1)]
    [InlineData(5, 64, 3)]
    [InlineData(12, 48, 1)]
    [InlineData(30, 24, 1)]
    [InlineData(4, 2, 1)]
    [InlineData(0, 24, 6)]
    public void Games_share_a_quarter_of_the_processors(int games, int processors, int tasks)
    {
        Assert.Equal(tasks, MeshSharing.TasksFor(games, processors));
    }

    [Fact]
    public void An_empty_folder_becomes_the_one_of_the_main_profile_when_it_holds_meshes()
    {
        MainMeshes();
        Character(1);

        Launch(1);

        Assert.Equal(_root.At(Main + Meshes), Folder(1));
        Assert.Empty(_errors);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void It_becomes_the_shared_one_otherwise(bool emptyFolder)
    {
        if (emptyFolder)
            _root.Folder(Main + Meshes);
        Character(1);

        Launch(1);

        Assert.Equal(_root.At(Shared), Folder(1));
    }

    [Fact]
    public void The_choice_is_kept_for_the_next_characters()
    {
        Character(1);
        Character(2);

        Launch(1);
        MainMeshes();
        Launch(2);

        Assert.Equal(_root.At(Shared), Folder(1));
        Assert.Equal(_root.At(Shared), Folder(2));
    }

    [Fact]
    public void A_main_profile_that_is_gone_is_replaced_by_the_shared_folder()
    {
        MainMeshes();
        Character(1);
        Launch(1);
        Directory.Delete(_root.At(Main), recursive: true);

        Launch(1);

        Assert.Equal(_root.At(Shared), Folder(1));
    }

    [Theory]
    [InlineData(@"Q:\meshes")]
    [InlineData(@"{root}\mine")]
    [InlineData(@"Q:\old\Characters\1\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm\Navigation\meshcache")]
    public void A_folder_chosen_by_the_player_is_kept(string folder)
    {
        MainMeshes();
        Character(2, folder);

        Launch(2);

        Assert.Equal(folder.Replace("{root}", _root.Dir), Folder(2));
    }

    [Theory]
    [InlineData(@"Q:\old launcher\Shared\MappingTheRealm\meshcache")]
    [InlineData(@"Q:\Users\someone\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm\Navigation\meshcache")]
    public void A_folder_of_the_launcher_that_is_gone_is_replaced(string folder)
    {
        Character(1, folder);

        Launch(1);

        Assert.Equal(_root.At(Shared), Folder(1));
    }

    [Fact]
    public void A_folder_of_the_launcher_that_still_exists_is_kept()
    {
        string other = _root.Folder(@"Other launcher\" + Shared);
        Character(1, other);

        Launch(1);

        Assert.Equal(other, Folder(1));
    }

    [Fact]
    public void A_network_folder_is_never_chosen()
    {
        DataLayout network = new(@"\\pc\share\launcher");

        Assert.Null(MeshSharing.SharedFolder(network, _root.At(Main), null));

        MainMeshes();
        Assert.Equal(_root.At(Main + Meshes), MeshSharing.SharedFolder(network, _root.At(Main), null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{"MeshFolder":""}""")]
    public void Nothing_is_created_before_MappingTheRealm_ran(string? settings)
    {
        if (settings != null)
            _root.Write(SettingsOf(1), settings);

        Launch(1, games: 4);

        Assert.Equal(settings != null, File.Exists(_root.At(SettingsOf(1))));
        if (settings != null)
            Assert.Equal(settings, _root.Read(SettingsOf(1)));
        Assert.False(File.Exists(_root.At(SpeedOf(1))));
        Assert.Empty(_errors);
    }

    [Fact]
    public void The_other_settings_and_their_order_are_kept()
    {
        const string before = """
            {
              "$type": "MappingTheRealm.MappingPluginConfiguration, MappingTheRealm",
              "SetupPending": false,
              "MeshFolder": "",
              "X": 0.101960786,
              "W": 1.0,
              "Name": "Élise <3",
              "CharacterSettings": {
                "18014498512345678": {
                  "MeshFolder": ""
                }
              }
            }
            """;
        _root.Write(SettingsOf(1), before);

        Launch(1);

        string folder = _root.At(Shared).Replace(@"\", @"\\");
        int at = before.IndexOf("\"MeshFolder\": \"\"", StringComparison.Ordinal);
        string expected = before[..at] + $"\"MeshFolder\": \"{folder}\"" + before[(at + "\"MeshFolder\": \"\"".Length)..];
        Assert.Equal(expected.ReplaceLineEndings(), _root.Read(SettingsOf(1)).ReplaceLineEndings());
    }

    [Fact]
    public void Four_games_get_three_tasks_each()
    {
        Character(1);
        Speed(1, """{"GroundMaxDrop":9.0,"GroundBuildThreads":0,"BuildSpeed":1}""");
        Character(2);

        Launch(1, games: 4);
        Launch(2, games: 4);

        Assert.Equal((3, 3), Build(1));
        Assert.Equal((3, 3), Build(2));
        Assert.Contains("\"GroundMaxDrop\": 9.0", _root.Read(SpeedOf(1)));
        Assert.Equal(1, (int)JsonNode.Parse(_root.Read(SpeedOf(2)))!["Version"]!);
    }

    [Fact]
    public void The_share_follows_the_number_of_games()
    {
        Character(1);

        Launch(1, games: 4);
        Launch(1, games: 2);
        Assert.Equal((3, 6), Build(1));

        Launch(1, games: 1);
        Assert.Equal((1, 0), Build(1));

        Launch(1, games: 4);
        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void A_single_game_is_left_at_the_normal_speed()
    {
        Character(1);

        Launch(1);

        Assert.False(File.Exists(_root.At(SpeedOf(1))));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 5)]
    [InlineData(null, 5)]
    public void A_speed_chosen_by_the_player_is_kept(int? speed, int tasks)
    {
        Character(1);
        Speed(1, speed is int s ? $$"""{"GroundBuildThreads":{{tasks}},"BuildSpeed":{{s}}}""" : $$"""{"GroundBuildThreads":{{tasks}}}""");

        Launch(1, games: 4);
        Launch(1, games: 1);

        Assert.Equal((speed, tasks), Build(1));
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 8)]
    public void A_speed_chosen_after_the_launcher_is_kept(int speed, int tasks)
    {
        Character(1);
        Launch(1, games: 4);
        Speed(1, $$"""{"GroundBuildThreads":{{tasks}},"BuildSpeed":{{speed}}}""");

        Launch(1, games: 4);
        Launch(1, games: 1);
        Launch(1, games: 4);

        Assert.Equal((speed, tasks), Build(1));
    }

    [Fact]
    public void Clearing_the_box_gives_the_speed_back_and_keeps_the_folder()
    {
        Character(1);
        Character(2);
        Launch(1, games: 4);

        Launch(1, games: 4, share: false);
        Launch(2, games: 4, share: false);

        Assert.Equal((1, 0), Build(1));
        Assert.Equal(_root.At(Shared), Folder(1));
        Assert.Equal((null, null), Build(2));
        Assert.Equal("", Folder(2));
    }

    [Fact]
    public void A_damaged_file_is_left_alone()
    {
        _root.Write(SettingsOf(1), "{");

        Launch(1, games: 4);

        Assert.Equal("{", _root.Read(SettingsOf(1)));
        Assert.NotEmpty(_errors);
        Assert.False(File.Exists(_root.At(SpeedOf(1))));
    }

    [Fact]
    public void A_damaged_speed_does_not_keep_the_folder_from_being_shared()
    {
        Character(1);
        _root.Write(SpeedOf(1), "{");

        Launch(1, games: 4);

        Assert.Equal(_root.At(Shared), Folder(1));
        Assert.Equal("{", _root.Read(SpeedOf(1)));
        Assert.Single(_errors);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("""{"MainProfile":"yes","Tasks":[3]}""")]
    public void A_damaged_memory_counts_as_none(string memory)
    {
        _root.Write(Memory, memory);
        Character(1);

        Launch(1, games: 4);

        Assert.Equal(_root.At(Shared), Folder(1));
        Assert.Equal((3, 3), Build(1));
        Assert.Empty(_errors);
    }

    [Fact]
    public void A_second_launch_writes_nothing()
    {
        Character(1);
        Assert.Equal(2, Launch(1, games: 4).Count(step => step.Contains("MappingTheRealm")));
        DateTime old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        string[] files = [_root.At(SettingsOf(1)), _root.At(SpeedOf(1)), _root.At(Memory)];
        foreach (string file in files)
            File.SetLastWriteTimeUtc(file, old);

        Assert.DoesNotContain(Launch(1, games: 4), step => step.Contains("MappingTheRealm"));

        Assert.All(files, file => Assert.Equal(old, File.GetLastWriteTimeUtc(file)));
        Assert.Empty(Directory.GetFiles(_root.Dir, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void The_button_replaces_what_the_player_chose()
    {
        MainMeshes();
        Character(1, @"Q:\meshes");
        Speed(1, """{"GroundMaxDrop":9.0,"GroundBuildThreads":5,"BuildSpeed":3}""");
        Assert.Equal(new MeshReset(MeshState.Ready, Folder: true, Speed: true), MeshSharing.Preview(_root.Layout, 1, _root.At(Main)));

        MeshSharing.Reset(_root.Layout, 1, _root.At(Main));

        Assert.Equal(_root.At(Main + Meshes), Folder(1));
        Assert.Equal((1, 0), Build(1));
        Assert.Contains("\"GroundMaxDrop\": 9.0", _root.Read(SpeedOf(1)));
        Assert.Equal(new MeshReset(MeshState.Ready, false, false), MeshSharing.Preview(_root.Layout, 1, _root.At(Main)));
        Launch(1, games: 4);
        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void The_button_makes_the_launcher_share_again_after_a_choice_of_the_player()
    {
        Character(1);
        Launch(1, games: 4);
        Speed(1, """{"GroundBuildThreads":0,"BuildSpeed":1}""");

        Assert.True(MeshSharing.Preview(_root.Layout, 1, _root.At(Main)).Speed);
        MeshSharing.Reset(_root.Layout, 1, _root.At(Main));
        Launch(1, games: 4);

        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void The_button_has_nothing_to_do_after_the_launcher()
    {
        Character(1);
        Launch(1, games: 4);

        Assert.Equal(new MeshReset(MeshState.Ready, false, false), MeshSharing.Preview(_root.Layout, 1, _root.At(Main)));
    }

    [Theory]
    [InlineData(null, MeshState.NeverOpened)]
    [InlineData("""{"MeshFolder":""}""", MeshState.NeverOpened)]
    [InlineData("{", MeshState.Unreadable)]
    public void The_button_leaves_a_character_it_cannot_set(string? settings, MeshState state)
    {
        if (settings != null)
            _root.Write(SettingsOf(1), settings);

        Assert.Equal(new MeshReset(state, false, false), MeshSharing.Preview(_root.Layout, 1, _root.At(Main)));
        Assert.False(File.Exists(_root.At(Memory)));
    }

    [Fact]
    public void Looking_at_what_the_button_would_do_writes_nothing()
    {
        Character(1);

        Assert.True(MeshSharing.Preview(_root.Layout, 1, _root.At(Main)).Folder);

        Assert.Equal("", Folder(1));
        Assert.False(File.Exists(_root.At(Memory)));
    }

    [Fact]
    public void A_preset_does_not_carry_what_the_launcher_wrote()
    {
        MainMeshes();
        Character(1);
        Character(5);
        Speed(1, """{"GroundMaxDrop":9.0}""");
        Launch(1, games: 4);

        PresetFiles.FromCharacter(_root.Layout, 1, _root.At("Preset"));

        string inPreset = @"Preset\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm";
        Assert.Equal("", (string)JsonNode.Parse(_root.Read(inPreset + ".json"))!["MeshFolder"]!);
        Assert.Contains("\"GroundMaxDrop\": 9.0", _root.Read(inPreset + @"\Navigation\config.json"));
        Assert.Equal((3, 3), Build(1));
        PresetFiles.ToCharacter(_root.Layout, _root.At("Preset"), 5);
        Assert.Equal((1, 0), Build(5));
        Launch(5, games: 12);
        Assert.Equal((3, 1), Build(5));
    }

    [Fact]
    public void A_preset_keeps_what_the_player_chose()
    {
        Character(1, @"Q:\mine");
        Speed(1, """{"GroundBuildThreads":5,"BuildSpeed":3}""");

        PresetFiles.FromCharacter(_root.Layout, 1, _root.At("Preset"));
        PresetFiles.ToCharacter(_root.Layout, _root.At("Preset"), 5);
        Launch(5, games: 4);

        Assert.Equal((3, 5), Build(5));
        Assert.Equal(@"Q:\mine", Folder(5));
    }

    [Fact]
    public void A_character_still_gets_its_share_after_a_preset_with_the_normal_speed()
    {
        Character(1);
        Launch(1, games: 4);
        _root.Write(@"Preset\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm\Navigation\config.json", """{"Payload":{"GroundBuildThreads":0,"BuildSpeed":1}}""");

        PresetFiles.ToCharacter(_root.Layout, _root.At("Preset"), 1);
        Launch(1, games: 4);

        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void A_preset_without_MappingTheRealm_changes_nothing()
    {
        Character(1);
        Launch(1, games: 4);
        _root.Write(@"Preset\AppData\Roaming\XIVLauncher\pluginConfigs\Other.json", "other");

        PresetFiles.ToCharacter(_root.Layout, _root.At("Preset"), 1);
        Launch(1, games: 1);

        Assert.Equal((1, 0), Build(1));
    }

    [Fact]
    public void A_preset_is_made_even_when_these_settings_are_damaged()
    {
        _root.Write(SettingsOf(1), "{");
        _root.Write(SpeedOf(1), "{");

        PresetFiles.FromCharacter(_root.Layout, 1, _root.At("Preset"));

        Assert.Equal("{", _root.Read(@"Preset\AppData\Roaming\XIVLauncher\pluginConfigs\MappingTheRealm.json"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_change_that_cannot_be_remembered_is_undone(bool back)
    {
        Character(1);
        if (back)
            Launch(1, games: 4);
        else
            Launch(1);
        (int?, int?) before = Build(1);
        string memory = _root.At(Memory);
        File.SetAttributes(memory, FileAttributes.ReadOnly);

        Launch(1, games: back ? 1 : 4);

        Assert.Single(_errors);
        File.SetAttributes(memory, FileAttributes.Normal);
        Launch(1, games: 2);
        Assert.Equal((3, 6), Build(1));
        Assert.Equal(back ? (3, 3) : (null, null), before);
    }

    [Fact]
    public void A_choice_of_the_player_that_equals_an_old_share_is_kept()
    {
        Character(1);
        Launch(1, games: 4);
        Speed(1, """{"GroundBuildThreads":3,"BuildSpeed":1}""");
        Launch(1, games: 4);
        Speed(1, """{"GroundBuildThreads":3,"BuildSpeed":3}""");

        Launch(1, games: 2);

        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void A_new_character_with_the_number_of_a_deleted_one_gets_its_share()
    {
        Character(1);
        Launch(1, games: 4);
        Directory.Delete(_root.At(@"Characters\1"), recursive: true);
        Launch(1, games: 4);
        Character(1);
        Speed(1, """{"GroundBuildThreads":0,"BuildSpeed":1}""");

        Launch(1, games: 4);

        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void Balanced_is_the_normal_speed_whatever_the_number_next_to_it()
    {
        Character(1);
        Speed(1, """{"GroundBuildThreads":12,"BuildSpeed":1}""");

        Launch(1, games: 4);

        Assert.Equal((3, 3), Build(1));
    }

    [Fact]
    public void The_button_does_not_claim_a_change_it_could_not_make()
    {
        _root.Write(SettingsOf(1), "{");

        Assert.Throws<IOException>(() => MeshSharing.Reset(_root.Layout, 1, _root.At(Main)));
    }

    [Fact]
    public void Settings_with_the_same_name_twice_are_unreadable()
    {
        _root.Write(SettingsOf(1), """{"SetupPending":false,"MeshFolder":"","MeshFolder":"a"}""");

        Assert.Equal(MeshState.Unreadable, MeshSharing.Preview(_root.Layout, 1, _root.At(Main)).State);
    }
}
