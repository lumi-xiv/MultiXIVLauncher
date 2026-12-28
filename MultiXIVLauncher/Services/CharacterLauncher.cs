using MultiXIVLauncher.Core.Overrides;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.View;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher.Services
{
    public static class CharacterLauncher
    {
        private static readonly string[] GameProcessNames = { "ffxiv_dx11", "ffxiv" };

        /// <summary>
        /// Checks that XIVLauncher is where the settings say, and tells the user when it is not.
        /// </summary>
        /// <returns>False when nothing can be launched.</returns>
        public static bool CheckXivLauncherPath(Config config, Window owner)
        {
            if (File.Exists(config.Launcher.Path))
                return true;

            Logger.Warn($"Nothing launched: XIVLauncher not found at '{config.Launcher.Path}'.");
            MessageBox.Show(owner, Properties.Resources.XIVLauncherNotFoundException,
                "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        /// <summary>
        /// Lance XIVLauncher dans un environnement "profil personnage" et attend l'apparition du process FFXIV.
        /// Option B: la fermeture de la LoadingWindow annule le lancement via CancellationToken.
        /// </summary>
        public static async Task LaunchCharacterAsync(
            Character character,
            Config config,
            Window ownerWindow,                // ex: MainWindow
            CancellationToken cancellationToken = default)
        {
            if (ownerWindow == null) throw new ArgumentNullException(nameof(ownerWindow));
            if (character == null) throw new ArgumentNullException(nameof(character));

            if (config?.Launcher?.Path == null || !File.Exists(config.Launcher.Path))
                throw new FileNotFoundException(Properties.Resources.XIVLauncherNotFoundException);

            // Racine = dossier de l’application (exigence V2)
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string charRoot = Path.Combine(baseDir, "Characters", character.Id.ToString());
            string appDataDir = Path.Combine(charRoot, "AppData");
            string documentsDir = Path.Combine(charRoot, "Documents");
            string ffxivDocs = Path.Combine(documentsDir, "My Games", "FINAL FANTASY XIV - A Realm Reborn");

            Directory.CreateDirectory(appDataDir);
            Directory.CreateDirectory(ffxivDocs);

            // Shared folders: missing or wrong links are created again before every launch.
            try
            {
                var links = SharedStorage.Store.EnsureLinks(SharedStorage.Folders(config), character.Id);
                var repaired = links.Where(link => link.State == LinkState.Repaired).Select(link => link.Folder).ToList();
                var notMigrated = links.Where(link => link.State == LinkState.NeedsMigration).Select(link => link.Folder).ToList();

                if (repaired.Count > 0)
                    Logger.Info($"Links to another or missing folder made again for character {character.Id}: {string.Join(", ", repaired)}");
                if (notMigrated.Count > 0)
                    Logger.Warn($"Duplicated folders not merged yet for character {character.Id}: {string.Join(", ", notMigrated)}");
            }
            catch (Exception ex)
            {
                Logger.Error("Shared folder linking failed (the game starts with local folders): " + ex.Message);
            }

            // Plugin lists and settings of the character and of its groups.
            try
            {
                var settings = SharedStorage.BuildSettings(character, config);
                foreach (string step in LaunchPreparer.Prepare(SharedStorage.Layout, SharedStorage.Plugins, settings, config.Launcher.TestingPlugins))
                    Logger.Info($"[Character {character.Id}] {step}");
            }
            catch (Exception ex)
            {
                Logger.Error("Applying plugin lists / configs failed (the game starts without them): " + ex.Message);
            }

            // Baseline: PIDs des jeux déjà présents pour les exclure.
            var baseline = SnapshotGamePids();

            var psi = new ProcessStartInfo
            {
                FileName = config.Launcher.Path,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(config.Launcher.Path) ?? baseDir
            };

            // Variables d’environnement pour "sandboxer" le profil
            psi.EnvironmentVariables["USERPROFILE"] = charRoot;
            psi.EnvironmentVariables["HOMEPATH"] = charRoot;
            psi.EnvironmentVariables["HOMEDRIVE"] = Path.GetPathRoot(charRoot) ?? "C:\\";
            psi.EnvironmentVariables["APPDATA"] = appDataDir;
            psi.EnvironmentVariables["LOCALAPPDATA"] = appDataDir;
            psi.EnvironmentVariables["DOCUMENTS"] = documentsDir;

            ToggleInteractivity(ownerWindow, false);

            LoadingWindow loading = null;
            CancellationTokenSource cts = null;
            try
            {
                // Token combiné : annulation externe + annulation via fermeture de la LoadingWindow
                cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                var effectiveToken = cts.Token;

                loading = new LoadingWindow { Owner = ownerWindow, CancellationSource = cts };
                loading.Show();

                // Version of Dalamud chosen in the settings.
                foreach (string option in await DalamudBranchService.LaunchOptionsAsync(config, character.Id, effectiveToken))
                    psi.ArgumentList.Add(option);

                // Lancement de XIVLauncher
                var launcher = Process.Start(psi);
                if (launcher == null)
                    throw new InvalidOperationException(LanguageManager.T("Launch_Error_Start"));

                var effectiveTimeout = config.Launcher.LaunchTimeout;

                // Attend l’apparition d’un NOUVEAU process FFXIV (dx11 ou non)
                var gameProc = await WaitForGameStartAsync(
                    baseline,
                    effectiveTimeout,
                    character.Name,
                    progress: title => loading.SetStatus(title),
                    cancellationToken: effectiveToken);

                // Enregistrer le process pour usage ultérieur (si tu utilises la registry)
                CharacterProcessRegistry.Track(character.Id.ToString(), gameProc);

                // Optionnel : attendre la fenêtre principale du jeu
                // await CharacterLaunchMonitor.WaitForFFXIVWindowAsync(gameProc.Id, loading, effectiveToken);
            }
            catch (OperationCanceledException)
            {
                MessageBox.Show(Properties.Resources.ActionCanceled, Properties.Resources.MonitoringError,
                                MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    string.Format(Properties.Resources.MonitoringErrorMessage, ex.Message),
                    Properties.Resources.MonitoringError,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                try { loading?.Close(); } catch { /* ignore */ }
                ToggleInteractivity(ownerWindow, true);
                cts?.Dispose();
            }
        }

        /// <summary>
        /// Attend l’apparition d’un nouveau process FFXIV par rapport à une baseline de PIDs.
        /// </summary>
        private static async Task<Process> WaitForGameStartAsync(
            HashSet<int> baselinePids,
            TimeSpan timeout,
            string characterName,
            Action<string> progress = null,
            CancellationToken cancellationToken = default)
        {
            var clock = new LaunchClock(timeout);
            long lastCheck = Stopwatch.GetTimestamp();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Cherche un nouveau process du jeu non présent dans la baseline
                var current = GameProcessNames
                    .SelectMany(Process.GetProcessesByName)
                    .Where(p => !baselinePids.Contains(p.Id))
                    .ToList();

                // Optionnel: filtrer ceux qui ont un MainWindowHandle non nul (indique une fenêtre créée)
                var candidate = current.FirstOrDefault(p =>
                {
                    try { return p.MainWindowHandle != IntPtr.Zero || !p.HasExited; } catch { return false; }
                });

                if (candidate != null)
                    return candidate;

                // The time spent waiting for the one-time code is not counted.
                long now = Stopwatch.GetTimestamp();
                bool codeAwaited = OneTimeCode.IsAwaited();
                clock.Add(Stopwatch.GetElapsedTime(lastCheck, now), codeAwaited);
                lastCheck = now;

                if (clock.Expired)
                    throw new TimeoutException(LanguageManager.T("Launch_Error_Timeout"));

                progress?.Invoke(codeAwaited
                    ? LanguageManager.T("LauncherStatus_WaitingForCode", characterName)
                    : Properties.Resources.LauncherStatus_WaitingForGame);
                await Task.Delay(1500, cancellationToken);
            }
        }

        /// <summary>
        /// True while a game is open, started by this launcher or not.
        /// </summary>
        public static bool IsGameRunning()
        {
            return SnapshotGamePids().Count > 0;
        }

        /// <summary>
        /// Libraries loaded by each open game, or null for a game that Windows does not let us look into.
        /// </summary>
        public static List<List<string>?> RunningGames()
        {
            return GameProcessNames.SelectMany(Process.GetProcessesByName).Select(game =>
            {
                try
                {
                    return game.Modules.Cast<ProcessModule>().Select(m => m.FileName).ToList();
                }
                catch (Exception)
                {
                    return null;
                }
            }).ToList();
        }

        private static HashSet<int> SnapshotGamePids()
        {
            return new HashSet<int>(
                GameProcessNames
                    .SelectMany(Process.GetProcessesByName)
                    .Select(p => p.Id));
        }

        /// <summary>
        /// Tente d’appeler SetLauncherInteractivity(bool) si dispo, sinon bascule IsEnabled.
        /// </summary>
        private static void ToggleInteractivity(Window owner, bool enable)
        {
            if (owner == null) return;

            try
            {
                var mi = owner.GetType().GetMethod(
                    "SetLauncherInteractivity",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    binder: null,
                    types: new[] { typeof(bool) },
                    modifiers: null);

                if (mi != null)
                {
                    if (owner.Dispatcher.CheckAccess())
                        mi.Invoke(owner, new object[] { enable });
                    else
                        owner.Dispatcher.Invoke(() => mi.Invoke(owner, new object[] { enable }));
                    return;
                }
            }
            catch
            {
                // fallback
            }

            if (owner.Dispatcher.CheckAccess())
                owner.IsEnabled = enable;
            else
                owner.Dispatcher.Invoke(() => owner.IsEnabled = enable);
        }
    }
}
