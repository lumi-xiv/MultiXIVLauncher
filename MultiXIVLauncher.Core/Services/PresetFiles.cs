using System;
using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// Copies the settings a preset is made of: those of the game, of Dalamud and of its plugins.
/// The account, the logs and the caches of a character never leave it.
/// </summary>
public static class PresetFiles
{
	private static readonly string GameDir = Path.Combine("Documents", "My Games", "FINAL FANTASY XIV - A Realm Reborn");

	private static readonly string RoamingXivDir = Path.Combine("AppData", "Roaming", DataLayout.XivFolderName);

	private static readonly string FlatXivDir = Path.Combine("AppData", DataLayout.XivFolderName);

	/// <summary>BossMod keeps its rotations outside the folder of XIVLauncher.</summary>
	private static readonly string BossModDir = Path.Combine("AppData", "Roaming", "vbm");

	private static readonly string[] DalamudFiles = { "dalamudConfig.json", "dalamudUI.ini" };

	/// <summary>Folders the game keeps next to its settings: pictures, recordings, downloads, and the chat of each character.</summary>
	private static readonly string[] NotSettings = { "screenshots", "replay", "downloads", "log" };

	public static void FromCharacter(DataLayout layout, int id, string presetDir)
	{
		Copy(layout.CharacterRoot(id), presetDir, Path.Combine(presetDir, RoamingXivDir), layout.CharacterXivDir(id));
		MeshSharing.CleanCopy(layout, id, Path.Combine(presetDir, RoamingXivDir));
	}

	/// <summary>
	/// Copies a preset over the settings of a character. A preset made by an older version may hold a whole character:
	/// only its settings are taken.
	/// </summary>
	public static void ToCharacter(DataLayout layout, string presetDir, int id)
	{
		Copy(presetDir, layout.CharacterRoot(id), layout.CharacterXivDir(id), PresetXivDirs(presetDir));
		if (PresetXivDirs(presetDir).Any(MeshSharing.HoldsBuildSpeed))
		{
			MeshSharing.Forget(layout, id);
		}
	}

	/// <summary>
	/// Copies a downloaded preset to the folder of a preset.
	/// </summary>
	public static void Import(string downloadedDir, string presetDir)
	{
		Copy(downloadedDir, presetDir, Path.Combine(presetDir, RoamingXivDir), PresetXivDirs(downloadedDir));
	}

	/// <summary>The one used today comes last, so its files win.</summary>
	private static string[] PresetXivDirs(string presetDir)
	{
		return new[] { Path.Combine(presetDir, FlatXivDir), Path.Combine(presetDir, RoamingXivDir) };
	}

	private static void Copy(string from, string to, string toXivDir, params string[] fromXivDirs)
	{
		Directory.CreateDirectory(to);
		foreach (string xivDir in fromXivDirs)
		{
			foreach (string file in DalamudFiles.Where(name => File.Exists(Path.Combine(xivDir, name))))
			{
				Directory.CreateDirectory(toXivDir);
				FsUtil.CopyFile(Path.Combine(xivDir, file), Path.Combine(toXivDir, file));
			}
			CopyFolder(Path.Combine(xivDir, "pluginConfigs"), Path.Combine(toXivDir, "pluginConfigs"));
		}
		CopyFolder(Path.Combine(from, BossModDir), Path.Combine(to, BossModDir));
		CopyFolder(Path.Combine(from, GameDir), Path.Combine(to, GameDir), NotSettings);
	}

	private static void CopyFolder(string from, string to, params string[] except)
	{
		if (!Directory.Exists(from) || FsUtil.IsLink(from))
		{
			return;
		}
		Directory.CreateDirectory(to);
		foreach (string file in Directory.GetFiles(from))
		{
			FsUtil.CopyFile(file, Path.Combine(to, Path.GetFileName(file)));
		}
		foreach (string dir in Directory.GetDirectories(from))
		{
			string name = Path.GetFileName(dir);
			if (!except.Contains(name, StringComparer.OrdinalIgnoreCase))
			{
				CopyFolder(dir, Path.Combine(to, name), except);
			}
		}
	}
}
