using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils;
using MultiXIVLauncher.View.Headers;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Collections.Generic;

namespace MultiXIVLauncher.View
{
    public partial class MainView : UserControl
    {
        private MainHeader _header;

        public MainView()
        {
            InitializeComponent();
            _header = new MainHeader();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(_header);

            WireHeader();
            PopulateGroups();
            RefreshCharacterCardsForSelection(); // affiche selon la sélection courante
        }

        private void WireHeader()
        {
            if (_header == null) return;

            if (_header.BtnLaunchGroup != null)
                _header.BtnLaunchGroup.Click += async (s, e) => await LaunchSelectedGroupAsync();

            if (_header.CmbGroups != null)
                _header.CmbGroups.SelectionChanged += (s, e) => RefreshCharacterCardsForSelection();
        }

        private void PopulateGroups()
        {
            if (_header?.CmbGroups == null) return;

            _header.CmbGroups.Items.Clear();
            _header.CmbGroups.Items.Add(new ComboBoxItem { Content = LanguageManager.T("Main_Header_AllCharacters") });

            var groups = ConfigManager.Current?.Groups;
            if (groups != null)
            {
                foreach (var g in groups)
                {
                    if (g != null && !string.IsNullOrWhiteSpace(g.Name))
                        _header.CmbGroups.Items.Add(new ComboBoxItem { Content = g.Name, Tag = g });
                }
            }

            if (_header.CmbGroups.Items.Count > 0)
                _header.CmbGroups.SelectedIndex = 0;
        }

        // ------- LANCEMENT DE GROUPE (séquentiel strict) -------

