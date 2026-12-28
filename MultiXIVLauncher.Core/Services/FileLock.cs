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
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		while (true)
		{
			ct.ThrowIfCancellationRequested();
			try
			{
				return new FileLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
			}
			catch (IOException ex) when (ex.HResult == SharingViolation)
			{
				await Task.Delay(Retry, ct);
			}
		}
	}

	public void Dispose()
	{
		_file.Dispose();
	}
}
