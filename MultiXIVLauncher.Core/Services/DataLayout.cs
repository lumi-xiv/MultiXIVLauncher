using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

public sealed class DataLayout
{
	public const string XivFolderName = "XIVLauncher";

	public string Root { get; }

	public string CharactersDir => Path.Combine(Root, "Characters");

	public string PresetsDir => Path.Combine(Root, "Presets");

	public string SharedXivDir => Path.Combine(Root, "Shared", "XIVLauncher");

	public DataLayout(string root)
	{
		Root = Path.GetFullPath(root);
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
		return Path.Combine(Root, "Groups", id.ToString());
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
