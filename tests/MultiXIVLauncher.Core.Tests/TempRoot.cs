using System.IO.Compression;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>A launcher folder of its own for each test, in the temporary directory.</summary>
public sealed class TempRoot : IDisposable
{
    public string Dir { get; } = Directory.CreateTempSubdirectory("mxl-tests-").FullName;

    public DataLayout Layout => new(Dir);

    public string At(string relative) => Path.Combine(Dir, relative);

    public string Folder(string relative) => Directory.CreateDirectory(At(relative)).FullName;

    public string Write(string relative, string content)
    {
        string path = At(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public string Read(string relative) => File.ReadAllText(At(relative));

    /// <summary>Makes a real junction, as the launcher does on a player's disk.</summary>
    public string Junction(string relative, string target)
    {
        string path = At(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        new JunctionLinker().Create(path, target);
        return path;
    }

    /// <summary>A Dalamud as XIVLauncher leaves it: a real library with its version, and version.json written at each launch.</summary>
    public void Dalamud(string folder, string assemblyVersion, string track, DateTime lastLaunch)
    {
        string dir = Folder(@"Shared\XIVLauncher\addon\Hooks\" + folder);
        PersistedAssemblyBuilder library = new(new AssemblyName("Dalamud") { Version = Version.Parse(assemblyVersion) }, typeof(object).Assembly);
        library.DefineDynamicModule("Dalamud");
        library.Save(Path.Combine(dir, "Dalamud.dll"));
        string info = Path.Combine(dir, "version.json");
        File.WriteAllText(info, $$"""{"AssemblyVersion":"{{folder}}","Track":"{{track}}"}""");
        File.SetLastWriteTimeUtc(info, lastLaunch);
    }

    public static MemoryStream Zip(params (string Name, string Content)[] entries)
    {
        MemoryStream stream = new();
        using (ZipArchive zip = new(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach ((string name, string content) in entries)
            {
                using Stream entry = zip.CreateEntry(name).Open();
                entry.Write(Encoding.UTF8.GetBytes(content));
            }
        }
        stream.Position = 0;
        return stream;
    }

    public string ZipFile(string relative, params (string Name, string Content)[] entries)
    {
        string path = At(relative);
        File.WriteAllBytes(path, Zip(entries).ToArray());
        return path;
    }

    // Links are removed first and never followed; read-only files would stop a plain delete.
    public void Dispose() => FsUtil.DeleteDirectorySafe(Dir);
}
