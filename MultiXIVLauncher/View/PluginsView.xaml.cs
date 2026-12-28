using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils.Interfaces;
using MultiXIVLauncher.View.Headers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Installs, updates and removes the plugins shared by all characters.
    /// </summary>
    public partial class PluginsView : UserControl, ISavableView
    {
        /// <summary>
        /// One line of the installed plugins.
        /// </summary>
        private sealed record InstalledItem(string InternalName, string Name, string Version, string ButtonText);

        /// <summary>
        /// One line of the plugins offered by the repository.
        /// </summary>
        private sealed record AvailableItem(RemotePlugin Remote, string Title, string Subtitle, string ButtonText, bool CanInstall);

        private readonly PluginCatalog _catalog = new();
        private List<RemotePlugin> _remote = new();
        private bool _busy;

        /// <summary>
        /// True during an installation. A list that finishes loading meanwhile must not allow a second one.
        /// </summary>
        private bool _installing;

        public PluginsView()
        {
            InitializeComponent();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader());

            CmbRepo.Items.Add(PluginCatalog.OfficialRepoUrl);
            foreach (string repo in ConfigManager.Current.Launcher.PluginRepos)
                CmbRepo.Items.Add(repo);

            // Loads the plugins of the repository.
            CmbRepo.SelectedIndex = 0;
        }

        private string CurrentRepo => CmbRepo.SelectedItem as string ?? PluginCatalog.OfficialRepoUrl;

        /// <summary>
        /// Everything on this page is applied at once; the header still offers to save.
        /// </summary>
        public void Save()
        {
            ConfigManager.Save();
        }

        private void SetBusy(bool busy, string? status = null)
        {
            _busy = busy;
            Busy.Visibility = busy || _installing ? Visibility.Visible : Visibility.Collapsed;
            if (status != null)
                StatusText.Text = status;
        }

        /// <summary>
        /// Downloads the plugin list of the selected repository.
        /// </summary>
        private async Task LoadRemoteAsync()
        {
            string repo = CurrentRepo;

            // Added before https was required.
            if (!PluginCatalog.IsSecureUrl(repo))
            {
                _remote = new List<RemotePlugin>();
                SetBusy(false, LanguageManager.T("Plugins_Repo_NotHttps"));
                RefreshLists();
                return;
            }

            SetBusy(true, LanguageManager.T("Plugins_Status_Loading"));
            try
            {
                var plugins = await _catalog.FetchAsync(repo);
                // Another repository was selected in the meantime: its own answer fills the page.
                if (repo != CurrentRepo)
                    return;
                _remote = plugins.ToList();
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Loaded"), _remote.Count));
            }
            catch (Exception ex)
            {
                Logger.Error("Plugin repo fetch failed: " + ex.Message);
                if (repo != CurrentRepo)
                    return;
                _remote = new List<RemotePlugin>();
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Error"), ex.Message));
            }

            RefreshLists();
        }

        /// <summary>
        /// Fills both lists again, with the search text applied to the available plugins.
        /// </summary>
        private void RefreshLists()
        {
            IReadOnlyList<InstalledPlugin> installed = SharedStorage.Plugins.ListInstalled();
            InstalledList.ItemsSource = installed
                .Select(p => new InstalledItem(p.InternalName, p.Name, p.Version, LanguageManager.T("Plugins_Button_Uninstall")))
                .ToList();

            var installedByName = installed.ToDictionary(p => p.InternalName, StringComparer.Ordinal);
            string filter = TxtSearch.Text?.Trim() ?? "";
            AvailableList.ItemsSource = _remote
                .Where(p => Matches(p, filter))
                .Select(p => ToItem(p, installedByName))
                .ToList();
        }

        private static bool Matches(RemotePlugin plugin, string filter)
        {
            return filter.Length == 0
                || plugin.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || plugin.InternalName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || (plugin.Punchline?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        /// <summary>
        /// Chooses the button of a plugin: install, update, or a tick when it is up to date.
        /// </summary>
        private static AvailableItem ToItem(RemotePlugin plugin, Dictionary<string, InstalledPlugin> installedByName)
        {
            string subtitle = string.Join(" • ", new[] { plugin.Version, plugin.Author, plugin.Punchline }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

            if (!installedByName.TryGetValue(plugin.InternalName, out var installed))
                return new AvailableItem(plugin, plugin.Name, subtitle, LanguageManager.T("Plugins_Button_Install"), true);

            bool newer = Version.TryParse(installed.Version, out var current)
                && Version.TryParse(plugin.Version, out var offered)
                && offered > current;
            return new AvailableItem(plugin, plugin.Name, subtitle, newer ? LanguageManager.T("Plugins_Button_Update") : "✓", newer);
        }

        private async void CmbRepo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CmbRepo.SelectedItem != null)
                await LoadRemoteAsync();
        }

        private async void Refresh_Click(object sender, RoutedEventArgs e)
        {
            await LoadRemoteAsync();
        }

        private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (IsLoaded || _remote.Count > 0)
                RefreshLists();
        }

        /// <summary>
        /// Adds a third-party repository and selects it.
        /// </summary>
        private void AddRepo_Click(object sender, RoutedEventArgs e)
        {
            string url = TxtNewRepo.Text?.Trim() ?? "";
            if (url.Length == 0)
                return;
            if (!PluginCatalog.IsSecureUrl(url))
            {
                StatusText.Text = LanguageManager.T("Plugins_Repo_NotHttps");
                return;
            }

            if (!CmbRepo.Items.Contains(url))
            {
                ConfigManager.Current.Launcher.PluginRepos = ConfigManager.Current.Launcher.PluginRepos.Append(url).ToArray();
                ConfigManager.Save();
                CmbRepo.Items.Add(url);
            }

            TxtNewRepo.Text = "";
            CmbRepo.SelectedItem = url;
        }

        /// <summary>
        /// Installs or updates a plugin for all characters.
        /// </summary>
        private async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _installing || (sender as FrameworkElement)?.DataContext is not AvailableItem item)
                return;

            RemotePlugin plugin = item.Remote;
            _installing = true;
            SetBusy(true, string.Format(LanguageManager.T("Plugins_Status_Installing"), plugin.Name));
            try
            {
                using MemoryStream zip = await _catalog.DownloadAsync(plugin);
                await Task.Run(() => SharedStorage.Plugins.InstallFromZip(zip, plugin));
                _installing = false;
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Installed"), plugin.Name));
                Logger.Info("Plugin installed: " + plugin.InternalName + " " + plugin.Version);
            }
            catch (Exception ex)
            {
                _installing = false;
                Logger.Error("Plugin install failed (" + plugin.InternalName + "): " + ex.Message);
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Error"), ex.Message));
            }

            RefreshLists();
        }

        /// <summary>
        /// Removes a plugin for all characters, after confirmation.
        /// </summary>
        private void Uninstall_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _installing || (sender as FrameworkElement)?.DataContext is not InstalledItem item)
                return;

            var answer = MessageBox.Show(
                string.Format(LanguageManager.T("Plugins_Confirm_Uninstall"), item.Name),
                "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes)
                return;

            try
            {
                SharedStorage.Plugins.Uninstall(item.InternalName);
                StatusText.Text = "";
            }
            catch (Exception ex)
            {
                Logger.Error("Plugin uninstall failed (" + item.InternalName + "): " + ex.Message);
                StatusText.Text = string.Format(LanguageManager.T("Plugins_Status_Error"), ex.Message);
            }

            RefreshLists();
        }
    }
}
