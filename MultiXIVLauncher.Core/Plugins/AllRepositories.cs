using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MultiXIVLauncher.Core.Dalamud;

namespace MultiXIVLauncher.Core.Plugins;

/// <param name="Error">Why there is no list, or null when the repository answered.</param>
public sealed record RepositoryAnswer(string Url, IReadOnlyList<RemotePlugin> Plugins, string? Error);

/// <summary>
/// The plugins of several repositories in one list.
/// </summary>
public static class AllRepositories
{
	/// <summary>
	/// Asks every repository at the same time. One that fails, or takes longer than the limit, does not stop the others.
	/// </summary>
	public static async Task<IReadOnlyList<RepositoryAnswer>> FetchAsync(PluginCatalog catalog, IEnumerable<string> urls, TimeSpan limit, CancellationToken ct = default)
	{
		return await Task.WhenAll(urls.Select(async url =>
		{
			using CancellationTokenSource timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
			timer.CancelAfter(limit);
			try
			{
				return new RepositoryAnswer(url, await catalog.FetchAsync(url, timer.Token), null);
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				return new RepositoryAnswer(url, [], $"No answer after {limit.TotalSeconds:0} s.");
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				return new RepositoryAnswer(url, [], ex.Message);
			}
		}));
	}

	/// <summary>
	/// Keeps one repository for each plugin. For an installed one it is its own, as in game, and nothing is offered while that
	/// one does not answer: another could replace the plugin. Otherwise it is the first whose version Dalamud can load.
	/// </summary>
	public static IReadOnlyList<RemotePlugin> Merge(IReadOnlyList<RepositoryAnswer> answers, IEnumerable<InstalledPlugin> installed, int? dalamudLevel)
	{
		Dictionary<string, string?> own = installed.ToDictionary(p => p.InternalName, p => p.Repository == "OFFICIAL" ? PluginCatalog.OfficialRepoUrl : p.Repository, StringComparer.Ordinal);
		HashSet<string> silent = answers.Where(a => a.Error != null).Select(a => a.Url).ToHashSet(StringComparer.Ordinal);
		return answers.SelectMany(a => a.Plugins)
			.GroupBy(p => p.InternalName, StringComparer.Ordinal)
			.SelectMany(offers =>
			{
				string? home = own.GetValueOrDefault(offers.Key);
				if (home != null && silent.Contains(home))
				{
					return [];
				}
				RemotePlugin chosen = offers.FirstOrDefault(p => p.RepoUrl == home)
					?? offers.FirstOrDefault(p => DalamudApi.CanLoad(p.DalamudApiLevel, dalamudLevel))
					?? offers.First();
				return offers.Where(p => p.RepoUrl == chosen.RepoUrl);
			})
			.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
			.ToList();
	}

	/// <summary>
	/// The part of an address that tells who the repository belongs to.
	/// </summary>
	public static string ShortName(string url)
	{
		if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri))
		{
			return url;
		}
		string[] parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0)
		{
			return uri.Host;
		}
		return uri.Host == "raw.githubusercontent.com" ? "github.com/" + parts[0] : uri.Host + "/" + Path.GetFileNameWithoutExtension(parts[^1]);
	}
}
