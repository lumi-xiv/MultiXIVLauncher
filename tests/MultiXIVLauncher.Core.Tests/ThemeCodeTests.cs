using System.IO.Compression;
using System.Text;
using MultiXIVLauncher.Core.Themes;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>The codes players send each other: a code comes from anyone, so nothing in it is trusted.</summary>
public class ThemeCodeTests
{
    /// <summary>"Broken Mountain", a style of the Artisan plugin (Copyright (c) 2023, Puni.sh, BSD-3-Clause), as Dalamud exports it.</summary>
    private const string BrokenMountain =
        "DS1H4sIAAAAAAAACq1YS3PbNhD+Kx2ePR6AeJG+xXYbH+KOJ3bHbW60REusaFGlKOXhyX/v4rEACEqumlY+ECD32/cuFn7NquyCnpOz7Cm7eM1+zy5yvfnDPL+fZTP4at7MHVntyMi5MGTwBLJn+HqWLZB46Ygbx64C5kQv/nRo8xXQ3AhZZRdCv2jdhxdHxUeqrJO3Ftslb5l5u/Fa2rfEvP0LWBkBPQiSerF1Cg7wApBn2c5wOMv2juNn9/zieH09aP63g+Kqyr1mI91mHdj5mj3UX4bEG+b5yT0fzRPoNeF1s62e2np+EuCxWc+7z5cLr1SuuCBlkTvdqBCEKmaQxCHJeZmXnFKlgMHVsmnnEZ5IyXMiFUfjwt6yCHvDSitx1212m4gHV0QURY4saMEYl6Q4rsRl18/rPuCZQ+rFJxeARwyAJb5fVmD4NBaJEK3eL331UscuAgflOcY0J5zLUioHpHmhCC0lCuSBwU23r3sfF/0N0wKdoxcGFqHezYZmHypJIkgiSCJIalc8NEM7Utb6ErWlwngt9aUoFRWSB3wilRUl5SRwISUFvhJt9lvDrMgLIjgLzK66tq0228j0H+R3W693l1UfmUd9kqA79MKn9/2sB9lPI8hbofb073vdh1BbQYRgqKzfGbTfTWVqHmnMOcXUpI6BXhzGJjEQCNULmy4x9GpZz1a3Vb8KqaIDz4RPVGZin6dlZPKDSS29baAyRqYfzVGnr0ekaaowTbEw9MLjLnfD0GGT1unHSSlKr2lRyqLA2qU5ESovi6m+lkvqYiZ1/ygxyqrgjDKF8Yr2lp1pd4R7dokhvOBUQk37TCVKQbX4TMVtyuymruKWJCURVEofClYWbNpWCQfFifDwsWnYyXXS8ZxDOI+H0uLToPzrhKg3VV8N3amt1dP/t5goW/E85pg2pB8N8sd623yr3/dNOPYVstELg9cLA8zFCJKapQpEYkPVi9CMA/L/Uv8hrk1hmg9WKKMQXyIxnGFrm6i06MkhBHlIiQ8rI0xx4k/rsLWBsWpbTmmhqFIypcvUHTRgQ859V/bbKaPf1s/dbBcfD0R6NnCWwg/dS3lB4MfQMSrnCY9EK8qEw9uUl4YdHjRQRVFTuu5mq2a9uOvrfVOH0SDHqtXxMjDfi1RA/fyyGb7G5y5KdJg8EnTXdsOHZl1vQyJJQrlCQTDsEBi80HdhO+VwrEP48hwdTRp202yHbgGzhRfu03/UCA4gjglDd44mUT2D2i4UH9coSy8mfjEYN54NfbcOOIZnn15M7YqAH5rFEmdl3eJ8r0N5E9zH0fz71nQQyN+1/zSP6yR2A/l93dazoY6n5DdyiumWc91Xi+u+2zxU/aI+Jipq2QD5tdrfgO3t2P5jcqz9gLEXAEjgFHzcMJUgr5uXyDQsNSxZtCvX81s3r1qLOw0EztC3ORiEs4vssu9W9fqn2263HqpmncFF016PqklGjh1kjQ2NUyUJH08mcIk9gSrqn+jg0XFoqeqTrmDPwQv+PDEr6wl3oljaxcRSRTCyMc/lJJ/lAcnNhMr3WWZ+ES3exrXE+HJ2yNOrowkb97A2cExdXcrYjaFToVDfGSMqnCaDa0pi/vzNMyLG/wQEyzmzfhx7KAwJUn93Fz6v5shD8B+DRAG4Oh+QHYapovAd3/OEQzuiDSdE4c8wjJHh7iiBFFozvP3+NxT8RWGlEQAA";

