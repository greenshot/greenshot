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


using System;
using System.Drawing.Text;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Greenshot.Editor.Panels.ViewModels;

namespace Greenshot.Editor.Panels.Views
{
    /// <summary>
    /// The Markdown of the selected text: the buttons, Ctrl+B, Ctrl+I and Ctrl+U put the formatting around the selected part (or the caret),
    /// Esc goes back to the canvas
    /// </summary>
    public partial class TextSectionView
    {
        private TextSectionViewModel _viewModel;
        private bool _resetting;

        public TextSectionView()
        {
            InitializeComponent();
            using (var fonts = new InstalledFontCollection())
            {
                FontBox.ItemsSource = fonts.Families.Select(family => family.Name).ToList();
            }

            DataContextChanged += (_, _) => Attach(DataContext as TextSectionViewModel);
            Loaded += (_, _) => _viewModel?.TakeEditRequest();
            Unloaded += (_, _) => Attach(null);
        }

        private void Attach(TextSectionViewModel viewModel)
        {
            if (_viewModel != null)
            {
                _viewModel.FocusRequested -= OnFocusRequested;
            }

            _viewModel = viewModel;
            if (_viewModel != null)
            {
                _viewModel.FocusRequested += OnFocusRequested;
            }
        }

        /// <summary>
        /// After the panel moved the keyboard to its first control: into the text, at its end
        /// </summary>
        private void OnFocusRequested(object sender, EventArgs e) =>
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                SourceBox.Focus();
                Keyboard.Focus(SourceBox);
                SourceBox.CaretIndex = SourceBox.Text.Length;
            }));

        /// <summary>
        /// Put before and after around the selected part, which stays selected
        /// </summary>
        private void Wrap(string before, string after)
        {
            int start = SourceBox.SelectionStart, length = SourceBox.SelectionLength;
            SourceBox.SelectedText = before + SourceBox.SelectedText + after;
            SourceBox.Select(start + before.Length, length);
            SourceBox.Focus();
        }

        private void Bold_Click(object sender, RoutedEventArgs e) => Wrap("**", "**");

        private void Italic_Click(object sender, RoutedEventArgs e) => Wrap("*", "*");

        private void Underline_Click(object sender, RoutedEventArgs e) => Wrap("++", "++");

        private void Strikeout_Click(object sender, RoutedEventArgs e) => Wrap("~~", "~~");

        private void Code_Click(object sender, RoutedEventArgs e) => Wrap("`", "`");

        /// <summary>
        /// A bullet at the start of the line of the caret
        /// </summary>
        private void Bullet_Click(object sender, RoutedEventArgs e)
        {
            int caret = SourceBox.CaretIndex;
            int lineStart = caret == 0 ? 0 : SourceBox.Text.LastIndexOf('\n', caret - 1) + 1;
            SourceBox.Text = SourceBox.Text.Insert(lineStart, "- ");
            SourceBox.CaretIndex = caret + 2;
            SourceBox.Focus();
        }

        /// <summary>
        /// The values and functions a text can use; Enter in the list copies one, to paste it into the text
        /// </summary>
        private void Variables_Click(object sender, RoutedEventArgs e) =>
            Base.Wpf.Views.ExpressionHelpWindow.ShowFor(TextSectionViewModel.VariablesHelp(), Window.GetWindow(this));

        private void Color_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: string color })
            {
                Wrap("[", "]{color=" + color + "}");
            }
        }

        private void Size_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_resetting && SizeBox.SelectedItem is string size)
            {
                Wrap("[", "]{size=" + size + "}");
                Reset(SizeBox);
            }
        }

        private void Font_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_resetting && FontBox.SelectedItem is string font)
            {
                Wrap("[", "]{font=\"" + font + "\"}");
                Reset(FontBox);
            }
        }

        /// <summary>
        /// The lists apply a choice once, then show nothing again
        /// </summary>
        private void Reset(ComboBox comboBox)
        {
            _resetting = true;
            comboBox.SelectedIndex = -1;
            _resetting = false;
        }

        private void Source_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                _viewModel?.FocusCanvas();
                e.Handled = true;
                return;
            }

            if (Keyboard.Modifiers != ModifierKeys.Control)
            {
                return;
            }

            switch (e.Key)
            {
                case Key.B:
                    Wrap("**", "**");
                    e.Handled = true;
                    break;
                case Key.I:
                    Wrap("*", "*");
                    e.Handled = true;
                    break;
                case Key.U:
                    Wrap("++", "++");
                    e.Handled = true;
                    break;
            }
        }
    }
}
