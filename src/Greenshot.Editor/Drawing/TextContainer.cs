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
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows.Forms;
using Dapplo.Ini;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Gdi32;
using Greenshot.Base.Core;
using Greenshot.Base.Expressions;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Base.Languages;
using Greenshot.Editor.Drawing.Fields;
using Greenshot.Editor.Memento;
using Greenshot.ImageSharpDrawing;
using SharpTexts = Greenshot.ImageSharpDrawing.Texts;
using Texts = Greenshot.Base.Languages.Texts;
using SixLabors.ImageSharp.PixelFormats;

namespace Greenshot.Editor.Drawing
{
    /// <summary>
    /// Represents a textbox (extends RectangleContainer for border/background support
    /// </summary>
    [Serializable]
    public class TextContainer : RectangleContainer, ITextContainer
    {
        // If makeUndoable is true the next text-change will make the change undoable.
        // This is set to true AFTER the first change is made, as there is already a "add element" on the undo stack
        // Although the name is wrong, we can't change it due to file serialization
        // ReSharper disable once InconsistentNaming
        private bool makeUndoable;
        [NonSerialized] private Font _font;
        public Font Font => _font;

        [NonSerialized] private TextBox _textBox;

        /// <summary>
        /// The StringFormat object is not serializable!!
        /// </summary>
        [NonSerialized] private StringFormat _stringFormat = new StringFormat();

        public StringFormat StringFormat => _stringFormat;

        // Although the name is wrong, we can't change it due to file serialization
        // ReSharper disable once InconsistentNaming
        private string text;

        /// <summary>
        /// The text is Markdown (see <see cref="MarkdownText"/>). Files of 1.3 don't have it: their texts are plain. 1.3 ignores it and shows the
        /// Markdown as it is. The name can't change due to file serialization.
        /// </summary>
        // ReSharper disable once InconsistentNaming
        [OptionalField(VersionAdded = 2)]
        private bool textIsMarkdown;

        /// <summary>
        /// The formatted text drawn last and what it was drawn for (see <see cref="DrawFormattedText"/>)
        /// </summary>
        [NonSerialized] private Bitmap _formattedTextBitmap;

        [NonSerialized] private string _formattedTextKey;

        /// <summary>
        /// The Markdown last checked for variables, and whether its ${...} can be filled in (see <see cref="RenderedMarkdown"/>)
        /// </summary>
        [NonSerialized] private string _checkedTemplate;

        [NonSerialized] private bool _templateUsable;

        /// <summary>
        /// The text is Markdown: drawn formatted, edited in the Text section of the editor's panel
        /// </summary>
        public bool IsMarkdown => textIsMarkdown;

        // there is a binding on the following property!
        public string Text
        {
            get => text;
            set => ChangeText(value, true);
        }

        internal void ChangeText(string newText, bool allowUndoable)
        {
            if ((text != null || newText == null) && string.Equals(text, newText)) return;

            if (makeUndoable && allowUndoable && IsUndoable)
            {
                makeUndoable = false;
                _parent.MakeUndoable(new TextChangeMemento(this), false);
            }

            text = newText;
            OnPropertyChanged("Text");
        }

        /// <summary>
        /// The text as Markdown, e.g. from the Text section: one undo step for the typing in a row. A plain text becomes Markdown.
        /// </summary>
        internal void ChangeMarkdown(string markdown)
        {
            markdown ??= string.Empty;
            if (textIsMarkdown && string.Equals(text, markdown))
            {
                return;
            }

            if (IsUndoable)
            {
                _parent.MakeUndoable(new TextChangeMemento(this), true);
            }

            Invalidate();
            textIsMarkdown = true;
            text = markdown;
            OnPropertyChanged("Text");
            Invalidate();
        }

        /// <summary>
        /// The text with its kind as it was, for undo and redo
        /// </summary>
        internal void RestoreText(string oldText, bool isMarkdown)
        {
            textIsMarkdown = isMarkdown;
            ChangeText(oldText, false);
        }

        /// <summary>
        /// The text as Markdown: a plain text escaped, so it shows the same
        /// </summary>
        internal string MarkdownSource => textIsMarkdown ? text ?? string.Empty : MarkdownText.Escape(text).Replace("${", "$${");

