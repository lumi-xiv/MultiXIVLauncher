using MultiXIVLauncher.Core.Themes;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MultiXIVLauncher.View.Components
{
    /// <summary>
    /// Chooses a colour with three sliders, or by its code. WPF has nothing for it.
    /// </summary>
    public partial class ColorEditor : UserControl
    {
        private Rgb _value;
        private bool _updating;

        public ColorEditor()
        {
            InitializeComponent();
            ShowSliders();
            ShowCode();
        }

        /// <summary>
        /// Raised when the player chooses another colour, not when the program does.
        /// </summary>
        public event Action<Rgb>? Changed;

        public Rgb Value
        {
            get => _value;
            set
            {
                // The page gives back the colour it was just told: the sliders must not move under the mouse.
                if (value == _value)
                    return;

                _value = value;
                ShowSliders();
                ShowCode();
            }
        }

        private void Slider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updating || !IsInitialized)
                return;

            // The sliders keep their own places: a gray has no hue, and would send the first one back to red.
            Rgb color = Rgb.FromHsl(Hue.Value, Saturation.Value / 100, Lightness.Value / 100);
            PaintSliders();
            if (color == _value)
                return;

            _value = color;
            ShowCode();
            Changed?.Invoke(color);
        }

        private void Code_TextChanged(object sender, TextChangedEventArgs e)
        {
            // Half typed: wait for the rest.
            if (_updating || !Rgb.TryParse(Code.Text, out Rgb color) || color == _value)
                return;

            _value = color;
            ShowSliders();
            Changed?.Invoke(color);
        }

        private void Code_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            ShowCode();
        }

        private void ShowCode()
        {
            _updating = true;
            Code.Text = _value.ToString();
            _updating = false;
        }

        private void ShowSliders()
        {
            var (hue, saturation, lightness) = _value.ToHsl();
            _updating = true;
            if (saturation > 0)
                Hue.Value = hue;
            Saturation.Value = saturation * 100;
            Lightness.Value = lightness * 100;
            _updating = false;
            PaintSliders();
        }

        /// <summary>
        /// Shows on each slider the colours it leads to.
        /// </summary>
        private void PaintSliders()
        {
            double hue = Hue.Value, saturation = Saturation.Value / 100, lightness = Lightness.Value / 100;
            Hue.Background = Gradient(6, part => Rgb.FromHsl(part * 360, 1, 0.5));
            Saturation.Background = Gradient(1, part => Rgb.FromHsl(hue, part, lightness));
            Lightness.Background = Gradient(2, part => Rgb.FromHsl(hue, saturation, part));
        }

        private static LinearGradientBrush Gradient(int steps, Func<double, Rgb> colorAt)
        {
            var stops = Enumerable.Range(0, steps + 1).Select(step =>
            {
                double part = (double)step / steps;
                Rgb color = colorAt(part);
                return new GradientStop(Color.FromRgb(color.R, color.G, color.B), part);
            });
            var brush = new LinearGradientBrush(new GradientStopCollection(stops), 0);
            brush.Freeze();
            return brush;
        }
    }
}
