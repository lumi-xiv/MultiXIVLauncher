using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public class CommandLineTests
{
    [Theory]
    [InlineData(LaunchKind.Character, "Foo Bar", "-launchcharacter", "Foo Bar")]
    [InlineData(LaunchKind.Group, "Bards", "-launchgroup", "Bards")]
    [InlineData(LaunchKind.Group, "Bards", "/launchgroup", "Bards")]
    [InlineData(LaunchKind.Group, "Bards", "--launchgroup=Bards")]
    [InlineData(LaunchKind.Group, "a=b", "--launchgroup=a=b")]
    [InlineData(LaunchKind.Character, "Foo", "-LaunchCharacter", "  Foo  ")]
    [InlineData(LaunchKind.Character, "-5", "-launchcharacter", "-5")]
    public void Reads_what_to_launch(LaunchKind kind, string value, params string[] args)
    {
        Assert.Equal(new LaunchRequest(kind, value, false, null), CommandLine.Parse(args));
    }

    [Theory]
    [InlineData]
    [InlineData("Foo")]
    [InlineData("-unknown", "Foo")]
    [InlineData("-")]
    public void Launches_nothing_without_a_known_option(params string[] args)
    {
        Assert.Equal(new LaunchRequest(LaunchKind.None, "", false, null), CommandLine.Parse(args));
    }

    [Theory]
    [InlineData("-quit")]
    [InlineData("--exit")]
    public void Reads_quit_after_the_launch(string quit)
    {
        Assert.Equal(new LaunchRequest(LaunchKind.Group, "Bards", true, null),
            CommandLine.Parse(["-launchgroup", "Bards", quit]));
    }

    [Theory]
    [InlineData("-launchcharacter")]
    [InlineData("-launchcharacter=", "Foo")]
    [InlineData("-launchcharacter", " ")]
    public void Reports_a_missing_value(params string[] args)
    {
        LaunchRequest request = CommandLine.Parse(args);

        Assert.Equal(LaunchKind.None, request.Kind);
        Assert.NotNull(request.Error);
    }

    [Fact]
    public void Does_not_take_the_next_option_as_a_value()
    {
        LaunchRequest request = CommandLine.Parse(["-launchcharacter", "-quit"]);

        Assert.NotNull(request.Error);
        Assert.True(request.QuitAfterLaunch);
    }

    [Fact]
    public void Keeps_the_first_target_and_reports_the_second()
    {
        LaunchRequest request = CommandLine.Parse(["-launchcharacter", "Foo", "-launchgroup", "Bards"]);

        Assert.Equal((LaunchKind.Character, "Foo"), (request.Kind, request.Value));
        Assert.NotNull(request.Error);
    }
}
