using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils.Interfaces;
using MultiXIVLauncher.View.Headers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
        /// One line of the plugins offered by the repositories.
        /// </summary>
        private sealed record AvailableItem(RemotePlugin Listed, PluginOffer Offer, string Subtitle, string ButtonText)
        {
            public string Title => Listed.Name;

            public bool CanInstall => Offer.Action is PluginAction.Install or PluginAction.Update or PluginAction.ReturnToNormal;

            public bool TestingChosen => Offer.TestingChosen;

            public string TestingText => LanguageManager.T("Plugins_Check_Testing");

            public Visibility TestingVisibility => Offer.ShowTestingChoice ? Visibility.Visible : Visibility.Collapsed;
        }

        private readonly PluginCatalog _catalog = new();
        private List<RemotePlugin> _remote = new();
        private ObservableCollection<AvailableItem> _available = new();
        private bool _busy;

        /// <summary>
        /// True when the list comes from several repositories: each line then tells its own.
        /// </summary>
        private bool _severalRepos;

        /// <summary>
        /// Shorter than for a single repository: one that is down must not hold the others back.
        /// </summary>
        private static readonly TimeSpan RepoLimit = TimeSpan.FromSeconds(15);

        /// <summary>
        /// True during an installation. A list that finishes loading meanwhile must not allow a second one,
        /// nor does leaving the page and opening it again.
        /// </summary>
        private static bool _installing;

        /// <summary>
        /// Tells the page that is open now, when the installation was started from a previous one.
        /// </summary>
        private static event Action? InstallationEnded;

        public PluginsView()
        {
            InitializeComponent();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader());

            CmbRepo.Items.Add(LanguageManager.T("Plugins_Repo_All"));
            foreach (string repo in PluginCatalog.Repositories(ConfigManager.Current.Launcher.PluginRepos, SharedStorage.Plugins.ListInstalled()))
                CmbRepo.Items.Add(repo);

            Loaded += (s, e) => InstallationEnded += ShowInstallationEnded;
            Unloaded += (s, e) => InstallationEnded -= ShowInstallationEnded;

            // Loads the plugins of every repository.
            CmbRepo.SelectedIndex = 0;
        }

        /// <summary>
        /// Address of the selected repository, or null for all of them.
        /// </summary>
        private string? CurrentRepo => CmbRepo.SelectedIndex > 0 ? (string)CmbRepo.SelectedItem : null;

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
        /// Downloads the plugin list of the selected repository, or of all of them.
        /// </summary>
        private async Task LoadRemoteAsync()
        {
            string? repo = CurrentRepo;

            // Added before https was required.
            if (repo != null && !PluginCatalog.IsSecureUrl(repo))
            {
                _remote = new List<RemotePlugin>();
                SetBusy(false, LanguageManager.T("Plugins_Repo_NotHttps"));
                RefreshLists();
                return;
            }

            SetBusy(true, LanguageManager.T("Plugins_Status_Loading"));
            try
            {
                IReadOnlyList<RepositoryAnswer> answers = repo != null
                    ? [new RepositoryAnswer(repo, await _catalog.FetchAsync(repo), null)]
                    : await AllRepositories.FetchAsync(_catalog, CmbRepo.Items.Cast<string>().Skip(1).ToList(), RepoLimit);
                // Another repository was selected in the meantime: its own answer fills the page.
                if (repo != CurrentRepo)
                    return;

                var dalamud = DalamudApi.Installed(SharedStorage.Layout);
                var installed = InstalledByName(SharedStorage.Plugins.ListInstalled());
                _severalRepos = repo == null;
                _remote = (repo != null ? answers[0].Plugins : AllRepositories.Merge(answers, installed.Values, dalamud?.Level)).ToList();

                int incompatible = _remote.Count(p => OfferFor(p, installed, dalamud?.Level).Action == PluginAction.Incompatible);
                string status = incompatible == 0
                    ? LanguageManager.T("Plugins_Status_Loaded", _remote.Count)
                    : LanguageManager.T("Plugins_Status_LoadedSome", _remote.Count - incompatible, incompatible);
                // The level is the one of the last launch: with another version chosen since then, it says nothing about the next one.
                if (dalamud?.Track != null && dalamud.Track != ConfigManager.Current.Launcher.DalamudBranch)
                    status += "\n" + LanguageManager.T("Plugins_Status_OtherDalamud");

                var silent = answers.Where(a => a.Error != null).ToList();
                foreach (RepositoryAnswer answer in silent)
                    Logger.Error($"Plugin repo fetch failed ({answer.Url}): {answer.Error}");
                if (silent.Count > 0)
                    status += "\n" + LanguageManager.T("Plugins_Status_NoAnswer", string.Join(", ", silent.Select(a => RepoName(a.Url))));
                SetBusy(false, status);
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
            int? dalamud = DalamudApi.InstalledLevel(SharedStorage.Layout);
            InstalledList.ItemsSource = installed
                .Select(p => new InstalledItem(p.InternalName, p.Name, WithNotes(p.Version, p.IsTesting, p.DalamudApiLevel, dalamud), LanguageManager.T("Plugins_Button_Uninstall")))
                .ToList();

            var installedByName = InstalledByName(installed);
            string filter = TxtSearch.Text?.Trim() ?? "";
            _available = new ObservableCollection<AvailableItem>(_remote
                .Where(p => Matches(p, filter))
                .Select(p => ToItem(p, installedByName, dalamud)));
            AvailableList.ItemsSource = _available;
        }

        private static Dictionary<string, InstalledPlugin> InstalledByName(IReadOnlyList<InstalledPlugin> installed)
        {
            return installed.ToDictionary(p => p.InternalName, StringComparer.Ordinal);
        }

        private static bool Matches(RemotePlugin plugin, string filter)
        {
            return filter.Length == 0
                || plugin.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || plugin.InternalName.Contains(filter, StringComparison.OrdinalIgnoreCase)
                || (plugin.Punchline?.Contains(filter, StringComparison.OrdinalIgnoreCase) ?? false);
        }

        /// <summary>
        /// Adds to a version that it is a testing one, and that Dalamud will not load this plugin, when that is the case.
        /// </summary>
        private static string WithNotes(string version, bool testing, int pluginLevel, int? dalamud)
        {
            if (testing)
                version = LanguageManager.T("Plugins_Version_Testing", version);
            return DalamudApi.CanLoad(pluginLevel, dalamud)
                ? version
                : version + " • " + LanguageManager.T("Plugins_Api_Mismatch", pluginLevel, dalamud!);
        }

        private static PluginOffer OfferFor(RemotePlugin plugin, Dictionary<string, InstalledPlugin> installedByName, int? dalamud)
        {
            bool? choice = ConfigManager.Current.Launcher.TestingPlugins.TryGetValue(plugin.InternalName, out bool testing) ? testing : null;
            return PluginOffer.For(plugin, installedByName.GetValueOrDefault(plugin.InternalName), choice, dalamud);
        }

        private static string RepoName(string url)
        {
            return url == PluginCatalog.OfficialRepoUrl ? LanguageManager.T("Plugins_Repo_Official") : AllRepositories.ShortName(url);
        }

        private AvailableItem ToItem(RemotePlugin plugin, Dictionary<string, InstalledPlugin> installedByName, int? dalamud)
        {
            PluginOffer offer = OfferFor(plugin, installedByName, dalamud);
            RemotePlugin release = offer.Release;
            // "Testing only" says it already: no need to mark the version too.
            string subtitle = string.Join(" • ", new[]
                {
                    WithNotes(release.Version, release.IsTesting && !plugin.IsTestingExclusive, release.DalamudApiLevel, dalamud),
                    plugin.IsTestingExclusive ? LanguageManager.T("Plugins_TestingOnly") : null,
                    _severalRepos ? RepoName(plugin.RepoUrl) : null,
                    plugin.Author,
                    plugin.Punchline
                }
                .Where(part => !string.IsNullOrWhiteSpace(part)));

            string button = offer.Action switch
            {
                PluginAction.Install => LanguageManager.T("Plugins_Button_Install"),
                PluginAction.Update => LanguageManager.T("Plugins_Button_Update"),
                PluginAction.ReturnToNormal => LanguageManager.T("Plugins_Button_Normal"),
                PluginAction.Incompatible => LanguageManager.T("Plugins_Button_Incompatible"),
                _ => "✓"
            };
            return new AvailableItem(plugin, offer, subtitle, button);
        }

        /// <summary>
        /// Chooses the testing version of a plugin, or gives it up. Nothing is installed: the version offered changes.
        /// </summary>
        private void Testing_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not AvailableItem item)
                return;

            if (!_busy && !_installing)
            {
                ConfigManager.Current.Launcher.TestingPlugins[item.Listed.InternalName] = !item.TestingChosen;
                ConfigManager.Save();
            }

            // Only this line is made again: filling the whole list would scroll back to its top.
            int index = _available.IndexOf(item);
            if (index >= 0)
                _available[index] = ToItem(item.Listed, InstalledByName(SharedStorage.Plugins.ListInstalled()), DalamudApi.InstalledLevel(SharedStorage.Layout));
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

            // One listed for an installed plugin is saved too: it stays when the plugin is removed.
            if (url != PluginCatalog.OfficialRepoUrl && !ConfigManager.Current.Launcher.PluginRepos.Contains(url))
            {
                ConfigManager.Current.Launcher.PluginRepos = ConfigManager.Current.Launcher.PluginRepos.Append(url).ToArray();
                ConfigManager.Save();
            }
            if (!CmbRepo.Items.Contains(url))
                CmbRepo.Items.Add(url);

            TxtNewRepo.Text = "";
            CmbRepo.SelectedItem = url;
        }

        /// <summary>
        /// Installs or updates a plugin for all characters, or goes back to its normal version.
        /// </summary>
        private async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || _installing || (sender as FrameworkElement)?.DataContext is not AvailableItem item)
                return;

            RemotePlugin plugin = item.Offer.Release;
            bool backToNormal = item.Offer.Action == PluginAction.ReturnToNormal;
            if (backToNormal && !ConfirmBackToNormal(plugin))
                return;

            _installing = true;
            SetBusy(true, string.Format(LanguageManager.T("Plugins_Status_Installing"), plugin.Name));
            try
            {
                using MemoryStream zip = await _catalog.DownloadAsync(plugin);
                // A game may have been started during the download.
                if (backToNormal && CharacterLauncher.IsGameRunning())
                    throw new IOException(LanguageManager.T("Plugins_Normal_GameOpen"));
                await Task.Run(() => backToNormal
                    ? SharedStorage.Plugins.ReturnToNormal(zip, plugin)
                    : SharedStorage.Plugins.InstallFromZip(zip, plugin));

                // Remembered as Dalamud does, or a plugin that only exists for testing would never be updated in game.
                if (plugin.IsTesting)
                {
                    ConfigManager.Current.Launcher.TestingPlugins[plugin.InternalName] = true;
                    ConfigManager.Save();
                }
                _installing = false;
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Installed"), plugin.Name));
                Logger.Info("Plugin installed: " + plugin.InternalName + " " + plugin.Version + (plugin.IsTesting ? " (testing)" : ""));
            }
            catch (Exception ex)
            {
                _installing = false;
                Logger.Error("Plugin install failed (" + plugin.InternalName + "): " + ex.Message);
                SetBusy(false, string.Format(LanguageManager.T("Plugins_Status_Error"), ex.Message));
            }

            RefreshLists();
            if (!IsLoaded)
                InstallationEnded?.Invoke();
        }

        private void ShowInstallationEnded()
        {
            SetBusy(_busy);
            RefreshLists();
        }

        /// <summary>
        /// Refused while a game is open, since it uses the files to remove; confirmed because of the settings of the plugin.
        /// </summary>
        private bool ConfirmBackToNormal(RemotePlugin plugin)
        {
            if (CharacterLauncher.IsGameRunning())
            {
                StatusText.Text = LanguageManager.T("Plugins_Normal_GameOpen");
                return false;
            }

            return MessageBox.Show(
                LanguageManager.T("Plugins_Confirm_Normal", plugin.Name),
                "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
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
