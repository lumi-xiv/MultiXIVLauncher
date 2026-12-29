using MultiXIVLauncher.Core.Themes;
using MultiXIVLauncher.Services;
using MultiXIVLauncher.Utils.Interfaces;
using MultiXIVLauncher.View.Headers;
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MultiXIVLauncher.View
{
    /// <summary>
    /// Chooses, makes and changes the themes. The whole launcher shows the theme being changed, but nothing is written
    /// before <see cref="Save"/>: leaving the page puts the saved theme back.
    /// </summary>
    public partial class ThemesView : UserControl, ISavableView
    {
        private readonly ThemeEditor _editor = new(ThemeService.Own, ThemeService.Active.Name);
        private readonly ColorItem[] _colors;

        /// <summary>
        /// True while the program fills the lists, which is not a choice of the user.
        /// </summary>
        private bool _filling;

        /// <param name="back">What the Back button does.</param>
        public ThemesView(Action back)
        {
            InitializeComponent();
            ((LauncherWindow)Application.Current.MainWindow).SetHeaderContent(new SettingsHeader(back));

            TxtName.MaxLength = ThemeList.MaxNameLength;
            // By line, two on each.
            _colors =
            [
                new(LanguageManager.T("Themes_Color_Background"), p => p.Background, (p, color) => p with { Background = color }),
                new(LanguageManager.T("Themes_Color_Button"), p => p.Button, (p, color) => p with { Button = color }),
                new(LanguageManager.T("Themes_Color_Card"), p => p.Card, (p, color) => p with { Card = color }),
                new(LanguageManager.T("Themes_Color_Hover"), p => p.Hover, (p, color) => p with { Hover = color }),
                new(LanguageManager.T("Themes_Color_Text"), p => p.Text, (p, color) => p with { Text = color }),
                new(LanguageManager.T("Themes_Color_Title"), p => p.Title, (p, color) => p with { Title = color }),
            ];
            ColorList.ItemsSource = _colors;
            ColorList.SelectedIndex = 0;
            Editor.Changed += ChangeColor;
            ShowTheme();
        }

        private ColorItem Selected => (ColorItem)ColorList.SelectedItem ?? _colors[0];

        public void Save()
        {
            FinishRename(accept: true);

            if (ThemeReadability.IsUnusable(_editor.Current.Colors)
                && MessageBox.Show(LanguageManager.T("Themes_Unreadable_Confirm"), "MultiXIVLauncher",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            ThemeService.Save(_editor.Own, _editor.Current.Name);
        }

        private void Page_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeService.Show(_editor.Current.Colors);
        }

        private void Page_Unloaded(object sender, RoutedEventArgs e)
        {
            ThemeService.ShowActive();
        }

        /// <summary>
        /// Shows the current theme on this page and on the whole launcher.
        /// </summary>
        private void ShowTheme()
        {
            Theme theme = _editor.Current;

            _filling = true;
            ThemeSelect.ItemsSource = _editor.All.ToList();
            ThemeSelect.SelectedItem = theme;
            _filling = false;

            BtnRename.IsEnabled = BtnDelete.IsEnabled = _editor.IsOwn;
            BtnRename.Opacity = BtnDelete.Opacity = _editor.IsOwn ? 1 : 0.4;
            // Hidden, not collapsed: the sliders must not move under the mouse when a copy is made.
            BuiltInHint.Visibility = _editor.IsOwn ? Visibility.Hidden : Visibility.Visible;

            foreach (ColorItem color in _colors)
                color.Show(theme.Colors);
            Editor.Value = Selected.Get(theme.Colors);
            ShareResult.Text = "";
            Warnings.ItemsSource = ThemeReadability.Check(theme.Colors).Select(warning => "⚠ " + Describe(warning)).ToList();

            ThemeService.Show(theme.Colors);
        }

        private static string Describe(ReadabilityWarning warning)
        {
            // Rounded down: 4.46 is not enough, and must not be shown as 4.5.
            double contrast = Math.Floor(warning.Contrast * 10) / 10, needed = warning.Needed;
            return warning.Pair switch
            {
                ReadabilityPair.TextOnBackground => LanguageManager.T("Themes_Warning_TextOnBackground", contrast, needed),
                ReadabilityPair.TextOnCard => LanguageManager.T("Themes_Warning_TextOnCard", contrast, needed),
                ReadabilityPair.TitleOnBackground => LanguageManager.T("Themes_Warning_TitleOnBackground", contrast, needed),
                ReadabilityPair.TitleOnCard => LanguageManager.T("Themes_Warning_TitleOnCard", contrast, needed),
                _ => LanguageManager.T("Themes_Warning_ButtonOnCard", contrast, needed),
            };
        }

        private void ChangeColor(Rgb color)
        {
            _editor.ChangeColors(Selected.With(_editor.Current.Colors, color));
            ShowTheme();
        }

        private void ColorList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Ctrl and a click on the chosen colour leaves none: the sliders would change one without showing which.
            if (ColorList.SelectedItem == null && e.RemovedItems.Count > 0)
            {
                ColorList.SelectedItem = e.RemovedItems[0];
                return;
            }
            Editor.Value = Selected.Get(_editor.Current.Colors);
        }

        private void ThemeSelect_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filling || ThemeSelect.SelectedItem is not Theme theme)
                return;

            _editor.Choose(theme.Name);
            ShowTheme();
        }

        private void Default_Click(object sender, RoutedEventArgs e)
        {
            FinishRename(accept: false);
            _editor.Choose(BuiltInThemes.Default.Name);
            ShowTheme();
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            FinishRename(accept: true);
            ShareResult.Text = "";
            if (TryClipboard(() => Clipboard.SetText(ThemeCode.Write(_editor.Current))))
                ShareResult.Text = LanguageManager.T("Themes_Copy_Done");
        }

        private void Paste_Click(object sender, RoutedEventArgs e)
        {
            FinishRename(accept: true);
            string text = "";
            if (!TryClipboard(() => text = Clipboard.GetText()))
                return;

            if (!ThemeCode.TryRead(text, out Theme? theme))
            {
                MessageBox.Show(LanguageManager.T("Themes_Paste_Invalid"), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _editor.Add(theme!);
            ShowTheme();
            ShareResult.Text = LanguageManager.T("Themes_Paste_Done");
        }

        /// <summary>
        /// Only one program at a time can use the clipboard: another one may hold it, even after the attempts made by Windows.
        /// </summary>
        private static bool TryClipboard(Action use)
        {
            try
            {
                use();
                return true;
            }
            catch (ExternalException ex)
            {
                Logger.Warn($"The clipboard could not be used: {ex.Message}");
                MessageBox.Show(LanguageManager.T("Themes_Clipboard_Busy"), "MultiXIVLauncher", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        private void Duplicate_Click(object sender, RoutedEventArgs e)
        {
            _editor.Duplicate();
            ShowTheme();
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show(LanguageManager.T("Themes_Delete_Confirm", _editor.Current.Name), LanguageManager.T("Themes_Delete_Title"),
                    MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;

            _editor.Delete();
            ShowTheme();
        }

        private void Rename_Click(object sender, RoutedEventArgs e)
        {
            ChoicePanel.Visibility = Visibility.Collapsed;
            RenamePanel.Visibility = Visibility.Visible;
            TxtName.Text = _editor.Current.Name;
            TxtName.Focus();
            TxtName.SelectAll();
        }

        private void RenameOk_Click(object sender, RoutedEventArgs e) => FinishRename(accept: true);

        private void RenameCancel_Click(object sender, RoutedEventArgs e) => FinishRename(accept: false);

        private void TxtName_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is Key.Enter or Key.Escape)
            {
                FinishRename(accept: e.Key == Key.Enter);
                e.Handled = true;
            }
        }

        /// <summary>
        /// Closes the name field, if it is open. An empty name changes nothing.
        /// </summary>
        private void FinishRename(bool accept)
        {
            if (RenamePanel.Visibility != Visibility.Visible)
                return;

            ChoicePanel.Visibility = Visibility.Visible;
            RenamePanel.Visibility = Visibility.Collapsed;
            if (accept && _editor.Rename(TxtName.Text))
                ShowTheme();
        }

        /// <summary>
        /// One of the six colours, as shown in the list.
        /// </summary>
        private sealed class ColorItem(string label, Func<ThemePalette, Rgb> get, Func<ThemePalette, Rgb, ThemePalette> with) : INotifyPropertyChanged
        {
            public event PropertyChangedEventHandler? PropertyChanged;

            public string Label { get; } = label;

            public string Code { get; private set; } = "";

            public Brush? Brush { get; private set; }

            public Rgb Get(ThemePalette palette) => get(palette);

            public ThemePalette With(ThemePalette palette, Rgb color) => with(palette, color);

            public void Show(ThemePalette palette)
            {
                Rgb color = get(palette);
                if (Code == color.ToString())
                    return;

                Code = color.ToString();
                Brush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
            }
        }
    }
}
