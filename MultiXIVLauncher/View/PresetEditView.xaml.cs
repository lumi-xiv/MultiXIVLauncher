using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Interaction logic for the preset editor view.
    /// Renaming a preset renames its folder, so it is saved at once.
    /// </summary>
    public partial class PresetEditView : UserControl
    {
        private readonly Preset currentPreset;
        private readonly PresetsView parentView;

        public PresetEditView(Preset preset, PresetsView parent)
        {
            InitializeComponent();
            currentPreset = preset ?? throw new ArgumentNullException(nameof(preset));
            parentView = parent ?? throw new ArgumentNullException(nameof(parent));

            UIHelper.SetHeaderButtonsVisible(false);

            TxtPresetName.Text = currentPreset.Name;
        }

        /// <summary>
        /// Opens the selection window to copy configuration from an existing character.
        /// </summary>
        private async void CopyFromCharacter_Click(object sender, RoutedEventArgs e)
        {
            var selectWindow = new PresetEditSelectCharacterWindow
            {
                Owner = Application.Current.MainWindow
            };

            if (selectWindow.ShowDialog() != true || selectWindow.SelectedCharacter == null)
                return;

            // Gives the preset its folder.
            if (!ApplyChanges())
                return;

            var character = selectWindow.SelectedCharacter;
            if (!Directory.Exists(SharedStorage.Layout.CharacterRoot(character.Id)))
            {
                MessageBox.Show(LanguageManager.T("Preset_Copy_NoFolder", character.Name),
                    LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var mainWindow = (LauncherWindow)Application.Current.MainWindow;
            var overlay = mainWindow.BeginWork(LanguageManager.T("Preset_Copy_Status"));
            string? error = null;
            try
            {
                string presetDir = currentPreset.FolderPath;
                await Task.Run(() => PresetFiles.FromCharacter(SharedStorage.Layout, character.Id, presetDir));
            }
            catch (Exception ex)
            {
                error = ex.Message;
                Logger.Error($"Failed to copy character {character.Id} to preset '{currentPreset.Name}': {ex.Message}");
            }
            finally
            {
                mainWindow.EndWork(overlay);
            }

            if (error == null)
                MessageBox.Show(LanguageManager.T("Preset_Copy_Done", character.Name, currentPreset.Name),
                    LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Information);
            else
                MessageBox.Show(LanguageManager.T("Preset_Copy_Failed", error),
                    LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }

        /// <summary>
        /// Opens the preset folder in Windows Explorer. Creates it if it doesn't exist.
        /// </summary>
        private void OpenPresetFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!ApplyChanges()) // ensures path exists
                    return;
                Process.Start("explorer.exe", currentPreset.FolderPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    LanguageManager.T("Folder_Open_Failed", ex.Message),
                    LanguageManager.T("Message_Title_Error"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Error
                );
            }
        }

        /// <summary>
        /// Applies changes to the preset: update name and RENAME folder if needed.
        /// </summary>
        /// <returns>False when the name is taken. The user was told.</returns>
        private bool ApplyChanges()
        {
            string newDisplayName = TxtPresetName.Text.Trim();
            if (string.IsNullOrEmpty(newDisplayName))
                return true;

            if (!SharedStorage.IsPresetNameFree(newDisplayName, currentPreset, parentView.AllPresets))
            {
                MessageBox.Show(LanguageManager.T("Preset_Name_Taken", newDisplayName),
                    LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            string newPath = Path.Combine(SharedStorage.Layout.PresetsDir, FsUtil.PresetFolderName(newDisplayName));

            try
            {
                SharedStorage.Store.MovePreset(SharedStorage.Folders(ConfigManager.Current), currentPreset.FolderPath, newPath,
                    SharedStorage.SharesPresetFolder(currentPreset, parentView.AllPresets));
            }
            catch (Exception ex)
            {
                // The preset keeps its old folder, and saving the presets tries again.
                Logger.Error($"Error renaming the folder of preset '{currentPreset.Name}': {ex.Message}");
                MessageBox.Show(LanguageManager.T("Preset_Rename_Failed", ex.Message), LanguageManager.T("Message_Title_Error"),
                    MessageBoxButton.OK, MessageBoxImage.Error);
                newPath = currentPreset.FolderPath;
            }

            // Update model (in-memory)
            currentPreset.Name = newDisplayName;
            currentPreset.FolderPath = newPath;

            // The folder is already renamed: the configuration must follow, even if the page is left without saving.
            var saved = ConfigManager.Current.Presets.FirstOrDefault(p => p.Id == currentPreset.Id);
            if (saved != null && (saved.Name != currentPreset.Name || saved.FolderPath != currentPreset.FolderPath))
            {
                saved.Name = currentPreset.Name;
                saved.FolderPath = currentPreset.FolderPath;
                ConfigManager.Save();
            }
            return true;
        }

        private void DownloadPreset_Click(object sender, RoutedEventArgs e)
        {
            var downloadWindow = new PresetDownloadWindow(currentPreset)
            {
                Owner = Application.Current.MainWindow
            };
            downloadWindow.ShowDialog();
        }

        /// <summary>
        /// Returns to the presets list view and refreshes its display.
        /// </summary>
        private void GoBack_Click(object sender, RoutedEventArgs e)
        {
            if (!ApplyChanges())            // Update in-memory preset and filesystem
                return;
            parentView.RefreshList();       // Refresh existing list UI
            UIHelper.SetHeaderButtonsVisible(true);
            ((LauncherWindow)Application.Current.MainWindow).SetPage(parentView); // Navigate back to the SAME instance
        }
    }
}