        private async Task LaunchSelectedGroupAsync()
        {
            var owner = Application.Current.MainWindow;
            var characters = SelectedCharacters();
            if (characters.Count == 0)
            {
                string message = SelectedGroup is Group group ? LanguageManager.T("Main_View_GroupEmpty", group.Name) : LanguageManager.T("Main_View_NoCharacter");
                MessageBox.Show(message, LanguageManager.T("Message_Title_Information"), MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!CharacterLauncher.CheckXivLauncherPath(ConfigManager.Current, owner))
                return;

            _header.BtnLaunchGroup.IsEnabled = false;
            try
            {
                await CharacterLauncher.LaunchAllAsync(characters, ConfigManager.Current, owner);
            }
            finally
            {
                _header.BtnLaunchGroup.IsEnabled = true;
            }
        }

        // ------- AFFICHAGE FILTRÉ SELON LA COMBO -------

        private void RefreshCharacterCardsForSelection() => LoadCharacterCards(SelectedCharacters());

        /// <summary>
        /// The group chosen in the header, or null for all characters. Two groups may have the same name.
        /// </summary>
        private Group? SelectedGroup => (_header.CmbGroups.SelectedItem as ComboBoxItem)?.Tag as Group;

        private List<Character> SelectedCharacters()
        {
            var group = SelectedGroup;
            return ConfigManager.Current.Characters.Where(c => group == null || c.GroupIds.Contains(group.Id)).ToList();
        }

        // ----------------- Rendu des cartes -----------------

        private void LoadCharacterCards(IList<Character> characters)
        {
            CharacterContainer.Children.Clear();

            if (characters == null || characters.Count == 0)
                return;

            foreach (var c in characters)
            {
                var card = CreateCharacterCard(c);
                CharacterContainer.Children.Add(card);
                AnimateCardAppearance(card);
            }
        }

        private Border CreateCharacterCard(Character character)
        {
            string portraitPath = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory, "cache", character.Id.ToString(), "portrait.jpg");

            ImageSource portraitSrc = LoadImageSafe(portraitPath)
                ?? LoadBitmapFromResources(Properties.Resources.portrait_default);

            var card = new Border
            {
                Style = (Style)FindResource("CardBorder"),
                Margin = new Thickness(0, 0, 0, 8),
                Opacity = 0,
                RenderTransform = new ScaleTransform(1, 1),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // --- Portrait ---
            var img = new Image
            {
                Source = portraitSrc,
                Width = 72,
                Height = 72,
                Stretch = Stretch.UniformToFill,
                Margin = new Thickness(0, 0, 12, 0),
                Clip = new RectangleGeometry(new Rect(0, 0, 72, 72), 8, 8)
            };
            grid.Children.Add(img);

            // --- Infos ---
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock
            {
                Text = character.Name,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("ClrTextPrimary")
            });

            string server = string.IsNullOrWhiteSpace(character.Server) ? LanguageManager.T("Character_UnknownServer") : character.Server;
            string job = JobHelper.GetDisplayName(character.Class);
            string level = character.Level > 0 ? character.Level.ToString() : "?";

            info.Children.Add(new TextBlock
            {
                Text = $"{server} - {job} {level}",
                Style = (Style)FindResource("BodyText"),
                Opacity = 0.8
            });
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            // --- Bouton Run ---
            var runBtn = new Button
            {
                Content = LanguageManager.T("Main_View_Button_Run"),
                Width = 120,
                Height = 36,
                Style = (Style)FindResource("RoundedButton"),
                VerticalAlignment = VerticalAlignment.Center
            };
            runBtn.Click += (s, e) => LaunchCharacter(character);
            Grid.SetColumn(runBtn, 2);
            grid.Children.Add(runBtn);

            card.Child = grid;

            // === Animation de SURVOL ===
            card.MouseEnter += (s, e) =>
            {
                var hoverAnim = new DoubleAnimation(1.0, 1.03, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new QuadraticEase()
                };
                var shadow = new DropShadowEffect
                {
                    Color = (Color)FindResource("ColorAccent2"),
                    BlurRadius = 25,
                    ShadowDepth = 0,
                    Opacity = 0.9
                };
                card.Effect = shadow;
                (card.RenderTransform as ScaleTransform)?.BeginAnimation(ScaleTransform.ScaleXProperty, hoverAnim);
                (card.RenderTransform as ScaleTransform)?.BeginAnimation(ScaleTransform.ScaleYProperty, hoverAnim);
            };

            card.MouseLeave += (s, e) =>
            {
                var leaveAnim = new DoubleAnimation(1.03, 1.0, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new QuadraticEase()
                };
                card.Effect = null;
                (card.RenderTransform as ScaleTransform)?.BeginAnimation(ScaleTransform.ScaleXProperty, leaveAnim);
                (card.RenderTransform as ScaleTransform)?.BeginAnimation(ScaleTransform.ScaleYProperty, leaveAnim);
            };

            return card;
        }

        private static ImageSource LoadBitmapFromResources(System.Drawing.Bitmap bitmap)
        {
            using (var memory = new MemoryStream())
            {
                bitmap.Save(memory, System.Drawing.Imaging.ImageFormat.Png);
                memory.Position = 0;

                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = memory;
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
        }

        private static ImageSource? LoadImageSafe(string path)
        {
            if (!File.Exists(path))
                return null;

            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.UriSource = new Uri(path, UriKind.Absolute);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private static ImageSource LoadPackImage(string packUri)
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(packUri, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }

        private void AnimateCardAppearance(Border card)
        {
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250))
            {
                EasingFunction = new QuadraticEase()
            };
            var slideUp = new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(250))
            {
                EasingFunction = new QuadraticEase()
            };

            card.BeginAnimation(OpacityProperty, fadeIn);
            // Note: si tu veux une vraie translation, mets un TranslateTransform séparé.
            card.RenderTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);
        }

        private async void LaunchCharacter(Character character)
        {
            if (!CharacterLauncher.CheckXivLauncherPath(ConfigManager.Current, Application.Current.MainWindow))
                return;

            await CharacterLauncher.LaunchCharacterAsync(
                character,
                ConfigManager.Current,
                Application.Current.MainWindow,
                cancellationToken: CancellationToken.None);
        }
    }
}
