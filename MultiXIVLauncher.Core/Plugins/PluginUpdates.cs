using System;
using System.Collections.Generic;
using System.Linq;

namespace MultiXIVLauncher.Core.Plugins;

/// <param name="Release">Version to download, testing or not.</param>
public sealed record PluginUpdate(InstalledPlugin Installed, RemotePlugin Release);

/// <summary>
/// Chooses the updates installed without asking. The rules are stricter than on the Plugins page, where the user decides.
/// </summary>
public static class PluginUpdates
{
	/// <summary>
	/// The installed plugins that may be updated: not those being removed, nor those the user never wants to update.
	/// </summary>
	/// <param name="never">Ids of the plugins set to "never update" in game.</param>
	public static IReadOnlyList<InstalledPlugin> Candidates(IEnumerable<InstalledPlugin> installed, IReadOnlySet<Guid> never)
	{
		return installed
			.Where(p => !p.ScheduledForDeletion && !never.Contains(p.WorkingPluginId) && PluginCatalog.IsSecureUrl(p.RepositoryUrl))
			.ToList();
	}

	/// <summary>
	/// The newer versions, each from the repository of its plugin. A version that Dalamud would not load is left out.
	/// </summary>
	/// <param name="testing">Testing choices of the Plugins page.</param>
	/// <param name="dalamud">Dalamud of the next launch.</param>
	public static IReadOnlyList<PluginUpdate> Choose(IEnumerable<InstalledPlugin> candidates, IReadOnlyList<RepositoryAnswer> answers, IReadOnlyDictionary<string, bool> testing, Version dalamud)
	{
		ILookup<(string, string), RemotePlugin> offers = answers.SelectMany(a => a.Plugins).ToLookup(p => (p.InternalName, p.RepoUrl));
		List<PluginUpdate> updates = new List<PluginUpdate>();
		foreach (InstalledPlugin plugin in candidates)
		{
			bool? choice = testing.TryGetValue(plugin.InternalName, out bool chosen) ? chosen : null;
			RemotePlugin? release = offers[(plugin.InternalName, plugin.RepositoryUrl ?? "")]
				.Where(p => p.MinimumDalamudVersion == null || p.MinimumDalamudVersion <= dalamud)
				.Select(p => PluginOffer.For(p, plugin, choice, dalamud.Major))
				.Where(o => o.Action == PluginAction.Update && o.Release.DalamudApiLevel == dalamud.Major)
				// A plugin can become "testing only". The page then offers its testing build, but it takes a choice of the user.
				.Where(o => !o.Release.IsTesting || o.TestingChosen)
				.Select(o => o.Release)
				.MaxBy(r => Version.Parse(r.Version));
			if (release != null)
			{
				updates.Add(new PluginUpdate(plugin, release));
			}
		}
		return updates;
	}
}
