using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

public sealed class DataLayout
{
	public const string XivFolderName = "XIVLauncher";

	public string Root { get; }

	public string CharactersDir => Path.Combine(Root, "Characters");

	public string GroupsDir => Path.Combine(Root, "Groups");

	public string PresetsDir => Path.Combine(Root, "Presets");

	public string SharedXivDir => Path.Combine(Root, "Shared", "XIVLauncher");

	public DataLayout(string root)
	{
		Root = Path.GetFullPath(root);
	}

	/// <summary>
	/// Folder of a preset. The configuration stores a full path, which still leads to the old installation
	/// once the launcher is copied or moved: a path that is not directly inside <see cref="PresetsDir"/> is ignored.
	/// </summary>
	public string PresetDir(string? storedPath, string? presetName)
	{
		if (!string.IsNullOrWhiteSpace(storedPath) && Path.IsPathFullyQualified(storedPath))
		{
			string stored = Path.TrimEndingDirectorySeparator(Path.GetFullPath(storedPath));
			if (Path.GetDirectoryName(stored) is string parent && FsUtil.SamePath(parent, PresetsDir))
			{
				return stored;
			}
		}
		return Path.Combine(PresetsDir, FsUtil.PresetFolderName(presetName));
	}

	/// <summary>
	/// True when a preset can take a name: two names such as "My Bards" and "My_Bards" lead to the same folder,
	/// where the files of one would replace those of the other.
	/// </summary>
	/// <param name="ownDir">Folder the preset already has, or null for a new one.</param>
	/// <param name="otherDirs">Folders of the other presets.</param>
	public bool IsPresetNameFree(string? name, string? ownDir, IEnumerable<string> otherDirs)
	{
		string dir = Path.Combine(PresetsDir, FsUtil.PresetFolderName(name));
		if (ownDir != null && FsUtil.SamePath(ownDir, dir))
		{
			return true;
		}
		return !otherDirs.Any(other => FsUtil.SamePath(other, dir)) && (!Directory.Exists(dir) || FsUtil.IsEmpty(dir));
	}

	/// <summary>
	/// Number for a new character or group. A deleted one leaves its folder behind: its number is not used again,
	/// so that the new one does not inherit its files.
	/// </summary>
	/// <param name="dir">Folder that holds one numbered folder for each.</param>
	/// <param name="used">Numbers in use.</param>
	public static int NextFreeId(string dir, IEnumerable<int> used)
	{
		IEnumerable<int> onDisk = !Directory.Exists(dir)
			? Enumerable.Empty<int>()
			: Directory.EnumerateDirectories(dir).Select(d => int.TryParse(Path.GetFileName(d), out int id) ? id : 0);
		return used.Concat(onDisk).DefaultIfEmpty(0).Max() + 1;
	}

	public string CharacterRoot(int id)
	{
		return Path.Combine(CharactersDir, id.ToString());
	}

	public string CharacterAppData(int id)
	{
		return Path.Combine(CharacterRoot(id), "AppData");
	}

	public string CharacterDocuments(int id)
	{
		return Path.Combine(CharacterRoot(id), "Documents");
	}

	public string CharacterXivDir(int id)
	{
		string text = CharacterRoamingXivDir(id);
		if (Directory.Exists(text) || !HasRealContent(CharacterFlatXivDir(id)))
		{
			return text;
		}
		return CharacterFlatXivDir(id);
	}

	public string CharacterRoamingXivDir(int id)
	{
		return Path.Combine(CharacterAppData(id), "Roaming", "XIVLauncher");
	}

	public string CharacterFlatXivDir(int id)
	{
		return Path.Combine(CharacterAppData(id), "XIVLauncher");
	}

	private static bool HasRealContent(string dir)
	{
		if (Directory.Exists(dir))
		{
			return Directory.EnumerateFileSystemEntries(dir).Any((string e) => !FsUtil.IsLink(e));
		}
		return false;
	}

	public string CharacterDalamudConfigPath(int id)
	{
		return Path.Combine(CharacterXivDir(id), "dalamudConfig.json");
	}

	public string CharacterGameConfigDir(int id)
	{
		return Path.Combine(CharacterDocuments(id), "My Games", "FINAL FANTASY XIV - A Realm Reborn");
	}

	public string GroupDir(int id)
	{
		return Path.Combine(GroupsDir, id.ToString());
	}

	public string GroupGameConfigDir(int id)
	{
		return Path.Combine(GroupDir(id), "GameConfig");
	}

	public string GroupDalamudConfigPath(int id)
	{
		return Path.Combine(GroupDir(id), "dalamudConfig.json");
	}
}
