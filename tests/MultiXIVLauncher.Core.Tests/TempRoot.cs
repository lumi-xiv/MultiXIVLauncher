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
        using (FileStream file = File.Create(Path.Combine(dir, "Dalamud.dll")))
            Library("Dalamud", assemblyVersion, file);
        string info = Path.Combine(dir, "version.json");
        File.WriteAllText(info, $$"""{"AssemblyVersion":"{{folder}}","Track":"{{track}}"}""");
        File.SetLastWriteTimeUtc(info, lastLaunch);
    }

    private static void Library(string name, string version, Stream destination)
    {
        PersistedAssemblyBuilder library = new(new AssemblyName(name) { Version = Version.Parse(version) }, typeof(object).Assembly);
        library.DefineDynamicModule(name);
        library.Save(destination);
    }

    /// <summary>A package of the launcher as GitHub publishes it, with a real library that carries its version.</summary>
    public string Package(string relative, string version, params (string Name, string Content)[] extra) => Package(relative, version, "", extra);

    public string Package(string relative, string version, string without, params (string Name, string Content)[] extra)
    {
        string path = At(relative);
        using MemoryStream zip = Zip([.. new[] { "MultiXIVLauncher.exe", "MultiXIVUpdater.exe" }.Where(f => f != without).Select(f => (f, "new " + f)), .. extra]);
        using (ZipArchive archive = new(zip, ZipArchiveMode.Update, leaveOpen: true))
        using (MemoryStream library = new())
        {
            Library("MultiXIVLauncher", version, library);
            using Stream entry = archive.CreateEntry("MultiXIVLauncher.dll").Open();
            entry.Write(library.ToArray());
        }
        File.WriteAllBytes(path, zip.ToArray());
        return path;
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
