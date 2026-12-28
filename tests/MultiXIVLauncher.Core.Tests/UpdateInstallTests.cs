using System.Diagnostics;
using System.Security.Cryptography;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;

namespace MultiXIVLauncher.Core.Tests;

/// <summary>Installs a new version of the launcher, and comes back to the previous one. Added after 3.0.2.</summary>
public sealed class UpdateInstallTests : IDisposable
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    private static readonly Version New = new(4, 1, 0);

    private readonly TempRoot _root = new();
    private readonly UpdateFolder _folder;
    private readonly Dictionary<string, string> _before;

    public UpdateInstallTests()
    {
        foreach (string file in new[] { "MultiXIVLauncher.exe", "MultiXIVLauncher.dll", "MultiXIVUpdater.exe", "a.dll", "z.dll", "unrelated.txt" })
            _root.Write(@"app\" + file, "old " + file);
        _root.Write(@"app\config.json", "mine");
        _root.Write(@"app\Characters\1\x.txt", "mine");
        _folder = new UpdateFolder(_root.At("app"));
        _before = Files(_root.At("app"));
        _root.Folder(@"app\.update");
    }

    public void Dispose() => _root.Dispose();

    /// <summary>Every file of an installation with its content, without the folder of the update.</summary>
    private static Dictionary<string, string> Files(string app) => Directory.EnumerateFiles(app, "*", SearchOption.AllDirectories)
        .Select(path => Path.GetRelativePath(app, path))
        .Where(path => !path.StartsWith(".update"))
        .ToDictionary(path => path, path => Convert.ToBase64String(File.ReadAllBytes(Path.Combine(app, path))));

    private void Unchanged() => Assert.Equal(_before, Files(_folder.AppDir));

    private string Package(params (string, string)[] extra) => _root.Package(@"app\.update\update.zip", "4.1.0", extra);

    private string FullPackage() => Package(("a.dll", "new a"), ("fr/texts.dll", "new fr"), ("z.dll", "new z"));

    private int Install(Action<string>? log = null, IProgress<double>? progress = null, TimeSpan? patience = null) =>
        UpdateApplier.Install(_folder, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(_folder.Zip))), New, patience ?? Short, progress, log);

    private UpdateException Fails(UpdateProblem problem, Action action)
    {
        UpdateException error = Assert.Throws<UpdateException>(action);
        Assert.Equal(problem, error.Problem);
        return error;
    }

    private static FileStream Lock(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);

    private sealed class Progress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }

    [Fact]
    public void Installs_the_new_files_and_leaves_the_data_of_the_player()
    {
        Package(("a.dll", "new a"), ("fr/texts.dll", "new fr"), ("config.json", "default"), ("Characters/1/x.txt", "default"), (".update/x", "x"));
        List<double> values = [];

        Assert.Equal(5, Install(progress: new Progress(values.Add)));

        Assert.Equal("new a", _root.Read(@"app\a.dll"));
        Assert.Equal("new fr", _root.Read(@"app\fr\texts.dll"));
        Assert.Equal("new MultiXIVUpdater.exe", _root.Read(@"app\MultiXIVUpdater.exe"));
        foreach (string kept in new[] { "z.dll", "unrelated.txt", "config.json", @"Characters\1\x.txt" })
            Assert.Equal(_before[kept], Files(_folder.AppDir)[kept]);
        Assert.False(File.Exists(Path.Combine(_folder.Dir, "x")));
        Assert.Equal(values.Order(), values);
        Assert.Equal(1.0, values[^1]);
        Assert.False(_folder.NeedsRepair);
    }

    [Fact]
    public void Refuses_a_package_with_another_hash()
    {
        FullPackage();

        Fails(UpdateProblem.BadPackage, () => UpdateApplier.Install(_folder, new string('0', 64), New, Short));

        Unchanged();
        Assert.False(_folder.NeedsRepair);
    }

    [Theory]
    [InlineData("not a zip")]
    [InlineData("outside")]
    [InlineData("other version")]
    [InlineData("MultiXIVLauncher.exe")]
    [InlineData("MultiXIVLauncher.dll")]
    [InlineData("MultiXIVUpdater.exe")]
    public void Refuses_a_package_that_is_not_the_expected_one(string defect)
    {
        const string zip = @"app\.update\update.zip";
        if (defect == "not a zip")
            _root.Write(zip, "<html>");
        else if (defect == "outside")
            Package(("a.dll", "new a"), ("../../evil.txt", "x"));
        else if (defect == "other version")
            _root.Package(zip, "4.0.9");
        else if (defect == "MultiXIVLauncher.dll")
            _root.ZipFile(zip, ("MultiXIVLauncher.exe", "new"), ("MultiXIVUpdater.exe", "new"));
        else
            _root.Package(zip, "4.1.0", without: defect);

        Fails(UpdateProblem.BadPackage, () => Install());

        Unchanged();
        Assert.False(File.Exists(_root.At("evil.txt")));
        Assert.False(_folder.NeedsRepair);
    }

    [Fact]
    public void Changes_nothing_when_a_file_is_in_use()
    {
        FullPackage();

        using (Lock(_root.At(@"app\a.dll")))
            Assert.Equal("a.dll", Fails(UpdateProblem.FileInUse, () => Install()).File);

        Unchanged();
        Assert.False(_folder.NeedsRepair);
    }

    [Fact]
    public void Changes_nothing_while_one_of_the_programs_runs()
    {
        string program = _root.At(@"app\ping.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), program);
        Package(("a.dll", "new a"), ("ping.exe", "new"));
        using Process running = Process.Start(new ProcessStartInfo(program, "-n 60 127.0.0.1") { CreateNoWindow = true, RedirectStandardOutput = true })!;
        try
        {
            Assert.Equal("ping.exe", Fails(UpdateProblem.FileInUse, () => Install()).File);
            Assert.Equal("old a.dll", _root.Read(@"app\a.dll"));
        }
        finally
        {
            running.Kill();
            running.WaitForExit();
        }
    }

    [Fact]
    public async Task Waits_a_moment_for_a_file_in_use()
    {
        FullPackage();
        FileStream held = Lock(_root.At(@"app\a.dll"));
        Task release = Task.Delay(500, TestContext.Current.CancellationToken).ContinueWith(_ => held.Dispose(), TaskScheduler.Default);

        Install(patience: TimeSpan.FromSeconds(10));

        await release;
        Assert.Equal("new a", _root.Read(@"app\a.dll"));
    }

    [Fact]
    public void Replaces_a_read_only_file()
    {
        FullPackage();
        File.SetAttributes(_root.At(@"app\a.dll"), FileAttributes.ReadOnly);

        Install();

        Assert.Equal("new a", _root.Read(@"app\a.dll"));
    }

    [Fact]
    public void Nobody_can_change_the_package_meanwhile()
    {
        FullPackage();
        int tries = 0;

        Install(log: _ =>
        {
            tries++;
            Assert.Throws<IOException>(() => new FileStream(_folder.Zip, FileMode.Open, FileAccess.Write, FileShare.ReadWrite));
        });

        Assert.Equal(6, tries);
    }

    [Fact]
    public void Says_that_nothing_changed_when_the_files_cannot_be_prepared()
    {
        FullPackage();
        File.WriteAllText(_folder.Old, "a file where the folder should be");
        File.SetAttributes(_folder.Old, FileAttributes.ReadOnly);

        using (Lock(_folder.Old))
            Fails(UpdateProblem.NotInstalled, () => Install());

        Unchanged();
        Assert.False(_folder.NeedsRepair);
    }

    [Fact]
    public void Puts_everything_back_when_a_file_cannot_be_replaced()
    {
        FullPackage();
        FileStream? held = null;

        Fails(UpdateProblem.RolledBack, () => Install(log: _ => held ??= Lock(_root.At(@"app\z.dll"))));

        held!.Dispose();
        Unchanged();
        Assert.False(_folder.NeedsRepair);
    }

    [Fact]
    public void Keeps_the_saved_files_when_they_cannot_be_put_back()
    {
        FullPackage();
        List<FileStream> held = [];

        UpdateException error = Fails(UpdateProblem.RestoreFailed, () => Install(log: file =>
        {
            if (file == "z.dll")
                held.AddRange([Lock(_root.At(@"app\z.dll")), Lock(_root.At(@"app\a.dll"))]);
        }));

        Assert.Equal(_folder.Old, error.File);
        Assert.True(_folder.NeedsRepair);
        held.ForEach(file => file.Dispose());
        UpdateApplier.Repair(_folder, Short);
        Unchanged();
        Assert.False(_folder.NeedsRepair);
    }

    // ---------- Power cuts ----------

    /// <summary>
    /// Copies the installation as a power cut would leave it now.
    /// </summary>
    private UpdateFolder Cut(UpdateFolder folder, string name)
    {
        string copy = _root.At(name);
        FsUtil.CopyDirectory(folder.AppDir, copy, overwrite: false, []);
        return new UpdateFolder(copy);
    }

    private void IsRepairable(UpdateFolder cut)
    {
        Assert.True(cut.NeedsRepair);
        Assert.Subset(Files(cut.AppDir).Keys.ToHashSet(), _before.Keys.ToHashSet());

        UpdateApplier.Repair(cut, Short);

        Assert.Equal(_before, Files(cut.AppDir));
        Assert.False(cut.NeedsRepair);
    }

    [Fact]
    public void A_power_cut_at_any_moment_can_be_repaired()
    {
        FullPackage();
        List<UpdateFolder> cuts = [];
        void Save()
        {
            if (_folder.NeedsRepair)
                cuts.Add(Cut(_folder, "cut" + cuts.Count));
        }

        Install(log: _ => Save(), progress: new Progress(_ => Save()));

        Assert.Equal(12, cuts.Count); // before and after each of the six files
        Assert.All(cuts, IsRepairable);
    }

    [Fact]
    public void A_power_cut_during_the_repair_can_be_repaired_too()
    {
        FullPackage();
        UpdateFolder? cut = null;
        Install(log: file => cut = file == "z.dll" ? Cut(_folder, "cut") : cut);
        List<UpdateFolder> again = [];

        UpdateApplier.Repair(cut!, Short, _ => again.Add(Cut(cut!, "again" + again.Count)));

        Assert.True(again.Count >= 5);
        Assert.All(again, IsRepairable);
    }

    [Fact]
    public void A_new_update_starts_by_repairing_the_interrupted_one()
    {
        FullPackage();
        UpdateFolder? cut = null;
        Install(log: file => cut = file == "z.dll" ? Cut(_folder, "cut") : cut);
        File.WriteAllText(cut!.Zip, "<html>");

        Fails(UpdateProblem.BadPackage, () => UpdateApplier.Install(cut, new string('0', 64), New, Short));

        Assert.Equal(_before, Files(cut.AppDir));
        Assert.False(cut.NeedsRepair);
    }

    [Theory]
    [InlineData("""{"version":"4.1.0","replaced":["..\\x.txt"],"added":[]}""")]
    [InlineData("""{"version":"4.1.0","replaced":[],"added":["..\\x.txt"]}""")]
    [InlineData("""{"version":"4.1.0","replaced":[],"added":["C:\\x.txt"]}""")]
    [InlineData("""{"version":"4.1.0","replaced":[],"added":["config.json"]}""")]
    [InlineData("""{"version":"4.1.0","replaced":["a.dll"],"added":[]}""")] // its copy is missing
    [InlineData("damaged")]
    public void A_repair_only_touches_the_files_of_the_launcher(string marker)
    {
        _root.Write("x.txt", "mine");
        File.WriteAllText(_folder.Marker, marker);

        Fails(UpdateProblem.RestoreFailed, () => UpdateApplier.Repair(_folder, Short));

        Unchanged();
        Assert.Equal("mine", _root.Read("x.txt"));
        Assert.True(_folder.NeedsRepair);
    }

    [Fact]
    public void There_is_nothing_to_repair_without_an_interrupted_update()
    {
        UpdateApplier.Repair(_folder, Short);

        Unchanged();
    }

    // ---------- Folder of the update ----------

    [Fact]
    public void The_updater_finds_the_installation_from_its_copy()
    {
        Assert.Equal(_root.At("app"), UpdateFolder.FromProgram(_root.At(@"app\.update")).AppDir);
        Assert.Equal(_root.At("app"), UpdateFolder.FromProgram(_root.At(@"app\.update\")).AppDir);
        Assert.Equal(_root.At("app"), UpdateFolder.FromProgram(_root.At(@"app\")).AppDir);
        Assert.True(UpdateApplier.IsProtected(".update/x"));
        Assert.False(UpdateApplier.IsProtected(".updates/x"));
    }

    [Fact]
    public void The_copy_of_the_updater_is_kept_for_a_repair()
    {
        Directory.Delete(_folder.Dir);

        _folder.CopyUpdater(overwrite: false);
        Assert.Equal("old MultiXIVUpdater.exe", File.ReadAllText(_folder.Updater));

        _root.Write(@"app\MultiXIVUpdater.exe", "other");
        _folder.CopyUpdater(overwrite: false);
        Assert.Equal("old MultiXIVUpdater.exe", File.ReadAllText(_folder.Updater));
        _folder.CopyUpdater(overwrite: true);
        Assert.Equal("other", File.ReadAllText(_folder.Updater));
    }

    [Fact]
    public async Task A_read_only_updater_does_not_prevent_the_cleanup()
    {
        File.SetAttributes(_root.At(@"app\MultiXIVUpdater.exe"), FileAttributes.ReadOnly);

        _folder.CopyUpdater(overwrite: true);
        _folder.CopyUpdater(overwrite: true);

        Assert.True(await _folder.CleanUpAsync(Short));
        File.SetAttributes(_root.At(@"app\MultiXIVUpdater.exe"), FileAttributes.Normal);
        Unchanged();
    }

    [Fact]
    public async Task Cleans_up_only_when_nothing_is_in_progress()
    {
        FullPackage();
        using (FileLock.TryAcquire(_folder.LockFile))
        {
            Assert.Null(FileLock.TryAcquire(_folder.LockFile));
            Assert.False(await _folder.CleanUpAsync(Short));
        }

        File.WriteAllText(_folder.Marker, "{}");
        Assert.False(await _folder.CleanUpAsync(Short));
        Assert.True(File.Exists(_folder.Zip));

        File.Delete(_folder.Marker);
        Assert.True(await _folder.CleanUpAsync(Short));
        Assert.False(Directory.Exists(_folder.Dir));
        Assert.True(await _folder.CleanUpAsync(Short));
        Assert.False(Directory.Exists(_folder.Dir));
        Unchanged();
    }
}
