using System.Collections.Generic;

namespace MultiXIVLauncher.Core.Overrides;

public sealed record GroupSettings(int Id, IReadOnlyList<string>? Plugins, bool UseGameConfig, bool UseDalamudConfig);