    private const string White = """{"X":1,"Y":1,"Z":1,"W":1}""";
    private const string Black = """{"X":0,"Y":0,"Z":0,"W":1}""";

    private static readonly Theme Coral = BuiltInThemes.All[2];

    private static Theme Read(string code)
    {
        Assert.True(ThemeCode.TryRead(code, out Theme? theme));
        return theme!;
    }

    private static void AssertRefused(string? code)
    {
        Assert.False(ThemeCode.TryRead(code, out Theme? theme));
        Assert.Null(theme);
    }

    private static string Own(string json) => "MXT1" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json));

    private static string Dalamud(byte[] content)
    {
        using MemoryStream packed = new();
        using (GZipStream gzip = new(packed, CompressionLevel.SmallestSize))
            gzip.Write(content);
        return "DS1" + Convert.ToBase64String(packed.ToArray());
    }

    private static string DalamudStyle(string? background = Black, string card = Black, string text = White, string button = White,
        string hover = White, string title = White, string name = "\"Style\"")
    {
        string first = background == null ? "" : $"\"WindowBg\":{background},";
        return Dalamud(Encoding.UTF8.GetBytes(
            $$"""{"name":{{name}},"col":{ {{first}}"FrameBg":{{card}},"Text":{{text}},"Button":{{button}},"ButtonHovered":{{hover}},"CheckMark":{{title}} } }"""));
    }

    private static string[] Colors(Theme theme) => ThemeList.ToSaved(theme).Colors!;

    [Theory]
    [InlineData("Coral")]
    [InlineData("Forêt d'été \"2\" 🎵")]
    public void A_code_gives_the_same_theme_back(string name)
    {
        Theme theme = new(name, Coral.Colors);

        string code = ThemeCode.Write(theme);

        Assert.StartsWith("MXT1", code);
        Assert.Equal(theme, Read(code));
    }

    [Fact]
    public void Reads_a_code_pasted_from_a_chat()
    {
        string code = ThemeCode.Write(Coral);

        Assert.Equal(Coral, Read($"  `{code}`\r\n"));
        Assert.Equal(Coral, Read($"```\n{code[..30]}\r\n{code[30..]}\n```"));
        Assert.Equal("Broken Mountain", Read($"```\n{BrokenMountain[..900]}\n {BrokenMountain[900..]}```").Name);
    }

    [Fact]
    public void Imports_a_Dalamud_style()
    {
        Theme theme = Read(BrokenMountain);

        Assert.Equal("Broken Mountain", theme.Name);
        Assert.Equal(["#462800", "#432E12", "#FFFFFF", "#8F471E", "#5C1514", "#BE6D40"], Colors(theme));
        Assert.Empty(ThemeReadability.Check(theme.Colors));
    }

    [Fact]
    public void Makes_the_text_and_titles_of_a_Dalamud_style_readable()
    {
        const string gray = """{"X":0.1,"Y":0.1,"Z":0.1,"W":1}""", light = """{"X":0.9,"Y":0.9,"Z":0.9,"W":1}""";

        foreach (Theme theme in new[] { Read(DalamudStyle(text: gray, title: gray)), Read(DalamudStyle(White, White, light, Black, Black, light)) })
            Assert.Empty(ThemeReadability.Check(theme.Colors));
    }

    [Fact]
    public void Keeps_color_values_within_limits()
    {
        Theme theme = Read(DalamudStyle(button: """{"X":-1,"Y":4,"Z":0,"W":7}"""));
        Assert.Equal("#00FF00", theme.Colors.Button.ToString());

        theme = Read(DalamudStyle(button: """{"X":0.5,"Y":0.5,"Z":0.5,"W":4}""", hover: """{"X":0.5,"Y":0.5,"Z":0.5,"W":-4}"""));
        Assert.Equal("#808080", theme.Colors.Button.ToString());
        Assert.Equal("#000000", theme.Colors.Hover.ToString());
    }

    [Fact]
    public void Cleans_the_name_in_a_code()
    {
        Assert.Equal("AB", Read(Own("""{"n":"A\nB","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","#FF7358"]}""")).Name);
        Assert.Equal(40, Read(DalamudStyle(name: $"\"{new string('a', 5000)}\"")).Name.Length);
        // A style is still worth importing when only its name is missing.
        Assert.Equal("Dalamud", Read(DalamudStyle(name: "null")).Name);
    }

    public static TheoryData<string?> NotThemes =>
    [
        (string?)null, "", "   ", "hello", "DS1", "MXT1", "DS1xxx", "MXT1xxx",
        Own("{}"), Own("[]"), Own("null"), Own("not json"),
        Own("""{"n":"A","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85"]}"""),
        Own("""{"n":"A","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","#FF7358","#FF7358"]}"""),
        Own("""{"n":"A","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","red"]}"""),
        Own("""{"n":"A","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85",7]}"""),
        Own("""{"n":"A","c":"#0F0F0F"}"""),
        Own("""{"n":" ","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","#FF7358"]}"""),
        Own("""{"n":7,"c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","#FF7358"]}"""),
        Own("""{"n":"\ud800","c":["#0F0F0F","#1C1C1C","#EDEDED","#FF7358","#FF9A85","#FF7358"]}"""),
        ThemeCode.Write(Coral)[..60],
        BrokenMountain[..1000],
        "DS1" + Convert.ToBase64String("{}"u8),
        Dalamud("{}"u8.ToArray()), Dalamud("[]"u8.ToArray()), Dalamud("""{"col":7}"""u8.ToArray()),
        DalamudStyle(background: null),
        DalamudStyle(text: """{"X":"NaN","Y":1,"Z":1,"W":1}"""),
        DalamudStyle(text: """{"X":1e999,"Y":1,"Z":1,"W":1}"""),
        DalamudStyle(text: """{"X":1,"Y":1,"Z":1}"""),
        DalamudStyle(text: "null"), DalamudStyle(text: "[1,1,1,1]"),
    ];

    [Theory]
    [MemberData(nameof(NotThemes), DisableDiscoveryEnumeration = true)]
    public void Refuses_anything_else(string? code)
    {
        AssertRefused(code);
    }

    [Fact]
    public void A_damaged_code_never_stops_the_launcher()
    {
        foreach (string code in new[] { ThemeCode.Write(Coral), BrokenMountain })
        {
            for (int i = 0; i < code.Length; i++)
            {
                ThemeCode.TryRead(code[..i], out _);
                ThemeCode.TryRead(code[..i] + (code[i] == 'A' ? 'z' : 'A') + code[(i + 1)..], out _);
            }
        }
    }

    [Fact]
    public void Refuses_a_code_too_large()
    {
        string code = ThemeCode.Write(Coral);
        Assert.Equal(Coral, Read(code.PadRight(65_536)));
        AssertRefused(code.PadRight(65_537));
    }

    [Fact]
    public void Refuses_a_style_too_large_once_unpacked()
    {
        byte[] small = Unpack(DalamudStyle());

        Assert.Equal("Style", Read(Dalamud(Padded(small, 262_144))).Name);
        AssertRefused(Dalamud(Padded(small, 262_145)));
        AssertRefused(Dalamud(Padded(small, 10_000_000)));

        static byte[] Padded(byte[] content, int size) => [.. content, .. Enumerable.Repeat((byte)' ', size - content.Length)];

        static byte[] Unpack(string code)
        {
            using GZipStream gzip = new(new MemoryStream(Convert.FromBase64String(code[3..])), CompressionMode.Decompress);
            using MemoryStream content = new();
            gzip.CopyTo(content);
            return content.ToArray();
        }
    }

    [Fact]
    public void Does_not_unpack_more_than_it_accepts()
    {
        // 40 MB of zeros in a code of the size of a true one.
        string code = Dalamud(new byte[40_000_000]);
        Assert.InRange(code.Length, 1, 65_536);

        long before = GC.GetAllocatedBytesForCurrentThread();
        AssertRefused(code);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 4_000_000);
    }
}
