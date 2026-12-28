using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Core.Services;

public sealed class SharedStore
{
	private readonly DataLayout _layout;

	private readonly IDirectoryLinker _linker;

	public SharedStore(DataLayout layout, IDirectoryLinker linker)
	{
		_layout = layout;
		_linker = linker;
	}

	public IReadOnlyList<LinkResult> EnsureLinks(IEnumerable<string> sharedFolders, int id)
	{
		RemoveStrayLinks(sharedFolders, id);
		Directory.CreateDirectory(_layout.CharacterXivDir(id));
		Directory.CreateDirectory(_layout.CharacterDocuments(id));
		List<LinkResult> list = new List<LinkResult>();
		foreach (string sharedFolder in sharedFolders)
		{
			string text = Path.Combine(_layout.SharedXivDir, sharedFolder);
			string text2 = Path.Combine(_layout.CharacterXivDir(id), sharedFolder);
			Directory.CreateDirectory(text);
			if (Directory.Exists(text2))
			{
				if (FsUtil.IsLink(text2))
				{
					list.Add(new LinkResult(sharedFolder, LinkState.AlreadyLinked));
					continue;
				}
				if (!FsUtil.IsEmpty(text2))
				{
					list.Add(new LinkResult(sharedFolder, LinkState.NeedsMigration));
					continue;
				}
				Directory.Delete(text2);
			}
			_linker.Create(text2, text);
			list.Add(new LinkResult(sharedFolder, LinkState.Linked));
		}
		return list;
	}

	private void RemoveStrayLinks(IEnumerable<string> sharedFolders, int id)
	{
		string text = _layout.CharacterFlatXivDir(id);
		if (!Directory.Exists(text) || string.Equals(Path.GetFullPath(text), Path.GetFullPath(_layout.CharacterXivDir(id)), StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		foreach (string sharedFolder in sharedFolders)
		{
			string path = Path.Combine(text, sharedFolder);
			if (Directory.Exists(path) && (FsUtil.IsLink(path) || FsUtil.IsEmpty(path)))
			{
				Directory.Delete(path);
			}
		}
		if (FsUtil.IsEmpty(text))
		{
			Directory.Delete(text);
		}
	}

	public bool NeedsMigration(IEnumerable<string> sharedFolders, int id)
	{
		return sharedFolders.Any(delegate(string n)
		{
			string path = Path.Combine(_layout.CharacterXivDir(id), n);
			return Directory.Exists(path) && !FsUtil.IsLink(path) && !FsUtil.IsEmpty(path);
		});
	}

	public long Migrate(IReadOnlyCollection<string> sharedFolders, int id)
	{
		long num = 0L;
		foreach (string sharedFolder in sharedFolders)
		{
			string dest = Path.Combine(_layout.SharedXivDir, sharedFolder);
			string text = Path.Combine(_layout.CharacterXivDir(id), sharedFolder);
			if (Directory.Exists(text) && !FsUtil.IsLink(text))
			{
				num += FsUtil.MergeInto(text, dest);
				if (Directory.Exists(text))
				{
					FsUtil.DeleteDirectorySafe(text);
				}
			}
		}
		EnsureLinks(sharedFolders, id);
		return num;
	}

	public long PrunePreset(IEnumerable<string> sharedFolders, string presetDir)
	{
		long num = 0L;
		string[] array = new string[2]
		{
			Path.Combine(presetDir, "AppData", "Roaming", "XIVLauncher"),
			Path.Combine(presetDir, "AppData", "XIVLauncher")
		};
		foreach (string path in array)
		{
			foreach (string sharedFolder in sharedFolders)
			{
				string path2 = Path.Combine(path, sharedFolder);
				if (Directory.Exists(path2) && !FsUtil.IsLink(path2))
				{
					num += FsUtil.SizeOf(path2);
					FsUtil.DeleteDirectorySafe(path2);
				}
			}
		}
		return num;
	}

	public long SharedSize()
	{
		return FsUtil.SizeOf(Path.GetDirectoryName(_layout.SharedXivDir));
	}
}
