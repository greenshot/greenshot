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
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace Greenshot.ImageSharpDrawing
{
    /// <summary>
    /// The look of a part of a formatted text, on top of the font and color of its element
    /// </summary>
    public sealed class TextRunStyle : IEquatable<TextRunStyle>
    {
        public static readonly TextRunStyle Default = new();

        public bool Bold { get; private set; }

        public bool Italic { get; private set; }

        public bool Underline { get; private set; }

        public bool Strikeout { get; private set; }

        /// <summary>
        /// Code: a monospace font
        /// </summary>
        public bool Code { get; private set; }

        /// <summary>
        /// The color of the letters, null for the color of the element
        /// </summary>
        public Rgba32? Color { get; private set; }

        /// <summary>
        /// The font family (an installed font), null for the font of the element
        /// </summary>
        public string Family { get; private set; }

        /// <summary>
        /// The size in pixels, null for the size of the element
        /// </summary>
        public float? Size { get; private set; }

        /// <summary>
        /// The size is multiplied with this, e.g. for a heading or "150%"
        /// </summary>
        public float SizeFactor { get; private set; } = 1;

        /// <summary>
        /// Pixels added to the size, e.g. "+4"
        /// </summary>
        public float SizeDelta { get; private set; }

        public bool IsDefault => Equals(Default);

        /// <summary>
        /// The size of the letters of this part for the size of the element
        /// </summary>
        public float SizeFor(float elementSize) => Math.Max(1, (Size ?? elementSize) * SizeFactor + SizeDelta);

        private TextRunStyle Copy() => (TextRunStyle)MemberwiseClone();

        internal TextRunStyle WithBold() => With(style => style.Bold = true);

        internal TextRunStyle WithItalic() => With(style => style.Italic = true);

        internal TextRunStyle WithUnderline() => With(style => style.Underline = true);

        internal TextRunStyle WithStrikeout() => With(style => style.Strikeout = true);

        internal TextRunStyle WithCode() => With(style => style.Code = true);

        internal TextRunStyle WithColor(Rgba32 color) => With(style => style.Color = color);

        internal TextRunStyle WithFamily(string family) => With(style => style.Family = family);

        internal TextRunStyle WithSize(float size) => With(style =>
        {
            style.Size = size;
            style.SizeFactor = 1;
            style.SizeDelta = 0;
        });

        internal TextRunStyle WithSizeFactor(float factor) => With(style => style.SizeFactor *= factor);

        internal TextRunStyle WithSizeDelta(float delta) => With(style => style.SizeDelta += delta);

        private TextRunStyle With(Action<TextRunStyle> change)
        {
            var copy = Copy();
            change(copy);
            return copy;
        }

        public bool Equals(TextRunStyle other) =>
            other != null && Bold == other.Bold && Italic == other.Italic && Underline == other.Underline && Strikeout == other.Strikeout && Code == other.Code
            && Nullable.Equals(Color, other.Color) && string.Equals(Family, other.Family, StringComparison.Ordinal) && Nullable.Equals(Size, other.Size)
            && SizeFactor.Equals(other.SizeFactor) && SizeDelta.Equals(other.SizeDelta);

        public override bool Equals(object obj) => Equals(obj as TextRunStyle);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (Bold ? 1 : 0) | (Italic ? 2 : 0) | (Underline ? 4 : 0) | (Strikeout ? 8 : 0) | (Code ? 16 : 0);
                hash = hash * 397 ^ Color.GetHashCode();
                hash = hash * 397 ^ (Family?.GetHashCode() ?? 0);
                hash = hash * 397 ^ Size.GetHashCode();
                hash = hash * 397 ^ SizeFactor.GetHashCode();
                return hash * 397 ^ SizeDelta.GetHashCode();
            }
        }
    }

    /// <summary>
    /// A part of a formatted text with its look: Start and Length count the chars of <see cref="FormattedText.Text"/>
    /// </summary>
    public sealed class TextRunSpan
    {
        public TextRunSpan(int start, int length, TextRunStyle style)
        {
            Start = start;
            Length = length;
            Style = style;
        }

        public int Start { get; }

        public int Length { get; internal set; }

        public TextRunStyle Style { get; }
    }

    /// <summary>
    /// A text to draw, with the parts which look different; the text between those parts has the look of its element
    /// </summary>
    public sealed class FormattedText
    {
        public FormattedText(string text, IReadOnlyList<TextRunSpan> runs)
        {
            Text = text ?? string.Empty;
            Runs = runs ?? Array.Empty<TextRunSpan>();
        }

        /// <summary>
        /// The text which is drawn, lines separated by \n
        /// </summary>
        public string Text { get; }

        public IReadOnlyList<TextRunSpan> Runs { get; }

        public static FormattedText Plain(string text) => new(text, null);
    }

    /// <summary>
    /// A small part of Markdown for the texts of the editor. Every line break is a new line (not a paragraph like in Markdown).
    /// <list type="bullet">
    /// <item>**bold** or __bold__, *italic* or _italic_ (an _ inside a word is just an _), ~~strikeout~~, ++underline++, `code`</item>
    /// <item>[text]{color=red size=20 font="Segoe UI"}: color (name or #rrggbb), size (pixels, +4 / -2, or 150%), font</item>
    /// <item># Heading, ## Heading, ### Heading: bold and bigger</item>
    /// <item>- item, * item or + item at the start of a line: a bullet</item>
    /// <item>\ before one of those characters makes it a plain character</item>
    /// </list>
    /// What isn't one of these stays as it is.
    /// </summary>
    public static class MarkdownText
    {
        private static readonly float[] HeadingFactors = { 1.6f, 1.35f, 1.15f };

        /// <summary>
        /// The text to draw and its formatted parts
        /// </summary>
        public static FormattedText Parse(string markdown)
        {
            var parser = new InlineParser();
            var lines = Lines(markdown);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    parser.Emit('\n', TextRunStyle.Default);
                }
                string line = lines[i];
                var style = TextRunStyle.Default;
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ')
                {
                    indent++;
                }
                int start = indent;
                int level = HeadingLevel(line, indent);
                if (level > 0)
                {
                    style = style.WithBold().WithSizeFactor(HeadingFactors[Math.Min(level, HeadingFactors.Length) - 1]);
                    start = Math.Min(line.Length, indent + level + 1);
                }
                else if (IsBullet(line, indent))
                {
                    parser.Emit(line.Substring(0, indent) + "• ", TextRunStyle.Default);
                    start = indent + 2;
                }
                else
                {
                    start = 0;
                }
                parser.Parse(line, start, line.Length, style);
            }
            return parser.Result();
        }

        /// <summary>
        /// Markdown for a plain text: it shows the same text, nothing in it becomes formatting
        /// </summary>
        public static string Escape(string plain)
        {
            if (string.IsNullOrEmpty(plain))
            {
                return plain ?? string.Empty;
            }
            var result = new StringBuilder(plain.Length + 8);
            var lines = Lines(plain);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                {
                    result.Append('\n');
                }
                string line = lines[i];
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ')
                {
                    indent++;
                }
                for (int c = 0; c < line.Length; c++)
                {
                    char ch = line[c];
                    bool lineStart = c == indent && (HeadingLevel(line, indent) > 0 || IsBullet(line, indent));
                    bool doubled = (ch is '~' or '+') && (c + 1 < line.Length && line[c + 1] == ch || c > 0 && line[c - 1] == ch);
                    if (lineStart || ch is '\\' or '`' or '*' or '_' or '[' || doubled)
                    {
                        result.Append('\\');
                    }
                    result.Append(ch);
                }
            }
            return result.ToString();
        }

        /// <summary>
        /// True when the Markdown has formatting, false when it shows just its text
        /// </summary>
        public static bool HasFormatting(string markdown)
        {
            var parsed = Parse(markdown);
            return parsed.Runs.Count > 0 || parsed.Text != (markdown ?? string.Empty).Replace("\r\n", "\n");
        }

        private static string[] Lines(string text) => (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        /// <summary>
        /// 1 to 6 for "# " to "###### " (or the # alone on the line), else 0
        /// </summary>
        private static int HeadingLevel(string line, int at)
        {
            int level = 0;
            while (at + level < line.Length && line[at + level] == '#')
            {
                level++;
            }
            if (level is 0 or > 6)
            {
                return 0;
            }
            return at + level == line.Length || line[at + level] == ' ' ? level : 0;
        }

        private static bool IsBullet(string line, int at) => at + 1 < line.Length && line[at] is '-' or '*' or '+' && line[at + 1] == ' ';

        /// <summary>
        /// The inline formatting of one line, the text goes into one builder
        /// </summary>
        private sealed class InlineParser
        {
            private readonly StringBuilder _text = new();
            private readonly List<TextRunSpan> _runs = new();

            public FormattedText Result() => new(_text.ToString(), _runs);

            public void Emit(char ch, TextRunStyle style) => Emit(ch.ToString(), style);

            public void Emit(string text, TextRunStyle style)
            {
                if (text.Length == 0)
                {
                    return;
                }
                int start = _text.Length;
                _text.Append(text);
                if (style.IsDefault)
                {
                    return;
                }
                var last = _runs.Count > 0 ? _runs[_runs.Count - 1] : null;
                if (last != null && last.Start + last.Length == start && last.Style.Equals(style))
                {
                    last.Length += text.Length;
                    return;
                }
                _runs.Add(new TextRunSpan(start, text.Length, style));
            }

            public void Parse(string s, int start, int end, TextRunStyle style)
            {
                int pos = start;
                while (pos < end)
                {
                    char c = s[pos];
                    if (c == '\\' && pos + 1 < end && char.IsPunctuation(s[pos + 1]) | char.IsSymbol(s[pos + 1]))
                    {
                        Emit(s[pos + 1], style);
                        pos += 2;
                        continue;
                    }
                    if (c == '`')
                    {
                        int count = RunLength(s, pos, end, '`');
                        int close = FindCodeEnd(s, pos + count, end, count);
                        if (close < 0)
                        {
                            Emit(new string('`', count), style);
                            pos += count;
                            continue;
                        }
                        string code = s.Substring(pos + count, close - pos - count);
                        if (code.Length > 1 && code[0] == ' ' && code[code.Length - 1] == ' ')
                        {
                            code = code.Substring(1, code.Length - 2);
                        }
                        Emit(code, style.WithCode());
                        pos = close + count;
                        continue;
                    }
                    if (c is '*' or '_' or '~' or '+')
                    {
                        int count = RunLength(s, pos, end, c);
                        int use = c is '~' or '+' ? 2 : Math.Min(count, 2);
                        if (count >= use && CanOpen(s, pos, count, end, c))
                        {
                            // More delimiters than used (***a***) belong to the inside
                            int innerStart = pos;
                            int closer = FindCloser(s, innerStart + use, end, c, use);
                            if (closer > innerStart + use)
                            {
                                var inner = c switch
                                {
                                    '~' => style.WithStrikeout(),
                                    '+' => style.WithUnderline(),
                                    _ => use == 2 ? style.WithBold() : style.WithItalic()
                                };
                                Parse(s, innerStart + use, closer, inner);
                                pos = closer + use;
                                continue;
                            }
                            Emit(s.Substring(innerStart, use), style);
                            pos = innerStart + use;
                            continue;
                        }
                        Emit(s.Substring(pos, count), style);
                        pos += count;
                        continue;
                    }
                    if (c == '[' && TryAttributeSpan(s, pos, end, style, out int next))
                    {
                        pos = next;
                        continue;
                    }
                    Emit(c, style);
                    pos++;
                }
            }

            /// <summary>
            /// [text]{attributes}: the text with the attributes, false when it isn't one (then [ is just a character)
            /// </summary>
            private bool TryAttributeSpan(string s, int pos, int end, TextRunStyle style, out int next)
            {
                next = pos;
                int depth = 0;
                int close = -1;
                for (int i = pos; i < end; i++)
                {
                    char c = s[i];
                    if (c == '\\')
                    {
                        i++;
                        continue;
                    }
                    if (c == '`')
                    {
                        int count = RunLength(s, i, end, '`');
                        int codeEnd = FindCodeEnd(s, i + count, end, count);
                        i = codeEnd < 0 ? i + count - 1 : codeEnd + count - 1;
                        continue;
                    }
                    if (c == '[')
                    {
                        depth++;
                    }
                    else if (c == ']' && --depth == 0)
                    {
                        close = i;
                        break;
                    }
                }
                if (close < 0 || close + 1 >= end || s[close + 1] != '{')
                {
                    return false;
                }
                int braceEnd = s.IndexOf('}', close + 2);
                if (braceEnd < 0 || braceEnd >= end)
                {
                    return false;
                }
                var attributed = ApplyAttributes(s.Substring(close + 2, braceEnd - close - 2), style);
                if (attributed == null)
                {
                    return false;
                }
                Parse(s, pos + 1, close, attributed);
                next = braceEnd + 1;
                return true;
            }

            private static int RunLength(string s, int pos, int end, char c)
            {
                int count = 0;
                while (pos + count < end && s[pos + count] == c)
                {
                    count++;
                }
                return count;
            }

            private static int FindCodeEnd(string s, int from, int end, int count)
            {
                for (int i = from; i < end; i++)
                {
                    if (s[i] != '`')
                    {
                        continue;
                    }
                    int run = RunLength(s, i, end, '`');
                    if (run == count)
                    {
                        return i;
                    }
                    i += run - 1;
                }
                return -1;
            }

            /// <summary>
            /// A run of delimiters opens when text follows it; an _ only at the start of a word (my_file_name stays as it is)
            /// </summary>
            private static bool CanOpen(string s, int pos, int count, int end, char c)
            {
                if (pos + count >= end || char.IsWhiteSpace(s[pos + count]))
                {
                    return false;
                }
                return c != '_' || pos == 0 || !char.IsLetterOrDigit(s[pos - 1]);
            }

            /// <summary>
            /// A run of delimiters closes when text is before it; an _ only at the end of a word
            /// </summary>
            private static bool CanClose(string s, int pos, int count, int end, char c)
            {
                if (pos == 0 || char.IsWhiteSpace(s[pos - 1]))
                {
                    return false;
                }
                return c != '_' || pos + count >= end || !char.IsLetterOrDigit(s[pos + count]);
            }

            /// <summary>
            /// Where the delimiters which close the ones before from start, -1 for none. Runs which open inside
            /// (*a **b** c*) are skipped with their closers, code and escaped characters too.
            /// </summary>
            private static int FindCloser(string s, int from, int end, char c, int use)
            {
                int i = from;
                while (i < end)
                {
                    char ch = s[i];
                    if (ch == '\\')
                    {
                        i += 2;
                        continue;
                    }
                    if (ch == '`')
                    {
                        int count = RunLength(s, i, end, '`');
                        int codeEnd = FindCodeEnd(s, i + count, end, count);
                        i = codeEnd < 0 ? i + count : codeEnd + count;
                        continue;
                    }
                    if (ch != c)
                    {
                        i++;
                        continue;
                    }
                    int run = RunLength(s, i, end, c);
                    if (run >= use && CanClose(s, i, run, end, c))
                    {
                        return i;
                    }
                    if (CanOpen(s, i, run, end, c) && (c is '*' or '_'))
                    {
                        int innerUse = Math.Min(run, 2);
                        int nested = FindCloser(s, i + run, end, c, innerUse);
                        if (nested > 0)
                        {
                            i = nested + innerUse;
                            continue;
                        }
                    }
                    i += run;
                }
                return -1;
            }

            /// <summary>
            /// color=red size=20 font="Segoe UI": the style with them, null when nothing in it is known
            /// </summary>
            private static TextRunStyle ApplyAttributes(string attributes, TextRunStyle style)
            {
                bool any = false;
                int i = 0;
                while (i < attributes.Length)
                {
                    while (i < attributes.Length && (char.IsWhiteSpace(attributes[i]) || attributes[i] == ','))
                    {
                        i++;
                    }
                    int keyStart = i;
                    while (i < attributes.Length && attributes[i] != '=' && !char.IsWhiteSpace(attributes[i]))
                    {
                        i++;
                    }
                    string key = attributes.Substring(keyStart, i - keyStart).ToLowerInvariant();
                    if (key.Length == 0 || i >= attributes.Length || attributes[i] != '=')
                    {
                        if (key.Length == 0)
                        {
                            break;
                        }
                        continue;
                    }
                    i++;
                    string value;
                    if (i < attributes.Length && attributes[i] is '"' or '\'')
                    {
                        char quote = attributes[i];
                        int valueEnd = attributes.IndexOf(quote, i + 1);
                        if (valueEnd < 0)
                        {
                            valueEnd = attributes.Length;
                        }
                        value = attributes.Substring(i + 1, valueEnd - i - 1);
                        i = Math.Min(attributes.Length, valueEnd + 1);
                    }
                    else
                    {
                        int valueStart = i;
                        while (i < attributes.Length && !char.IsWhiteSpace(attributes[i]) && attributes[i] != ',')
                        {
                            i++;
                        }
                        value = attributes.Substring(valueStart, i - valueStart);
                    }
                    var changed = Apply(key, value.Trim(), style);
                    if (changed != null)
                    {
                        style = changed;
                        any = true;
                    }
                }
                return any ? style : null;
            }

            private static TextRunStyle Apply(string key, string value, TextRunStyle style)
            {
                switch (key)
                {
                    case "color" or "colour":
                        return Color.TryParse(value, out var color) || Color.TryParseHex(value, out color) ? style.WithColor(color.ToPixel<Rgba32>()) : null;
                    case "size":
                        if (value.EndsWith("%", StringComparison.Ordinal)
                            && float.TryParse(value.Substring(0, value.Length - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out float percent) && percent > 0)
                        {
                            return style.WithSizeFactor(percent / 100f);
                        }
                        if (value.Length > 1 && value[0] is '+' or '-' && float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float delta))
                        {
                            return style.WithSizeDelta(delta);
                        }
                        if (value.EndsWith("px", StringComparison.OrdinalIgnoreCase))
                        {
                            value = value.Substring(0, value.Length - 2);
                        }
                        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float size) && size > 0 ? style.WithSize(size) : null;
                    case "font" or "family":
                        return value.Length > 0 ? style.WithFamily(value) : null;
                    default:
                        return null;
                }
            }
        }
    }
}
