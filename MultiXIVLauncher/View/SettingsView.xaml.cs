using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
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
        /// Initializes a new instance of the <see cref="SettingsView"/> class
        /// and sets the header content.
        /// </summary>
        public SettingsView()
        {
            InitializeComponent();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader());

            // Chargement initial des données depuis la config
            XIVLauncherPath.Text = ConfigManager.Current.Launcher.Path;
            DalamudBetaKey.Text = ConfigManager.Current.Launcher.DalamudBetaKey;
            DalamudBetaKind.Text = ConfigManager.Current.Launcher.DalamudBetaKind;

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
        /// Saves the current settings into ConfigManager, and applies the language if it changed.
        /// </summary>
        public void Save()
        {
            // Sauvegarde des valeurs dans la configuration
            ConfigManager.Current.Launcher.Path = XIVLauncherPath.Text;
            ConfigManager.Current.Launcher.DalamudBetaKey = DalamudBetaKey.Text;
            ConfigManager.Current.Launcher.DalamudBetaKind = DalamudBetaKind.Text;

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
