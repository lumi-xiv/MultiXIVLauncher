using System.Text.Json;
using System.Text.Json.Nodes;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Reading and writing config.json without ever losing it. Fixed after 3.0.2.</summary>
public sealed class ConfigFileTests : IDisposable
{
    private const string Good = """{ "Name": "good" }""";
    private const string Older = """{ "Name": "older" }""";

    private readonly TempRoot _root = new();
    private readonly ConfigFile<JsonNode> _file;

    public ConfigFileTests() => _file = new ConfigFile<JsonNode>(_root.At("config.json"), text => JsonNode.Parse(text));

    public void Dispose() => _root.Dispose();

    private string[] BrokenCopies() => Directory.GetFiles(_root.Dir, "config.json.broken-*");

    [Fact]
    public void A_first_start_has_no_file()
    {
        ConfigLoad<JsonNode> load = _file.Load();

        Assert.Equal(ConfigOrigin.Missing, load.Origin);
        Assert.Null(load.Value);
        Assert.Empty(Directory.GetFiles(_root.Dir));
    }

    [Fact]
    public void A_good_file_is_read_and_left_alone()
    {
        _root.Write("config.json", Good);

        ConfigLoad<JsonNode> load = _file.Load();

        Assert.Equal(ConfigOrigin.File, load.Origin);
        Assert.Equal("good", (string)load.Value!["Name"]!);
        Assert.Single(Directory.GetFiles(_root.Dir));
    }

    [Theory]
    [InlineData("""{ "Name": "go""")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("\0\0\0\0")]
    public void A_damaged_file_is_kept_and_replaced_by_the_backup(string damaged)
    {
        _root.Write("config.json", damaged);
        _root.Write("config.json.bak", Older);

        ConfigLoad<JsonNode> load = _file.Load();

        Assert.Equal(ConfigOrigin.Backup, load.Origin);
        Assert.Equal("older", (string)load.Value!["Name"]!);
        Assert.Equal(damaged, File.ReadAllText(Assert.Single(BrokenCopies())));
        Assert.Equal(BrokenCopies()[0], load.BrokenCopy);
        Assert.Equal(Older, _root.Read("config.json"));
        Assert.Equal(Older, _root.Read("config.json.bak"));
    }

    [Fact]
    public void Without_a_good_backup_the_damaged_file_is_still_kept()
    {
        _root.Write("config.json", "{ half");
        _root.Write("config.json.bak", "{ too");

        ConfigLoad<JsonNode> load = _file.Load();

        Assert.Equal(ConfigOrigin.Lost, load.Origin);
        Assert.Null(load.Value);
        Assert.Equal("{ half", File.ReadAllText(Assert.Single(BrokenCopies())));
    }

    [Fact]
    public void A_file_that_cannot_be_opened_is_not_taken_for_a_damaged_one()
    {
        _root.Write("config.json", Good);
        _root.Write("config.json.bak", Older);
        using (File.Open(_root.At("config.json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.ThrowsAny<IOException>(() => _file.Load());
        }

        Assert.Equal(Good, _root.Read("config.json"));
        Assert.Empty(BrokenCopies());
    }

    [Fact]
    public void Saving_keeps_the_previous_file_as_a_backup_and_nothing_else()
    {
        _root.Write("config.json", Older);

        _file.Save(Good);

        Assert.Equal(Good, _root.Read("config.json"));
        Assert.Equal(Older, _root.Read("config.json.bak"));
        Assert.Equal(2, Directory.GetFiles(_root.Dir).Length);
    }

    [Fact]
    public void A_damaged_file_never_replaces_a_good_backup()
    {
        _root.Write("config.json", "{ half");
        _root.Write("config.json.bak", Older);

        _file.Save(Good);

        Assert.Equal(Good, _root.Read("config.json"));
        Assert.Equal(Older, _root.Read("config.json.bak"));
    }

    [Fact]
    public void A_save_that_fails_says_so_and_leaves_the_file_whole()
    {
        _root.Write("config.json", Older);
        using (File.Open(_root.At("config.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Exception? error = Record.Exception(() => _file.Save(Good));
            Assert.True(error is IOException or UnauthorizedAccessException, error?.ToString() ?? "no error");
        }

        Assert.Equal(Older, _root.Read("config.json"));
        Assert.Empty(Directory.GetFiles(_root.Dir, "*.tmp"));
    }
}
