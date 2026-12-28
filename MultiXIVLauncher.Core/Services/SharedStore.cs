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

	/// <summary>
	/// Links the shared folders to a character. A folder that fails does not stop the others: see the state of each one.
	/// </summary>
	public IReadOnlyList<LinkResult> EnsureLinks(IEnumerable<string> sharedFolders, int id)
	{
		try
		{
			RemoveStrayLinks(sharedFolders, id);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			// Only a cleanup: tried again at the next launch.
		}
		Directory.CreateDirectory(_layout.CharacterXivDir(id));
		Directory.CreateDirectory(_layout.CharacterDocuments(id));
		List<LinkResult> list = new List<LinkResult>();
		foreach (string sharedFolder in sharedFolders)
		{
			string target = Path.Combine(_layout.SharedXivDir, sharedFolder);
			string link = Path.Combine(_layout.CharacterXivDir(id), sharedFolder);
			try
			{
				list.Add(new LinkResult(sharedFolder, EnsureLink(link, target)));
			}
			catch (Exception ex)
			{
				bool elsewhere = FsUtil.IsLink(link) && !FsUtil.IsLinkTo(link, target);
				list.Add(new LinkResult(sharedFolder, elsewhere ? LinkState.LeadsElsewhere : LinkState.Failed, ex.Message));
			}
		}
		return list;
	}

	private LinkState EnsureLink(string link, string target)
	{
		Directory.CreateDirectory(target);
		LinkState state = LinkState.Linked;
		// True as well for a link whose target is gone.
		if (Directory.Exists(link))
		{
			if (FsUtil.IsLink(link))
			{
				if (FsUtil.IsLinkTo(link, target))
				{
					return LinkState.AlreadyLinked;
				}
				state = LinkState.Repaired;
			}
			else if (!FsUtil.IsEmpty(link))
			{
				return LinkState.NeedsMigration;
			}
			// Removes the link or the empty folder, never the files behind a link.
			Directory.Delete(link);
		}
		_linker.Create(link, target);
		return state;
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
		LinkResult? failed = EnsureLinks(sharedFolders, id).FirstOrDefault(link => link.Error != null);
		if (failed != null)
		{
			throw new IOException($"'{failed.Folder}' could not be linked: {failed.Error}");
		}
		return num;
	}

	/// <summary>
	/// Moves the shared folders kept in a preset to the shared store. Files already there are kept as they are.
	/// </summary>
	/// <returns>Number of bytes freed.</returns>
	public long MergePreset(IEnumerable<string> sharedFolders, string presetDir)
	{
		long freed = 0L;
		foreach ((string name, string path) in OwnSharedFolders(sharedFolders, presetDir))
		{
			freed += FsUtil.MergeInto(path, Path.Combine(_layout.SharedXivDir, name));
		}
		return freed;
	}

	/// <summary>
	/// True when a preset still holds its own copy of a shared folder.
	/// </summary>
	public bool PresetNeedsMigration(IEnumerable<string> sharedFolders, string presetDir)
	{
		return OwnSharedFolders(sharedFolders, presetDir).Any(f => !FsUtil.IsEmpty(f.Path));
	}

	/// <summary>
	/// Gives a preset another folder.
	/// </summary>
	/// <param name="usedByAnother">True when another preset has the same folder, as older versions allowed: it keeps its files.</param>
	/// <exception cref="IOException">The other folder already holds files.</exception>
	public void MovePreset(IReadOnlyCollection<string> sharedFolders, string? from, string to, bool usedByAnother = false)
	{
		bool sameFolder = string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
		if (sameFolder || !Directory.Exists(from))
		{
			Directory.CreateDirectory(to);
			return;
		}
		if (Directory.Exists(to))
		{
			if (!FsUtil.IsEmpty(to))
			{
				throw new IOException($"The folder '{to}' already holds files.");
			}
			Directory.Delete(to);
		}
		Directory.CreateDirectory(Path.GetDirectoryName(to)!);
		if (usedByAnother)
		{
			// The copy leaves the shared folders out, so their files are moved first.
			MergePreset(sharedFolders, from);
			FsUtil.CopyDirectory(from, to, overwrite: true, sharedFolders);
			return;
		}
		FsUtil.MoveDirectory(from, to);
	}

	private static List<(string Name, string Path)> OwnSharedFolders(IEnumerable<string> sharedFolders, string presetDir)
	{
		string[] xivDirs =
		{
			Path.Combine(presetDir, "AppData", "Roaming", DataLayout.XivFolderName),
			Path.Combine(presetDir, "AppData", DataLayout.XivFolderName)
		};
		return (from dir in xivDirs
			from name in sharedFolders
			let path = Path.Combine(dir, name)
			where Directory.Exists(path) && !FsUtil.IsLink(path)
			select (name, path)).ToList();
	}

	public long SharedSize()
	{
		return FsUtil.SizeOf(Path.GetDirectoryName(_layout.SharedXivDir));
	}
}
