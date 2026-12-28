using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Services;
using System;
using System.Collections.Generic;
using System.IO;

namespace MultiXIVLauncher.Utils
{
    /// <summary>
    /// Provides helper methods related to character jobs and class icon mapping from the Lodestone API.
    /// </summary>
    public static class JobHelper
    {
        private const string UnknownJob = "Unknown";

        /// <summary>
        /// Contains a mapping between Lodestone job icon filenames and their corresponding internal job names.
        /// </summary>
        public static readonly Dictionary<string, string> JobIconMap = new(StringComparer.OrdinalIgnoreCase)
        {
            // --- Base Classes ---
            { "ZpqEJWYHj9SvHGuV9cIyRNnIkk.png", "Archer" },
            { "VYP1LKTDpt8uJVvUT7OKrXNL9E.png", "Arcanist" },
            { "gl62VOTBJrm7D_BmAZITngUEM8.png", "Conjurer" },
            { "tYTpoSwFLuGYGDJMff8GEFuDQs.png", "Lancer" },
            { "St9rjDJB3xNKGYg-vwooZ4j6CM.png", "Marauder" },
            { "F5JzG9RPIKFSogtaKNBk455aYA.png", "Gladiator" },
            { "iW7IBKQ7oglB9jmbn6LwdZXkWw.png", "Pugilist" },
            { "IM3PoP6p06GqEyReygdhZNh7fU.png", "Thaumaturge" },

            // --- Jobs (Combatants) ---
            { "KWI-9P3RX_Ojjn_mwCS2N0-3TI.png", "Bard" },
            { "WdFey0jyHn9Nnt1Qnm-J3yTg5s.png", "Scholar" },
            { "4ghjpyyuNelzw1Bl0sM_PBA_FE.png", "Summoner" },
            { "i20QvSPcSQTybykLZDbQCgPwMw.png", "WhiteMage" },
            { "gX4OgBIHw68UcMU79P7LYCpldA.png", "Dragoon" },
            { "A3UhbjZvDeN3tf_6nJ85VP0RY0.png", "Warrior" },
            { "d0Tx-vhnsMYfYpGe9MvslemEfg.png", "Paladin" },
            { "HW6tKOg4SOJbL8Z20GnsAWNjjM.png", "Monk" },
            { "V01m8YRBYcIs5vgbRtpDiqltSE.png", "BlackMage" },
            { "s3MlLUKmRAHy0pH57PnFStHmIw.png", "RedMage" },
            { "KndG72XtCFwaq1I1iqwcmO_0zc.png", "Samurai" },
            { "erCgjnMSiab4LiHpWxVc-tXAqk.png", "Astrologian" },
            { "vmtbIlf6Uv8rVp2YFCWA25X0dc.png", "Machinist" },
            { "Fso5hanZVEEAaZ7OGWJsXpf3jw.png", "Ninja" },
            { "wdwVVcptybfgSruoh8R344y_GA.png", "Rogue" },
            { "5CZEvDOMYMyVn2td9LZigsgw9s.png", "DarkKnight" },
            { "jdV3RRKtWzgo226CC09vjen5sk.png", "BlueMage" },
            { "hg8ofSSOKzqng290No55trV4mI.png", "Gunbreaker" },
            { "HK0jQ1y7YV9qm30cxGOVev6Cck.png", "Dancer" },
            { "cLlXUaeMPJDM2nBhIeM-uDmPzM.png", "Reaper" },
            { "_oYApASVVReLLmsokuCJGkEpk0.png", "Sage" },
            { "WojNTqMJ_Ye1twvkIhw825zc20.png", "Viper" },
            { "kLob-U-yh652LQPX1NHpLlUYQY.png", "Pictomancer" },
            { "OFfyg3oiCvw6DQmECas-wZv01A.png", "Beastmaster" },

            // --- Disciples of the Hand (Crafters) ---
            { "bBVQ9IFeXqjEdpuIxmKvSkqalE.png", "Alchemist" },
            { "Rq5wcK3IPEaAB8N-T9l6tBPxCY.png", "Armorer" },
            { "EEHVV5cIPkOZ6v5ALaoN5XSVRU.png", "Blacksmith" },
            { "YCN6F-xiXf03Ts3pXoBihh2OBk.png", "Carpenter" },
            { "1kMI2v_KEVgo30RFvdFCyySkFo.png", "Culinarian" },
            { "LbEjgw0cwO_2gQSmhta9z03pjM.png", "Goldsmith" },
            { "ACAcQe3hWFxbWRVPqxKj_MzDiY.png", "Leatherworker" },
            { "E69jrsOMGFvFpCX87F5wqgT_Vo.png", "Weaver" },

            // --- Disciples of the Land (Gatherers) ---
            { "jGRnjIlwWridqM-mIPNew6bhHM.png", "Botanist" },
            { "B4Azydbn7Prubxt7OL9p1LZXZ0.png", "Fisher" },
            { "aM2Dd6Vo4HW_UGasK7tLuZ6fu4.png", "Miner" }
        };

        /// <summary>
        /// Jobs of Evercold, whose icons are not on the Lodestone yet. Move them to <see cref="JobIconMap"/> once
        /// the log gives the names of the files.
        /// </summary>
        private static readonly string[] JobsWithoutIcon = ["Bastion", "Zephyr"];

        /// <summary>
        /// Retrieves the internal (non-localized) job key from an icon URL. An unknown icon is written to the log.
        /// </summary>
        /// <param name="iconUrl">The Lodestone job icon URL.</param>
        /// <returns>The English job key if found, or "Unknown" if not recognized.</returns>
        public static string GetJobKey(string? iconUrl)
        {
            if (string.IsNullOrWhiteSpace(iconUrl))
                return UnknownJob;

            string fileName = Path.GetFileName(iconUrl);
            if (JobIconMap.TryGetValue(fileName, out var jobKey))
                return jobKey;

            Logger.Warn($"[JobHelper] Unknown job icon detected: {fileName} (URL: {iconUrl})");
            return UnknownJob;
        }

        /// <summary>
        /// Returns the name of a job in the current language.
        /// </summary>
        /// <param name="storedJob">Job of a character: a key, or a name written by an older version.</param>
        public static string GetDisplayName(string? storedJob)
        {
            if (string.IsNullOrWhiteSpace(storedJob))
                return LanguageManager.T("Character_UnknownJob");

            string? key = JobNames.FindKey(storedJob, [.. JobIconMap.Values, .. JobsWithoutIcon, UnknownJob],
                job => LanguageManager.AllTranslations("Job_" + job));
            return key == null ? storedJob : LanguageManager.T("Job_" + key);
        }
    }
}
