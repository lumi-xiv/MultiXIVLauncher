using MultiXIVLauncher.Core.Update;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Offers a new version of the launcher and hands it over to MultiXIVUpdater.exe, which installs it.
    /// </summary>
    public static class UpdateService
    {
        /// <summary>
        /// Address of the file that describes the latest version. Empty: updates are off.
        /// It must point to our own releases. The address used by 3.0.2 offers the original launcher,
        /// which would replace this one.
        /// </summary>
        private static readonly string ManifestUrl = "";

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

        /// <summary>
        /// Looks for a new version, asks before installing it, then downloads and checks it.
        /// </summary>
        /// <returns>True when the updater was started: the launcher must close at once.</returns>
        public static async Task<bool> CheckAndOfferAsync()
        {
            if (string.IsNullOrEmpty(ManifestUrl))
                return false;

            UpdateManifest? manifest;
            try
            {
                manifest = UpdateManifest.Parse(await Http.GetStringAsync(ManifestUrl));
            }
            catch (Exception ex)
            {
                Logger.Info("Update check skipped: " + ex.Message);
                return false;
            }

            Version local = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
            if (manifest == null || !UpdateManifest.IsNewer(local, manifest.Version))
                return false;

            if (string.IsNullOrWhiteSpace(manifest.Sha256)
                || !Uri.TryCreate(manifest.Url, UriKind.Absolute, out var zipUrl)
                || zipUrl.Scheme != Uri.UriSchemeHttps)
            {
                Logger.Warn("Update ignored: manifest has no SHA-256 or no HTTPS url.");
                return false;
            }

            string title = LanguageManager.T("Update_Title");
            var answer = MessageBox.Show(
                string.Format(LanguageManager.T("Update_Prompt"), manifest.Version, manifest.ReleaseNotes),
                title, MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (answer != MessageBoxResult.Yes)
                return false;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string updaterExe = Path.Combine(baseDir, LegacyCleanup.UpdaterExeName);
            if (!File.Exists(updaterExe))
            {
                MessageBox.Show(LanguageManager.T("Update_Error_NoUpdater"), title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            string zipPath = Path.Combine(Path.GetTempPath(), "MultiXIVLauncher.update.zip");
            try
            {
                using var response = await Http.GetAsync(zipUrl, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                await using var file = File.Create(zipPath);
                await response.Content.CopyToAsync(file);
            }
            catch (Exception ex)
            {
                Logger.Error("Update download failed: " + ex.Message);
                MessageBox.Show(ex.Message, title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            if (!await UpdateApplier.VerifySha256Async(zipPath, manifest.Sha256))
            {
                File.Delete(zipPath);
                MessageBox.Show(LanguageManager.T("Update_Error_Integrity"), title, MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            Logger.Info("Launching updater for version " + manifest.Version + ".");
            Process.Start(new ProcessStartInfo(updaterExe)
            {
                UseShellExecute = true,
                ArgumentList =
                {
                    Environment.ProcessId.ToString(),
                    baseDir.TrimEnd('\\'),
                    zipPath,
                    Path.Combine(baseDir, "MultiXIVLauncher.exe"),
                    manifest.Sha256,
                    "--lang=" + LanguageManager.CurrentLanguage
                }
            });
            return true;
        }
    }
}
