using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        private void CopyFromCharacter_Click(object sender, RoutedEventArgs e)
        {
            var selectWindow = new PresetEditSelectCharacterWindow
            {
                Owner = Application.Current.MainWindow
            };

            if (selectWindow.ShowDialog() == true && selectWindow.SelectedCharacter != null)
            {
                try
                {
                    ApplyChanges(); // ensure preset folder path is correct and exists

                    string sourceDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Characters", selectWindow.SelectedCharacter.Id.ToString());
                    string targetDir = currentPreset.FolderPath;

                    if (!Directory.Exists(sourceDir))
                    {
                        MessageBox.Show(LanguageManager.T("Preset_Copy_NoFolder", selectWindow.SelectedCharacter.Name),
                            LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                        return;
                    }

                    if (!Directory.Exists(targetDir))
                        Directory.CreateDirectory(targetDir);

                    CopyDirectory(sourceDir, targetDir, overwrite: true);

                    MessageBox.Show(LanguageManager.T("Preset_Copy_Done", selectWindow.SelectedCharacter.Name, currentPreset.Name),
                        LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(LanguageManager.T("Preset_Copy_Failed", ex.Message),
                        LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        /// <summary>
        /// Opens the preset folder in Windows Explorer. Creates it if it doesn't exist.
        /// </summary>
        private void OpenPresetFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ApplyChanges(); // ensures path exists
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
        private void ApplyChanges()
        {
            string newDisplayName = TxtPresetName.Text.Trim();
            if (string.IsNullOrEmpty(newDisplayName))
                return;

            string presetsBase = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Presets");

            string newPath = Path.Combine(presetsBase, FsUtil.PresetFolderName(newDisplayName));

            try
            {
                SharedStorage.Store.MovePreset(SharedStorage.Folders(ConfigManager.Current), currentPreset.FolderPath, newPath);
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
        /// Copies a folder and its content, without the folders shared by all characters.
        /// </summary>
        private static void CopyDirectory(string sourceDir, string destDir, bool overwrite)
        {
            FsUtil.CopyDirectory(sourceDir, destDir, overwrite, SharedStorage.Folders(ConfigManager.Current));
        }

        /// <summary>
        /// Returns to the presets list view and refreshes its display.
        /// </summary>
        private void GoBack_Click(object sender, RoutedEventArgs e)
        {
            ApplyChanges();                 // Update in-memory preset and filesystem
            parentView.RefreshList();       // Refresh existing list UI
            UIHelper.SetHeaderButtonsVisible(true);
            ((LauncherWindow)Application.Current.MainWindow).SetPage(parentView); // Navigate back to the SAME instance
        }
    }
}
