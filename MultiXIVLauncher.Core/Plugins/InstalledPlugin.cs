using System;

namespace MultiXIVLauncher.Core.Plugins;

public sealed record InstalledPlugin(string InternalName, string Name, string Version, Guid WorkingPluginId, string? Author);
