using System;

namespace MultiXIVLauncher.Core.Plugins;

public sealed record InstalledPlugin(string InternalName, string Name, string Version, Guid WorkingPluginId, string? Author)
{
	/// <summary>Dalamud API level the plugin was made for, 0 when it does not tell.</summary>
	public int DalamudApiLevel { get; init; }
}
