using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Themes;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace MultiXIVLauncher.Models
{
    public class LauncherConfig
    {
        /// <summary>
        /// Path to the XIVLauncher executable.
        /// </summary>
        public string Path { get; set; }

        /// <summary>
        /// Current language used by the launcher interface.
        /// </summary>
        public string Language { get; set; }

        /// <summary>
        /// Name of the theme in use, built in or made by the player.
        /// </summary>
        public string Theme { get; set; } = BuiltInThemes.Default.Name;

        /// <summary>
        /// Version of Dalamud used by all characters, "release" for the stable one.
        /// The "DalamudBetaKey" and "DalamudBetaKind" of older files had no effect and are left out on purpose.
        /// </summary>
        public string DalamudBranch { get; set; } = DalamudBranches.Release;

        /// <summary>
        /// Last known key of this version. It is public, and changes from time to time.
        /// </summary>
        public string DalamudBranchKey { get; set; } = "";

        /// <summary>
        /// Version that was withdrawn and replaced by the stable one, until the settings are saved again.
        /// </summary>
        public string? RetiredDalamudBranch { get; set; }

        /// <summary>
        /// XIVLauncher folders kept once for all characters. "installedPlugins" is always added to them.
        /// </summary>
        public string[] SharedFolders { get; set; } = ["runtime", "dalamudAssets", "addon"];

        /// <summary>
        /// Third-party plugin repositories added by the user.
        /// </summary>
        public string[] PluginRepos { get; set; } = [];

        /// <summary>
        /// Plugins whose testing version was chosen (true) or given up (false). The others were never touched.
        /// </summary>
        public Dictionary<string, bool> TestingPlugins
        {
            get => _testingPlugins;
            set => _testingPlugins = value ?? [];
        }

        private Dictionary<string, bool> _testingPlugins = [];

        /// <summary>
        /// Updates the shared plugins before the first game, and keeps Dalamud from doing it while other games start.
        /// </summary>
        public bool UpdatePluginsBeforeLaunch { get; set; } = true;

        /// <summary>
        /// Gives the games one folder for the meshes of MappingTheRealm, and a share of the processors to build them.
        /// </summary>
        public bool ShareMeshes { get; set; } = true;

        /// <summary>
        /// Asks GitHub for a new version of the launcher each time it opens.
        /// </summary>
        public bool CheckForUpdates { get; set; } = true;

        /// <summary>
        /// Seconds to wait for the game before giving up. On patch days Dalamud downloads its files first.
        /// </summary>
        public int LaunchTimeoutSeconds { get; set; } = DefaultLaunchTimeout;

        public const int DefaultLaunchTimeout = 90;

        /// <summary>
        /// The same wait, kept within reason whatever the file says.
        /// </summary>
        [JsonIgnore]
        public TimeSpan LaunchTimeout => TimeSpan.FromSeconds(Math.Clamp(LaunchTimeoutSeconds, 30, 3600));

        public LauncherConfig()
        {
            Path = "";
            Language = "en";
        }
    }
}
