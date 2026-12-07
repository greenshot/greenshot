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
using Greenshot.ImageSharpDrawing;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Greenshot.Tests.ImageSharpDrawing
{
    /// <summary>
    /// The Markdown of the editor's texts: what becomes formatting, what stays text, and that an escaped plain text stays the same
    /// </summary>
    public class MarkdownTextTests
    {
        private static (string Text, TextRunSpan[] Runs) Parse(string markdown)
        {
            var parsed = MarkdownText.Parse(markdown);
            return (parsed.Text, parsed.Runs.ToArray());
        }

        private static string Part(string text, TextRunSpan run) => text.Substring(run.Start, run.Length);

        [Fact]
        public void BoldItalicUnderlineStrikeoutCode_AreRuns()
        {
            var (text, runs) = Parse("a **b** *c* ++d++ ~~e~~ `f*g`");

            Assert.Equal("a b c d e f*g", text);
            Assert.Equal(5, runs.Length);
            Assert.True(runs[0].Style.Bold);
            Assert.Equal("b", Part(text, runs[0]));
            Assert.True(runs[1].Style.Italic);
            Assert.True(runs[2].Style.Underline);
            Assert.True(runs[3].Style.Strikeout);
            Assert.True(runs[4].Style.Code);
            Assert.Equal("f*g", Part(text, runs[4]));
        }

        [Theory]
        [InlineData("my_file_name.txt")]
        [InlineData("C++ and C++")]
        [InlineData("2 * 3 = 6")]
        [InlineData("a [link] here")]
        [InlineData("**not closed")]
        public void TextWithoutFormatting_StaysAsItIs(string plain)
        {
            var (text, runs) = Parse(plain);

            Assert.Equal(plain, text);
            Assert.Empty(runs);
        }

        [Fact]
        public void Nested_BoldInsideItalic()
        {
            var (text, runs) = Parse("*a **b** c*");

            Assert.Equal("a b c", text);
            Assert.Contains(runs, run => Part(text, run) == "b" && run.Style.Bold && run.Style.Italic);
            Assert.All(runs, run => Assert.True(run.Style.Italic));
        }

        [Fact]
        public void ThreeStars_AreBoldAndItalic()
        {
            var (text, runs) = Parse("***x***");

            Assert.Equal("x", text);
            Assert.Single(runs);
            Assert.True(runs[0].Style.Bold && runs[0].Style.Italic);
        }

        [Fact]
        public void Attributes_ColorSizeAndFont()
        {
            var (text, runs) = Parse("say [this]{color=red size=150% font=\"Courier New\"} now [and]{size=30} [more]{size=+4}");

            Assert.Equal("say this now and more", text);
            Assert.Equal(new Rgba32(255, 0, 0, 255), runs[0].Style.Color);
            Assert.Equal("Courier New", runs[0].Style.Family);
            Assert.Equal(15f, runs[0].Style.SizeFor(10), 3);
            Assert.Equal(30f, runs[1].Style.SizeFor(10), 3);
            Assert.Equal(14f, runs[2].Style.SizeFor(10), 3);
        }

        [Fact]
        public void UnknownAttributes_StayText()
        {
            var (text, runs) = Parse("[a]{nothing=1}");

            Assert.Equal("[a]{nothing=1}", text);
            Assert.Empty(runs);
        }

        [Fact]
        public void EveryLineBreak_IsANewLine_HeadingsAndBullets()
        {
            var (text, runs) = Parse("# Title\r\nline\n- one\n  * two");

            Assert.Equal("Title\nline\n• one\n  • two", text);
            Assert.True(runs[0].Style.Bold);
            Assert.True(runs[0].Style.SizeFor(10) > 10);
            Assert.Equal("Title", Part(text, runs[0]));
        }

        [Theory]
        [InlineData("plain text")]
        [InlineData("**stars** and _under_ ~~x~~ ++y++ `z` [a]{color=red}")]
        [InlineData("# not a heading\n- not a bullet\n\\ backslash")]
        [InlineData("C++ is ~~ok~ and a_b_c")]
        public void EscapedPlainText_ShowsTheSameText(string plain)
        {
            var (text, runs) = Parse(MarkdownText.Escape(plain));

            Assert.Equal(plain, text);
            Assert.Empty(runs);
        }

        [Fact]
        public void Draw_ColoredRun_HasItsColor()
        {
            using var image = new Image<Rgba32>(200, 40, new Rgba32(255, 255, 255, 255));

            Texts.Draw(image, ImageValues.Srgb, new Rectangle(0, 0, 200, 40), MarkdownText.Parse("WWW [WWW]{color=blue}"), new TextFont("Arial", 24),
                new Rgba32(255, 0, 0, 255), TextPlacement.Near, TextPlacement.Center);

            bool red = false, blue = false;
            image.ProcessPixelRows(rows =>
            {
                for (int y = 0; y < rows.Height; y++)
                {
                    foreach (var pixel in rows.GetRowSpan(y))
                    {
                        red |= pixel.R > 200 && pixel.G < 60 && pixel.B < 60;
                        blue |= pixel.B > 200 && pixel.R < 60 && pixel.G < 60;
                    }
                }
            });
            Assert.True(red, "No letters in the color of the element");
            Assert.True(blue, "No letters in the color of the part");
        }
    }
}
