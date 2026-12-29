using System;
using System.Windows;
using System.Windows.Controls;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils.Interfaces;

namespace MultiXIVLauncher.View.Headers
{
    /// <summary>
    /// Header displayed at the top of the Settings view.
    /// Provides navigation back to the main launcher view and allows contextual saving.
    /// </summary>
    public partial class SettingsHeader : UserControl
    {
        private readonly Action? _back;

        /// <param name="back">Returns to the settings, for a page opened from them. By default, Back leads to the main view.</param>
        public SettingsHeader(Action? back = null)
        {
            InitializeComponent();
            _back = back;
            if (back != null)
                LanguageBehavior.SetToolTipKey(BtnReturn, "Settings_Header_Tooltip_BackToSettings");
        }

        /// <summary>
        /// Saves the content of the current view if it supports saving.
        /// </summary>
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = (LauncherWindow)Application.Current.MainWindow;

            if (mainWindow.MainContent.Content is ISavableView savableView)
            {
                savableView.Save();
            }
        }

        /// <summary>
        /// Returns the user to the main view of the launcher, or to the page this one was opened from.
        /// </summary>
        private void ReturnToMain(object sender, RoutedEventArgs e)
        {
            if (_back != null)
            {
                _back();
                return;
            }
            ((LauncherWindow)Application.Current.MainWindow).MainContent.Content = new View.MainView();
        }

        /// <summary>
        /// Shows or hides the Save and Return buttons in the header.
        /// </summary>
        /// <param name="isVisible">True to show, false to hide.</param>
        public void SetButtonsVisible(bool isVisible)
        {
            BtnSave.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
            BtnReturn.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
