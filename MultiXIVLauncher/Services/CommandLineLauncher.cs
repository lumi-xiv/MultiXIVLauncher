using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MultiXIVLauncher.Services
{
    /// <summary>
    /// Starts the character or group asked on the command line:
    /// -launchcharacter &lt;id or name&gt;, -launchgroup &lt;name&gt;, and -quit to close the launcher afterwards.
    /// </summary>
    public static class CommandLineLauncher
    {
        /// <summary>
        /// Launches what the command line asks for, one character after the other. The main window must be open.
        /// </summary>
        public static async Task RunAsync(LaunchRequest request)
        {
            var config = ConfigManager.Current;
            var owner = Application.Current.MainWindow;

            if (request.Error != null)
            {
                Logger.Warn("Command line: " + request.Error);
                MessageBox.Show(owner,
                    LanguageManager.T("CommandLine_Examples", LanguageManager.T(request.Error)),
                    "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (request.Kind == LaunchKind.None)
                return;

            var characters = request.Kind == LaunchKind.Character
                ? FindCharacter(config, request.Value)
                : FindGroupMembers(config, request.Value);

            if (characters == null || characters.Count == 0)
            {
                Logger.Warn($"Command line: {request.Kind} '{request.Value}' not found or empty.");
                string messageKey = request.Kind == LaunchKind.Character ? "CommandLine_CharacterNotFound" : "CommandLine_GroupNotFound";
                MessageBox.Show(owner, LanguageManager.T(messageKey, request.Value),
                    "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!CharacterLauncher.CheckXivLauncherPath(config, owner))
                return;

            Logger.Info($"Command line launch: {request.Kind} '{request.Value}' ({characters.Count} character(s)).");
            bool started = request.Kind == LaunchKind.Group
                ? await CharacterLauncher.LaunchAllAsync(characters, config, owner)
                : await CharacterLauncher.LaunchCharacterAsync(characters[0], config, owner) == LaunchOutcome.Started;

            // After a failure, the launcher stays open to try again.
            if (request.QuitAfterLaunch && started)
                Application.Current.Shutdown();
        }

        /// <summary>
        /// Finds a character by ID first, then by name.
        /// </summary>
        private static List<Character>? FindCharacter(Config config, string value)
        {
            Character? character = int.TryParse(value, out int id)
                ? config.Characters.FirstOrDefault(c => c.Id == id)
                : null;
            character ??= config.Characters.FirstOrDefault(c => string.Equals(c.Name, value, StringComparison.OrdinalIgnoreCase));

            return character != null ? new List<Character> { character } : null;
        }

        private static List<Character>? FindGroupMembers(Config config, string name)
        {
            var group = config.Groups.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
            if (group == null)
                return null;

            return config.Characters.Where(c => c.GroupIds != null && c.GroupIds.Contains(group.Id)).ToList();
        }
    }
}
