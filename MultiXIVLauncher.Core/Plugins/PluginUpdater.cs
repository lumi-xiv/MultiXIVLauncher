using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Plugins;

/// <summary>
/// Updates the shared plugins before the first game. Dalamud removes the old versions when it starts, even if another game
/// is loading them, so the versions must not change once a game is open.
/// </summary>
public sealed class PluginUpdater
{
	/// <summary>Written to the log when nothing is updated because of a game.</summary>
	public const string GameOpenMessage = "Plugins not updated: a game that may use them is open.";

	private readonly DataLayout _layout;

	private readonly PluginStore _store;

	private readonly PluginCatalog _catalog;

	public PluginUpdater(DataLayout layout, PluginStore store, PluginCatalog catalog)
	{
		_layout = layout;
		_store = store;
		_catalog = catalog;
	}

	/// <summary>How long to wait for the repositories, asked together.</summary>
	public TimeSpan RepositoryLimit { get; init; } = TimeSpan.FromSeconds(5.0);

	/// <summary>How long one download can take.</summary>
	public TimeSpan DownloadLimit { get; init; } = TimeSpan.FromSeconds(60.0);

	/// <summary>How long all downloads can take. The other updates wait for the next launch.</summary>
	public TimeSpan TotalLimit { get; init; } = TimeSpan.FromMinutes(3.0);

	/// <summary>Tells whether a game may be using the shared plugins.</summary>
	public Func<bool> GameOpen { get; init; } = () => false;

	/// <summary>Called before each download, with its position and the number of updates.</summary>
	public Action<PluginUpdate, int, int> Updating { get; init; } = (_, _, _) => { };

	public Action<string> Log { get; init; } = _ => { };

	public Action<string> Warn { get; init; } = _ => { };

	/// <summary>
	/// Installs the updates. One that fails keeps its version and does not stop the others.
	/// </summary>
	/// <param name="dalamud">Gives the Dalamud of the next launch, or null when it is not known: nothing is then updated.</param>
	/// <param name="testing">Testing choices of the Plugins page.</param>
	/// <param name="never">Ids of the plugins never to update.</param>
	/// <exception cref="OperationCanceledException">The user cancelled. The plugins already updated stay so.</exception>
	public async Task RunAsync(Func<CancellationToken, Task<Version?>> dalamud, IReadOnlyDictionary<string, bool> testing, IReadOnlySet<Guid> never, CancellationToken ct)
	{
		string shared = Path.GetDirectoryName(_layout.SharedXivDir)!;
		using FileLock only = await FileLock.AcquireAsync(Path.Combine(shared, ".plugin-updates.lock"), ct);
		if (GameOpen())
		{
			Log(GameOpenMessage);
			return;
		}
		// Read once the lock is held: another launcher may just have updated them.
		IReadOnlyList<InstalledPlugin> candidates = PluginUpdates.Candidates(_store.ListInstalled(), never);
		if (candidates.Count == 0)
		{
			return;
		}

		Task<Version?> version = dalamud(ct);
		IReadOnlyList<RepositoryAnswer> answers = await AllRepositories.FetchAsync(_catalog, candidates.Select(p => p.RepositoryUrl!).Distinct(), RepositoryLimit, ct);
		foreach (RepositoryAnswer silent in answers.Where(a => a.Error != null))
		{
			Warn($"No plugin update from {silent.Url}: {silent.Error}");
		}
		if (await version is not Version next)
		{
			Log("Plugins not updated: the next version of Dalamud is not known.");
			return;
		}
		IReadOnlyList<PluginUpdate> updates = PluginUpdates.Choose(candidates, answers, testing, next);
		if (updates.Count == 0)
		{
			Log($"No plugin update found ({candidates.Count} checked).");
		}
		await InstallAsync(updates, next, ct);
	}

	private async Task InstallAsync(IReadOnlyList<PluginUpdate> updates, Version dalamud, CancellationToken ct)
	{
		using CancellationTokenSource total = CancellationTokenSource.CreateLinkedTokenSource(ct);
		total.CancelAfter(TotalLimit);
		for (int i = 0; i < updates.Count; i++)
		{
			PluginUpdate update = updates[i];
			string name = update.Installed.InternalName;
			Updating(update, i + 1, updates.Count);
			using CancellationTokenSource one = CancellationTokenSource.CreateLinkedTokenSource(total.Token);
			one.CancelAfter(DownloadLimit);
			try
			{
				using MemoryStream zip = await _catalog.DownloadAsync(update.Release, one.Token);
				CheckArchive(zip, update, dalamud);
				if (GameOpen())
				{
					Log($"Plugin updates stopped, a game was opened. Left for the next launch: {Names(updates.Skip(i))}.");
					return;
				}
				InstalledPlugin installed = await Task.Run(() => _store.InstallFromZip(zip, update.Release), CancellationToken.None);
				Log($"Plugin updated: {name} {update.Installed.Version} -> {installed.Version}{(installed.IsTesting ? " (testing)" : "")}");
			}
			catch (OperationCanceledException) when (total.IsCancellationRequested && !ct.IsCancellationRequested)
			{
				Warn($"Plugin updates took more than {TotalLimit.TotalSeconds:0} s. Left for the next launch: {Names(updates.Skip(i))}.");
				return;
			}
			catch (OperationCanceledException) when (!ct.IsCancellationRequested)
			{
				Warn($"{name} not updated: the download took more than {DownloadLimit.TotalSeconds:0} s.");
			}
			catch (Exception ex) when (ex is not OperationCanceledException)
			{
				Warn($"{name} not updated: {ex.Message}");
			}
		}
		// An installation is never interrupted: the user may have cancelled during the last one.
		ct.ThrowIfCancellationRequested();
	}

	private static string Names(IEnumerable<PluginUpdate> updates)
	{
		return string.Join(", ", updates.Select(u => u.Installed.InternalName));
	}

	/// <summary>
	/// As strict as Dalamud when it updates a plugin. Repositories often leave out the oldest Dalamud that loads a plugin, and may
	/// announce a version before its archive is there.
	/// </summary>
	/// <exception cref="IOException">Dalamud would refuse this archive.</exception>
	private static void CheckArchive(MemoryStream zip, PluginUpdate update, Version dalamud)
	{
		using (ZipArchive archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true))
		{
			string name = update.Release.InternalName;
			// Without its library, Dalamud removes a version at its next start, and the older ones with it.
			if (archive.GetEntry(name + ".json") is not ZipArchiveEntry entry || archive.GetEntry(name + ".dll") == null)
			{
				throw new IOException($"{name}.json or {name}.dll is missing from the archive.");
			}
			using StreamReader reader = new StreamReader(entry.Open());
			if (JsonNode.Parse(reader.ReadToEnd()) is not JsonObject manifest)
			{
				throw new IOException("The manifest of the archive cannot be read.");
			}
			if (Version.TryParse(manifest["MinimumDalamudVersion"]?.ToString(), out Version? minimum) && minimum > dalamud)
			{
				throw new IOException($"The archive needs Dalamud {minimum}, not {dalamud}.");
			}
			if (int.TryParse(manifest["DalamudApiLevel"]?.ToString(), out int level) && level != dalamud.Major)
			{
				throw new IOException($"The archive is made for Dalamud {level}, not {dalamud.Major}.");
			}
			string? version = manifest["AssemblyVersion"]?.ToString();
			if (!Version.TryParse(version, out Version? held) || held != Version.Parse(update.Release.Version))
			{
				throw new IOException($"The archive holds version {version ?? "?"} instead of {update.Release.Version}.");
			}
		}
		zip.Position = 0L;
	}
}
