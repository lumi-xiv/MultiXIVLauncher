using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Connects the Core library (shared folders, plugins, launch settings) to the launcher configuration.
    /// </summary>
    public static class SharedStorage
    {
        /// <summary>
        /// Where the launcher keeps its data, next to the program.
        /// </summary>
        public static DataLayout Layout { get; } = new DataLayout(AppDomain.CurrentDomain.BaseDirectory);

        /// <summary>
        /// Folders kept once for all characters.
        /// </summary>
        public static SharedStore Store { get; } = new SharedStore(Layout, new JunctionLinker());

        /// <summary>
        /// Plugins installed for all characters.
        /// </summary>
        public static PluginStore Plugins { get; } = new PluginStore(Layout);

        /// <summary>
        /// Returns the names of the shared folders. The plugins are always shared.
        /// </summary>
        public static string[] Folders(Config config)
        {
            return config.Launcher.SharedFolders
                .Append("installedPlugins")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        /// <summary>
        /// Gathers the settings of a character and of its groups. Groups that no longer exist are ignored.
        /// </summary>
        public static CharacterSettings BuildSettings(Character character, Config config)
        {
            var groups = character.GroupIds
                .Select(id => config.Groups.FirstOrDefault(g => g.Id == id))
                .Where(g => g != null)
                .Select(g => new GroupSettings(g!.Id, g.Plugins, g.UseGameConfig, g.UseDalamudConfig))
                .ToList();

            return new CharacterSettings(character.Id, character.Plugins, character.OwnGameConfig, character.OwnDalamudConfig, groups);
        }

        /// <summary>
        /// Moves the duplicated folders of every character to the shared store, and removes them from the presets.
        /// A character that fails (game running, for example) does not stop the others.
        /// </summary>
        /// <returns>Number of bytes freed.</returns>
        public static long MigrateExisting(Config config)
        {
            string[] folders = Folders(config);
            long freed = 0;

            foreach (var character in config.Characters)
            {
                try
                {
                    freed += Store.Migrate(folders, character.Id);
                }
                catch (Exception ex)
                {
                    Logger.Error($"Shared folder migration of character {character.Id} failed (game running?): {ex.Message}");
                }
            }

            foreach (var preset in config.Presets)
            {
                try
                {
                    string presetDir = Path.Combine(Layout.PresetsDir, preset.Id.ToString());
                    freed += Store.PrunePreset(folders, presetDir);

                    if (!string.IsNullOrWhiteSpace(preset.FolderPath) && preset.FolderPath != presetDir)
                        freed += Store.PrunePreset(folders, preset.FolderPath);
                }
                catch (Exception ex)
                {
                    Logger.Error($"Shared folder cleanup of preset {preset.Id} failed: {ex.Message}");
                }
            }

            return freed;
        }

        /// <summary>
        /// True when at least one character still has its own copy of a shared folder.
        /// </summary>
        public static bool NeedsMigration(Config config)
        {
            return config.Characters.Any(c => Store.NeedsMigration(Folders(config), c.Id));
        }

        /// <summary>
        /// Writes a size in a readable unit.
        /// </summary>
        public static string FormatSize(long bytes)
        {
            const double Kilo = 1024, Mega = Kilo * 1024, Giga = Mega * 1024;

            if (bytes >= Giga)
                return LanguageManager.T("Size_Gigabytes", bytes / Giga);
            if (bytes >= Mega)
                return LanguageManager.T("Size_Megabytes", bytes / Mega);
            return LanguageManager.T("Size_Kilobytes", bytes / Kilo);
        }
    }
}
