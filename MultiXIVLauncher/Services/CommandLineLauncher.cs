using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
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
                    request.Error + "\n\nExemples :\n  -launchcharacter 45\n  -launchgroup \"Bard\"",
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
                string reason = request.Kind == LaunchKind.Character ? "Personnage introuvable" : "Groupe introuvable ou vide";
                Logger.Warn("Command line: " + reason + " : " + request.Value);
                MessageBox.Show(owner, reason + " : " + request.Value,
                    "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            Logger.Info($"Command line launch: {request.Kind} '{request.Value}' ({characters.Count} character(s)).");
            foreach (var character in characters)
                await CharacterLauncher.LaunchCharacterAsync(character, config, owner, TimeSpan.FromSeconds(90), CancellationToken.None);

            if (request.QuitAfterLaunch)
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
