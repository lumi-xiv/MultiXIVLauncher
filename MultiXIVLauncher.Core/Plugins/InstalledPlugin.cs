using System;

namespace MultiXIVLauncher.Core.Plugins;

public sealed record InstalledPlugin(string InternalName, string Name, string Version, Guid WorkingPluginId, string? Author)
{
	/// <summary>Dalamud API level the plugin was made for, 0 when it does not tell.</summary>
	public int DalamudApiLevel { get; init; }

	/// <summary>True for a testing build, installed here or in game.</summary>
	public bool IsTesting { get; init; }

	/// <summary>Address of the repository it comes from, "OFFICIAL" for the one of Dalamud, null when it does not tell.</summary>
	public string? Repository { get; init; }
}
