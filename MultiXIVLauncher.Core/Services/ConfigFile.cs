using System;
using System.IO;
using System.Text;

namespace MultiXIVLauncher.Core.Services;

public enum ConfigOrigin
{
	/// <summary>No file: first start.</summary>
	Missing,
	File,
	/// <summary>The file was damaged: its backup is used, and was put in its place.</summary>
	Backup,
	/// <summary>The file and its backup are both damaged.</summary>
	Lost
}

/// <param name="Value">Null when nothing could be read.</param>
/// <param name="BrokenCopy">Where the damaged file was kept.</param>
/// <param name="BackupDate">When the backup in use was written.</param>
public sealed record ConfigLoad<T>(T? Value, ConfigOrigin Origin, string? BrokenCopy = null, DateTime? BackupDate = null) where T : class;

/// <summary>
/// A settings file that survives a crash or a power cut: it is replaced in one step, the previous one is kept
/// as ".bak", and a damaged one is never overwritten.
/// </summary>
public sealed class ConfigFile<T> where T : class
{
	private readonly string _path;

	private readonly Func<string, T?> _read;

	private string BackupPath => _path + ".bak";

	/// <param name="read">Reads the text of the file. A null or an exception means that it is damaged.</param>
	public ConfigFile(string path, Func<string, T?> read)
	{
		_path = path;
		_read = read;
	}

	/// <summary>
	/// Reads the file, or its backup when it is damaged.
	/// </summary>
	/// <exception cref="IOException">The file is there but cannot be opened, which does not mean that it is damaged.</exception>
	public ConfigLoad<T> Load()
	{
		if (!File.Exists(_path))
		{
			return new ConfigLoad<T>(null, ConfigOrigin.Missing);
		}
		string text = FsUtil.Retry(() => File.ReadAllText(_path));
		if (TryRead(text) is T value)
		{
			return new ConfigLoad<T>(value, ConfigOrigin.File);
		}

		string broken = $"{_path}.broken-{DateTime.Now:yyyyMMdd-HHmmss}";
		File.Copy(_path, broken, overwrite: true);
		if (!File.Exists(BackupPath))
		{
			return new ConfigLoad<T>(null, ConfigOrigin.Lost, broken);
		}
		string backup = FsUtil.Retry(() => File.ReadAllText(BackupPath));
		if (TryRead(backup) is not T saved)
		{
			return new ConfigLoad<T>(null, ConfigOrigin.Lost, broken);
		}
		Replace(backup);
		return new ConfigLoad<T>(saved, ConfigOrigin.Backup, broken, File.GetLastWriteTime(BackupPath));
	}

	/// <summary>
	/// Writes the file. When it fails, the file is still the previous one, whole.
	/// </summary>
	public void Save(string text)
	{
		if (File.Exists(_path) && TryRead(FsUtil.Retry(() => File.ReadAllText(_path))) != null)
		{
			File.Copy(_path, BackupPath, overwrite: true);
		}
		Replace(text);
	}

	private void Replace(string text)
	{
		string temp = _path + ".tmp";
		try
		{
			using (FileStream stream = new(temp, FileMode.Create, FileAccess.Write))
			{
				stream.Write(Encoding.UTF8.GetBytes(text));
				// On the disk before it takes the place of the other one, or a power cut could leave an empty file.
				stream.Flush(flushToDisk: true);
			}
			FsUtil.Retry(() =>
			{
				File.Move(temp, _path, overwrite: true);
				return true;
			});
		}
		catch
		{
			File.Delete(temp);
			throw;
		}
	}

	private T? TryRead(string text)
	{
		try
		{
			return _read(text);
		}
		catch (Exception)
		{
			return null;
		}
	}
}
