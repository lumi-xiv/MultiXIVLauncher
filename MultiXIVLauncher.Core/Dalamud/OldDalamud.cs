using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Dalamud;

/// <summary>
/// Removes the versions of Dalamud, and of its assets, that are older than the one used last.
/// XIVLauncher does it too, but only when it downloads a new version while no game is open at all.
/// </summary>
public static class OldDalamud
{
	private const string Leftover = ".old";

	/// <param name="Removed">Names of the folders removed.</param>
	/// <param name="Freed">Space freed, in bytes.</param>
	public sealed record Cleanup(IReadOnlyList<string> Removed, long Freed);

	/// <summary>
	/// Removes the old versions. A newer one is never touched: XIVLauncher may be downloading it.
	/// When the version in use is not certain, nothing is removed.
	/// </summary>
	public static Cleanup Remove(DataLayout layout)
	{
		List<string> removed = new();
		long freed = 0L;
		foreach (string folder in OldVersions(layout).Concat(OldAssets(layout)))
		{
			try
			{
				long size = FsUtil.SizeOf(folder);
				string trash = folder;
				if (!folder.EndsWith(Leftover, StringComparison.OrdinalIgnoreCase))
				{
					// Windows refuses to rename a folder with an open file, so a version is removed whole or not at all.
					trash = folder + Leftover;
					Directory.Move(folder, trash);
				}
				FsUtil.DeleteDirectorySafe(trash);
				removed.Add(Path.GetFileName(folder));
				freed += size;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				// Tried again at the next start.
			}
		}
		return new Cleanup(removed, freed);
	}

	/// <summary>
	/// True when a running game may use the shared files. False only when its Dalamud is known to come from somewhere else.
	/// </summary>
	/// <param name="modules">Full paths of the libraries loaded by the game.</param>
	public static bool MayBeUsedBy(DataLayout layout, IEnumerable<string> modules)
	{
		string root = Path.TrimEndingDirectorySeparator(layout.Root) + Path.DirectorySeparatorChar;
		List<string> dalamud = modules
			.Where(m => Path.GetFileName(m).Equals("Dalamud.Boot.dll", StringComparison.OrdinalIgnoreCase))
			.ToList();
		return dalamud.Count == 0 || dalamud.Any(m => m.StartsWith(root, StringComparison.OrdinalIgnoreCase));
	}

	private static List<string> OldVersions(DataLayout layout)
	{
		string? current = DalamudApi.LastUsedFolder(layout);
		if (current == null)
		{
			return new List<string>();
		}
		DateTime since = Directory.GetCreationTimeUtc(current);
		return Folders(Path.GetDirectoryName(current)!, name => Regex.IsMatch(name, @"^\d+\.\d+\.\d+\.\d+(-|$)"))
			.Where(f => !FsUtil.SamePath(f, current) && (IsLeftover(f) || Directory.GetCreationTimeUtc(f) < since))
			.ToList();
	}

	private static List<string> OldAssets(DataLayout layout)
	{
		string assets = Path.Combine(layout.SharedXivDir, "dalamudAssets");
		string versionFile = Path.Combine(assets, "asset.ver");
		if (!File.Exists(versionFile)
			|| !int.TryParse(File.ReadAllText(versionFile), out int current)
			|| !Directory.Exists(Path.Combine(assets, current.ToString())))
		{
			return new List<string>();
		}
		return Folders(assets, name => Regex.IsMatch(name, @"^\d{1,9}$"))
			.Where(f => IsLeftover(f) || int.Parse(Path.GetFileName(f)) < current)
			.ToList();
	}

	/// <summary>
	/// Real folders named after a version, and what an interrupted cleanup left of them, which come first.
	/// </summary>
	private static IEnumerable<string> Folders(string parent, Func<string, bool> isVersion)
	{
		return Directory.EnumerateDirectories(parent)
			.Where(f => !FsUtil.IsLink(f) && isVersion(IsLeftover(f) ? Path.GetFileName(f)[..^Leftover.Length] : Path.GetFileName(f)))
			.OrderByDescending(IsLeftover);
	}

	private static bool IsLeftover(string folder) => folder.EndsWith(Leftover, StringComparison.OrdinalIgnoreCase);
}
