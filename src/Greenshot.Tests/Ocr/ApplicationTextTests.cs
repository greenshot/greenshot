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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Automation;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Threading;
using Xunit;

namespace Greenshot.Tests.Ocr
{
    /// <summary>
    /// The text read from the applications: into pixels of the capture, without what other windows cover, and the OCR only where it has none
    /// </summary>
    public class ApplicationTextTests
    {
        private static UiAutomationTextLine Line(params UiAutomationTextWord[] words) =>
            new(words.Select(word => word.Bounds).Aggregate((a, b) => a.Union(b)), words);

        /// <summary>
        /// Dapplo.Windows on a real window: a WPF window with a text and a text box shows on the screen for a moment, its text is read
        /// through UI Automation. Only with GREENSHOT_UIA_TEST set, as it shows a window.
        /// </summary>
        [Fact]
        public async Task ReadVisibleText_OfAWpfWindow_GivesItsWords()
        {
            Assert.SkipWhen(Environment.OSVersion.Platform != PlatformID.Win32NT || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GREENSHOT_UIA_TEST")),
                "Set GREENSHOT_UIA_TEST on Windows, it shows a window");
            var shown = new TaskCompletionSource<IntPtr>(TaskCreationOptions.RunContinuationsAsynchronously);
            System.Windows.Threading.Dispatcher dispatcher = null;
            var thread = new Thread(() =>
            {
                var panel = new System.Windows.Controls.StackPanel();
                panel.Children.Add(new System.Windows.Controls.TextBlock { Text = "Greenshot reads application text", FontSize = 20 });
                panel.Children.Add(new System.Windows.Controls.TextBox { Text = "Text in a text box", FontSize = 20 });
                var window = new System.Windows.Window { Content = panel, Width = 600, Height = 200, Left = 100, Top = 100, Topmost = true, ShowActivated = false };
                window.ContentRendered += (_, _) => shown.TrySetResult(new System.Windows.Interop.WindowInteropHelper(window).Handle);
                dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
                window.Show();
                System.Windows.Threading.Dispatcher.Run();
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.IsBackground = true;
            thread.Start();
            try
            {
                var handle = await shown.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

                var snapshot = await UiAutomationText.ReadVisibleTextAsync(handle, NativeRect.Empty, null, null, TestContext.Current.CancellationToken);

                var words = snapshot.Words.Select(word => word.Text).ToList();
                Assert.Contains("application", string.Join(" ", words));
                Assert.Contains("box", string.Join(" ", words));
                Assert.All(snapshot.Words, word => Assert.False(word.Bounds.IsEmpty));
            }
            finally
            {
                dispatcher?.InvokeShutdown();
            }
        }

        [Fact]
        public void ToLines_MovesIntoTheCapture_KeepsLinkTargets()
        {
            var captureBounds = new NativeRect(100, 50, 800, 600);
            var lines = ApplicationText.ToLines(new[]
            {
                Line(new UiAutomationTextWord(new NativeRect(110, 60, 40, 16), "Visit", null),
                     new UiAutomationTextWord(new NativeRect(160, 60, 120, 16), "Greenshot", "https://getgreenshot.org/"))
            }, captureBounds, new List<NativeRect>());

            var line = Assert.Single(lines);
            Assert.Equal(TextSource.UiAutomation, line.Source);
            Assert.Equal("Visit Greenshot", line.Text);
            Assert.Equal(new NativeRect(10, 10, 170, 16), line.Bounds);
            Assert.Null(line.Words[0].LinkTarget);
            Assert.Equal("https://getgreenshot.org/", line.Words[1].LinkTarget);
            Assert.Null(line.Score);
        }

        [Fact]
        public void ToLines_TheSameElementAgain_IsOneLine()
        {
            var captureBounds = new NativeRect(0, 0, 800, 600);
            var label = new UiAutomationTextWord(new NativeRect(700, 20, 28, 18), "1791", null);
            var lines = ApplicationText.ToLines(Enumerable.Range(0, 50).Select(_ => Line(label))
                .Append(Line(new UiAutomationTextWord(new NativeRect(700, 60, 28, 18), "1791", null))), captureBounds, new List<NativeRect>());

            // The same text in another place is another line
            Assert.Equal(2, lines.Count);
        }

        [Fact]
        public void ToLines_ColumnsInOneLine_AreSplit()
        {
            var captureBounds = new NativeRect(0, 0, 2000, 600);
            var lines = ApplicationText.ToLines(new[]
            {
                // A side bar entry and the page next to it, given as one line; the page words come first
                Line(new UiAutomationTextWord(new NativeRect(340, 100, 60, 20), "Your", null),
                     new UiAutomationTextWord(new NativeRect(408, 100, 60, 20), "guess", null),
                     new UiAutomationTextWord(new NativeRect(10, 100, 80, 20), "Document", null),
                     new UiAutomationTextWord(new NativeRect(96, 100, 60, 20), "intake", null),
                     new UiAutomationTextWord(new NativeRect(1300, 100, 60, 20), "right", null))
            }, captureBounds, new List<NativeRect>());

            Assert.Equal(new[] { "Document intake", "Your guess", "right" }, lines.Select(line => line.Text));
            Assert.Equal(new NativeRect(10, 100, 146, 20), lines[0].Bounds);
        }

        [Fact]
        public void SplitAtGaps_NormalWordGaps_StayOneLine()
        {
            var words = new List<OcrWordInfo>
            {
                new("one", new NativeRect(0, 0, 40, 16)),
                new("two", new NativeRect(48, 0, 40, 16)),
                // A tab stop: 40 px is less than 3 times the height
                new("three", new NativeRect(128, 0, 50, 16))
            };

            var part = Assert.Single(ApplicationText.SplitAtGaps(words));
            Assert.Equal(new[] { "one", "two", "three" }, part.Select(word => word.Text));
        }

        [Fact]
        public void ToLines_WordsUnderAnotherWindow_AreLeftOut()
        {
            var captureBounds = new NativeRect(0, 0, 800, 600);
            var lines = ApplicationText.ToLines(new[]
            {
                Line(new UiAutomationTextWord(new NativeRect(10, 10, 40, 16), "Seen", null),
                     new UiAutomationTextWord(new NativeRect(300, 10, 40, 16), "Covered", null)),
                Line(new UiAutomationTextWord(new NativeRect(300, 40, 40, 16), "Hidden", null))
            }, captureBounds, new List<NativeRect> { new(250, 0, 200, 100) });

            var line = Assert.Single(lines);
            Assert.Equal("Seen", line.Text);
        }

        [Fact]
        public void Split_ElementName_SharesTheWidthByCharacters()
        {
            var words = ApplicationText.Split("ab cd", new NativeRect(0, 0, 50, 10), "https://example.com").ToList();

            Assert.Equal(new[] { "ab", "cd" }, words.Select(word => word.Text));
            Assert.Equal(0, words[0].Box.Unrotated.Left, 6);
            Assert.Equal(20, words[0].Box.Width, 6);
            Assert.Equal(30, words[1].Box.Unrotated.Left, 6);
            Assert.All(words, word => Assert.Equal("https://example.com", word.LinkTarget));
        }

        [Fact]
        public void AddApplicationText_AfterTheOcr_ReplacesTheOcrLinesUnderIt()
        {
            var details = new CaptureDetails();
            details.Features.Add(new DetectedOcrLine(new NativeRect(2, 2, 190, 18), "exakt toxt", new List<OcrWordInfo>()));
            details.Features.Add(new DetectedOcrLine(new NativeRect(0, 300, 200, 20), "text in an image", new List<OcrWordInfo>()));
            var applicationLine = new DetectedOcrLine(new NativeRect(0, 0, 200, 20), "exact text", new List<OcrWordInfo>()) { Source = TextSource.UiAutomation };

            OcrLines.AddApplicationText(details, new IOcrLineFeature[] { applicationLine }, details.CropArea);

            Assert.Equal(new[] { "text in an image", "exact text" }, OcrLines.Find(details).Select(line => line.Text));
        }

        [Fact]
        public void AddRecognized_KeepsOcrLinesOnlyOutsideTheApplicationText()
        {
            var details = new CaptureDetails();
            details.Features.Add(new DetectedOcrLine(new NativeRect(0, 0, 200, 20), "exact text", new List<OcrWordInfo>()) { Source = TextSource.UiAutomation });
            var underApplicationText = new DetectedOcrLine(new NativeRect(2, 2, 190, 18), "exakt toxt", new List<OcrWordInfo>());
            var inAnImage = new DetectedOcrLine(new NativeRect(0, 300, 200, 20), "text in an image", new List<OcrWordInfo>());

            Assert.True(OcrLines.TryStartOcr(details));
            OcrLines.AddRecognized(details, new IOcrLineFeature[] { underApplicationText, inAnImage }, details.CropArea);

            Assert.Equal(new[] { "exact text", "text in an image" }, OcrLines.Find(details).Select(line => line.Text));
            // The OCR ran: it doesn't run again
            Assert.False(OcrLines.TryStartOcr(details));
        }
        /// <summary>An OCR line of words 50 pixels wide with 10 pixels between them, starting at x 0</summary>
        private static DetectedOcrLine OcrLine(params string[] words) =>
            new(NativeRect.Empty, string.Join(" ", words),
                words.Select((word, index) => new OcrWordInfo(word, new NativeRect(index * 60, 0, 50, 20))).ToList());

        private static DetectedOcrLine ApplicationLine(string text, NativeRect bounds) =>
            new(bounds, text, new List<OcrWordInfo> { new(text, bounds) }) { Source = TextSource.UiAutomation };

        [Fact]
        public void AddRecognized_LinePartlyUnderApplicationText_KeepsItsOtherWords()
        {
            // The application gives only the code span "OcrParts" of the line
            var details = new CaptureDetails();
            details.Features.Add(ApplicationLine("OcrParts", new NativeRect(0, 0, 52, 20)));

            OcrLines.AddRecognized(details, new IOcrLineFeature[] { OcrLine("OcrParts", "(Base):", "parts", "cut") }, details.CropArea);

            Assert.Equal(new[] { "OcrParts", "(Base): parts cut" }, OcrLines.Find(details).Select(line => line.Text));
            var rest = OcrLines.Find(details).Single(line => line.Source == TextSource.Ocr);
            Assert.Equal(60, rest.Bounds.X);
        }

        [Fact]
        public void AddRecognized_ApplicationTextInTheMiddle_SplitsTheLine()
        {
            var details = new CaptureDetails();
            details.Features.Add(ApplicationLine("link", new NativeRect(120, 0, 50, 20)));

            OcrLines.AddRecognized(details, new IOcrLineFeature[] { OcrLine("see", "the", "link", "for", "more") }, details.CropArea);

            Assert.Equal(new[] { "link", "see the", "for more" }, OcrLines.Find(details).Select(line => line.Text));
        }

        [Fact]
        public void AddRecognized_WordOnlyTouchedByApplicationText_Stays()
        {
            // The application line ends 5 pixels into the second word: the whole OCR line stays as it is
            var details = new CaptureDetails();
            details.Features.Add(ApplicationLine("first", new NativeRect(0, 0, 65, 20)));
            var line = OcrLine("first", "second");

            OcrLines.AddRecognized(details, new IOcrLineFeature[] { line }, details.CropArea);

            Assert.Equal(new[] { "first", "second" }, OcrLines.Find(details).Select(found => found.Text));
        }

        [Fact]
        public void AddApplicationText_AfterTheOcr_KeepsTheOtherWordsInPlace()
        {
            var details = new CaptureDetails();
            details.Features.Add(OcrLine("see", "the", "link"));
            details.Features.Add(new DetectedOcrLine(new NativeRect(0, 300, 200, 20), "below", new List<OcrWordInfo>()));

            OcrLines.AddApplicationText(details, new IOcrLineFeature[] { ApplicationLine("link", new NativeRect(120, 0, 50, 20)) }, details.CropArea);

            Assert.Equal(new[] { "see the", "below", "link" }, OcrLines.Find(details).Select(line => line.Text));
        }

        [Theory]
        [InlineData(0, 0, 100, 10, true)]
        [InlineData(0, 0, 50, 10, true)]
        [InlineData(0, 0, 49, 10, false)]
        [InlineData(200, 0, 100, 10, false)]
        public void IsCovered_NeedsHalfOfTheArea(int x, int y, int width, int height, bool covered)
        {
            Assert.Equal(covered, OcrLines.IsCovered(new NativeRect(0, 0, 100, 10), new[] { new NativeRect(x, y, width, height) }));
        }
    }
}
