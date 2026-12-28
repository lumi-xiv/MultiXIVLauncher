using MultiXIVLauncher.Core.Services;
using MultiXIVLauncher.Models;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils;
using MultiXIVLauncher.Utils.Interfaces;
using MultiXIVLauncher.View.Headers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading.Tasks;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Displays and manages the list of characters.
    /// All edits happen in temporary memory and are only persisted when the header Save is clicked.
    /// </summary>
    public partial class CharactersView : UserControl, ISavableView
    {
        private List<Character>? TemporaryCharacters { get; set; }
        private bool isAddingCharacter = false;

        private static readonly TimeSpan LodestoneLimit = TimeSpan.FromSeconds(40);

        public CharactersView()
        {
            InitializeComponent();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader());
            LoadTemporaryData();
            RefreshCharacterList();
        }

        private void LoadTemporaryData()
        {
            TemporaryCharacters = ConfigManager.Current.Characters
                .Select(c => c.Clone())
                .ToList();
        }

        public void RefreshCharacterList()
        {
            CharacterListPanel.Children.Clear();
            if (TemporaryCharacters == null) return;
            foreach (var ch in TemporaryCharacters)
                AddCharacterCard(ch, animate: false);
        }

        private void BtnAddCharacter_Click(object sender, RoutedEventArgs e)
        {
            if (!isAddingCharacter)
            {
                isAddingCharacter = true;
                BtnAddCharacter.Visibility = Visibility.Collapsed;
                ShowElement(TxtCharacterName);
                ShowElement(BtnValidate);
            }
        }

        private void BtnValidate_Click(object sender, RoutedEventArgs e)
        {
            if (!isAddingCharacter) return;

            string name = TxtCharacterName.Text.Trim();
            if (!string.IsNullOrEmpty(name))
            {
                var newCharacter = new Character
                {
                    Id = GenerateNextCharacterId(),
                    Name = name,
                    LodestoneId = 0,
                    PresetId = 0,
                    GroupIds = new List<int>(),
                    Class = null,
                    Server = null,
                    Level = 0
                };

                TemporaryCharacters!.Add(newCharacter);
                AddCharacterCard(newCharacter);
            }

            isAddingCharacter = false;
            HideElement(TxtCharacterName);
            HideElement(BtnValidate);
            TxtCharacterName.Text = string.Empty;
            BtnAddCharacter.Visibility = Visibility.Visible;
        }

        private void AddCharacterCard(Character character, bool animate = true)
        {
            var transformGroup = new TransformGroup();
            transformGroup.Children.Add(new ScaleTransform(1.0, 1.0));
            transformGroup.Children.Add(new TranslateTransform(0, animate ? 30 : 0));

            Border card = new Border
            {
                Style = (Style)FindResource("CardBorder"),
                Opacity = animate ? 0 : 1,
                RenderTransform = transformGroup,
                RenderTransformOrigin = new Point(0.5, 0.5),
                Tag = character.Id
            };

            Grid content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel info = new StackPanel { Orientation = Orientation.Vertical };
            info.Children.Add(new TextBlock
            {
                Text = character.Name,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = (Brush)FindResource("ClrTextPrimary")
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{(string.IsNullOrWhiteSpace(character.Server) ? LanguageManager.T("Character_UnknownServer") : character.Server)} — {JobHelper.GetDisplayName(character.Class)}",
                Style = (Style)FindResource("BodyText"),
                Opacity = 0.8
            });

            StackPanel actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            var editButton = new Button
            {
                Content = LanguageManager.T("Character_View_Button_Modify"),
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0),
                Style = (Style)FindResource("OutlineButton")
            };
            editButton.Click += (s, e) =>
            {
                var id = (int)card.Tag;
                var tempChar = TemporaryCharacters!.First(c => c.Id == id);
                var editView = new CharacterEditView(tempChar, this);
                ((LauncherWindow)Application.Current.MainWindow).SetPage(editView);
            };
            actions.Children.Add(editButton);

            var deleteButton = new Button
            {
                Content = LanguageManager.T("Character_View_Button_Delete"),
                Height = 30,
                Style = (Style)FindResource("OutlineButton")
            };
            deleteButton.Click += (s, e) =>
            {
                var id = (int)card.Tag;
                var tempChar = TemporaryCharacters!.FirstOrDefault(c => c.Id == id);
                if (tempChar != null)
                {
                    TemporaryCharacters!.Remove(tempChar);
                    try
                    {
                        string cacheDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cache", id.ToString());
                        if (Directory.Exists(cacheDir))
                        {
                            Directory.Delete(cacheDir, true);
                            Logger.Info($"Deleted cache for character '{tempChar.Name}' (ID: {id})");
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn($"Failed to delete cache for character '{tempChar.Name}': {ex.Message}");
                    }
                }

                RemoveCharacterCard(card);
            };
            actions.Children.Add(deleteButton);

            content.Children.Add(info);
            content.Children.Add(actions);
            Grid.SetColumn(actions, 1);
            card.Child = content;
            CharacterListPanel.Children.Add(card);

            var hoverShadow = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = (Color)FindResource("ColorAccent2"),
                BlurRadius = 25,
                ShadowDepth = 0,
                Opacity = 0.9
            };

            card.MouseEnter += (s, e) =>
            {
                var hoverAnim = new DoubleAnimation(1.0, 1.03, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new QuadraticEase()
                };
                card.Effect = hoverShadow;
                ((ScaleTransform)transformGroup.Children[0]).BeginAnimation(ScaleTransform.ScaleXProperty, hoverAnim);
                ((ScaleTransform)transformGroup.Children[0]).BeginAnimation(ScaleTransform.ScaleYProperty, hoverAnim);
            };

            card.MouseLeave += (s, e) =>
            {
                var leaveAnim = new DoubleAnimation(1.03, 1.0, TimeSpan.FromMilliseconds(150))
                {
                    EasingFunction = new QuadraticEase()
                };
                card.Effect = null;
                ((ScaleTransform)transformGroup.Children[0]).BeginAnimation(ScaleTransform.ScaleXProperty, leaveAnim);
                ((ScaleTransform)transformGroup.Children[0]).BeginAnimation(ScaleTransform.ScaleYProperty, leaveAnim);
            };

            if (animate)
                AnimateCardAppearance(card);
        }

        private int GenerateNextCharacterId()
        {
            return DataLayout.NextFreeId(SharedStorage.Layout.CharactersDir, TemporaryCharacters?.Select(c => c.Id) ?? []);
        }

        /// <summary>
        /// Saves the characters at once, then updates them from the Lodestone and saves what changed.
        /// </summary>
        public async void Save()
        {
            var mainWindow = (LauncherWindow)Application.Current.MainWindow;
            var overlay = mainWindow.BeginWork(LanguageManager.T("Character_View_Status_Characters"));

            try
            {
                var characters = ConfigManager.Current.Characters;
                characters.Clear();
                // Copies: what is edited after this point waits for the next save.
                characters.AddRange(TemporaryCharacters.Select(c => c.Clone()));
                ConfigManager.Save();

                Directory.CreateDirectory(SharedStorage.Layout.CharactersDir);

                int total = characters.Count;
                int index = 0;
                overlay.Progress.IsIndeterminate = false;
                overlay.Progress.Maximum = total;
                overlay.UpdateStatus(LanguageManager.T("Character_View_Status_Lodestone", 0, total));

                // Four at a time: fast, without flooding the Lodestone. The window is blocked meanwhile, so not for ever.
                using var gate = new SemaphoreSlim(4);
                using var limit = new CancellationTokenSource(LodestoneLimit);
                await Task.WhenAll(characters.ToList().Select(async character =>
                {
                    try
                    {
                        await gate.WaitAsync(limit.Token);
                        try
                        {
                            // A copy: an answer that comes too late must not change the saved character.
                            var updated = character.Clone();
                            if (await LodestoneFetcher.UpdateCharacterFromLodestoneAsync(updated).WaitAsync(limit.Token))
                            {
                                characters[characters.IndexOf(character)] = updated;
                                Logger.Info($"Lodestone data up to date for '{updated.Name}'.");
                            }
                            else
                            {
                                Logger.Warn($"Lodestone data update failed for '{character.Name}'.");
                            }
                        }
                        finally
                        {
                            gate.Release();
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        Logger.Warn($"The Lodestone did not answer in time for '{character.Name}'.");
                    }
                    catch (Exception ex)
                    {
                        Logger.Error($"Error updating Lodestone for '{character.Name}': {ex.Message}");
                    }
                    index++;
                    overlay.UpdateStatus(LanguageManager.T("Character_View_Status_Lodestone", index, total));
                    overlay.Progress.Value = index;
                }).ToList());

                overlay.UpdateStatus(LanguageManager.T("Character_View_Status_Config"));
                ConfigManager.Save();

                // Shows what the Lodestone changed.
                TemporaryCharacters = characters.Select(c => c.Clone()).ToList();
                RefreshCharacterList();
                overlay.UpdateStatus(LanguageManager.T("Character_View_Status_Done"));
                await Task.Delay(600);
            }
            finally
            {
                mainWindow.EndWork(overlay);
            }
        }

        private void AnimateCardAppearance(Border card)
        {
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() };
            var slideUp = new DoubleAnimation(30, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() };
            card.BeginAnimation(OpacityProperty, fadeIn);
            card.RenderTransform.BeginAnimation(TranslateTransform.YProperty, slideUp);
        }

        private void ShowElement(UIElement element)
        {
            element.Visibility = Visibility.Visible;
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
        }

        private void HideElement(UIElement element)
        {
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(150));
            fadeOut.Completed += (s, _) => element.Visibility = Visibility.Collapsed;
            element.BeginAnimation(OpacityProperty, fadeOut);
        }

        private void RemoveCharacterCard(Border card)
        {
            var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() };
            var slideDown = new DoubleAnimation(0, 30, TimeSpan.FromMilliseconds(250)) { EasingFunction = new QuadraticEase() };
            card.BeginAnimation(OpacityProperty, fadeOut);
            card.RenderTransform.BeginAnimation(TranslateTransform.YProperty, slideDown);
            fadeOut.Completed += (s, _) => CharacterListPanel.Children.Remove(card);
        }
    }
}
