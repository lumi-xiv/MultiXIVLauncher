using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>
/// Checks the .resx files of the launcher against its source code. A missing text is shown as "[Its_Key]".
/// </summary>
public partial class InterfaceTextTests
{
    internal static readonly string LauncherDir = Path.GetFullPath(Path.Combine(SourceDir(), "..", "..", "MultiXIVLauncher"));

    internal static readonly Dictionary<string, Dictionary<string, string>> Texts = new()
    {
        ["en"] = Load("Resources.resx"),
        ["fr"] = Load("Resources.fr.resx"),
        ["de"] = Load("Resources.de.resx"),
    };

    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    public void Every_text_exists_in_each_language(string language)
    {
        Assert.Equal(Texts["en"].Keys.Order(), Texts[language].Keys.Order());
        Assert.DoesNotContain(Texts[language], text => string.IsNullOrWhiteSpace(text.Value));
    }

    [Theory]
    [InlineData("fr")]
    [InlineData("de")]
    public void Translations_have_the_same_placeholders(string language)
    {
        foreach (var (key, english) in Texts["en"])
            if (Texts[language].TryGetValue(key, out string? translated))
                Assert.True(Placeholders(english).SequenceEqual(Placeholders(translated)), $"{language}: {key}");
    }

    [Fact]
    public void Every_text_used_by_the_code_exists()
    {
        var used = new HashSet<string>();
        foreach (string dir in new[] { LauncherDir, LauncherDir + ".Core" })
            foreach (string file in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories))
            {
                if (Path.GetExtension(file) is not (".cs" or ".xaml") || Regex.IsMatch(file, @"[\\/](obj|bin)[\\/]"))
                    continue;
                foreach (Match match in UsedKey().Matches(File.ReadAllText(file)))
                    used.Add(match.Groups["key"].Value);
            }

        Assert.True(used.Count > 150, $"only {used.Count} keys found");
        Assert.Empty(used.Except(Texts["en"].Keys));
    }

    /// <summary>
    /// T("Key") in C#, LanguageBehavior.Key="Key" in XAML, and the keys chosen by a condition, found by how they start.
    /// </summary>
    [GeneratedRegex("""(?:\bT\(|LanguageBehavior\.\w*Key=)"(?<key>\w+)"(?! *\+)|"(?<key>(?:Overrides|CommandLine|Message|Size)_\w+)"|Properties\.Resources\.(?!portrait_)(?<key>\w+)""")]
    private static partial Regex UsedKey();

    private static IEnumerable<string> Placeholders(string text) =>
        Regex.Matches(text, @"\{\d[^}]*\}").Select(match => match.Value).Distinct().Order();

    private static Dictionary<string, string> Load(string file) =>
        XDocument.Load(Path.Combine(LauncherDir, "Properties", file)).Root!.Elements("data")
            .Where(data => data.Attribute("type") == null) // the default portrait is not a text
            .ToDictionary(data => data.Attribute("name")!.Value, data => data.Element("value")?.Value ?? "");

    private static string SourceDir([CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;
}
