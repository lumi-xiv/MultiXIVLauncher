using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Looks for a new version of the launcher and hands it over to MultiXIVUpdater.exe, which installs it.
    /// </summary>
    public static class UpdateService
    {
        private static readonly TimeSpan SearchLimit = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Longest wait for the cleaning done at startup, or for another launcher that is downloading.
        /// </summary>
        private static readonly TimeSpan LockLimit = TimeSpan.FromSeconds(15);

        private static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

        private static readonly HttpClient Http = CreateClient();

        /// <summary>
        /// The version to offer. Kept while the user goes from page to page.
        /// </summary>
        public static LauncherRelease? Offer { get; private set; }

        public static event Action? OfferChanged;

        /// <summary>
        /// Asks GitHub for the latest version. A failure only goes to the log.
        /// </summary>
        public static async Task LookForUpdateAsync()
        {
            if (!ConfigManager.Current.Launcher.CheckForUpdates)
                return;

            try
            {
                using var limit = new CancellationTokenSource(SearchLimit);
                string answer = await Http.GetStringAsync(LauncherRelease.LatestUrl, limit.Token);
                var latest = LauncherRelease.Parse(answer, out string? problem);
                if (latest == null)
                    Logger.Warn("Update check: " + problem);
                else if (!latest.IsNewerThan(Current))
                    Logger.Info("The launcher is up to date.");
                else
                {
                    Logger.Info($"Version {latest.Version} of the launcher is available.");
                    SetOffer(latest);
                }
            }
            catch (Exception ex)
            {
                Logger.Info("Update check skipped: " + ex.Message);
            }
        }

        /// <summary>
        /// Hides the offer until the launcher is opened again.
        /// </summary>
        public static void Dismiss() => SetOffer(null);

        /// <summary>
        /// Downloads the offered version, checks it, and starts the updater.
        /// </summary>
        /// <returns>Null when the updater was started: the launcher must close. Otherwise, what to tell the user.</returns>
        public static async Task<string?> DownloadAndStartAsync()
        {
            LauncherRelease release = Offer ?? throw new InvalidOperationException("No version to install.");
            var folder = new UpdateFolder(AppDomain.CurrentDomain.BaseDirectory);
            if (!File.Exists(Path.Combine(folder.AppDir, LegacyCleanup.UpdaterExeName)))
                return LanguageManager.T("Update_Error_NoUpdater");

            try
            {
                using var limit = new CancellationTokenSource(LockLimit);
                using (await FileLock.AcquireAsync(folder.LockFile, limit.Token))
                {
                    await UpdateDownload.SaveAsync(Http, release, folder.Zip, CancellationToken.None);
                    folder.CopyUpdater(overwrite: true);
                    var command = new UpdaterCommand(UpdaterMode.Install, Environment.ProcessId, release.Sha256, release.Version, LanguageManager.CurrentLanguage);
                    Process.Start(new ProcessStartInfo(folder.Updater, command.ToArguments()))?.Dispose();
                }
                Logger.Info($"Version {release.Version} handed over to the updater.");
                return null;
            }
            catch (UpdateException ex)
            {
                Logger.Error("Update refused: " + ex.Message);
                return LanguageManager.T("Update_Error_Integrity");
            }
            catch (UnauthorizedAccessException ex)
            {
                Logger.Error("Update failed: " + ex.Message);
                return LanguageManager.T("Update_Error_Folder");
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or TimeoutException or OperationCanceledException or Win32Exception)
            {
                Logger.Error("Update failed: " + ex.Message);
                return LanguageManager.T("Update_Error_Download", ex.Message);
            }
        }

        private static void SetOffer(LauncherRelease? offer)
        {
            Offer = offer;
            OfferChanged?.Invoke();
        }

        private static HttpClient CreateClient()
        {
            // The limits are set by each request. The answer of GitHub is a few kilobytes.
            var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = 1024 * 1024 };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MultiXIVLauncher/" + Current.ToString(3));
            return http;
        }
    }
}
