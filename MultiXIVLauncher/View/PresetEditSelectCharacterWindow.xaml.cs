using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Modal window allowing the user to select a character to copy configuration from.
    /// </summary>
    public partial class PresetEditSelectCharacterWindow : Window
    {
        /// <summary>
        /// Gets the selected character after validation.
        /// </summary>
        public Character SelectedCharacter { get; private set; }

        public PresetEditSelectCharacterWindow()
        {
            InitializeComponent();
            LoadCharacters();
        }

        /// <summary>
        /// Loads all existing characters from the configuration.
        /// </summary>
        private void LoadCharacters()
        {
            List<Character> characters = ConfigManager.Current.Characters;
            if (characters.Count == 0)
            {
                CharacterList.Items.Add(new Character { Name = LanguageManager.T("Window_Preset_CopyChar_None") });
                CharacterList.IsEnabled = false;
                return;
            }

            CharacterList.ItemsSource = characters.ToList();
        }

        private void Validate_Click(object sender, RoutedEventArgs e)
        {
            if (CharacterList.SelectedItem == null)
            {
                MessageBox.Show(LanguageManager.T("Window_Member_Add_MessageBox_SelectChar"), LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SelectedCharacter = (Character)CharacterList.SelectedItem;
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
