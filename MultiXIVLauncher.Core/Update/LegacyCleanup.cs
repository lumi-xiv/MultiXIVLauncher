using System.IO;

namespace MultiXIVLauncher.Core.Update;

public static class LegacyCleanup
{
	public const string UpdaterExeName = "MultiXIVUpdater.exe";

	private static readonly string[] LegacyUpdaterFiles = new string[5] { "Updater.exe", "Updater.dll", "Updater.pdb", "Updater.deps.json", "Updater.runtimeconfig.json" };

	public static int Run(string appDir)
	{
		UpdateApplier.CleanupLeftovers(appDir);
		if (!File.Exists(Path.Combine(appDir, "MultiXIVUpdater.exe")))
		{
			return 0;
		}
		int num = 0;
		string[] legacyUpdaterFiles = LegacyUpdaterFiles;
		foreach (string path in legacyUpdaterFiles)
		{
			string path2 = Path.Combine(appDir, path);
			try
			{
				if (File.Exists(path2))
				{
					File.Delete(path2);
					num++;
				}
			}
			catch
			{
			}
		}
		return num;
	}
}
