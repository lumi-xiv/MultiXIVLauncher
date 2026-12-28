using MultiXIVLauncher.Core.Plugins;
using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MultiXIVLauncher.View
{
    public partial class PresetDownloadWindow : Window
    {
        private readonly Preset targetPreset;
        private WebClient? _download;
        private bool _installing;
        private bool _closed;

        private class RemotePreset
        {
            public string Name { get; set; } = "";
            public string Author { get; set; } = "";
            public string Description { get; set; } = "";
            public string Version { get; set; } = "";
            public string DownloadUrl { get; set; } = "";
            public List<string> Plugins { get; set; } = new();
        }

        public PresetDownloadWindow(Preset preset)
        {
            InitializeComponent();
            targetPreset = preset ?? throw new ArgumentNullException(nameof(preset));

            _ = LoadPresetsAsync();
        }

        private async Task LoadPresetsAsync()
        {
            string url = "https://raw.githubusercontent.com/TheNickoos/MultiXIVPresets/main/presets.json";

            try
            {
                using var client = new WebClient();
                string json = await client.DownloadStringTaskAsync(url);
                var presets = JsonSerializer.Deserialize<List<RemotePreset>>(json);

                if (presets == null || presets.Count == 0)
                {
                    MessageBox.Show(LanguageManager.T("Preset_Download_None"), LanguageManager.T("Message_Title_Information"),
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                foreach (var preset in presets)
                    AddPresetCard(preset);
            }
            catch (Exception ex)
            {
                MessageBox.Show(LanguageManager.T("Preset_Download_ListFailed", ex.Message),
                    LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddPresetCard(RemotePreset preset)
        {
            Border card = new()
            {
                Style = (Style)FindResource("CardBorder"),
                Margin = new Thickness(0, 0, 0, 12),
                Effect = new DropShadowEffect
                {
                    Color = (Color)FindResource("ColorAccent2"),
                    BlurRadius = 20,
                    ShadowDepth = 0,
                    Opacity = 0.7
                },
                Padding = new Thickness(10)
            };

            StackPanel panel = new() { Orientation = Orientation.Vertical };

            panel.Children.Add(new TextBlock
            {
                Text = $"{preset.Name} (v{preset.Version})",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("ClrTextPrimary")
            });

            panel.Children.Add(new TextBlock
            {
                Text = LanguageManager.T("Preset_Download_Author", preset.Author),
                Foreground = (Brush)FindResource("ClrTextMuted"),
                Margin = new Thickness(0, 2, 0, 4)
            });

            panel.Children.Add(new TextBlock
            {
                Text = preset.Description,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)FindResource("ClrTextSecondary"),
                Margin = new Thickness(0, 0, 0, 6)
            });

            if (preset.Plugins.Count > 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = LanguageManager.T("Preset_Download_Plugins", string.Join(", ", preset.Plugins)),
                    Foreground = (Brush)FindResource("ClrTextSecondary"),
                    FontStyle = FontStyles.Italic,
                    Margin = new Thickness(0, 0, 0, 8)
                });
            }

            ProgressBar progressBar = new()
            {
                Height = 8,
                Margin = new Thickness(0, 6, 0, 6),
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Visibility = Visibility.Collapsed
            };

            Button downloadButton = new()
            {
                Content = LanguageManager.T("Preset_Download_Button"),
                Height = 30,
                Width = 120,
                Style = (Style)FindResource("RoundedButton"),
                HorizontalAlignment = HorizontalAlignment.Right
            };

            downloadButton.Click += async (s, e) =>
            {
                progressBar.Visibility = Visibility.Visible;
                downloadButton.IsEnabled = false;

                if (!await DownloadPresetAsync(preset, progressBar))
                {
                    progressBar.Visibility = Visibility.Collapsed;
                    downloadButton.IsEnabled = true;
                    return;
                }

                downloadButton.Content = LanguageManager.T("Preset_Download_Button_Installed");
                await Task.Delay(700);

                // Sécurisé : pas d'exception si la fenêtre n'est pas en modal
                SetDialogResultSafe(true);
            };

            panel.Children.Add(progressBar);
            panel.Children.Add(downloadButton);
            card.Child = panel;
            PresetsListPanel.Children.Add(card);
        }

        /// <returns>False when the preset could not be installed. The user was told why.</returns>
        private async Task<bool> DownloadPresetAsync(RemotePreset preset, ProgressBar progressBar)
        {
            if (!PluginCatalog.IsSecureUrl(preset.DownloadUrl))
            {
                Logger.Warn($"Preset '{preset.Name}' refused: '{preset.DownloadUrl}' is not an https address.");
                MessageBox.Show(LanguageManager.T("Preset_Download_NotHttps"),
                    LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            string zip = TempPath(preset) + ".zip";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
                using var client = new WebClient();
                client.DownloadProgressChanged += (s, e) => progressBar.Value = e.ProgressPercentage;
                _download = client;
                await client.DownloadFileTaskAsync(new Uri(preset.DownloadUrl), zip);
            }
            catch (Exception ex)
            {
                Logger.Error($"Preset '{preset.Name}' could not be downloaded: {ex.Message}");
                // Closing the window cancels the download: nothing to explain.
                if (!_closed)
                    ShowFailure(ex);
                return false;
            }
            finally
            {
                _download = null;
            }

            progressBar.Value = 100;
            return await InstallAsync(preset, zip);
        }

        /// <summary>
        /// Copies the settings of a downloaded preset to the preset being edited. The window stays open meanwhile.
        /// </summary>
        private async Task<bool> InstallAsync(RemotePreset preset, string zip)
        {
            string extractDir = TempPath(preset);
            _installing = true;
            try
            {
                var missingPlugins = await Task.Run(() =>
                {
                    FsUtil.DeleteDirectorySafe(extractDir);
                    ZipFile.ExtractToDirectory(zip, extractDir);
                    PresetFiles.Import(extractDir, targetPreset.FolderPath);
                    // The settings of the plugins are copied, but not the plugins: they are shared by all characters.
                    var missing = SharedStorage.Plugins.MissingPlugins(extractDir);
                    File.Delete(zip);
                    FsUtil.DeleteDirectorySafe(extractDir);
                    return missing;
                });

                if (missingPlugins.Count > 0)
                    MessageBox.Show(LanguageManager.T("Preset_Download_MissingPlugins", string.Join("\n", missingPlugins.Select(name => "- " + name))),
                        LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Information);
                return true;
            }
            catch (Exception ex)
            {
                Logger.Error($"Preset '{preset.Name}' could not be installed: {ex.Message}");
                ShowFailure(ex);
                return false;
            }
            finally
            {
                _installing = false;
            }
        }

        /// <summary>
        /// The name comes from the network: it must not lead out of the temporary folder.
        /// </summary>
        private static string TempPath(RemotePreset preset)
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "temp", FsUtil.PresetFolderName(preset.Name));
        }

        private static void ShowFailure(Exception ex)
        {
            MessageBox.Show(LanguageManager.T("Preset_Download_Failed", ex.Message),
                LanguageManager.T("Message_Title_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            // Closing now would leave the preset half copied.
            e.Cancel = _installing;
            if (!e.Cancel)
            {
                _closed = true;
                _download?.CancelAsync();
            }
            base.OnClosing(e);
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            // Sécurisé : supporte ShowDialog() et Show()
            SetDialogResultSafe(false);
        }

        /// <summary>
        /// Définit DialogResult en toute sécurité (ShowDialog) sinon ferme proprement (Show),
        /// tout en garantissant l’exécution sur le thread UI.
        /// </summary>
        private void SetDialogResultSafe(bool? result)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.Invoke(() => SetDialogResultSafe(result));
                return;
            }

            if (!IsLoaded || !IsVisible)
            {
                try { Close(); } catch { /* ignore */ }
                return;
            }

            try
            {
                if (result.HasValue)
                    DialogResult = result; // OK si ouverte via ShowDialog()
                else
                    Close();
            }
            catch (InvalidOperationException)
            {
                // Pas en modal (ouverte via Show()) -> on ferme sans DialogResult
                try { Close(); } catch { /* ignore */ }
            }
        }
    }
}
