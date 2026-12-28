using System.Collections.Generic;

namespace MultiXIVLauncher.Models
{
    public class Character
    {
        /// <summary>
        /// Internal unique identifier of the character in the configuration.
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// Character name displayed in the launcher.
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Lodestone ID (FFXIV) used to retrieve the character profile or portrait.
        /// </summary>
        public int LodestoneId { get; set; }

        /// <summary>
        /// ID of the preset linked to this character (optional).
        /// </summary>
        public int PresetId { get; set; }

        /// <summary>
        /// List of group IDs the character belongs to.
        /// </summary>
        public List<int> GroupIds { get; set; }

        /// <summary>
        /// Key of the current class or job (e.g. WhiteMage), translated when shown. Older versions stored its name instead.
        /// </summary>
        public string Class { get; set; }

        /// <summary>
        /// Server where the character is located.
        /// </summary>
        public string Server { get; set; }

        /// <summary>
        /// Current character level.
        /// </summary>
        public int Level { get; set; }

        /// <summary>
        /// Plugins enabled for this character only. Null when the lists of its groups apply.
        /// </summary>
        public List<string>? Plugins { get; set; }

        /// <summary>
        /// Keeps the character's own game settings instead of those of its groups.
        /// </summary>
        public bool OwnGameConfig { get; set; }

        /// <summary>
        /// Keeps the character's own Dalamud settings instead of those of its groups.
        /// </summary>
        public bool OwnDalamudConfig { get; set; }

#pragma warning disable CS8618
        public Character()
#pragma warning restore CS8618
        {
            Name = "";
            GroupIds = new List<int>();
        }

        /// <summary>
        /// Returns an independent copy, to edit it without touching the configuration.
        /// </summary>
        public Character Clone()
        {
            var copy = (Character)MemberwiseClone();
            copy.GroupIds = new List<int>(GroupIds);
            copy.Plugins = Plugins == null ? null : new List<string>(Plugins);
            return copy;
        }
    }
}
