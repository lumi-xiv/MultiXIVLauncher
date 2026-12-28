using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Update;

/// <summary>
/// Replaces the files of the launcher, and puts the previous ones back after a failure or a power cut.
/// The caller holds the lock of the update folder.
/// </summary>
public static class UpdateApplier
{
	private const string LauncherLibrary = "MultiXIVLauncher.dll";

	private static readonly string[] ProtectedTopLevel = ["config.json", "config.json.bak", "Characters", "Presets", "Groups", "Shared", "cache", UpdateFolder.Name];

	/// <summary>
	/// Folders of the updater of 3.0.2.
	/// </summary>
	private static readonly string[] LeftoverPrefixes = [".update-staging-", ".update-backup-"];

	private static readonly string[] Required = ["MultiXIVLauncher.exe", LauncherLibrary, LegacyCleanup.UpdaterExeName];

	/// <summary>
	/// Names the files an installation in progress replaces and adds, relative to the folder of the launcher.
	/// </summary>
	private sealed record InProgress(
		[property: JsonPropertyName("version")] string Version,
		[property: JsonPropertyName("replaced")] IReadOnlyList<string> Replaced,
		[property: JsonPropertyName("added")] IReadOnlyList<string> Added);

	/// <summary>
	/// True for what belongs to the player: an update never touches it.
	/// </summary>
	public static bool IsProtected(string relativePath)
	{
		string top = relativePath.Replace('\\', '/').Split('/', 2)[0];
		return ProtectedTopLevel.Contains(top, StringComparer.OrdinalIgnoreCase)
			|| top.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
			|| LeftoverPrefixes.Any((string prefix) => top.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// Deletes what an older updater left.
	/// </summary>
	public static void CleanupLeftovers(string appDir)
	{
		if (!Directory.Exists(appDir))
		{
			return;
		}
		foreach (string dir in Directory.EnumerateDirectories(appDir))
		{
			if (LeftoverPrefixes.Any((string prefix) => Path.GetFileName(dir).StartsWith(prefix, StringComparison.Ordinal)))
			{
				try
				{
					Directory.Delete(dir, recursive: true);
				}
				catch
				{
				}
			}
		}
	}

	/// <summary>
	/// Installs the downloaded package. At every moment, each file of the launcher is either the old or the new one.
	/// </summary>
	/// <param name="patience">Longest wait for a file in use.</param>
	/// <param name="log">Receives the name of each file just before it is replaced.</param>
	/// <returns>The number of files installed.</returns>
	/// <exception cref="UpdateException">Its problem says in which state the launcher is.</exception>
	public static int Install(UpdateFolder folder, string sha256, Version version, TimeSpan patience, IProgress<double>? progress = null, Action<string>? log = null)
	{
		// The saved files of an interrupted update are the only good ones.
		Repair(folder, patience, log);

		// Kept open until the end, so that what was checked is what gets installed.
		FileStream? package = null;
		try
		{
			List<string> files;
			InProgress update;
			try
			{
				package = new FileStream(folder.Zip, FileMode.Open, FileAccess.Read, FileShare.Read);
				CheckHash(package, sha256);
				files = Unpack(package, folder, progress);
				CheckContent(folder, files, version);
				update = new InProgress(
					version.ToString(),
					files.Where((string f) => File.Exists(Path.Combine(folder.AppDir, f))).ToList(),
					files.Where((string f) => !File.Exists(Path.Combine(folder.AppDir, f))).ToList());
				WaitUntilFree(folder, update.Replaced, patience);
				Save(folder, update);
			}
			catch (Exception ex) when (ex is not UpdateException)
			{
				UpdateProblem problem = ex is InvalidDataException or BadImageFormatException ? UpdateProblem.BadPackage : UpdateProblem.NotInstalled;
				throw new UpdateException(problem, ex.Message, null, ex);
			}

			HashSet<string> done = [];
			try
			{
				foreach (string file in files)
				{
					log?.Invoke(file);
					string dest = Path.Combine(folder.AppDir, file);
					Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
					FsUtil.Retry(() => { File.Move(Path.Combine(folder.New, file), dest, overwrite: true); return true; });
					done.Add(file);
					progress?.Report(0.5 + 0.5 * done.Count / files.Count);
				}
				RemoveMarker(folder);
			}
			catch (Exception ex)
			{
				InProgress changed = new(update.Version, update.Replaced.Where(done.Contains).ToList(), update.Added.Where(done.Contains).ToList());
				PutBack(folder, changed, patience, log);
				throw new UpdateException(UpdateProblem.RolledBack, ex.Message, null, ex);
			}
			return files.Count;
		}
		finally
		{
			package?.Dispose();
		}
	}

	/// <summary>
	/// Puts the previous version back after an update that was interrupted. Does nothing when there is none.
	/// The saved files are kept until the end, so it can itself be interrupted.
	/// </summary>
	public static void Repair(UpdateFolder folder, TimeSpan patience, Action<string>? log = null)
	{
		if (!folder.NeedsRepair)
		{
			return;
		}
		InProgress? update = null;
		Exception? cause = null;
		try
		{
			update = JsonSerializer.Deserialize<InProgress>(File.ReadAllText(folder.Marker));
		}
		catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
		{
			cause = ex;
		}
		if (update?.Replaced == null || update.Added == null || !update.Replaced.Concat(update.Added).All((string f) => IsOurs(folder, f)))
		{
			throw new UpdateException(UpdateProblem.RestoreFailed, "The list of the replaced files cannot be used.", folder.Old, cause);
		}
		PutBack(folder, update, patience, log);
	}

	private static void CheckHash(FileStream package, string sha256)
	{
		if (!string.Equals(Convert.ToHexString(SHA256.HashData(package)), sha256, StringComparison.OrdinalIgnoreCase))
		{
			throw new InvalidDataException("The SHA-256 of the package is not the expected one.");
		}
		package.Position = 0;
	}

	/// <returns>The files of the package, without those of the player.</returns>
	private static List<string> Unpack(FileStream package, UpdateFolder folder, IProgress<double>? progress)
	{
		FsUtil.DeleteDirectorySafe(folder.New);
		FsUtil.DeleteDirectorySafe(folder.Old);
		Directory.CreateDirectory(folder.New);
		Directory.CreateDirectory(folder.Old);

		List<string> files = [];
		using ZipArchive zip = new(package, ZipArchiveMode.Read, leaveOpen: true);
		List<ZipArchiveEntry> entries = zip.Entries.Where((ZipArchiveEntry e) => e.Name.Length > 0).ToList();
		for (int i = 0; i < entries.Count; i++)
		{
			string file = Path.GetRelativePath(folder.AppDir, Path.GetFullPath(entries[i].FullName, folder.AppDir));
			if (!IsInside(file))
			{
				throw new InvalidDataException("Path outside the folder of the launcher: " + entries[i].FullName);
			}
			if (!IsProtected(file))
			{
				using Stream content = entries[i].Open();
				WriteThrough(content, Path.Combine(folder.New, file));
				files.Add(file);
			}
			progress?.Report(0.5 * (i + 1) / entries.Count);
		}
		return files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	private static void CheckContent(UpdateFolder folder, List<string> files, Version version)
	{
		string? missing = Required.FirstOrDefault((string f) => !files.Contains(f, StringComparer.OrdinalIgnoreCase));
		if (missing != null)
		{
			throw new InvalidDataException(missing + " is missing from the package.");
		}
		Version found = AssemblyName.GetAssemblyName(Path.Combine(folder.New, LauncherLibrary)).Version ?? new Version(0, 0);
		if (LauncherRelease.ThreeParts(found) != LauncherRelease.ThreeParts(version))
		{
			throw new InvalidDataException($"The package contains version {found} instead of {version}.");
		}
	}

	/// <summary>
	/// Windows refuses to open for writing a file that another program uses or runs.
	/// </summary>
	private static void WaitUntilFree(UpdateFolder folder, IEnumerable<string> files, TimeSpan patience)
	{
		Stopwatch waited = Stopwatch.StartNew();
		foreach (string file in files)
		{
			string path = Path.Combine(folder.AppDir, file);
			AllowWriting(path);
			while (true)
			{
				try
				{
					new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None).Dispose();
					break;
				}
				catch (IOException) when (waited.Elapsed < patience)
				{
					Thread.Sleep(100);
				}
				catch (IOException ex)
				{
					throw new UpdateException(UpdateProblem.FileInUse, ex.Message, file, ex);
				}
			}
		}
	}

	/// <summary>
	/// Copies the files that will be replaced. The marker comes last: from then on, the copies are complete.
	/// </summary>
	private static void Save(UpdateFolder folder, InProgress update)
	{
		foreach (string file in update.Replaced)
		{
			using FileStream source = File.OpenRead(Path.Combine(folder.AppDir, file));
			WriteThrough(source, Path.Combine(folder.Old, file));
		}
		string draft = folder.Marker + ".tmp";
		using (MemoryStream json = new(JsonSerializer.SerializeToUtf8Bytes(update)))
		{
			WriteThrough(json, draft);
		}
		File.Move(draft, folder.Marker, overwrite: true);
	}

	private static void PutBack(UpdateFolder folder, InProgress update, TimeSpan patience, Action<string>? log)
	{
		Stopwatch waited = Stopwatch.StartNew();
		Exception? failure = null;
		void Try(string file, Action<string> action)
		{
			log?.Invoke(file);
			while (true)
			{
				try
				{
					action(Path.Combine(folder.AppDir, file));
					return;
				}
				catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
				{
					if (waited.Elapsed >= patience || ex is FileNotFoundException or DirectoryNotFoundException)
					{
						// The others are put back all the same.
						failure ??= ex;
						return;
					}
					Thread.Sleep(100);
				}
			}
		}

		foreach (string file in update.Replaced)
		{
			Try(file, delegate(string dest)
			{
				byte[] saved = File.ReadAllBytes(Path.Combine(folder.Old, file));
				if (File.Exists(dest) && File.ReadAllBytes(dest).AsSpan().SequenceEqual(saved))
				{
					return;
				}
				string draft = Path.Combine(folder.Dir, "back.tmp");
				using (MemoryStream source = new(saved))
				{
					WriteThrough(source, draft);
				}
				AllowWriting(dest);
				File.Move(draft, dest, overwrite: true);
			});
		}
		foreach (string file in update.Added)
		{
			Try(file, delegate(string dest)
			{
				if (File.Exists(dest))
				{
					AllowWriting(dest);
					File.Delete(dest);
				}
				string? dir = Path.GetDirectoryName(dest);
				if (Directory.Exists(dir) && !FsUtil.SamePath(dir, folder.AppDir) && FsUtil.IsEmpty(dir))
				{
					Directory.Delete(dir);
				}
			});
		}
		if (failure == null)
		{
			try
			{
				RemoveMarker(folder);
				return;
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				failure = ex;
			}
		}
		throw new UpdateException(UpdateProblem.RestoreFailed, failure.Message, folder.Old, failure);
	}

	private static void RemoveMarker(UpdateFolder folder)
	{
		FsUtil.Retry(() => { File.Delete(folder.Marker); return true; });
	}

	private static bool IsOurs(UpdateFolder folder, string? file)
	{
		if (string.IsNullOrWhiteSpace(file))
		{
			return false;
		}
		string relative = Path.GetRelativePath(folder.AppDir, Path.GetFullPath(file, folder.AppDir));
		return IsInside(relative) && !IsProtected(relative);
	}

	/// <param name="relative">Given by Path.GetRelativePath.</param>
	private static bool IsInside(string relative)
	{
		return relative != "." && relative != ".." && !relative.StartsWith(@"..\", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
	}

	internal static void AllowWriting(string path)
	{
		if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
		{
			File.SetAttributes(path, FileAttributes.Normal);
		}
	}

	/// <summary>
	/// Writes a file and waits until it is really on the disk: a power cut could otherwise leave it empty.
	/// </summary>
	internal static void WriteThrough(Stream source, string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		using FileStream file = new(path, FileMode.Create, FileAccess.Write, FileShare.None);
		source.CopyTo(file);
		file.Flush(flushToDisk: true);
	}
}
