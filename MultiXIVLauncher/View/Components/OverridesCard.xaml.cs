using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MultiXIVLauncher.View.Components
{
    /// <summary>
    /// Plugin list, game settings and Dalamud settings of a character or of a group.
    /// Changes go to the temporary character or group, and are saved by the header Save button.
    /// Importing settings into a group copies the files at once.
    /// </summary>
    public partial class OverridesCard : UserControl
    {
        /// <summary>
        /// One line of the plugin list.
        /// </summary>
        private sealed class PluginChoice
        {
            private readonly Action _changed;
            private bool _isChecked;

            public PluginChoice(string internalName, string label, bool isChecked, Action changed)
            {
                InternalName = internalName;
                Label = label;
                _isChecked = isChecked;
                _changed = changed;
            }

            public string InternalName { get; }

            public string Label { get; }

            public bool IsChecked
            {
                get => _isChecked;
                set
                {
                    _isChecked = value;
                    _changed();
                }
            }
        }

        // Exactly one of the two is set.
        private readonly Character? _character;
        private readonly Group? _group;

        private readonly DataLayout _layout = SharedStorage.Layout;
        private readonly ObservableCollection<PluginChoice> _choices = new();

        /// <summary>
        /// Plugins of the list that are not installed. They are kept when the list changes.
        /// </summary>
        private HashSet<string> _unknownNames = new();

        /// <summary>
        /// True while the constructor fills the controls, so that their events change nothing.
        /// </summary>
        private bool _loading = true;

        /// <summary>
        /// Settings of a single character.
        /// </summary>
        public OverridesCard(Character character) : this(character, null, Array.Empty<Character>())
        {
        }

        /// <summary>
        /// Settings of a group. Its files can be imported from any of the given characters.
        /// </summary>
        public OverridesCard(Group group, IEnumerable<Character> allCharacters) : this(null, group, allCharacters)
        {
        }

        private OverridesCard(Character? character, Group? group, IEnumerable<Character> allCharacters)
        {
            InitializeComponent();
            _character = character;
            _group = group;

            ChkPlugins.Content = LanguageManager.T(IsGroup ? "Overrides_Plugins_Group_Check" : "Overrides_Plugins_Char_Check");
            ChkGame.Content = LanguageManager.T(IsGroup ? "Overrides_Game_Group_Check" : "Overrides_Game_Char_Check");
            ChkDalamud.Content = LanguageManager.T(IsGroup ? "Overrides_Dalamud_Group_Check" : "Overrides_Dalamud_Char_Check");

            var sources = allCharacters.ToList();
            CmbImportGame.ItemsSource = sources;
            CmbImportDalamud.ItemsSource = sources;
            CmbImportGame.SelectedIndex = sources.Count > 0 ? 0 : -1;
            CmbImportDalamud.SelectedIndex = sources.Count > 0 ? 0 : -1;

            // Only a group has files of its own to import.
            Visibility groupOnly = IsGroup ? Visibility.Visible : Visibility.Collapsed;
            GameHint.Visibility = groupOnly;
            DalamudHint.Visibility = groupOnly;
            GameImportRow.Visibility = groupOnly;
            DalamudImportRow.Visibility = groupOnly;

            LoadPlugins();
            ChkGame.IsChecked = IsGroup ? _group!.UseGameConfig : _character!.OwnGameConfig;
            ChkDalamud.IsChecked = IsGroup ? _group!.UseDalamudConfig : _character!.OwnDalamudConfig;

            _loading = false;
            ApplyVisibility();
            RefreshStatus();
        }

        private bool IsGroup => _group != null;

        private int OwnerId => _group?.Id ?? _character!.Id;

        private List<string>? OwnerPlugins
        {
            get => IsGroup ? _group!.Plugins : _character!.Plugins;
            set
            {
                if (IsGroup)
                    _group!.Plugins = value;
                else
                    _character!.Plugins = value;
            }
        }

        private string GameDir => IsGroup ? _layout.GroupGameConfigDir(OwnerId) : _layout.CharacterGameConfigDir(OwnerId);

        private string DalamudDir => IsGroup ? _layout.GroupDir(OwnerId) : _layout.CharacterXivDir(OwnerId);

        /// <summary>
        /// Lists the installed plugins and ticks those of the character or group.
        /// </summary>
        private void LoadPlugins()
        {
            IReadOnlyList<InstalledPlugin> installed = SharedStorage.Plugins.ListInstalled();
            List<string>? selected = OwnerPlugins;

            var installedNames = installed.Select(p => p.InternalName).ToHashSet(StringComparer.Ordinal);
            _unknownNames = (selected ?? new List<string>())
                .Where(name => !installedNames.Contains(name))
                .ToHashSet(StringComparer.Ordinal);

            foreach (var plugin in installed)
            {
                _choices.Add(new PluginChoice(
                    plugin.InternalName,
                    plugin.Name + "  (" + plugin.Version + ")",
                    selected?.Contains(plugin.InternalName) ?? false,
                    PluginSelectionChanged));
            }

            PluginList.ItemsSource = _choices;
            NoPluginsText.Visibility = installed.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PluginList.Visibility = installed.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            ChkPlugins.IsChecked = selected != null;
        }

        private List<string> SelectedPlugins()
        {
            return _choices.Where(c => c.IsChecked).Select(c => c.InternalName).Concat(_unknownNames).ToList();
        }

        private void PluginSelectionChanged()
        {
            if (!_loading && ChkPlugins.IsChecked == true)
                OwnerPlugins = SelectedPlugins();
        }

        private void ChkPlugins_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
                return;

            OwnerPlugins = ChkPlugins.IsChecked == true ? SelectedPlugins() : null;
            ApplyVisibility();
        }

        private void ChkGame_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
                return;

            if (IsGroup)
                _group!.UseGameConfig = ChkGame.IsChecked == true;
            else
                _character!.OwnGameConfig = ChkGame.IsChecked == true;

            ApplyVisibility();
            RefreshStatus();
        }

        private void ChkDalamud_Changed(object sender, RoutedEventArgs e)
        {
            if (_loading)
                return;

            if (IsGroup)
                _group!.UseDalamudConfig = ChkDalamud.IsChecked == true;
            else
                _character!.OwnDalamudConfig = ChkDalamud.IsChecked == true;

            ApplyVisibility();
            RefreshStatus();
        }

        /// <summary>
        /// Shows the details of the ticked options only.
        /// </summary>
        private void ApplyVisibility()
        {
            PluginsPanel.Visibility = ChkPlugins.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            GamePanel.Visibility = ChkGame.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            DalamudPanel.Visibility = ChkDalamud.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>
        /// Tells whether the group already has files to copy to its members.
        /// </summary>
        private void RefreshStatus()
        {
            if (!IsGroup)
            {
                GameStatus.Text = "";
                DalamudStatus.Text = "";
                return;
            }

            bool hasGame = Directory.Exists(GameDir) && Directory.EnumerateFileSystemEntries(GameDir).Any();
            bool hasDalamud = File.Exists(_layout.GroupDalamudConfigPath(OwnerId));
            GameStatus.Text = LanguageManager.T(hasGame ? "Overrides_Status_Present" : "Overrides_Status_Absent");
            DalamudStatus.Text = LanguageManager.T(hasDalamud ? "Overrides_Status_Present" : "Overrides_Status_Absent");
        }

        private static void OpenFolder(string dir)
        {
            try
            {
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch (Exception ex)
            {
                MessageBox.Show(LanguageManager.T("Folder_Open_Failed", ex.Message), LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenGame_Click(object sender, RoutedEventArgs e) => OpenFolder(GameDir);

        private void OpenDalamud_Click(object sender, RoutedEventArgs e) => OpenFolder(DalamudDir);

        /// <summary>
        /// Copies the game settings of the selected character to the group.
        /// </summary>
        private void ImportGame_Click(object sender, RoutedEventArgs e)
        {
            if (CmbImportGame.SelectedItem is not Character source)
                return;

            string sourceDir = _layout.CharacterGameConfigDir(source.Id);
            if (!Directory.Exists(sourceDir) || !Directory.EnumerateFileSystemEntries(sourceDir).Any())
            {
                GameStatus.Text = LanguageManager.T("Overrides_Status_NothingToImport");
                return;
            }

            try
            {
                FsUtil.CopyDirectory(sourceDir, GameDir, overwrite: true, Array.Empty<string>());

                // Hotbars, macros and gear sets belong to one character: they are not shared.
                foreach (string characterDir in Directory.GetDirectories(GameDir, "FFXIV_CHR*"))
                    FsUtil.DeleteDirectorySafe(characterDir);

                RefreshStatus();
                GameStatus.Text = LanguageManager.T("Overrides_Status_Imported");
            }
            catch (Exception ex)
            {
                Logger.Error("Game config import failed: " + ex.Message);
                GameStatus.Text = ex.Message;
            }
        }

        /// <summary>
        /// Copies the Dalamud settings of the selected character to the group.
        /// </summary>
        private void ImportDalamud_Click(object sender, RoutedEventArgs e)
        {
            if (CmbImportDalamud.SelectedItem is not Character source)
                return;

            string sourceFile = _layout.CharacterDalamudConfigPath(source.Id);
            if (!File.Exists(sourceFile))
            {
                DalamudStatus.Text = LanguageManager.T("Overrides_Status_NothingToImport");
                return;
            }

            try
            {
                Directory.CreateDirectory(_layout.GroupDir(OwnerId));
                File.Copy(sourceFile, _layout.GroupDalamudConfigPath(OwnerId), overwrite: true);
                RefreshStatus();
                DalamudStatus.Text = LanguageManager.T("Overrides_Status_Imported");
            }
            catch (Exception ex)
            {
                Logger.Error("Dalamud config import failed: " + ex.Message);
                DalamudStatus.Text = ex.Message;
            }
        }
    }
}
