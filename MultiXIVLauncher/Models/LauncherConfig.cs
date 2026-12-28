using Newtonsoft.Json;
using System;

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
        /// Gets or sets the beta access key used to connect to Dalamud’s testing environment.
        /// </summary>
        public string DalamudBetaKey { get; set; }

        /// <summary>
        /// Gets or sets the selected Dalamud beta channel or build type (e.g. “stg”, “canary”).
        /// </summary>
        public string DalamudBetaKind { get; set; }

        /// <summary>
        /// XIVLauncher folders kept once for all characters. "installedPlugins" is always added to them.
        /// </summary>
        public string[] SharedFolders { get; set; } = ["runtime", "dalamudAssets", "addon"];

        /// <summary>
        /// Third-party plugin repositories added by the user.
        /// </summary>
        public string[] PluginRepos { get; set; } = [];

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
            DalamudBetaKey = "";
            DalamudBetaKind = "";
        }
    }
}
