/*
 * Greenshot - a free and open source screenshot tool
 * Copyright (C) 2007-2026 Thomas Braun, Jens Klingen, Robin Krom
 * 
 * For more information see: https://getgreenshot.org/
 * The Greenshot project is hosted on GitHub https://github.com/greenshot/greenshot
 * 
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */


using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// The value of a <see cref="ValueSlider"/> as a text box next to it: shows the value with its unit, and a typed value goes to the slider
    /// with Enter or when the focus leaves (Escape takes the value back, Up and Down change it in small steps). Faster than the slider
    /// for an exact value:
    /// <code>&lt;wpf:ValueSlider x:Name="SizeSlider" ValueFormat="{}{0:0} px" .../&gt;
    /// &lt;wpf:SliderValueBox Slider="{Binding ElementName=SizeSlider}"/&gt;</code>
    /// The box is named for a screen reader like its slider (the label of the slider).
    /// </summary>
    public class SliderValueBox : TextBox
    {
        public static readonly DependencyProperty SliderProperty = DependencyProperty.Register(
            nameof(Slider), typeof(ValueSlider), typeof(SliderValueBox), new PropertyMetadata(null, (d, e) => ((SliderValueBox)d).OnSliderChanged((ValueSlider)e.OldValue, (ValueSlider)e.NewValue)));

        public SliderValueBox()
        {
            MinWidth = 56;
            TextAlignment = TextAlignment.Right;
            VerticalAlignment = VerticalAlignment.Center;
            Loaded += (_, _) => NameLikeSlider();
        }

        /// <summary>
        /// The slider whose value this box shows and changes
        /// </summary>
        public ValueSlider Slider
        {
            get => (ValueSlider)GetValue(SliderProperty);
            set => SetValue(SliderProperty, value);
        }

        private void OnSliderChanged(ValueSlider oldSlider, ValueSlider newSlider)
        {
            if (oldSlider != null)
            {
                oldSlider.ValueChanged -= OnSliderValueChanged;
            }

            if (newSlider != null)
            {
                newSlider.ValueChanged += OnSliderValueChanged;
            }

            NameLikeSlider();
            ShowValue();
        }

        private void OnSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Not while typing: the text is the user's until it is taken
            if (!IsKeyboardFocusWithin)
            {
                ShowValue();
            }
        }

        private void NameLikeSlider()
        {
            if (Slider == null || AutomationProperties.GetLabeledBy(this) != null || !string.IsNullOrEmpty(AutomationProperties.GetName(this)))
            {
                return;
            }

            // A Label with the slider as target names the slider
            if (AutomationProperties.GetLabeledBy(Slider) is { } label)
            {
                AutomationProperties.SetLabeledBy(this, label);
            }
        }

        /// <summary>
        /// With the unit while not typing, only the number while typing
        /// </summary>
        private void ShowValue()
        {
            var slider = Slider;
            if (slider == null)
            {
                Text = string.Empty;
                return;
            }

            Text = IsKeyboardFocusWithin ? slider.Value.ToString("0.##", CultureInfo.CurrentCulture) : slider.ValueText;
        }

        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnGotKeyboardFocus(e);
            ShowValue();
            SelectAll();
        }

        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e)
        {
            base.OnLostKeyboardFocus(e);
            TakeValue();
            ShowValue();
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            var slider = Slider;
            if (slider != null && Keyboard.Modifiers == ModifierKeys.None)
            {
                switch (e.Key)
                {
                    case Key.Enter:
                        TakeValue();
                        ShowValue();
                        SelectAll();
                        e.Handled = true;
                        return;
                    case Key.Escape when Text != slider.Value.ToString("0.##", CultureInfo.CurrentCulture):
                        // Back to the value, a second Escape goes on to the window
                        ShowValue();
                        SelectAll();
                        e.Handled = true;
                        return;
                    case Key.Up or Key.Down:
                        TakeValue();
                        slider.SetTypedValue(slider.Value + (e.Key == Key.Up ? slider.SmallChange : -slider.SmallChange));
                        ShowValue();
                        SelectAll();
                        e.Handled = true;
                        return;
                }
            }

            base.OnPreviewKeyDown(e);
        }

        /// <summary>
        /// The typed value goes to the slider; a text which isn't a number is ignored and shows the value again
        /// </summary>
        private void TakeValue()
        {
            var slider = Slider;
            if (slider != null && ValueSlider.TryParseValue(Text, out double value))
            {
                slider.SetTypedValue(value);
            }
        }
    }
}
