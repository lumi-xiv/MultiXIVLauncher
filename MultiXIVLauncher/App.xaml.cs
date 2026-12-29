using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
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
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            if (InterruptedUpdate.StartRepair())
            {
                Shutdown();
                return;
            }
            Start(e.Args);
        }

        /// <summary>
        /// Everything else. Kept apart so that Core is not loaded before <see cref="InterruptedUpdate"/> has looked.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private async void Start(string[] args)
        {
#if DEBUG
            AllocConsole();
#endif

            ErrorManager.Initialize();
            if (!LoadConfig())
            {
                Shutdown(1);
                return;
            }

            // A shortcut that starts a character must not stop on a question.
            LaunchRequest request = CommandLine.Parse(args);
            bool launchedFromCommandLine = request.Kind != LaunchKind.None || request.Error != null;

            // Files left by an update, or by an older updater. Nothing depends on it.
            _ = Task.Run(async () =>
            {
                try
                {
                    string appDir = AppDomain.CurrentDomain.BaseDirectory;
                    LegacyCleanup.Run(appDir);
                    // The updater closes a few seconds after it opened the launcher.
                    await new UpdateFolder(appDir).CleanUpAsync(TimeSpan.FromSeconds(10));
                }
                catch { /* tried again at the next start */ }
            });

            if (!launchedFromCommandLine)
                await OfferSharedFolderMigrationAsync();

            // After the merge, which moves the same folders.
            _ = Task.Run(SharedStorage.RemoveOldDalamud);

            new LauncherWindow().Show();
            Logger.Info("Application startup complete.");

            if (launchedFromCommandLine)
                await CommandLineLauncher.RunAsync(request);
            else
                await UpdateService.LookForUpdateAsync();
        }

        /// <summary>
        /// Loads the configuration, its language and its theme, and tells the user when the file was damaged.
        /// </summary>
        /// <returns>False when the file cannot be opened: starting without it would erase it at the next save.</returns>
        private static bool LoadConfig()
        {
            ConfigLoad<Config> load;
            try
            {
                load = ConfigManager.Load();
            }
            catch (Exception ex)
            {
                Logger.Error("The configuration file cannot be opened: " + ex.Message);
                MessageBox.Show(LanguageManager.T("Config_Unreadable", ex.Message), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            LanguageManager.Initialize(ConfigManager.Current.Launcher.Language);
            ThemeService.ShowActive();
            if (load.Origin == ConfigOrigin.Backup)
                MessageBox.Show(LanguageManager.T("Config_Restored", load.BackupDate, Path.GetFileName(load.BrokenCopy)), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
            else if (load.Origin == ConfigOrigin.Lost)
                MessageBox.Show(LanguageManager.T("Config_Lost", Path.GetFileName(load.BrokenCopy)), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Error);
            return true;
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
