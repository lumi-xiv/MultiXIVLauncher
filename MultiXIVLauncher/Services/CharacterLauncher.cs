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

        private static int _launches;

        /// <summary>
        /// True from the first character of a launch to the last. Used on the interface thread only.
        /// </summary>
        public static bool IsLaunching => _launches > 0;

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
        /// Launches several characters, one after the other. Those already in game are left alone.
        /// </summary>
        /// <returns>True when every character is in game.</returns>
        public static async Task<bool> LaunchAllAsync(IReadOnlyList<Character> characters, Config config, Window owner)
        {
            var inGame = InGame(characters);
            var toLaunch = characters.Except(inGame).ToList();
            if (inGame.Count > 0)
                Logger.Info("Already in game, not launched again: " + string.Join(", ", inGame.Select(c => c.Name)));
            if (toLaunch.Count == 0)
            {
                MessageBox.Show(owner, LanguageManager.T("Launch_AllInGame"), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
                return true;
            }

            _launches++;
            try
            {
                // The plugins are updated once, even if the first game does not start.
                return await GroupLaunch.RunAsync(toLaunch, (character, left) =>
                    LaunchCharacterAsync(character, config, owner, CancellationToken.None, left, updatePlugins: character == toLaunch[0]));
            }
            finally
            {
                _launches--;
            }
        }

        /// <summary>
        /// Starts XIVLauncher with the folder of the character as its profile, and waits for the game.
        /// Closing the waiting window cancels the launch.
        /// </summary>
        /// <param name="left">How many characters are launched after this one. After a failure, the user is asked whether to go on.</param>
        /// <param name="updatePlugins">False when the plugins were already updated for this launch.</param>
        public static async Task<LaunchOutcome> LaunchCharacterAsync(
            Character character,
            Config config,
            Window ownerWindow,
            CancellationToken cancellationToken = default,
            int left = 0,
            bool updatePlugins = true)
        {
            if (ownerWindow == null) throw new ArgumentNullException(nameof(ownerWindow));
            if (character == null) throw new ArgumentNullException(nameof(character));

            string error;
            LoadingWindow loading = null;
            ToggleInteractivity(ownerWindow, false);
            _launches++;
            // Both the caller and the waiting window can cancel.
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                try
                {
                    if (config?.Launcher?.Path == null || !File.Exists(config.Launcher.Path))
                        throw new FileNotFoundException(Properties.Resources.XIVLauncherNotFoundException);

                    loading = new LoadingWindow { Owner = ownerWindow, CancellationSource = cts };
                    loading.Show();

                    // Before the folder of the character, which receives the ids of the installed plugins.
                    if (updatePlugins)
                        await PluginUpdateService.BeforeFirstGameAsync(config, loading.SetStatus, cts.Token);

                    loading.SetStatus(Properties.Resources.LauncherStatus_WaitingForGame);
                    PrepareFolder(character, config, left);

                    var game = await StartAsync(character, config, loading, cts.Token);
                    CharacterProcessRegistry.Track(character.Id.ToString(), game);
                    return LaunchOutcome.Started;
                }
                catch (OperationCanceledException)
                {
                    error = null;
                }
                catch (Exception ex)
                {
                    Logger.Error($"[Character {character.Id}] Launch failed: {ex.Message}");
                    error = ex.Message;
                }
                finally
                {
                    try { loading?.Close(); } catch { /* ignore */ }
                    _launches--;
                    ToggleInteractivity(ownerWindow, true);
                }
            }

            if (error == null)
            {
                MessageBox.Show(ownerWindow, Properties.Resources.ActionCanceled, "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
                return LaunchOutcome.Stopped;
            }
            if (left == 0)
            {
                MessageBox.Show(ownerWindow, string.Format(Properties.Resources.MonitoringErrorMessage, error),
                    Properties.Resources.MonitoringError, MessageBoxButton.OK, MessageBoxImage.Error);
                return LaunchOutcome.Failed;
            }
            var answer = MessageBox.Show(ownerWindow, LanguageManager.T("Launch_Continue", character.Name, error, left),
                Properties.Resources.MonitoringError, MessageBoxButton.YesNo, MessageBoxImage.Error);
            return answer == MessageBoxResult.Yes ? LaunchOutcome.Failed : LaunchOutcome.Stopped;
        }

        /// <summary>
        /// Links the shared folders, then applies the plugin lists and the settings of the groups.
        /// </summary>
        private static void PrepareFolder(Character character, Config config, int left)
        {
            var layout = SharedStorage.Layout;
            Directory.CreateDirectory(layout.CharacterAppData(character.Id));
            Directory.CreateDirectory(layout.CharacterGameConfigDir(character.Id));

            var links = SharedStorage.Store.EnsureLinks(SharedStorage.Folders(config), character.Id);
            string Named(LinkState state) => string.Join(", ", links.Where(link => link.State == state)
                .Select(link => link.Error == null ? link.Folder : $"{link.Folder} ({link.Error})"));

            if (links.Any(link => link.State == LinkState.Repaired))
                Logger.Info($"Links to another or missing folder made again for character {character.Id}: {Named(LinkState.Repaired)}");
            if (links.Any(link => link.State == LinkState.NeedsMigration))
                Logger.Warn($"Duplicated folders not merged yet for character {character.Id}: {Named(LinkState.NeedsMigration)}");
            if (links.Any(link => link.State == LinkState.Failed))
                Logger.Error($"Folders not shared for character {character.Id}, the game uses local ones: {Named(LinkState.Failed)}");
            // Dalamud would update the files of another installation.
            if (links.Any(link => link.State == LinkState.LeadsElsewhere))
                throw new IOException(LanguageManager.T("Launch_Error_Link", Named(LinkState.LeadsElsewhere)));

            var settings = SharedStorage.BuildSettings(character, config);
            // An open game could write its settings back, which would look like a choice of the player.
            var meshes = InGame([character]).Count > 0 ? null : new MeshSettings(config.Launcher.ShareMeshes, SharedStorage.MainXivDir,
                Games: SnapshotGamePids().Count + 1 + left, Environment.ProcessorCount);
            foreach (string step in LaunchPreparer.Prepare(layout, SharedStorage.Plugins, settings, config.Launcher.TestingPlugins,
                error => Logger.Error($"[Character {character.Id}] Not applied, the game starts without it. {error}"), notifyOnly: config.Launcher.UpdatePluginsBeforeLaunch, meshes: meshes))
                Logger.Info($"[Character {character.Id}] {step}");
        }

        private static async Task<Process> StartAsync(Character character, Config config, LoadingWindow loading, CancellationToken cancellationToken)
        {
            string root = SharedStorage.Layout.CharacterRoot(character.Id);
            string appData = SharedStorage.Layout.CharacterAppData(character.Id);

            // Every game open before is somebody else's.
            var before = SnapshotGamePids();

            var psi = new ProcessStartInfo
            {
                FileName = config.Launcher.Path,
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(config.Launcher.Path)
            };
            psi.EnvironmentVariables["USERPROFILE"] = root;
            psi.EnvironmentVariables["HOMEPATH"] = root;
            psi.EnvironmentVariables["HOMEDRIVE"] = Path.GetPathRoot(root) ?? "C:\\";
            psi.EnvironmentVariables["APPDATA"] = appData;
            psi.EnvironmentVariables["LOCALAPPDATA"] = appData;
            psi.EnvironmentVariables["DOCUMENTS"] = SharedStorage.Layout.CharacterDocuments(character.Id);

            // Version of Dalamud chosen in the settings.
            foreach (string option in await DalamudBranchService.LaunchOptionsAsync(config, character.Id, cancellationToken))
                psi.ArgumentList.Add(option);

            var codeWatch = new CodeWatch(OneTimeCode.IsAwaited());
            cancellationToken.ThrowIfCancellationRequested();
            if (Process.Start(psi) == null)
                throw new InvalidOperationException(LanguageManager.T("Launch_Error_Start"));

            return await WaitForGameStartAsync(before, codeWatch, config.Launcher.LaunchTimeout, character, loading.SetStatus, cancellationToken);
        }

        /// <summary>
        /// Waits for the game of this character: a new one, which did not load the Dalamud of somebody else.
        /// </summary>
        private static async Task<Process> WaitForGameStartAsync(
            HashSet<int> before,
            CodeWatch codeWatch,
            TimeSpan timeout,
            Character character,
            Action<string> progress,
            CancellationToken cancellationToken)
        {
            var clock = new LaunchClock(timeout);
            var firstSeen = new Dictionary<int, long>();
            long lastCheck = Stopwatch.GetTimestamp();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();

                foreach (var game in GameProcesses().Where(p => !before.Contains(p.Id)))
                {
                    try { if (game.HasExited) continue; } catch { continue; }

                    if (!firstSeen.TryGetValue(game.Id, out long seen))
                        firstSeen[game.Id] = seen = Stopwatch.GetTimestamp();
                    var owner = GameOwner.Of(SharedStorage.Layout, character.Id, ModulesOf(game));
                    if (GameOwner.CanTake(owner, Stopwatch.GetElapsedTime(seen)))
                    {
                        Logger.Info($"[Character {character.Id}] Game started (process {game.Id}, {(owner == GameOwnership.Mine ? "with its Dalamud" : "Dalamud not seen")}).");
                        return game;
                    }
                }

                // The time spent waiting for the one-time code is not counted.
                long now = Stopwatch.GetTimestamp();
                bool codeAwaited = codeWatch.IsAwaited(OneTimeCode.IsAwaited());
                clock.Add(Stopwatch.GetElapsedTime(lastCheck, now), codeAwaited);
                lastCheck = now;

                if (clock.Expired)
                    throw new TimeoutException(LanguageManager.T("Launch_Error_Timeout"));

                progress(codeAwaited
                    ? LanguageManager.T("LauncherStatus_WaitingForCode", character.Name)
                    : Properties.Resources.LauncherStatus_WaitingForGame);
                await Task.Delay(1500, cancellationToken);
            }
        }

        /// <summary>
        /// The characters whose game is open, even if it was launched before this launcher was restarted.
        /// </summary>
        public static List<Character> InGame(IEnumerable<Character> characters)
        {
            var games = RunningGames();
            return characters.Where(c => CharacterProcessRegistry.TryGetProcess(c.Id.ToString(), out _)
                || games.Any(modules => GameOwner.Of(SharedStorage.Layout, c.Id, modules) == GameOwnership.Mine)).ToList();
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
            return GameProcesses().Select(ModulesOf).ToList();
        }

        private static IEnumerable<Process> GameProcesses() => GameProcessNames.SelectMany(Process.GetProcessesByName);

        private static List<string>? ModulesOf(Process game)
        {
            try
            {
                return game.Modules.Cast<ProcessModule>().Select(m => m.FileName).ToList();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static HashSet<int> SnapshotGamePids()
        {
            return GameProcesses().Select(p => p.Id).ToHashSet();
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
