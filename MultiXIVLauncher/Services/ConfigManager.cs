using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Windows;

namespace MultiXIVLauncher.Services
{
    public static class ConfigManager
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");
        private static readonly ConfigFile<Config> _file = new(ConfigPath, JsonConvert.DeserializeObject<Config>);
        private static readonly object _lock = new();
        private static Config? _config;

        private const int CURRENT_VERSION = 2;

        public static Config Current => _config ?? throw new InvalidOperationException("Configuration not loaded.");

        /// <summary>
        /// Loads the configuration file from disk and applies upgrades if necessary. A damaged file is replaced by its backup.
        /// </summary>
        /// <returns>Where the configuration comes from, to tell the user when it was damaged.</returns>
        /// <exception cref="IOException">The file cannot be opened. Nothing is loaded, or the next save would erase it.</exception>
        public static ConfigLoad<Config> Load()
        {
            lock (_lock)
            {
                var load = _file.Load();
                _config = load.Value ?? CreateDefaultConfig();
                if (load.BrokenCopy != null)
                    Logger.Error($"The configuration file was damaged: {(load.Value == null ? "no backup, starting empty" : "backup used")}. Kept as '{load.BrokenCopy}'.");

                bool upgraded = UpgradeIfNeeded();
                if (upgraded || load.Value == null)
                {
                    Save();
                    Logger.Info(load.Origin == ConfigOrigin.Missing ? "No configuration file found. Default configuration created." : "Configuration file upgraded.");
                }
                else
                {
                    Logger.Info("Configuration loaded successfully, no upgrade required.");
                }
                return load;
            }
        }

        /// <summary>
        /// Saves the current configuration to disk; the previous file becomes the .bak backup. The user is told when it fails.
        /// </summary>
        public static void Save()
        {
            string error;
            lock (_lock)
            {
                if (_config == null)
                {
                    Logger.Warn("No configuration to save (ConfigManager.Current is null).");
                    return;
                }

                try
                {
                    _file.Save(JsonConvert.SerializeObject(_config, Formatting.Indented));
                    Logger.Info("Configuration saved successfully.");
                    return;
                }
                catch (Exception ex)
                {
                    Logger.Error("Failed to save configuration: " + ex.Message);
                    error = ex.Message;
                }
            }

            MessageBox.Show(LanguageManager.T("Config_Save_Failed", error), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        /// <summary>
        /// Reloads the configuration from disk, overwriting the current one.
        /// </summary>
        public static void Reload()
        {
            Logger.Info("Reloading configuration...");
            Load();
        }

        /// <summary>
        /// Checks and updates the configuration if it is outdated or incomplete.
        /// </summary>
        private static bool UpgradeIfNeeded()
        {
            bool changed = false;

            try
            {
                if (_config == null)
                {
                    _config = CreateDefaultConfig();
                    Logger.Warn("Configuration was null. Default created.");
                    return true;
                }

                if (_config.Launcher == null)
                {
                    _config.Launcher = new LauncherConfig();
                    Logger.Warn("Launcher section missing. Created default instance.");
                    changed = true;
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(_config.Launcher.Language))
                    {
                        _config.Launcher.Language = "en";
                        Logger.Warn("Launcher.Language missing. Set to 'en'.");
                        changed = true;
                    }

                    if (string.IsNullOrWhiteSpace(_config.Launcher.Path))
                    {
                        _config.Launcher.Path = "";
                        Logger.Warn("Launcher.Path missing. Set to empty string.");
                        changed = true;
                    }
                }

                if (_config.Presets == null)
                {
                    _config.Presets = [];
                    Logger.Warn("Presets list missing. Created empty list.");
                    changed = true;
                }

                // The path is stored in full: after the launcher is moved or copied, it still leads to the old folder.
                foreach (var preset in _config.Presets)
                {
                    string dir = SharedStorage.PresetDir(preset);
                    if (preset.FolderPath != dir)
                    {
                        Logger.Warn($"Folder of preset '{preset.Name}' set to '{dir}' (was '{preset.FolderPath}').");
                        preset.FolderPath = dir;
                        changed = true;
                    }
                }

                if (_config.Groups == null)
                {
                    _config.Groups = [];
                    Logger.Warn("Groups list missing. Created empty list.");
                    changed = true;
                }

                if (_config.Characters == null)
                {
                    _config.Characters = [];
                    Logger.Warn("Characters list missing. Created empty list.");
                    changed = true;
                }

                if (_config.Version < CURRENT_VERSION)
                {
                    Logger.Info($"Upgrading configuration version from {_config.Version} to {CURRENT_VERSION}.");
                    _config.Version = CURRENT_VERSION;
                    changed = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Error("Error during configuration upgrade: " + ex.Message);
            }

            return changed;
        }

        /// <summary>
        /// Creates a new default configuration.
        /// </summary>
        private static Config CreateDefaultConfig()
        {
            return new Config
            {
                Version = CURRENT_VERSION,
                Launcher = new LauncherConfig
                {
                    Language = "en",
                    Path = ""
                },
                Presets = [],
                Groups = [],
                Characters = []
            };
        }

        /// <summary>
        /// Returns the absolute path of the configuration file.
        /// </summary>
        public static string GetConfigPath() => ConfigPath;
    }
}
