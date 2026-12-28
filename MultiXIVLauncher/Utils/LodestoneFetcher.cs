using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using NetStone;
using NetStone.Model;
using NetStone.Search;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace MultiXIVLauncher.Utils
{
    /// <summary>
    /// Reads the name, server, job and portrait of a character from the Lodestone.
    /// </summary>
    public static class LodestoneFetcher
    {
        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

        private static readonly object ClientLock = new();
        private static Task<LodestoneClient>? _client;

        private static readonly LodestoneCache Cache = new(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cache"));

        /// <summary>
        /// Returns the client shared by all updates. A client that failed or timed out is forgotten, so the next call tries again.
        /// </summary>
        private static Task<LodestoneClient> GetClient()
        {
            lock (ClientLock)
            {
                var client = _client ??= LodestoneClient.GetClientAsync();
                client.ContinueWith(failed =>
                {
                    lock (ClientLock)
                    {
                        if (_client == failed)
                            _client = null;
                    }
                }, TaskContinuationOptions.NotOnRanToCompletion);
                return client;
            }
        }

        /// <summary>
        /// True when the character was updated in the last minutes, with the same Lodestone ID.
        /// </summary>
        public static bool IsFresh(Character character)
        {
            return !string.IsNullOrEmpty(character.Server) && Cache.IsFresh(character.Id, character.LodestoneId);
        }

        /// <summary>
        /// Updates a character from the Lodestone.
        /// </summary>
        /// <param name="character">Character to update. It needs a Lodestone ID.</param>
        /// <param name="force">Downloads it even if it was just updated.</param>
        /// <returns>False when the character has no Lodestone ID or could not be read.</returns>
        public static async Task<bool> UpdateCharacterFromLodestoneAsync(Character character, bool force = false)
        {
            if (character == null || character.LodestoneId <= 0)
                return false;

            if (!force && IsFresh(character))
                return true;

            try
            {
                var lodestoneClient = await GetClient();

                var lodestoneCharacter = await lodestoneClient.GetCharacter(character.LodestoneId.ToString());
                if (lodestoneCharacter == null)
                {
                    Logger.Warn($"Lodestone: no character with the ID {character.LodestoneId} ('{character.Name}').");
                    return false;
                }


                character.Name = lodestoneCharacter.Name;
                character.Server = lodestoneCharacter.Server;
                character.Level = lodestoneCharacter.ActiveClassJobLevel;
                string classIcon = lodestoneCharacter.ActiveClassJobIcon;
                character.Class = JobHelper.GetJobKey(classIcon);

#pragma warning disable CS8602
                string portraitUrl = lodestoneCharacter.Avatar.ToString();
#pragma warning restore CS8602
                if (!string.IsNullOrEmpty(portraitUrl))
                {
                    byte[] portrait = await Http.GetByteArrayAsync(portraitUrl);
                    string portraitPath = Cache.PortraitPath(character.Id);
                    Directory.CreateDirectory(Path.GetDirectoryName(portraitPath)!);
                    await File.WriteAllBytesAsync(portraitPath, portrait);
                    Cache.MarkUpdated(character.Id, character.LodestoneId);
                }
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Lodestone: could not read '{character.Name}' (ID {character.LodestoneId}): {ex.Message}");
                return false;
            }
        }
    }
}
