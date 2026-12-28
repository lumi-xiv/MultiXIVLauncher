using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Models;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Updates the plugins of all characters before the first game, see <see cref="PluginUpdater"/>.
    /// </summary>
    public static class PluginUpdateService
    {
        private static readonly PluginCatalog Catalog = new PluginCatalog();

        /// <summary>
        /// Installs the updates, unless the user does not want them or a game is using the plugins. A failure never stops the launch.
        /// </summary>
        /// <param name="progress">Receives what to show while waiting.</param>
        /// <exception cref="OperationCanceledException">The user closed the waiting window.</exception>
        public static async Task BeforeFirstGameAsync(Config config, Action<string> progress, CancellationToken cancellationToken)
        {
            try
            {
                if (!config.Launcher.UpdatePluginsBeforeLaunch)
                    return;
                if (SharedStorage.IsUsedByAGame())
                {
                    Logger.Info(PluginUpdater.GameOpenMessage);
                    return;
                }

                progress(LanguageManager.T("LauncherStatus_CheckingPlugins"));
                var never = config.Characters
                    .SelectMany(c => DalamudConfigEditor.NeverUpdated(SharedStorage.Layout.CharacterDalamudConfigPath(c.Id)))
                    .ToHashSet();
                var updater = new PluginUpdater(SharedStorage.Layout, SharedStorage.Plugins, Catalog)
                {
                    GameOpen = SharedStorage.IsUsedByAGame,
                    Updating = (update, position, count) => progress(LanguageManager.T("LauncherStatus_UpdatingPlugin", update.Installed.Name, position, count)),
                    Log = Logger.Info,
                    Warn = Logger.Warn
                };
                await updater.RunAsync(ct => DalamudBranchService.UpcomingVersionAsync(config, ct), config.Launcher.TestingPlugins, never, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Logger.Error("Plugins not updated before the launch: " + ex.Message);
            }
        }
    }
}
