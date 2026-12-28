using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Core.Update;
using MultiXIVLauncher.Services;
using System;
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
                    "Des dossiers volumineux (runtime, assets Dalamud, plugins…) sont dupliqués pour chaque personnage.\n\n" +
                    "Les regrouper en un seul exemplaire partagé pour libérer de l'espace disque ?\n" +
                    "(Ferme le jeu et XIVLauncher avant de continuer. Les plugins de chaque personnage sont fusionnés dans le stock commun ; " +
                    "les configurations et l'état activé/désactivé de chacun sont conservés.)",
                    "MultiXIVLauncher", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes)
                    return;

                long freed = await Task.Run(() => SharedStorage.MigrateExisting(config));
                MessageBox.Show("Terminé. Espace libéré : " + SharedStorage.FormatSize(freed) + ".",
                    "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Logger.Error("Shared folder migration failed: " + ex.Message);
            }
        }
    }
}
