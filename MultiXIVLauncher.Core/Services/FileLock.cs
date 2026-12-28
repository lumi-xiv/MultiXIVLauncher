using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Services;

/// <summary>
/// Lets one launcher work at a time, even when two were started. Windows frees it if the launcher crashes.
/// The empty file stays: removing it while another launcher opens it would let both in.
/// </summary>
public sealed class FileLock : IDisposable
{
	private const int SharingViolation = unchecked((int)0x80070020);

	private static readonly TimeSpan Retry = TimeSpan.FromMilliseconds(250.0);

	private readonly FileStream _file;

	private FileLock(FileStream file)
	{
		_file = file;
	}

	/// <summary>
	/// Waits while another launcher holds the file.
	/// </summary>
	/// <exception cref="IOException">The file cannot be created, for a reason that waiting does not solve.</exception>
	public static async Task<FileLock> AcquireAsync(string path, CancellationToken ct)
	{
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			FileLock? free = TryAcquire(path);
			if (free != null)
			{
				return free;
			}
			await Task.Delay(Retry, ct);
		}
	}

	/// <returns>Null when someone else holds the file.</returns>
	/// <exception cref="IOException">The file cannot be created, for another reason.</exception>
	public static FileLock? TryAcquire(string path)
	{
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		try
		{
			return new FileLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
		}
		catch (IOException ex) when (ex.HResult == SharingViolation)
		{
			return null;
		}
	}

	public void Dispose()
	{
		_file.Dispose();
	}
}
