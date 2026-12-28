using System.Collections.Generic;

namespace MultiXIVLauncher.Core.Overrides;

public sealed record CharacterSettings(int Id, IReadOnlyList<string>? Plugins, bool OwnGameConfig, bool OwnDalamudConfig, IReadOnlyList<GroupSettings> Groups);
