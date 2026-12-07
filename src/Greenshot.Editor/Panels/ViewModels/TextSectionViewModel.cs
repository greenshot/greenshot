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
using System.ComponentModel;
using System.Linq;
using Greenshot.Base.Expressions;
using Greenshot.Base.Interfaces.Editor;
using Greenshot.Editor.Drawing;
using Greenshot.Editor.Panels.Sections;

namespace Greenshot.Editor.Panels.ViewModels
{
    /// <summary>
    /// The Text section: the Markdown of the selected text. Typing changes the text at once, typing in a row is one undo step. A plain text
    /// (e.g. from 1.3) shows as Markdown which looks the same, it becomes Markdown with the first change. No UI toolkit here.
    /// </summary>
    internal sealed class TextSectionViewModel : INotifyPropertyChanged, IDisposable
    {
        private readonly IEditorPanelContext _context;
        private Surface _surface;
        private TextContainer _text;
        private string _source = string.Empty;

        public TextSectionViewModel(IEditorPanelContext context)
        {
            _context = context;
            _context.SelectionChanged += OnChanged;
            _context.CurrentSurfaceChanged += OnSurfaceChanged;
            _context.ElementsChanged += OnChanged;
            AttachSurface();
            Refresh();
        }

        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// The view moves the keyboard into the text: a new text, a double click, "Edit text"
        /// </summary>
        public event EventHandler FocusRequested;

        /// <summary>
        /// The colors of the color buttons, as they are written in the Markdown
        /// </summary>
        public static string[] Colors { get; } = { "black", "white", "gray", "red", "orange", "gold", "green", "blue", "purple", "magenta" };

        /// <summary>
        /// The sizes of the size list, relative, so they grow and shrink with the text
        /// </summary>
        public static string[] Sizes { get; } = { "50%", "75%", "125%", "150%", "200%", "300%" };

        /// <summary>
        /// The Markdown of the selected text
        /// </summary>
        public string Source
        {
            get => _source;
            set
            {
                value ??= string.Empty;
                if (value == _source)
                {
                    return;
                }

                _source = value;
                UpdateProblem();
                if (_text != null && _surface != null)
                {
                    _text.ChangeMarkdown(value);
                    _surface.Modified = true;
                }
            }
        }

        /// <summary>
        /// What is wrong with a ${...} in the text, empty when nothing; the text is drawn as it is typed until it is right
        /// </summary>
        public string Problem { get; private set; } = string.Empty;

        public bool HasProblem => Problem.Length > 0;

        /// <summary>
        /// The values and functions a text can use, for the help window
        /// </summary>
        public static System.Collections.Generic.IReadOnlyList<ExpressionHelpEntry> VariablesHelp() => ExpressionHelp.For(TemplatePurpose.Markdown);

        private void UpdateProblem()
        {
            string problem = _source.IndexOf("${", StringComparison.Ordinal) < 0
                ? string.Empty
                : VariableResolver.Instance.Validate(_source, TemplatePurpose.Markdown).FirstOrDefault(error => !error.IsWarning)?.Message ?? string.Empty;
            if (problem == Problem)
            {
                return;
            }

            Problem = problem;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Problem)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HasProblem)));
        }

        /// <summary>
        /// The keyboard goes back to the canvas
        /// </summary>
        public void FocusCanvas() => _context.FocusCanvas();

        /// <summary>
        /// When the selected text asked to be edited: raise <see cref="FocusRequested"/> once
        /// </summary>
        public void TakeEditRequest()
        {
            if (_surface == null || _text == null || !ReferenceEquals(_surface.TextToEdit, _text))
            {
                return;
            }

            _surface.TextToEdit = null;
            FocusRequested?.Invoke(this, EventArgs.Empty);
        }

        private void AttachSurface()
        {
            if (_surface != null)
            {
                _surface.TextEditingRequested -= OnTextEditingRequested;
            }

            _surface = _context.CurrentSurface as Surface;
            if (_surface != null)
            {
                _surface.TextEditingRequested += OnTextEditingRequested;
            }
        }

        private void OnSurfaceChanged(object sender, EventArgs e)
        {
            AttachSurface();
            Refresh();
        }

        private void OnChanged(object sender, EventArgs e) => Refresh();

        private void OnTextEditingRequested(object sender, EventArgs e)
        {
            Refresh();
            TakeEditRequest();
        }

        /// <summary>
        /// Show the text of the selected element, e.g. after another one was selected or a change was undone
        /// </summary>
        private void Refresh()
        {
            _text = TextSection.SelectedText(_context);
            string source = _text?.MarkdownSource ?? string.Empty;
            if (source == _source)
            {
                return;
            }

            _source = source;
            UpdateProblem();
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Source)));
        }

        public void Dispose()
        {
            _context.SelectionChanged -= OnChanged;
            _context.CurrentSurfaceChanged -= OnSurfaceChanged;
            _context.ElementsChanged -= OnChanged;
            if (_surface != null)
            {
                _surface.TextEditingRequested -= OnTextEditingRequested;
                _surface = null;
            }
        }
    }
}
