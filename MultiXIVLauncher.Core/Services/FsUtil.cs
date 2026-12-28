using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace MultiXIVLauncher.Core.Services;

public static class FsUtil
{
	public static bool IsLink(string path)
	{
		return new DirectoryInfo(path).LinkTarget != null;
	}

	/// <summary>
	/// True when a link leads to this folder, whether the folder still exists or not.
	/// </summary>
	public static bool IsLinkTo(string link, string folder)
	{
		string? target = new DirectoryInfo(link).LinkTarget;
		return target != null && SamePath(Path.GetFullPath(target, Path.GetDirectoryName(Path.GetFullPath(link))!), folder);
	}

	/// <summary>
	/// Compares two paths, without regard to case or to a final separator.
	/// </summary>
	public static bool SamePath(string a, string b)
	{
		return string.Equals(
			Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
			Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
			StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// True when a name can only be a folder inside its parent: no path, no drive, no "..", nothing Windows would trim.
	/// </summary>
	public static bool IsPlainFolderName(string? name)
	{
		return !string.IsNullOrEmpty(name)
			&& name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0
			&& !name.EndsWith('.')
			&& !name.EndsWith(' ');
	}

	/// <summary>
	/// Moves a folder. New files are often opened for a moment by an antivirus or the search index,
	/// and Windows then refuses the move: it is tried again for about two seconds.
	/// </summary>
	public static void MoveDirectory(string source, string dest)
	{
		for (int tries = 1; ; tries++)
		{
			try
			{
				Directory.Move(source, dest);
				return;
			}
			catch (IOException) when (tries < 20 && Directory.Exists(source))
			{
				Thread.Sleep(100);
			}
		}
	}

	public static void DeleteDirectorySafe(string path)
	{
		if (!Directory.Exists(path))
		{
			return;
		}
		if (IsLink(path))
		{
			Directory.Delete(path, recursive: false);
			return;
		}
		foreach (string item in Directory.EnumerateDirectories(path))
		{
			DeleteDirectorySafe(item);
		}
		foreach (string item2 in Directory.EnumerateFiles(path))
		{
			File.SetAttributes(item2, FileAttributes.Normal);
			File.Delete(item2);
		}
		Directory.Delete(path, recursive: false);
	}

	/// <summary>
	/// Name of the folder that holds a preset: its name, with spaces and forbidden characters replaced by "_".
	/// Final dots are dropped, as Windows does, so ".." cannot lead out of the presets folder.
	/// </summary>
	public static string PresetFolderName(string? presetName)
	{
		if (string.IsNullOrWhiteSpace(presetName))
		{
			return "Preset";
		}
		char[] invalid = Path.GetInvalidFileNameChars();
		string folder = new string(presetName.Replace(' ', '_').Trim().Select((char c) => invalid.Contains(c) ? '_' : c).ToArray()).TrimEnd('.');
		return folder.Length == 0 ? "Preset" : folder;
	}

	public static long SizeOf(string path)
	{
		if (!Directory.Exists(path) || IsLink(path))
		{
			return 0L;
		}
		long num = 0L;
		foreach (string item in Directory.EnumerateFiles(path))
		{
			num += new FileInfo(item).Length;
		}
		foreach (string item2 in Directory.EnumerateDirectories(path))
		{
			num += SizeOf(item2);
		}
		return num;
	}

	public static bool IsEmpty(string path)
	{
		return !Directory.EnumerateFileSystemEntries(path).Any();
	}

	public static void CopyDirectory(string source, string dest, bool overwrite, IReadOnlyCollection<string> sharedFolders)
	{
		Directory.CreateDirectory(dest);
		string[] files = Directory.GetFiles(source);
		foreach (string text in files)
		{
			string text2 = Path.Combine(dest, Path.GetFileName(text));
			if (!File.Exists(text2) || !IsSameFile(text, text2))
			{
				if (overwrite)
				{
					CopyFile(text, text2);
				}
				else
				{
					File.Copy(text, text2);
				}
			}
		}
		bool flag = string.Equals(Path.GetFileName(source), "XIVLauncher", StringComparison.OrdinalIgnoreCase);
		files = Directory.GetDirectories(source);
		foreach (string text3 in files)
		{
			string fileName = Path.GetFileName(text3);
			if (!IsLink(text3) && (!flag || !sharedFolders.Contains<string>(fileName, StringComparer.OrdinalIgnoreCase)))
			{
				string text4 = Path.Combine(dest, fileName);
				if (!Directory.Exists(text4) || !IsLink(text4))
				{
					CopyDirectory(text3, text4, overwrite, sharedFolders);
				}
			}
		}
	}

	/// <summary>
	/// Copies a file over another one, even a read-only one: some players protect FFXIV.cfg that way.
	/// </summary>
	public static void CopyFile(string source, string dest)
	{
		if (File.Exists(dest) && (File.GetAttributes(dest) & FileAttributes.ReadOnly) != 0)
		{
			File.SetAttributes(dest, FileAttributes.Normal);
		}
		File.Copy(source, dest, overwrite: true);
	}

	/// <summary>
	/// Does something with a file that an antivirus or the search index may hold for a moment: tried for about two seconds.
	/// </summary>
	public static T Retry<T>(Func<T> action)
	{
		for (int tries = 1; ; tries++)
		{
			try
			{
				return action();
			}
			catch (Exception ex) when (tries < 20 && (ex is IOException or UnauthorizedAccessException))
			{
				Thread.Sleep(100);
			}
		}
	}

	private static bool IsSameFile(string a, string b)
	{
		FileInfo fileInfo = new FileInfo(a);
		FileInfo fileInfo2 = new FileInfo(b);
		if (fileInfo.Length == fileInfo2.Length)
		{
			return fileInfo.LastWriteTimeUtc == fileInfo2.LastWriteTimeUtc;
		}
		return false;
	}

	public static long MergeInto(string source, string dest)
	{
		long num = 0L;
		Directory.CreateDirectory(dest);
		string[] files = Directory.GetFiles(source);
		foreach (string text in files)
		{
			string text2 = Path.Combine(dest, Path.GetFileName(text));
			if (File.Exists(text2))
			{
				num += new FileInfo(text).Length;
				File.SetAttributes(text, FileAttributes.Normal);
				File.Delete(text);
			}
			else
			{
				File.Move(text, text2);
			}
		}
		files = Directory.GetDirectories(source);
		foreach (string text3 in files)
		{
			string text4 = Path.Combine(dest, Path.GetFileName(text3));
			if (IsLink(text3))
			{
				Directory.Delete(text3);
			}
			else if (Directory.Exists(text4))
			{
				num += MergeInto(text3, text4);
			}
			else
			{
				Directory.Move(text3, text4);
			}
		}
		if (Directory.Exists(source) && IsEmpty(source))
		{
			Directory.Delete(source);
		}
		return num;
	}
}
