using MultiXIVLauncher.Core.Dalamud;
using MultiXIVLauncher.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Asks the Dalamud server for its versions, and tells XIVLauncher which one to use.
    /// </summary>
    public static class DalamudBranchService
    {
        private static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(5);

        /// <summary>
        /// An answer, or its absence, is good for this long: launching ten characters must not wait ten times.
        /// </summary>
        private static readonly TimeSpan AnswerLifetime = TimeSpan.FromMinutes(10);

        private static readonly HttpClient Http = CreateClient();

        private static IReadOnlyList<DalamudBranch>? _known;
        private static DateTime _askedAt = DateTime.MinValue;

        /// <summary>
        /// Returns the versions of the server, or null when it does not answer.
        /// </summary>
        /// <param name="refresh">True to ask again even if the last answer is recent.</param>
        public static async Task<IReadOnlyList<DalamudBranch>?> KnownAsync(bool refresh, CancellationToken cancellationToken = default)
        {
            if (!refresh && DateTime.UtcNow - _askedAt < AnswerLifetime)
                return _known;

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limit.CancelAfter(AnswerTimeout);
            try
            {
                _known = await DalamudBranches.FetchAsync(Http, limit.Token);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                Logger.Warn("The list of Dalamud versions could not be loaded: " + ex.Message);
                _known = null;
            }
            _askedAt = DateTime.UtcNow;
            return _known;
        }

        /// <summary>
        /// Dalamud that XIVLauncher will use at the next launch, or null when it cannot be told.
        /// </summary>
        public static async Task<Version?> UpcomingVersionAsync(Config config, CancellationToken cancellationToken)
        {
            var known = await KnownAsync(refresh: false, cancellationToken);
            var choice = DalamudBranches.Resolve(config.Launcher.DalamudBranch, config.Launcher.DalamudBranchKey, known);
            return DalamudBranches.Upcoming(choice, known, DalamudApi.Installed(SharedStorage.Layout));
        }

        /// <summary>
        /// Options that make XIVLauncher use the chosen version. None for the stable one, unless the profile keeps another.
        /// </summary>
        public static async Task<IReadOnlyList<string>> LaunchOptionsAsync(Config config, int characterId, CancellationToken cancellationToken)
        {
            var launcher = config.Launcher;
            bool stable = string.IsNullOrEmpty(launcher.DalamudBranch) || launcher.DalamudBranch == DalamudBranches.Release;
            var known = stable ? null : await KnownAsync(refresh: false, cancellationToken);
            var choice = DalamudBranches.Resolve(launcher.DalamudBranch, launcher.DalamudBranchKey, known);

            if (choice.Retired)
            {
                Logger.Warn($"Dalamud version '{launcher.DalamudBranch}' no longer exists: back to the stable one.");
                launcher.RetiredDalamudBranch = launcher.DalamudBranch;
            }
            if (!stable && (choice.Track != launcher.DalamudBranch || choice.Key != launcher.DalamudBranchKey))
            {
                launcher.DalamudBranch = choice.Track;
                launcher.DalamudBranchKey = choice.Key;
                ConfigManager.Save();
            }

            string? profileTrack = DalamudBranches.ProfileTrack(
                Path.Combine(SharedStorage.Layout.CharacterXivDir(characterId), "launcherConfigV3.json"));
            var options = DalamudBranches.LaunchOptions(choice, profileTrack);
            if (options.Count > 0)
                Logger.Info($"[Character {characterId}] Dalamud version: {options[0][(options[0].IndexOf('=') + 1)..]} (profile: {profileTrack ?? DalamudBranches.Release}).");
            return options;
        }

        private static HttpClient CreateClient()
        {
            var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MultiXIVLauncher/3.0");
            return http;
        }
    }
}
