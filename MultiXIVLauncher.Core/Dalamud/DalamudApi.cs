using System;
using System.IO;
using System.Linq;
using MultiXIVLauncher.Core.Services;

namespace MultiXIVLauncher.Core.Dalamud;

/// <summary>
/// Dalamud only loads the plugins made for its own API level, which is its major version.
/// After a big game patch, plugins stay out of use until their authors update them.
/// </summary>
public static class DalamudApi
{
	/// <summary>
	/// API level of the newest Dalamud downloaded by XIVLauncher, or null before the first download.
	/// </summary>
	public static int? InstalledLevel(DataLayout layout)
	{
		string hooks = Path.Combine(layout.SharedXivDir, "addon", "Hooks");
		if (!Directory.Exists(hooks))
		{
			return null;
		}
		return Directory.EnumerateDirectories(hooks)
			.Where(d => File.Exists(Path.Combine(d, "Dalamud.dll")))
			.Select(d => Version.TryParse(Path.GetFileName(d), out Version? version) ? version.Major : (int?)null)
			.Max();
	}

	/// <summary>
	/// True when Dalamud can load a plugin. A plugin without a level (0) or an unknown Dalamud gets the benefit of the doubt.
	/// </summary>
	public static bool CanLoad(int pluginLevel, int? dalamudLevel)
	{
		return pluginLevel == 0 || dalamudLevel == null || pluginLevel == dalamudLevel;
	}
}
