using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;
using MultiXIVLauncher.Services;
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher
{
    public partial class App : Application
    {
#if DEBUG
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool AllocConsole();
#endif
        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
#if DEBUG
            AllocConsole();
#endif

            ErrorManager.Initialize();
            ConfigManager.Load();
            LanguageManager.Initialize(ConfigManager.Current.Launcher.Language);

            // A shortcut that starts a character must not stop on a question.
            LaunchRequest request = CommandLine.Parse(e.Args);
            bool launchedFromCommandLine = request.Kind != LaunchKind.None || request.Error != null;

            // Files left by an older updater. Nothing depends on it.
            _ = Task.Run(() =>
            {
                try
                {
                    LegacyCleanup.Run(AppDomain.CurrentDomain.BaseDirectory);
                }
                catch { /* tried again at the next start */ }
            });

            if (!launchedFromCommandLine)
            {
                try
                {
                    if (await UpdateService.CheckAndOfferAsync())
                    {
                        Environment.Exit(0);
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Error("Update check failed: " + ex.Message);
                }

                await OfferSharedFolderMigrationAsync();
            }

            // After the merge, which moves the same folders.
            _ = Task.Run(SharedStorage.RemoveOldDalamud);

            new LauncherWindow().Show();
            Logger.Info("Application startup complete.");

            if (launchedFromCommandLine)
                await CommandLineLauncher.RunAsync(request);
        }

        /// <summary>
        /// Offers to merge the folders duplicated for each character, when there are any.
        /// </summary>
        private static async Task OfferSharedFolderMigrationAsync()
        {
            try
            {
                var config = ConfigManager.Current;
                if (!SharedStorage.NeedsMigration(config))
                    return;

                var answer = MessageBox.Show(
                    LanguageManager.T("Shared_Migration_Prompt"),
                    "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes)
                    return;

                var report = await Task.Run(() => SharedStorage.MigrateExisting(config));
                string freed = SharedStorage.FormatSize(report.Freed);
                if (report.Failed.Count == 0)
                    MessageBox.Show(LanguageManager.T("Shared_Migration_Done", freed),
                        "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
                else
                    MessageBox.Show(LanguageManager.T("Shared_Migration_Partial", string.Join("\n", report.Failed.Select(name => "- " + name)), freed),
                        "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                Logger.Error("Shared folder migration failed: " + ex.Message);
            }
        }
    }
}
