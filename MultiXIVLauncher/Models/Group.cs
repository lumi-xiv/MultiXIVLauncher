using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace MultiXIVLauncher.Models
{
    public class Group : INotifyPropertyChanged
    {
        private int _id;
        private string _name = "";

        public int Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(); }
        }

        public string Name
        {
            get => _name;
            set { _name = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// Plugins enabled for the members of this group. Null when the group does not manage them.
        /// </summary>
        public List<string>? Plugins { get; set; }

        /// <summary>
        /// Copies the game settings of the group over those of its members at every launch.
        /// </summary>
        public bool UseGameConfig { get; set; }

        /// <summary>
        /// Copies the Dalamud settings of the group over those of its members at every launch.
        /// </summary>
        public bool UseDalamudConfig { get; set; }

        /// <summary>
        /// Returns an independent copy, to edit it without touching the configuration.
        /// </summary>
        public Group Clone()
        {
            return new Group
            {
                Id = Id,
                Name = Name,
                Plugins = Plugins == null ? null : new List<string>(Plugins),
                UseGameConfig = UseGameConfig,
                UseDalamudConfig = UseDalamudConfig
            };
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? name = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }
}
