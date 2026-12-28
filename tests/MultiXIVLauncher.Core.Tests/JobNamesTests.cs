using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

public class JobNamesTests
{
    private static readonly string[] Keys = InterfaceTextTests.Texts["en"].Keys
        .Where(key => key.StartsWith("Job_")).Select(key => key["Job_".Length..]).ToArray();

    private static string? Find(string? stored) =>
        JobNames.FindKey(stored, Keys, key => InterfaceTextTests.Texts.Values.Select(texts => texts["Job_" + key]));

    [Fact]
    public void Finds_every_job_from_its_key_and_from_its_name_in_each_language()
    {
        Assert.True(Keys.Length > 40);
        foreach (string key in Keys)
        {
            Assert.Equal(key, Find(key));
            foreach (var texts in InterfaceTextTests.Texts.Values)
                Assert.Equal(key, Find(texts["Job_" + key]));
        }
    }

    [Theory]
    [InlineData("White Mahe", "WhiteMage")]
    [InlineData("Erudit", "Scholar")]
    [InlineData("[Job_Monk]", "Monk")]
    [InlineData(" barde ", "Bard")]
    public void Understands_what_older_versions_wrote(string stored, string key)
    {
        Assert.Equal(key, Find(stored));
    }

    [Theory]
    [InlineData("Bastion", "Bastion")]
    [InlineData("Zephyr", "Zephyr")]
    [InlineData("Z\u00e9phyr", "Zephyr")]
    public void Knows_the_jobs_of_Evercold(string stored, string key)
    {
        Assert.Equal(key, Find(stored));
    }

    [Fact]
    public void The_launcher_knows_every_job_that_has_a_name()
    {
        string helper = File.ReadAllText(Path.Combine(InterfaceTextTests.LauncherDir, "Utils", "JobHelper.cs"));
        Assert.DoesNotContain(Keys, key => !helper.Contains($"\"{key}\""));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Not a job")]
    [InlineData("[Job_NotAJob]")]
    public void Finds_nothing_for_an_unknown_name(string? stored)
    {
        Assert.Null(Find(stored));
    }
}
