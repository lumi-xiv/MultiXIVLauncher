using System;
using System.Collections.Generic;
using System.IO;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Overrides;

public static class LaunchPreparer
{
	/// <summary>
	/// Corrects the settings of XIVLauncher, then applies those of the groups and the plugin lists. A step that fails does not stop the next ones.
	/// </summary>
	/// <param name="testing">Testing choices of the Plugins page. Written last, so the Dalamud settings of a group do not erase them.</param>
	/// <param name="onError">Receives the reason of each failure.</param>
	/// <returns>What was done.</returns>
	public static IReadOnlyList<string> Prepare(DataLayout layout, PluginStore plugins, CharacterSettings c, IReadOnlyDictionary<string, bool>? testing = null, Action<string>? onError = null)
	{
		List<string> done = new List<string>();
		string configPath = layout.CharacterDalamudConfigPath(c.Id);
		bool templateApplied = false;

		void Step(string what, Func<string?> apply)
		{
			try
			{
				if (apply() is string result)
				{
					done.Add(result);
				}
			}
			catch (Exception ex)
			{
				onError?.Invoke($"{what}: {ex.Message}");
			}
		}

		Step("Folder of the game updates", () => PatchFolder.Repair(layout, c.Id) ? "Folder of the game updates set back to this character." : null);

		Step("Game config of the group", () =>
		{
			GroupSettings? group = OverrideResolver.GameConfigSource(c);
			if (group is null || !Directory.Exists(layout.GroupGameConfigDir(group.Id)))
			{
				return null;
			}
			FsUtil.CopyDirectory(layout.GroupGameConfigDir(group.Id), layout.CharacterGameConfigDir(c.Id), overwrite: true, Array.Empty<string>());
			return $"Game config of group {group.Id} applied.";
		});

		Step("Dalamud config of the group", () =>
		{
			GroupSettings? group = OverrideResolver.DalamudConfigSource(c);
			templateApplied = group is not null && DalamudConfigEditor.ApplyTemplate(layout.GroupDalamudConfigPath(group.Id), configPath);
			return templateApplied ? $"Dalamud config of group {group!.Id} applied." : null;
		});

		Step("Plugin list", () =>
		{
			ISet<string> wanted = OverrideResolver.ResolvePlugins(c);
			// Already saved above: a second backup would hold the settings of the group instead of those of the character.
			if (!DalamudConfigEditor.SyncPlugins(configPath, plugins.ListInstalled(), wanted, testing, backup: !templateApplied))
			{
				return null;
			}
			return (wanted == null) ? "Plugins synchronized (no list set)." : $"Plugin list applied ({wanted.Count}).";
		});
		return done;
	}
}
