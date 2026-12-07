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


using System.Linq;
using Greenshot.Base.Interfaces.Editor;
using Greenshot.Base.Languages;
using Greenshot.Editor.Drawing;
using Greenshot.Editor.Panels.ViewModels;
using Greenshot.Editor.Panels.Views;

namespace Greenshot.Editor.Panels.Sections
{
    /// <summary>
    /// The Text section of the Selection panel (beta): the text of the one selected text box or speech bubble as Markdown, with buttons
    /// for the formatting. A new text, a double click or "Edit text" opens it with the keyboard in the text.
    /// </summary>
    internal sealed class TextSection : IEditorSection
    {
        public const string SectionId = "Greenshot.Text";

        public string Id => SectionId;

        public string Title => Texts.Editor.SectionText;

        public int Order => EditorSectionOrder.Element;

        public bool ShowsPanel => false;

        public bool FillsHeight => false;

        public bool AppliesTo(IEditorPanelContext context) => TextContainer.EditsInPanel && SelectedText(context) != null;

        public object CreateViewModel(IEditorPanelContext context) => new TextSectionViewModel(context);

        public object CreateView(object viewModel) => new TextSectionView { DataContext = viewModel };

        /// <summary>
        /// The one selected text box or speech bubble, else null
        /// </summary>
        internal static TextContainer SelectedText(IEditorPanelContext context) =>
            context.CurrentSurface is Surface { SelectedElements: { Count: 1 } selected } && selected.First() is TextContainer text ? text : null;
    }
}
