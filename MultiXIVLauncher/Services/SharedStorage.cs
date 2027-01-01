using MultiXIVLauncher.Core.Dalamud;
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
        /// Folder of the XIVLauncher used outside this launcher, whether it exists or not.
        /// </summary>
        public static string MainXivDir { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), DataLayout.XivFolderName);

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
        /// Folder of a preset, always inside this installation.
        /// </summary>
        public static string PresetDir(Preset preset)
        {
            return Layout.PresetDir(preset.FolderPath, preset.Name);
        }

        /// <summary>
        /// True when a name leads to a folder that no other preset uses.
        /// </summary>
        /// <param name="preset">Preset to rename, or null for a new one.</param>
        public static bool IsPresetNameFree(string name, Preset? preset, IEnumerable<Preset> all)
        {
            return Layout.IsPresetNameFree(name, preset == null ? null : PresetDir(preset), Others(preset, all).Select(PresetDir));
        }

        /// <summary>
        /// True when another preset has the same folder. Older versions allowed it.
        /// </summary>
        public static bool SharesPresetFolder(Preset preset, IEnumerable<Preset> all)
        {
            return Others(preset, all).Any(p => FsUtil.SamePath(PresetDir(p), PresetDir(preset)));
        }

        private static IEnumerable<Preset> Others(Preset? preset, IEnumerable<Preset> all)
        {
            return preset == null ? all : all.Where(p => p.Id != preset.Id);
        }

        /// <summary>
        /// Result of a migration: space freed, and names of the characters and presets that could not be finished.
        /// </summary>
        public sealed record MigrationReport(long Freed, IReadOnlyList<string> Failed);

        /// <summary>
        /// Moves the duplicated folders of every character and preset to the shared store.
        /// One that fails (game running, for example) does not stop the others and loses nothing: it can be tried again.
        /// </summary>
        public static MigrationReport MigrateExisting(Config config)
        {
            string[] folders = Folders(config);
            long freed = 0;
            var failed = new List<string>();

            foreach (var character in config.Characters)
            {
                try
                {
                    freed += Store.Migrate(folders, character.Id);
                }
                catch (Exception ex)
                {
                    failed.Add(character.Name);
                    Logger.Error($"Shared folder migration of character {character.Id} failed (game running?): {ex.Message}");
                }
            }

            foreach (var preset in config.Presets)
            {
                try
                {
                    foreach (string dir in PresetDirs(preset))
                        freed += Store.MergePreset(folders, dir);
                }
                catch (Exception ex)
                {
                    failed.Add(preset.Name);
                    Logger.Error($"Shared folder migration of preset {preset.Id} failed: {ex.Message}");
                }
            }

            return new MigrationReport(freed, failed);
        }

        /// <summary>
        /// True when at least one character or preset still has its own copy of a shared folder.
        /// </summary>
        public static bool NeedsMigration(Config config)
        {
            string[] folders = Folders(config);
            return config.Characters.Any(c => Store.NeedsMigration(folders, c.Id))
                || config.Presets.Any(p => PresetDirs(p).Any(dir => Store.PresetNeedsMigration(folders, dir)));
        }

        /// <summary>
        /// True while an open game may use the shared folders. A game known to use another Dalamud does not count.
        /// </summary>
        public static bool IsUsedByAGame()
        {
            return CharacterLauncher.RunningGames().Any(modules => modules == null || OldDalamud.MayBeUsedBy(Layout, modules));
        }

        /// <summary>
        /// Removes the old versions of Dalamud from the shared folders, unless an open game may use them.
        /// </summary>
        public static void RemoveOldDalamud()
        {
            try
            {
                if (IsUsedByAGame())
                    return;

                var cleanup = OldDalamud.Remove(Layout);
                if (cleanup.Removed.Count > 0)
                    Logger.Info($"Old versions of Dalamud and its assets removed: {string.Join(", ", cleanup.Removed)} ({cleanup.Freed / 1048576} MB).");
            }
            catch (Exception ex)
            {
                Logger.Warn("Old versions of Dalamud could not be removed: " + ex.Message);
            }
        }

        /// <summary>
        /// Folders a preset may use: older versions named them after the ID of the preset.
        /// </summary>
        private static string[] PresetDirs(Preset preset)
        {
            return new[] { PresetDir(preset), Path.Combine(Layout.PresetsDir, preset.Id.ToString()) };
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
