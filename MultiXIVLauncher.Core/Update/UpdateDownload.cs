using System;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Update;

public static class UpdateDownload
{
	/// <summary>
	/// Downloads the zip of a version and checks its content. Nothing stays on the disk when it fails.
	/// </summary>
	/// <param name="silence">Longest wait without receiving anything: 30 seconds by default.</param>
	/// <exception cref="UpdateException">The content is not the one GitHub announced.</exception>
	/// <exception cref="TimeoutException">The server stopped answering.</exception>
	public static async Task SaveAsync(HttpClient http, LauncherRelease release, string path, CancellationToken ct, TimeSpan? silence = null, long maxSize = 50 * 1024 * 1024)
	{
		TimeSpan limit = silence ?? TimeSpan.FromSeconds(30.0);
		using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
		stop.CancelAfter(limit);
		bool saved = false;
		try
		{
			using HttpResponseMessage response = await http.GetAsync(release.Zip, HttpCompletionOption.ResponseHeadersRead, stop.Token);
			response.EnsureSuccessStatusCode();
			using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			await using (Stream source = await response.Content.ReadAsStreamAsync(stop.Token))
			await using (FileStream file = new(path, FileMode.Create, FileAccess.Write, FileShare.None))
			{
				byte[] buffer = new byte[81920];
				long size = response.Content.Headers.ContentLength ?? 0;
				int read;
				while (size <= maxSize && (read = await source.ReadAsync(buffer, stop.Token)) > 0)
				{
					stop.CancelAfter(limit);
					hash.AppendData(buffer, 0, read);
					await file.WriteAsync(buffer.AsMemory(0, read), stop.Token);
					size = Math.Max(size, file.Position);
				}
				if (size > maxSize)
				{
					throw new InvalidDataException($"The download is bigger than {maxSize} bytes.");
				}
			}
			if (!string.Equals(Convert.ToHexString(hash.GetHashAndReset()), release.Sha256, StringComparison.OrdinalIgnoreCase))
			{
				throw new UpdateException(UpdateProblem.BadPackage, "The SHA-256 of the download is not the one GitHub announced.");
			}
			saved = true;
		}
		catch (OperationCanceledException ex) when (!ct.IsCancellationRequested)
		{
			throw new TimeoutException($"No answer for {limit.TotalSeconds:0} seconds.", ex);
		}
		finally
		{
			if (!saved)
			{
				File.Delete(path);
			}
		}
	}
}
