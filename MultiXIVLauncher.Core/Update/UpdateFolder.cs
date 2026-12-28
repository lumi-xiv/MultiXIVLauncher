using System;
using System.IO;
using System.Threading.Tasks;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Update;

/// <summary>
/// The ".update" folder, next to the launcher: everything an update needs, and what it takes to undo it.
/// </summary>
public sealed class UpdateFolder(string appDir)
{
	/// <summary>
	/// The launcher looks for this folder and this file by itself when it starts: see RepairInterruptedUpdate.
	/// </summary>
	public const string Name = ".update";

	public const string MarkerName = "in-progress.json";

	public string AppDir { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(appDir));

	public string Dir => Path.Combine(AppDir, Name);

	public string Zip => Path.Combine(Dir, "update.zip");

	/// <summary>
	/// The copy of the updater that works, so that the installed one can be replaced too.
	/// </summary>
	public string Updater => Path.Combine(Dir, LegacyCleanup.UpdaterExeName);

	/// <summary>
	/// The new files, before they replace the others.
	/// </summary>
	public string New => Path.Combine(Dir, "new");

	/// <summary>
	/// A copy of every file that is replaced.
	/// </summary>
	public string Old => Path.Combine(Dir, "old");

	/// <summary>
	/// Exists from just before the first file is replaced until the installation is whole again.
	/// </summary>
	public string Marker => Path.Combine(Dir, MarkerName);

	/// <summary>
	/// Held by the launcher while it downloads, then by the updater.
	/// </summary>
	public string LockFile => Path.Combine(Dir, "lock");

	public bool NeedsRepair => File.Exists(Marker);

	/// <summary>
	/// Finds the installation from the folder of the running updater, installed or copied.
	/// </summary>
	public static UpdateFolder FromProgram(string programDir)
	{
		string dir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(programDir));
		bool copied = string.Equals(Path.GetFileName(dir), Name, StringComparison.OrdinalIgnoreCase);
		return new UpdateFolder(copied ? Path.GetDirectoryName(dir)! : dir);
	}

	/// <summary>
	/// On the disk before it returns: this copy does the repair after a power cut.
	/// </summary>
	public void CopyUpdater(bool overwrite)
	{
		if (!overwrite && File.Exists(Updater))
		{
			return;
		}
		using FileStream installed = File.OpenRead(Path.Combine(AppDir, LegacyCleanup.UpdaterExeName));
		UpdateApplier.AllowWriting(Updater);
		UpdateApplier.WriteThrough(installed, Updater);
	}

	/// <summary>
	/// Deletes what an update left, unless one is in progress or must be repaired.
	/// </summary>
	/// <param name="patience">Longest wait for the updater to close.</param>
	/// <returns>True when nothing is left.</returns>
	public async Task<bool> CleanUpAsync(TimeSpan patience)
	{
		if (!Directory.Exists(Dir))
		{
			return true;
		}
		try
		{
			FileLock? held;
			long end = Environment.TickCount64 + (long)patience.TotalMilliseconds;
			while ((held = FileLock.TryAcquire(LockFile)) == null)
			{
				if (Environment.TickCount64 >= end)
				{
					return false;
				}
				await Task.Delay(100);
			}
			using (held)
			{
				if (NeedsRepair)
				{
					return false;
				}
				foreach (string dir in Directory.GetDirectories(Dir))
				{
					FsUtil.DeleteDirectorySafe(dir);
				}
				foreach (string file in Directory.GetFiles(Dir))
				{
					if (!FsUtil.SamePath(file, LockFile))
					{
						// The updater frees the lock a moment before it is gone.
						FsUtil.Retry(() => { File.Delete(file); return true; });
					}
				}
			}
			File.Delete(LockFile);
			Directory.Delete(Dir);
			return true;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			return false;
		}
	}
}
