using System;
using System.Collections.Generic;
using System.IO;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Overrides;

public static class LaunchPreparer
{
	/// <param name="testing">Testing choices of the Plugins page. Written last, so the Dalamud settings of a group do not erase them.</param>
	public static IReadOnlyList<string> Prepare(DataLayout layout, PluginStore plugins, CharacterSettings c, IReadOnlyDictionary<string, bool>? testing = null)
	{
		List<string> list = new List<string>();
		GroupSettings groupSettings = OverrideResolver.GameConfigSource(c);
		if ((object)groupSettings != null && Directory.Exists(layout.GroupGameConfigDir(groupSettings.Id)))
		{
			FsUtil.CopyDirectory(layout.GroupGameConfigDir(groupSettings.Id), layout.CharacterGameConfigDir(c.Id), overwrite: true, (IReadOnlyCollection<string>)(object)Array.Empty<string>());
			list.Add($"Game config of group {groupSettings.Id} applied.");
		}
		string configPath = layout.CharacterDalamudConfigPath(c.Id);
		GroupSettings groupSettings2 = OverrideResolver.DalamudConfigSource(c);
		if ((object)groupSettings2 != null && DalamudConfigEditor.ApplyTemplate(layout.GroupDalamudConfigPath(groupSettings2.Id), configPath))
		{
			list.Add($"Dalamud config of group {groupSettings2.Id} applied.");
		}
		ISet<string> set = OverrideResolver.ResolvePlugins(c);
		if (DalamudConfigEditor.SyncPlugins(configPath, plugins.ListInstalled(), set, testing))
		{
			list.Add((set == null) ? "Plugins synchronized (no list set)." : $"Plugin list applied ({set.Count}).");
		}
		return list;
	}
}
