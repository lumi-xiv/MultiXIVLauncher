using MultiXIVLauncher.Services;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;

namespace MultiXIVLauncher.View.Components
{
    /// <summary>
    /// Offers the new version of the launcher, on the main page. Nothing is installed without a click.
    /// </summary>
    public partial class UpdateBanner : UserControl
    {
        public UpdateBanner()
        {
            InitializeComponent();
            Loaded += (_, _) =>
            {
                UpdateService.OfferChanged += ShowOffer;
                ShowOffer();
            };
            Unloaded += (_, _) => UpdateService.OfferChanged -= ShowOffer;
        }

        private void ShowOffer()
        {
            var offer = UpdateService.Offer;
            Visibility = offer == null ? Visibility.Collapsed : Visibility.Visible;
            Problem.Visibility = Visibility.Collapsed;
            if (offer != null)
                Message.Text = LanguageManager.T("Update_Available", offer.Version);
        }

        private async void Install_Click(object sender, RoutedEventArgs e)
        {
            if (CharacterLauncher.IsLaunching || UpdateService.Offer is not { } offer)
                return;

            var window = (LauncherWindow)Application.Current.MainWindow;
            var overlay = window.BeginWork(LanguageManager.T("Update_Status_Download", offer.Version));
            string? problem;
            try
            {
                problem = await UpdateService.DownloadAndStartAsync();
            }
            finally
            {
                window.EndWork(overlay);
            }

            if (problem == null)
            {
                Application.Current.Shutdown();
                return;
            }
            Problem.Text = problem;
            Problem.Visibility = Visibility.Visible;
        }

        private void News_Click(object sender, RoutedEventArgs e)
        {
            if (UpdateService.Offer is not { } offer)
                return;
            try
            {
                Process.Start(new ProcessStartInfo(offer.Page.ToString()) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(LanguageManager.T("Browser_Open_Failed", ex.Message),
                    LanguageManager.T("Browser_Open_Title"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Later_Click(object sender, RoutedEventArgs e) => UpdateService.Dismiss();
    }
}
