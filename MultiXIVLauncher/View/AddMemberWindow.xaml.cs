using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using System.Collections.Generic;
using System.Windows;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Window that allows the user to select a character to add to a group.
    /// Displays only characters not already part of the group.
    /// </summary>
    public partial class AddMemberWindow : Window
    {
        /// <summary>
        /// Gets the character selected by the user.
        /// </summary>
        public Character? SelectedCharacter { get; private set; }

        /// <param name="available">Characters to choose from. Two of them may have the same name.</param>
        public AddMemberWindow(List<Character> available)
        {
            InitializeComponent();
            CharacterList.ItemsSource = available;
        }

        /// <summary>
        /// Validates the user's selection and closes the window with a positive result.
        /// Shows a warning message if no character is selected.
        /// </summary>
        private void Validate_Click(object sender, RoutedEventArgs e)
        {
            if (CharacterList.SelectedItem is Character character)
            {
                SelectedCharacter = character;
                DialogResult = true;
            }
            else
            {
                MessageBox.Show(
                    LanguageManager.T("Window_Member_Add_MessageBox_SelectChar"),
                    LanguageManager.T("Warning"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
            }
        }
    }
}
