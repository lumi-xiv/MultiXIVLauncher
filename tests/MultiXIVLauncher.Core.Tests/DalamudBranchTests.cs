using System.Net;
using MultiXIVLauncher.Core.Dalamud;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>The version of Dalamud chosen for all characters, and how XIVLauncher is told about it.</summary>
public sealed class DalamudBranchTests : IDisposable
{
    // From the server, reduced to the fields that are read.
    private const string Meta = """
        { "stg": { "key": "Saltimbocca", "track": "stg", "hidden": true, "displayName": "Beta Testing", "description": "Prerelease" },
          "api16": { "key": "Torgal!", "track": "api16", "hidden": false, "displayName": "API16 Preview", "description": "New major" },
          "release": { "key": "", "track": "release", "hidden": false, "displayName": "Stable", "description": "Released" } }
        """;

    private readonly TempRoot _root = new();

    public void Dispose() => _root.Dispose();

    [Fact]
    public void Reads_the_branches_with_the_stable_one_first()
    {
        Assert.Equal(
            [
                new("release", "", "Stable", "Released", false),
                new("stg", "Saltimbocca", "Beta Testing", "Prerelease", true),
                new("api16", "Torgal!", "API16 Preview", "New major", false),
            ],
            DalamudBranches.Parse(Meta));
    }

    [Theory]
    [InlineData("\"16.0.0.0\"", "16.0.0.0")]
    [InlineData("\"15.0.5.0-85-g2585433d0\"", null)] // could be a version 16: the number does not tell
    [InlineData("\"\"", null)]
    [InlineData("16", null)]
    public void Reads_the_version_when_it_is_certain(string value, string? expected)
    {
        DalamudBranch branch = DalamudBranches.Parse($$"""{ "release": { "track": "release", "assemblyVersion": {{value}} } }""").Single();

        Assert.Equal(expected, branch.Version?.ToString());
    }

    [Theory]
    [InlineData("release", "", true, "15.0.5.0", "release", "16.0.0.0")]
    [InlineData("release", "", true, null, null, "16.0.0.0")]
    [InlineData("release", "", false, "15.0.5.0", "release", "15.0.5.0")]
    [InlineData("release", "", false, "15.0.5.0", "stg", null)]
    [InlineData("release", "", false, "15.0.5.0", null, null)]
    [InlineData("release", "", false, null, null, null)]
    [InlineData("stg", "k", true, "15.0.5.0", "stg", "15.0.5.0")]
    [InlineData("stg", "k", true, "15.0.5.0", "release", null)]
    [InlineData("stg", "k", true, null, null, null)]
    [InlineData("stg", "", false, "15.0.5.0", "release", "15.0.5.0")] // without a key, XIVLauncher takes the stable one
    public void Tells_the_version_of_the_next_launch(string track, string key, bool answered, string? last, string? lastTrack, string? expected)
    {
        IReadOnlyList<DalamudBranch>? known = answered ? [new("release", "", "Stable", "", false) { Version = new(16, 0, 0, 0) }, new("stg", "k", "Beta", "", false)] : null;
        InstalledDalamud? installed = last == null ? null : new(Version.Parse(last), lastTrack);

        Assert.Equal(expected, DalamudBranches.Upcoming(new(track, key, false), known, installed)?.ToString());
    }

    [Fact]
    public void A_branch_without_a_name_shows_its_track()
    {
        DalamudBranch branch = DalamudBranches.Parse("""{ "release": { "track": "release" }, "x": { "track": "x", "key": "k" } }""")[1];

        Assert.Equal(new("x", "k", "x", "", false), branch);
    }

    [Fact]
    public void A_branch_without_a_key_is_left_out()
    {
        // XIVLauncher would take the stable version without a word.
        Assert.Equal("release", Assert.Single(DalamudBranches.Parse("""{ "release": { "track": "release" }, "x": { "track": "x" } }""")).Track);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "error": "maintenance" }""")]
    [InlineData("""{ "stg": { "track": "stg", "key": "k" } }""")]
    public void An_answer_without_the_stable_branch_is_not_a_list(string answer)
    {
        // Otherwise a server error would look like a withdrawn branch.
        Assert.Throws<FormatException>(() => DalamudBranches.Parse(answer));
    }

    [Theory]
    [InlineData("release", "x", true, "release", "", false)]
    [InlineData("release", "x", false, "release", "", false)]
    [InlineData(null, null, false, "release", "", false)]
    [InlineData("", "", true, "release", "", false)]
    [InlineData("stg", "old", true, "stg", "Saltimbocca", false)]
    [InlineData("stg", "old", false, "stg", "old", false)]
    [InlineData("stg", null, false, "stg", "", false)]
    [InlineData("gone", "old", true, "release", "", true)]
    public void The_choice_follows_the_server_when_it_answers(string? track, string? lastKey, bool answered, string expected, string key, bool retired)
    {
        Assert.Equal(new(expected, key, retired), DalamudBranches.Resolve(track, lastKey, answered ? DalamudBranches.Parse(Meta) : null));
    }

    [Theory]
    [InlineData("""{ "DalamudBetaKind": "stg", "DalamudBetaKey": "k" }""", "stg")]
    [InlineData("""{ "DalamudBetaKind": "stg", "DalamudBetaKey": "" }""", null)]
    [InlineData("""{ "DalamudBetaKind": "stg" }""", null)]
    [InlineData("""{ "DalamudBetaKind": "release", "DalamudBetaKey": "none" }""", null)]
    [InlineData("""{ "DalamudBetaKind": 1, "DalamudBetaKey": 2 }""", null)]
    [InlineData("""{ "GamePath": "x" }""", null)]
    [InlineData("[]", null)]
    [InlineData("{ not json", null)]
    [InlineData("", null)]
    public void Reads_the_branch_kept_by_a_profile(string config, string? expected)
    {
        Assert.Equal(expected, DalamudBranches.ProfileTrack(_root.Write("launcherConfigV3.json", config)));
    }

    [Fact]
    public void A_new_profile_keeps_no_branch()
    {
        Assert.Null(DalamudBranches.ProfileTrack(_root.At("missing.json")));
    }

    [Theory]
    [InlineData("release", "", null, null)]
    [InlineData("release", "", "stg", "--dalamud-beta-kind=release --dalamud-beta-key=none")]
    [InlineData("stg", "Saltimbocca", null, "--dalamud-beta-kind=stg --dalamud-beta-key=Saltimbocca")]
    [InlineData("stg", "Saltimbocca", "api16", "--dalamud-beta-kind=stg --dalamud-beta-key=Saltimbocca")]
    [InlineData("stg", "", null, null)]
    [InlineData("stg", "", "api16", "--dalamud-beta-kind=release --dalamud-beta-key=none")]
    public void XIVLauncher_gets_options_only_when_needed(string track, string key, string? profile, string? expected)
    {
        Assert.Equal(expected?.Split(' ') ?? [], DalamudBranches.LaunchOptions(new(track, key, false), profile));
    }

    [Fact]
    public async Task Downloads_the_list()
    {
        Assert.Equal(3, (await Fetch(HttpStatusCode.OK, Meta)).Count);
        await Assert.ThrowsAsync<HttpRequestException>(() => Fetch(HttpStatusCode.ServiceUnavailable, Meta));
    }

    private static Task<IReadOnlyList<DalamudBranch>> Fetch(HttpStatusCode status, string body) =>
        DalamudBranches.FetchAsync(new HttpClient(new FakeServer(status, body)), TestContext.Current.CancellationToken);

    private sealed class FakeServer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(DalamudBranches.MetaUrl, request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }
}