        /// <summary>
        /// The Markdown with its ${...} filled in with the values of the capture now (e.g. ${payload.title}, ${time.now}); values are escaped,
        /// they show as they are. With a problem in a ${...} (shown in the Text section) the text is drawn as it is typed.
        /// </summary>
        internal string RenderedMarkdown()
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("${", StringComparison.Ordinal) < 0)
            {
                return text;
            }

            if (!string.Equals(_checkedTemplate, text, StringComparison.Ordinal))
            {
                _checkedTemplate = text;
                _templateUsable = !VariableResolver.Instance.Validate(text, TemplatePurpose.Markdown).Any(error => !error.IsWarning);
            }

            if (!_templateUsable)
            {
                return text;
            }

            try
            {
                return VariableResolver.Instance.Render(text, TemplatePurpose.Markdown, VariableScope.ForCapture(InternalParent?.CaptureDetails));
            }
            catch (Exception ex) when (ex is TemplateException or FormatException)
            {
                return text;
            }
        }

        /// <summary>
        /// Texts are edited in the Text section of the panel (with Markdown) instead of on the canvas: a beta feature for now
        /// </summary>
        internal static bool EditsInPanel => IniConfigRegistry.GetSection<ICoreConfiguration>()?.IsBetaTester == true;

        public TextContainer(ISurface parent) : base(parent)
        {
            Init();
        }

        protected override void InitializeFields()
        {
            AddField(GetType(), FieldType.LINE_THICKNESS, 2);
            AddField(GetType(), FieldType.LINE_COLOR, Color.Red);
            AddField(GetType(), FieldType.SHADOW, true);
            AddField(GetType(), FieldType.FONT_ITALIC, false);
            AddField(GetType(), FieldType.FONT_BOLD, false);
            AddField(GetType(), FieldType.FILL_COLOR, Color.Transparent);
            AddField(GetType(), FieldType.FONT_FAMILY, FontFamily.GenericSansSerif.Name);
            AddField(GetType(), FieldType.FONT_SIZE, 11f);
            AddField(GetType(), FieldType.TEXT_HORIZONTAL_ALIGNMENT, StringAlignment.Center);
            AddField(GetType(), FieldType.TEXT_VERTICAL_ALIGNMENT, StringAlignment.Center);
        }

        /// <summary>
        /// Do some logic to make sure all field are initiated correctly
        /// </summary>
        /// <param name="streamingContext">StreamingContext</param>
        protected override void OnDeserialized(StreamingContext streamingContext)
        {
            base.OnDeserialized(streamingContext);
            Init();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_font != null)
                {
                    _font.Dispose();
                    _font = null;
                }

                if (_stringFormat != null)
                {
                    _stringFormat.Dispose();
                    _stringFormat = null;
                }

                if (_textBox != null)
                {
                    _textBox.Dispose();
                    _textBox = null;
                }

                _formattedTextBitmap?.Dispose();
                _formattedTextBitmap = null;
                _formattedTextKey = null;
            }

            base.Dispose(disposing);
        }

        private void Init()
        {
            _stringFormat = new StringFormat
            {
                Trimming = StringTrimming.EllipsisWord
            };

            CreateTextBox();

            UpdateFormat();
            UpdateTextBoxFormat();

            PropertyChanged += TextContainer_PropertyChanged;
            FieldChanged += TextContainer_FieldChanged;
        }

        protected override void SwitchParent(ISurface newParent)
        {
            if (InternalParent != null)
            {
                InternalParent.SizeChanged -= Parent_SizeChanged;
            }

            base.SwitchParent(newParent);
            if (InternalParent != null)
            {
                InternalParent.SizeChanged += Parent_SizeChanged;
            }
        }

        private void Parent_SizeChanged(object sender, EventArgs e)
        {
            UpdateTextBoxPosition();
            UpdateTextBoxFont();
        }

        public override void ApplyBounds(NativeRectFloat newBounds)
        {
            base.ApplyBounds(newBounds);
            UpdateTextBoxPosition();
        }

        public override void Invalidate()
        {
            base.Invalidate();
            if (_textBox != null && _textBox.Visible)
            {
                _textBox.Invalidate();
            }
        }

        public void FitToText()
        {
            Size textSize = TextRenderer.MeasureText(text, _font);
            int lineThickness = GetFieldValueAsInt(FieldType.LINE_THICKNESS);
            Width = textSize.Width + lineThickness;
            Height = textSize.Height + lineThickness;
        }

        private void TextContainer_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_textBox == null)
            {
                return;
            }

            if (_textBox.Visible)
            {
                _textBox.Invalidate();
            }

            UpdateTextBoxPosition();
            UpdateTextBoxFormat();
            if (e.PropertyName.Equals("Selected"))
            {
                if (!Selected && _textBox.Visible)
                {
                    HideTextBox();
                }
                else if (Selected && Status == EditStatus.DRAWING)
                {
                    if (EditsInPanel)
                    {
                        // A new text: Markdown from the start, there is nothing to convert. It is edited in the panel once it is drawn
                        // (see HandleMouseUp), the keyboard doesn't leave the canvas while the mouse draws it.
                        if (string.IsNullOrEmpty(text))
                        {
                            textIsMarkdown = true;
                        }
                    }
                    else
                    {
                        ShowTextBox();
                    }
                }
                else if (InternalParent != null && Selected && Status == EditStatus.IDLE && _textBox.Visible)
                {
                    // Fix (workaround) for BUG-1698
                    InternalParent.KeysLocked = true;
                }
            }

            if (_textBox.Visible)
            {
                _textBox.Invalidate();
            }
        }

        private void TextContainer_FieldChanged(object sender, FieldChangedEventArgs e)
        {
            if (_textBox == null)
            {
                return;
            }

            if (_textBox.Visible)
            {
                _textBox.Invalidate();
            }

            // Only dispose the font, and re-create it, when a font field has changed.
            if (e.Field.FieldType.Name.StartsWith("FONT"))
            {
                if (_font != null)
                {
                    _font.Dispose();
                    _font = null;
                }

                UpdateFormat();
            }
            else
            {
                UpdateAlignment();
            }

            UpdateTextBoxFormat();

            if (_textBox.Visible)
            {
                _textBox.Invalidate();
            }
        }

        /// <summary>
        /// The new text is drawn: with the panel, its text is edited there now
        /// </summary>
        public override void HandleMouseUp(int x, int y)
        {
            base.HandleMouseUp(x, y);
            if (EditsInPanel)
            {
                StartEditing();
            }
        }

        public override void OnDoubleClick()
        {
            StartEditing();
        }

        /// <summary>
        /// Edit the text: in the Text section of the panel (beta), else in the text box on the canvas
        /// </summary>
        private void StartEditing()
        {
            if (EditsInPanel && InternalParent is Surface surface)
            {
                surface.RequestTextEditing(this);
                return;
            }

            ShowTextBox();
        }

        public override void AddContextMenuItems(ContextMenuStrip menu, ISurface surface, MouseEventArgs mouseEventArgs)
        {
            // The surface asks every element, only the selected text adds its item
            if (!Selected)
            {
                return;
            }

            var editItem = new ToolStripMenuItem(Texts.Editor.EditText);
            editItem.Click += (_, _) => StartEditing();
            menu.Items.Add(editItem);
        }

        private void CreateTextBox()
        {
            _textBox = new TextBox
            {
                ImeMode = ImeMode.NoControl,
                Multiline = true,
                AcceptsTab = true,
                AcceptsReturn = true,
                BorderStyle = BorderStyle.None,
                Visible = false,
                Font = new Font(FontFamily.GenericSansSerif, 1) // just need something non-default here
            };

            _textBox.DataBindings.Add("Text", this, "Text", false, DataSourceUpdateMode.OnPropertyChanged);
            _textBox.LostFocus += TextBox_LostFocus;
            _textBox.KeyDown += textBox_KeyDown;
        }

        private void ShowTextBox()
        {
            if (InternalParent != null)
            {
                InternalParent.KeysLocked = true;
                InternalParent.Controls.Add(_textBox);
            }

            EnsureTextBoxContrast();
            if (_textBox != null)
            {
                _textBox.Show();
                _textBox.Focus();
            }
        }

        /// <summary>
        /// Makes textbox background dark if text color is very bright
        /// </summary>
        private void EnsureTextBoxContrast()
        {
            if (_textBox == null)
            {
                return;
            }

            Color lc = GetFieldValueAsColor(FieldType.LINE_COLOR);
            if (lc.R > 203 && lc.G > 203 && lc.B > 203)
            {
                _textBox.BackColor = Color.FromArgb(51, 51, 51);
            }
            else
            {
                _textBox.BackColor = Color.White;
            }
        }

        private void HideTextBox()
        {
            InternalParent?.Focus();
            _textBox?.Hide();
            if (InternalParent == null)
            {
                return;
            }

            InternalParent.KeysLocked = false;
            if (_textBox != null)
            {
                InternalParent.Controls.Remove(_textBox);
            }
        }

        /// <summary>
        /// Make sure the size of the font is scaled
        /// </summary>
        /// <param name="matrix"></param>
        public override void Transform(Matrix matrix)
        {
            var rect = new NativeRect(Left, Top, Width, Height).Normalize();
            int pixelsBefore = rect.Width * rect.Height;

            // Transform this container
            base.Transform(matrix);
            rect = new NativeRect(Left, Top, Width, Height).Normalize();

            int pixelsAfter = rect.Width * rect.Height;

            // Guard against zero-area containers (e.g. a collapsed/degenerate rectangle
            // loaded from an old file) which would produce Infinity/NaN for the scale
            // factor and corrupt FONT_SIZE, ultimately causing ArgumentException in GDI.
            if (pixelsBefore > 0)
            {
                float factor = pixelsAfter / (float) pixelsBefore;
                float fontSize = GetFieldValueAsFloat(FieldType.FONT_SIZE);
                fontSize = Math.Max(1f, fontSize * factor);
                SetFieldValue(FieldType.FONT_SIZE, fontSize);
            }

            UpdateFormat();
        }

        private Font CreateFont(string fontFamilyName, bool fontBold, bool fontItalic, float fontSize)
        {
            FontStyle fontStyle = FontStyle.Regular;

            bool hasStyle = false;
            using var fontFamily = new FontFamily(fontFamilyName);
            bool boldAvailable = fontFamily.IsStyleAvailable(FontStyle.Bold);
            if (fontBold && boldAvailable)
            {
                fontStyle |= FontStyle.Bold;
                hasStyle = true;
            }

            bool italicAvailable = fontFamily.IsStyleAvailable(FontStyle.Italic);
            if (fontItalic && italicAvailable)
            {
                fontStyle |= FontStyle.Italic;
                hasStyle = true;
            }

            if (!hasStyle)
            {
                bool regularAvailable = fontFamily.IsStyleAvailable(FontStyle.Regular);
                if (regularAvailable)
                {
                    fontStyle = FontStyle.Regular;
                }
                else
                {
                    if (boldAvailable)
                    {
                        fontStyle = FontStyle.Bold;
                    }
                    else if (italicAvailable)
                    {
                        fontStyle = FontStyle.Italic;
                    }
                }
            }

            return new Font(fontFamily, fontSize, fontStyle, GraphicsUnit.Pixel);
        }

        /// <summary>
        /// Generate the Font-Formal so we can draw correctly
        /// </summary>
        protected void UpdateFormat()
        {
            if (_textBox == null)
            {
                return;
            }

            string fontFamily = GetFieldValueAsString(FieldType.FONT_FAMILY);
            bool fontBold = GetFieldValueAsBool(FieldType.FONT_BOLD);
            bool fontItalic = GetFieldValueAsBool(FieldType.FONT_ITALIC);
            float fontSize = GetFieldValueAsFloat(FieldType.FONT_SIZE);
            try
            {
                var newFont = CreateFont(fontFamily, fontBold, fontItalic, fontSize);
                _font?.Dispose();
                _font = newFont;
            }
            catch (Exception ex)
            {
                // Problem, try again with the default
                try
                {
                    fontFamily = FontFamily.GenericSansSerif.Name;
                    SetFieldValue(FieldType.FONT_FAMILY, fontFamily);
                    var newFont = CreateFont(fontFamily, fontBold, fontItalic, fontSize);
                    _font?.Dispose();
                    _font = newFont;
                }
                catch (Exception)
                {
                    // When this happens... the PC is broken
                    ex.Data.Add("fontFamilyName", fontFamily);
                    ex.Data.Add("fontBold", fontBold);
                    ex.Data.Add("fontItalic", fontItalic);
                    ex.Data.Add("fontSize", fontSize);
                    throw ex;
                }
            }

            UpdateTextBoxFont();

            UpdateAlignment();
        }

        private void UpdateAlignment()
        {
            _stringFormat.Alignment = (StringAlignment) GetFieldValue(FieldType.TEXT_HORIZONTAL_ALIGNMENT);
            _stringFormat.LineAlignment = (StringAlignment) GetFieldValue(FieldType.TEXT_VERTICAL_ALIGNMENT);
        }

        /// <summary>
        /// Set TextBox font according to the TextContainer font and the parent zoom factor.
        /// </summary>
        private void UpdateTextBoxFont()
        {
            if (_textBox == null || _font == null)
            {
                return;
            }

            var textBoxFontScale = _parent?.ZoomFactor ?? Fraction.Identity;

            // Clamp to ≥1px: GDI rejects zero/negative/sub-pixel sizes with
            // "Parameter is not valid" deep inside Font.ToHfont().  This can happen
            // with fonts deserialized from old .greenshot files whose FONT_SIZE field
            // was stored as a very small or zero value.
            float scaledSize = Math.Max(1f, _font.Size * textBoxFontScale);

            Font newFont = null;
            try
            {
                newFont = new Font(_font.FontFamily, scaledSize, _font.Style, GraphicsUnit.Pixel);
                // Probe GDI compatibility before handing the font to WinForms.
                // Font.ToHfont() is exactly what WinForms calls internally when creating
                // the control handle; calling it here lets us catch and recover from
                // ArgumentException for fonts that cannot be represented as a GDI HFONT
                // (e.g. faces no longer installed, or invalid metrics from old .greenshot files).
                var hFont = newFont.ToHfont();
                Gdi32Api.DeleteObject(hFont);
            }
            catch (ArgumentException)
            {
                // Fall back to a safe generic font, preserving the style so bold/italic
                // text remains visually consistent.
                newFont?.Dispose();
                newFont = new Font(FontFamily.GenericSansSerif, scaledSize, _font.Style, GraphicsUnit.Pixel);
            }

            // Assign new font before disposing old: Control.Font setter is a no-op when
            // the fonts compare equal by value (same family/size/style/unit). Disposing
            // first then hitting the no-op would leave _textBox.Font pointing to a freed
            // Font object, causing ArgumentException in Font.ToHfont on handle creation.
            var oldFont = _textBox.Font;
            _textBox.Font = newFont;

            if (ReferenceEquals(_textBox.Font, oldFont))
            {
                // Setter was a no-op; oldFont is still in use. Dispose the unused newFont.
                newFont.Dispose();
            }
            else
            {
                // Setter ran and newFont is now stored. Dispose the replaced oldFont.
                oldFont.Dispose();
            }
        }

        /// <summary>
        /// This will align the textbox exactly to the inner size of the element
        /// is a bit of a hack, but for now it seems to work...
        /// </summary>
        private void UpdateTextBoxPosition()
        {
            if (_textBox == null || Parent == null)
            {
                return;
            }

            int lineThickness = GetFieldValueAsInt(FieldType.LINE_THICKNESS);

            int lineWidth = (int) Math.Floor(lineThickness / 2d);
            int correction = (lineThickness + 1) % 2;
            if (lineThickness <= 1)
            {
                lineWidth = 1;
                correction = -1;
            }

            var absRectangle = new NativeRect(Left, Top, Width, Height).Normalize();
            var displayRectangle = Parent.ToSurfaceCoordinates(absRectangle);
            _textBox.Left = displayRectangle.X + lineWidth;
            _textBox.Top = displayRectangle.Y + lineWidth;
            if (lineThickness <= 1)
            {
                lineWidth = 0;
            }

            _textBox.Width = displayRectangle.Width - 2 * lineWidth + correction;
            _textBox.Height = displayRectangle.Height - 2 * lineWidth + correction;
        }

        /// <summary>
        /// Set TextBox text align and fore color according to field values.
        /// </summary>
        private void UpdateTextBoxFormat()
        {
            if (_textBox == null)
            {
                return;
            }

            var alignment = (StringAlignment) GetFieldValue(FieldType.TEXT_HORIZONTAL_ALIGNMENT);
            switch (alignment)
            {
                case StringAlignment.Near:
                    _textBox.TextAlign = HorizontalAlignment.Left;
                    break;
                case StringAlignment.Far:
                    _textBox.TextAlign = HorizontalAlignment.Right;
                    break;
                case StringAlignment.Center:
                    _textBox.TextAlign = HorizontalAlignment.Center;
                    break;
            }

            var lineColor = GetFieldValueAsColor(FieldType.LINE_COLOR);
            _textBox.ForeColor = lineColor;
        }

        private void textBox_KeyDown(object sender, KeyEventArgs e)
        {
            // ESC and Enter/Return (w/o Shift) hide text editor
            if (e.KeyCode == Keys.Escape || ((e.KeyCode == Keys.Return || e.KeyCode == Keys.Enter) && e.Modifiers == Keys.None))
            {
                HideTextBox();
                e.SuppressKeyPress = true;
            }

            if (e.Control && !e.Alt && e.KeyCode == Keys.A)
            {
                _textBox.SelectAll();
            }

            // Added for FEATURE-1064
            if (e.KeyCode == Keys.Back && e.Control)
            {
                e.SuppressKeyPress = true;
                // Remove the word before the cursor, a line break ends a word too (BUG-2583)
                string currentText = _textBox.Text;
                int end = _textBox.SelectionStart;
                int start = end;
                while (start > 0 && (currentText[start - 1] == ' ' || currentText[start - 1] == '\t'))
                {
                    start--;
                }

                if (start > 0 && currentText[start - 1] == '\n')
                {
                    // At the start of a line only the line break is removed
                    start--;
                    if (start > 0 && currentText[start - 1] == '\r')
                    {
                        start--;
                    }
                }
                else
                {
                    while (start > 0 && !char.IsWhiteSpace(currentText[start - 1]))
                    {
                        start--;
                    }
                }

                _textBox.Select(start, end - start);
                _textBox.SelectedText = string.Empty;
            }
        }

        private void TextBox_LostFocus(object sender, EventArgs e)
        {
            // next change will be made undoable
            makeUndoable = true;
            HideTextBox();
        }

        public override void Draw(Graphics graphics, RenderMode rm)
        {
            base.Draw(graphics, rm);

            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.None;
            graphics.TextRenderingHint = TextRenderingHint.SystemDefault;

            var rect = new NativeRect(Left, Top, Width, Height).Normalize();
            if (Selected && rm == RenderMode.EDIT)
            {
                DrawSelectionBorder(graphics, rect);
            }

            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            // we only draw the shadow if there is no background
            bool shadow = GetFieldValueAsBool(FieldType.SHADOW);
            Color fillColor = GetFieldValueAsColor(FieldType.FILL_COLOR);
            int lineThickness = GetFieldValueAsInt(FieldType.LINE_THICKNESS);
            Color lineColor = GetFieldValueAsColor(FieldType.LINE_COLOR);
            bool drawShadow = shadow && (fillColor == Color.Transparent || fillColor == Color.Empty);

            DrawElementText(graphics, rect, lineThickness, lineColor, drawShadow);
        }

        /// <summary>
        /// The text of the element in its box: formatted when it is Markdown
        /// </summary>
        protected void DrawElementText(Graphics graphics, NativeRect rect, int lineThickness, Color lineColor, bool drawShadow)
        {
            if (textIsMarkdown)
            {
                DrawFormattedText(graphics, rect, lineThickness, lineColor, drawShadow);
                return;
            }

            DrawText(graphics, rect, lineThickness, lineColor, drawShadow, _stringFormat, text, _font);
        }

        /// <summary>
        /// The Markdown text drawn with ImageSharp (like for HDR, see ElementDrawing): letters, line breaks and shadow can look a little different
        /// from a plain text. It is drawn again only when it or its look changes.
        /// </summary>
        private void DrawFormattedText(Graphics graphics, NativeRect rect, int lineThickness, Color lineColor, bool drawShadow)
        {
            string markdown = RenderedMarkdown();
            if (string.IsNullOrEmpty(markdown) || _font == null || rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }

            // The shadow falls up to 4 pixels right of and below the box
            const int shadowRoom = 5;
            int width = rect.Width + shadowRoom, height = rect.Height + shadowRoom;
            string key = string.Join("|", markdown, width, height, _font.FontFamily.Name, _font.Size, _font.Bold, _font.Italic, lineColor.ToArgb(),
                _stringFormat?.Alignment, _stringFormat?.LineAlignment, lineThickness, drawShadow);
            if (_formattedTextBitmap == null || key != _formattedTextKey)
            {
                _formattedTextBitmap?.Dispose();
                _formattedTextBitmap = FormattedTextBitmap(markdown, width, height, rect.Width, rect.Height, lineThickness, lineColor, drawShadow);
                _formattedTextKey = key;
            }

            graphics.DrawImage(_formattedTextBitmap, new Rectangle(rect.X, rect.Y, width, height), 0, 0, width, height, GraphicsUnit.Pixel);
        }

        private Bitmap FormattedTextBitmap(string markdown, int width, int height, int boxWidth, int boxHeight, int lineThickness, Color lineColor, bool drawShadow)
        {
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var bitmapData = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                unsafe
                {
                    using var image = SixLabors.ImageSharp.Image.WrapMemory<Bgra32>((void*)bitmapData.Scan0, width, height);
                    SharpTexts.Draw(image, ImageValues.Srgb, new SixLabors.ImageSharp.Rectangle(0, 0, boxWidth, boxHeight), MarkdownText.Parse(markdown), TextFontOf(_font),
                        new Rgba32(lineColor.R, lineColor.G, lineColor.B, lineColor.A), Placement(_stringFormat?.Alignment), Placement(_stringFormat?.LineAlignment),
                        lineThickness, drawShadow);
                }
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }

            return bitmap;
        }

        /// <summary>
        /// The font of the element for ImageSharp
        /// </summary>
        internal static TextFont TextFontOf(Font font) => new(font.FontFamily.Name, font.Size, font.Bold, font.Italic);

        internal static TextPlacement Placement(StringAlignment? alignment) => alignment switch
        {
            StringAlignment.Near => TextPlacement.Near,
            StringAlignment.Far => TextPlacement.Far,
            _ => TextPlacement.Center
        };

        /// <summary>
        /// This method can be used from other containers
        /// </summary>
        /// <param name="graphics"></param>
        /// <param name="drawingRectange"></param>
        /// <param name="lineThickness"></param>
        /// <param name="fontColor"></param>
        /// <param name="drawShadow"></param>
        /// <param name="stringFormat"></param>
        /// <param name="text"></param>
        /// <param name="font"></param>
        public static void DrawText(Graphics graphics, NativeRect drawingRectange, int lineThickness, Color fontColor, bool drawShadow, StringFormat stringFormat, string text,
            Font font)
        {
#if DEBUG
            Debug.Assert(font != null);
#else
            if (font == null)
            {
                return;
            }
#endif
            int textOffset = lineThickness > 0 ? (int) Math.Ceiling(lineThickness / 2d) : 0;
            // draw shadow before anything else
            if (drawShadow)
            {
                DrawShadow(lineThickness, (alpha, currentStep, nil, fontBrush) =>
                {
                    int offset = currentStep;
                    Rectangle shadowRect = new NativeRect(drawingRectange.Left + offset, drawingRectange.Top + offset, drawingRectange.Width, drawingRectange.Height);
                    if (lineThickness > 0)
                    {
                        shadowRect.Inflate(-textOffset, -textOffset);
                    }
                    graphics.DrawString(text, font, fontBrush, shadowRect, stringFormat);
                });
            }

            if (lineThickness > 0)
            {
                drawingRectange = drawingRectange.Inflate(-textOffset, -textOffset);
            }
            using (Brush fontBrush = new SolidBrush(fontColor))
            {
                if (stringFormat != null)
                {
                    graphics.DrawString(text, font, fontBrush, drawingRectange, stringFormat);
                }
                else
                {
                    graphics.DrawString(text, font, fontBrush, drawingRectange);
                }
            }
        }

        public override bool ClickableAt(int x, int y)
        {
            var r = new NativeRect(Left, Top, Width, Height).Normalize().Inflate(5, 5);
            return r.Contains(x, y);
        }
    }
}
