using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Core.Update;

public static class UpdateApplier
{
	private const string StagingPrefix = ".update-staging-";

	private const string BackupPrefix = ".update-backup-";

	private static readonly string[] ProtectedTopLevel = new string[7] { "config.json", "config.json.bak", "Characters", "Presets", "Groups", "Shared", "cache" };

	public static bool IsProtected(string relativePath)
	{
		string text = relativePath.Replace('\\', '/').Split('/', 2)[0];
		if (!ProtectedTopLevel.Contains<string>(text, StringComparer.OrdinalIgnoreCase) && !text.EndsWith(".log", StringComparison.OrdinalIgnoreCase) && !text.StartsWith(".update-staging-", StringComparison.OrdinalIgnoreCase))
		{
			return text.StartsWith(".update-backup-", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	public static async Task<bool> VerifySha256Async(string file, string expectedHex)
	{
		bool result;
		await using (FileStream fs = File.OpenRead(file))
		{
			result = string.Equals(Convert.ToHexString(await SHA256.HashDataAsync(fs)), expectedHex.Trim(), StringComparison.OrdinalIgnoreCase);
		}
		return result;
	}

	public static void CleanupLeftovers(string appDir)
	{
		if (!Directory.Exists(appDir))
		{
			return;
		}
		foreach (string item in Directory.EnumerateDirectories(appDir))
		{
			string fileName = Path.GetFileName(item);
			if (fileName.StartsWith(".update-staging-", StringComparison.Ordinal) || fileName.StartsWith(".update-backup-", StringComparison.Ordinal))
			{
				try
				{
					Directory.Delete(item, recursive: true);
				}
				catch
				{
				}
			}
		}
	}

	public static int Apply(string zipPath, string appDir, IProgress<double>? progress = null, Action<string>? log = null)
	{
		appDir = Path.GetFullPath(appDir);
		string text = Guid.NewGuid().ToString("N").Substring(0, 8);
		string text2 = Path.Combine(appDir, ".update-staging-" + text);
		string text3 = Path.Combine(appDir, ".update-backup-" + text);
		List<(string, string)> list = new List<(string, string)>();
		try
		{
			foreach (string item in Stage(zipPath, appDir, text2, progress, log))
			{
				string src = Path.Combine(text2, item);
				string dest = Path.Combine(appDir, item);
				Directory.CreateDirectory(Path.GetDirectoryName(dest));
				string saved = null;
				if (File.Exists(dest))
				{
					saved = Path.Combine(text3, item);
					Directory.CreateDirectory(Path.GetDirectoryName(saved));
					Retry(delegate
					{
						File.Move(dest, saved);
					});
				}
				list.Add((dest, saved));
				Retry(delegate
				{
					File.Move(src, dest);
				});
				log?.Invoke("✓ " + item);
			}
		}
		catch
		{
			log?.Invoke("Échec : retour à la version précédente…");
			foreach (var (text4, text5) in Enumerable.Reverse(list))
			{
				try
				{
					if (File.Exists(text4))
					{
						File.Delete(text4);
					}
					if (text5 != null && File.Exists(text5))
					{
						File.Move(text5, text4);
					}
				}
				catch (Exception ex)
				{
					log?.Invoke("Restauration impossible pour " + text4 + " : " + ex.Message);
				}
			}
			TryDelete(text2);
			TryDelete(text3);
			throw;
		}
		TryDelete(text2);
		progress?.Report(1.0);
		TryDelete(text3);
		return list.Count;
	}

	private static List<string> Stage(string zipPath, string appDir, string staging, IProgress<double>? progress, Action<string>? log)
	{
		Directory.CreateDirectory(staging);
		string value = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
		List<string> list = new List<string>();
		using ZipArchive zipArchive = ZipFile.OpenRead(zipPath);
		long num = zipArchive.Entries.Where((ZipArchiveEntry e) => !string.IsNullOrEmpty(e.Name)).Sum((ZipArchiveEntry e) => e.Length);
		long num2 = 0L;
		foreach (ZipArchiveEntry entry in zipArchive.Entries)
		{
			if (string.IsNullOrEmpty(entry.Name))
			{
				continue;
			}
			string text = entry.FullName.Replace('\\', '/');
			string fullPath = Path.GetFullPath(Path.Combine(staging, text));
			if (!fullPath.StartsWith(value, StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException("Archive invalide : chemin hors du dossier de destination (" + entry.FullName + ").");
			}
			if (IsProtected(text))
			{
				log?.Invoke("↷ ignoré (données utilisateur) : " + text);
				num2 += entry.Length;
				continue;
			}
			Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
			using (Stream stream = entry.Open())
			{
				using FileStream fileStream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
				byte[] array = new byte[131072];
				int num3;
				while ((num3 = stream.Read(array, 0, array.Length)) > 0)
				{
					fileStream.Write(array, 0, num3);
					num2 += num3;
					if (num > 0)
					{
						progress?.Report(Math.Min(0.9, 0.9 * (double)num2 / (double)num));
					}
				}
			}
			list.Add(text);
		}
		progress?.Report(0.9);
		return list;
	}

	private static void Retry(Action action)
	{
		int num = 1;
		while (true)
		{
			try
			{
				action();
				break;
			}
			catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? true : false) && num < 5)
			{
				Thread.Sleep(200 * num);
			}
			num++;
		}
	}

	private static void TryDelete(string dir)
	{
		try
		{
			if (Directory.Exists(dir))
			{
				Directory.Delete(dir, recursive: true);
			}
		}
		catch
		{
		}
	}
}
