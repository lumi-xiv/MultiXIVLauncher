using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.View.Headers;
using MultiXIVLauncher.Utils.Interfaces;
using MultiXIVLauncher.Services;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Interaction logic for the settings view.
    /// Allows users to configure launcher paths, language preferences, and other global options.
    /// </summary>
    public partial class SettingsView : UserControl, ISavableView
    {
        /// <summary>
        /// True while the program fills the list of Dalamud versions, which is not a choice of the user.
        /// </summary>
        private bool _fillingBranches;

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsView"/> class
        /// and sets the header content.
        /// </summary>
        public SettingsView()
        {
            InitializeComponent();
            ShowHeaderAndTheme();

            // Chargement initial des données depuis la config
            XIVLauncherPath.Text = ConfigManager.Current.Launcher.Path;
            ShowDalamudBranch();
            UpdatePluginsCheck.IsChecked = ConfigManager.Current.Launcher.UpdatePluginsBeforeLaunch;
            ShareMeshesCheck.IsChecked = ConfigManager.Current.Launcher.ShareMeshes;
            CheckForUpdatesCheck.IsChecked = ConfigManager.Current.Launcher.CheckForUpdates;

            // A value typed in the file and missing from the list stays as it is until another one is chosen.
            foreach (ComboBoxItem item in LaunchTimeoutSelect.Items)
            {
                if ((string)item.Tag == ConfigManager.Current.Launcher.LaunchTimeoutSeconds.ToString())
                    LaunchTimeoutSelect.SelectedItem = item;
            }

            foreach (ComboBoxItem item in LanguageSelect.Items)
            {
                if ((string)item.Tag == ConfigManager.Current.Launcher.Language)
                {
                    LanguageSelect.SelectedItem = item;
                    break;
                }
            }
        }

        private void ShowHeaderAndTheme()
        {
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader());
            ThemeName.Text = ThemeService.Active.Name;
        }

        /// <summary>
        /// Opens the themes. Coming back shows this same page: what was changed and not saved yet is still there.
        /// </summary>
        private void OpenThemes(object sender, RoutedEventArgs e)
        {
            var window = (LauncherWindow)Application.Current.MainWindow;
            window.SetPage(new ThemesView(back: () =>
            {
                window.SetPage(this);
                ShowHeaderAndTheme();
            }));
        }

        /// <summary>
        /// Opens a file dialog for the user to select the XIVLauncher executable.
        /// </summary>
        private void BrowseXIVLauncher(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "XIVLauncher.exe|XIVLauncher.exe",
                Title = LanguageManager.T("Parameter_View_Browse_Title")
            };

            if (dialog.ShowDialog() == true)
                XIVLauncherPath.Text = dialog.FileName;
        }

        /// <summary>
        /// Shows the chosen version of Dalamud at once, then the others when the server answers.
        /// </summary>
        private async void ShowDalamudBranch()
        {
            var launcher = ConfigManager.Current.Launcher;
            if (launcher.RetiredDalamudBranch != null)
            {
                DalamudBranchRetired.Text = LanguageManager.T("Parameter_View_DalamudBranch_Retired", launcher.RetiredDalamudBranch);
                DalamudBranchRetired.Visibility = Visibility.Visible;
            }

            var stable = new DalamudBranch(DalamudBranches.Release, "", "Stable", "", false);
            var current = string.IsNullOrEmpty(launcher.DalamudBranch) || launcher.DalamudBranch == DalamudBranches.Release
                ? stable
                : new DalamudBranch(launcher.DalamudBranch, launcher.DalamudBranchKey ?? "", launcher.DalamudBranch, "", false);
            FillDalamudBranches(current == stable ? [stable] : [stable, current], current.Track);

            var known = await DalamudBranchService.KnownAsync(refresh: true);
            if (known == null)
            {
                DalamudBranchOffline.Visibility = Visibility.Visible;
                return;
            }

            // The user may have chosen another one while the server was answering.
            string selected = (DalamudBranchSelect.SelectedItem as DalamudBranch)?.Track ?? current.Track;
            var shown = known.Where(b => !b.Hidden || b.Track == selected).ToList();
            // Withdrawn: it stays in the list until the next launch goes back to the stable one, or another choice.
            if (shown.All(b => b.Track != selected))
                shown.Add(current);
            FillDalamudBranches(shown, selected);
        }

        private void FillDalamudBranches(IReadOnlyList<DalamudBranch> branches, string selected)
        {
            _fillingBranches = true;
            DalamudBranchSelect.ItemsSource = branches;
            DalamudBranchSelect.SelectedItem = branches.First(b => b.Track == selected);
            _fillingBranches = false;
        }

        /// <summary>
        /// Asks for a confirmation before an unstable version, and puts the previous one back if it is refused.
        /// </summary>
        private void DalamudBranch_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_fillingBranches || DalamudBranchSelect.SelectedItem is not DalamudBranch branch || branch.Track == DalamudBranches.Release)
                return;

            var answer = MessageBox.Show(
                LanguageManager.T("Parameter_View_DalamudBranch_Confirm", branch.Name),
                "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer == MessageBoxResult.Yes)
                return;

            _fillingBranches = true;
            DalamudBranchSelect.SelectedItem = e.RemovedItems.Count > 0 ? e.RemovedItems[0] : DalamudBranchSelect.Items[0];
            _fillingBranches = false;
        }

        /// <summary>
        /// Gives every character the common folder and the normal speed in MappingTheRealm, even those the player set by hand.
        /// </summary>
        private void ShareMeshes_Click(object sender, RoutedEventArgs e)
        {
            void Tell(string text, MessageBoxImage image) =>
                MessageBox.Show(text, "MultiXIVLauncher", MessageBoxButton.OK, image);

            if (CharacterLauncher.IsGameRunning())
            {
                Tell(LanguageManager.T("ShareMeshes_GameOpen"), MessageBoxImage.Warning);
                return;
            }

            var found = ConfigManager.Current.Characters
                .Select(c => (Character: c, Change: MeshSharing.Preview(SharedStorage.Layout, c.Id, SharedStorage.MainXivDir)))
                .ToList();
            var toChange = found.Where(f => f.Change.Folder || f.Change.Speed).ToList();

            string NamesOf(MeshState state) => string.Join(", ", found.Where(f => f.Change.State == state).Select(f => f.Character.Name));
            string skipped = "";
            if (NamesOf(MeshState.NeverOpened) is { Length: > 0 } neverOpened)
                skipped += "\n\n" + LanguageManager.T("ShareMeshes_NeverOpened", neverOpened);
            if (NamesOf(MeshState.Unreadable) is { Length: > 0 } unreadable)
                skipped += "\n\n" + LanguageManager.T("ShareMeshes_Unreadable", unreadable);

            if (toChange.Count == 0)
            {
                Tell(LanguageManager.T("ShareMeshes_Nothing") + skipped, MessageBoxImage.Information);
                return;
            }

            string changes = string.Join("\n", toChange.Select(f => f.Change switch
            {
                { Folder: true, Speed: true } => LanguageManager.T("ShareMeshes_Change_Both", f.Character.Name),
                { Folder: true } => LanguageManager.T("ShareMeshes_Change_Folder", f.Character.Name),
                _ => LanguageManager.T("ShareMeshes_Change_Speed", f.Character.Name)
            }));
            var answer = MessageBox.Show(LanguageManager.T("ShareMeshes_Confirm", changes) + skipped,
                "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
                return;

            var failed = new List<string>();
            foreach (var (character, _) in toChange)
            {
                try
                {
                    MeshSharing.Reset(SharedStorage.Layout, character.Id, SharedStorage.MainXivDir);
                    Logger.Info($"[Character {character.Id}] MappingTheRealm set to the common folder and the normal speed.");
                }
                catch (Exception ex)
                {
                    failed.Add(character.Name);
                    Logger.Error($"[Character {character.Id}] Settings of MappingTheRealm not changed: {ex.Message}");
                }
            }

            if (failed.Count == 0)
                Tell(LanguageManager.T("ShareMeshes_Done"), MessageBoxImage.Information);
            else
                Tell(LanguageManager.T("ShareMeshes_Failed", string.Join(", ", failed)), MessageBoxImage.Error);
        }

        /// <summary>
        /// Saves the current settings into ConfigManager, and applies the language if it changed.
        /// </summary>
        public void Save()
        {
            // Sauvegarde des valeurs dans la configuration
            ConfigManager.Current.Launcher.Path = XIVLauncherPath.Text;
            if (DalamudBranchSelect.SelectedItem is DalamudBranch branch)
            {
                ConfigManager.Current.Launcher.DalamudBranch = branch.Track;
                ConfigManager.Current.Launcher.DalamudBranchKey = branch.Key;
            }
            ConfigManager.Current.Launcher.RetiredDalamudBranch = null;
            DalamudBranchRetired.Visibility = Visibility.Collapsed;

            ConfigManager.Current.Launcher.UpdatePluginsBeforeLaunch = UpdatePluginsCheck.IsChecked == true;
            ConfigManager.Current.Launcher.ShareMeshes = ShareMeshesCheck.IsChecked == true;
            ConfigManager.Current.Launcher.CheckForUpdates = CheckForUpdatesCheck.IsChecked == true;

            if (LaunchTimeoutSelect.SelectedItem is ComboBoxItem timeout)
                ConfigManager.Current.Launcher.LaunchTimeoutSeconds = int.Parse((string)timeout.Tag);

            if (LanguageSelect.SelectedItem is ComboBoxItem selected)
                ConfigManager.Current.Launcher.Language = selected.Tag.ToString();

            // Écriture du fichier
            ConfigManager.Save();

            // Translates the open page, the menu and the header without a restart.
            if (ConfigManager.Current.Launcher.Language != LanguageManager.CurrentLanguage)
                LanguageManager.ChangeLanguage(ConfigManager.Current.Launcher.Language);
        }
    }
}
