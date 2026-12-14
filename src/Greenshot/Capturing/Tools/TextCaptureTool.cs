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
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.User32;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Base.Languages;
using Greenshot.Base.Threading;
using CaptureMode = Greenshot.Base.Interfaces.CaptureMode;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;

namespace Greenshot.Capturing.Tools
{
    /// <summary>
    /// Select text: the text lines of the OCR are shown, a click selects a line, a drag the words in the rectangle
    /// </summary>
    public class TextCaptureTool : RegionCaptureTool
    {
        private static readonly TimeSpan OcrHintDelay = TimeSpan.FromMilliseconds(300);
        private IOcrLineFeature _hoveredLine;
        private Task _pendingOcr;
        private bool _showOcrHint;
        private readonly System.Diagnostics.Stopwatch _ocrHintTime = new();
        private DispatcherTimer _ocrHintTimer;
        private NativePoint _ocrHintOffset = new(ZoomerPlacement.Distance, ZoomerPlacement.Distance);
        // The screens the OCR reads one after the other, and how many are read: the hint says which one it reads
        private int _ocrParts;
        private int _ocrPartsRead;
        // Of the screen read now: how many of its lines are read, of how many (0 when the engine doesn't say): the mark in the hint fills up
        private int _ocrLinesRead;
        private int _ocrLinesToRead;
        // What the user took while the OCR still reads: only the text there is still needed (null: all of it, empty: nothing more,
        // a clicked line is complete). Read by the OCR thread.
        private readonly object _neededAreaLock = new();
        private NativeRect? _neededArea;

        public override CaptureMode Mode => CaptureMode.Text;

        /// <summary>
        /// T switches to this tool from every other tool, Enter (from the region tool) selects while it is active
        /// </summary>
        public override void Attach(ICaptureToolHost host)
        {
            base.Attach(host);
            host.RegisterKey(this, Key.T, ModifierKeys.None, () => Texts.Core.CaptureKeyText, () => host.ActivateTool(this));
        }

        public override void Activate(ICaptureToolHost host)
        {
            base.Activate(host);
            _hoveredLine = null;
            // After the window is shown, the OCR can take a moment
            _ = Dispatcher.CurrentDispatcher.BeginInvoke(new Action(EnsureOcr), DispatcherPriority.ContextIdle);
        }

        public override void Deactivate()
        {
            HideOcrHint();
            base.Deactivate();
        }

        public override void OnMouseMove()
        {
            base.OnMouseMove();
            var hoveredLine = IsSelecting ? null : FindOcrLine(Host.CursorPosition);
            // While selecting the highlighted words change with every move
            // The OCR hint follows the cursor
            bool redraw = IsSelecting || _showOcrHint || hoveredLine != _hoveredLine;
            _hoveredLine = hoveredLine;
            if (redraw)
            {
                Host.RedrawForeground();
            }
        }

        protected override bool OnClick()
        {
            if (FindOcrLine(Host.CursorPosition) is not { } clickedLine)
            {
                return false;
            }
            // The OCR, when it still reads, stops: the clicked line is complete
            NeededArea = NativeRect.Empty;
            // A click on a single line selects it. The rectangle around the line also touches the words of the lines next to it (the
            // boxes of the detection are larger than the text, rotated text even more): only the clicked line is kept, so its text is
            // what was selected
            var features = Host.Capture.CaptureDetails.Features;
            lock (features)
            {
                features.RemoveAll(feature => feature is IOcrLineFeature && feature != clickedLine);
            }
            AcceptSelection(clickedLine.Bounds);
            return true;
        }

        protected override void AcceptSelection(NativeRect rect)
        {
            // The OCR, when it still reads, only reads the lines in the selection: the text is there without waiting for the rest
            NeededArea ??= rect;
            Host.Capture.CaptureDetails.CaptureMode = CaptureMode.Text;
            base.AcceptSelection(rect);
        }

        /// <summary>
        /// The outlines of all text lines: they only change when text was found, the mouse doesn't redraw them
        /// </summary>
        public override void DrawBackground(DrawingContext drawingContext)
        {
            var linePen = new Pen((Brush)Host.FindResource("OcrLineBrush"), 1);
            linePen.Freeze();
            // Text read from the application has its own color, so it's clear where a text comes from
            var applicationTextPen = new Pen((Brush)Host.FindResource("ApplicationTextLineBrush"), 1);
            applicationTextPen.Freeze();
            foreach (var line in GetOcrLines())
            {
                var lineBox = line.Box;
                if (lineBox.IsEmpty)
                {
                    continue;
                }
                // The outline on the pixel grid for horizontal text, on the text for rotated text
                var outline = lineBox.IsRotated ? lineBox.Unrotated : new Rect(line.Bounds.X + 0.5, line.Bounds.Y + 0.5, line.Bounds.Width, line.Bounds.Height);
                var pen = line.Source == TextSource.UiAutomation ? applicationTextPen : linePen;
                DrawRotated(drawingContext, lineBox, () => drawingContext.DrawRectangle(null, pen, outline));
            }
        }

        /// <summary>
        /// The hovered line or the selected words highlighted, and the OCR hint: only these follow the mouse
        /// </summary>
        public override void Draw(DrawingContext drawingContext)
        {
            var highlightBrush = (Brush)Host.FindResource("OcrHighlightBrush");
            if (_showOcrHint)
            {
                DrawOcrHint(drawingContext);
            }
            if (IsSelecting)
            {
                // Highlight the words which are selected
                foreach (var line in GetOcrLines())
                {
                    var lineBox = line.Box;
                    if (lineBox.IsEmpty || !lineBox.IntersectsWith(Selection))
                    {
                        continue;
                    }
                    foreach (var word in line.Words)
                    {
                        var wordBox = word.Box;
                        if (wordBox.IntersectsWith(Selection))
                        {
                            DrawRotated(drawingContext, wordBox, () => drawingContext.DrawRectangle(highlightBrush, null, wordBox.Unrotated));
                        }
                    }
                }
            }
            else if (_hoveredLine != null && !_hoveredLine.Box.IsEmpty)
            {
                var lineBox = _hoveredLine.Box;
                DrawRotated(drawingContext, lineBox, () => drawingContext.DrawRectangle(highlightBrush, null, lineBox.Unrotated));
            }
        }

        /// <summary>
        /// Draw the unrotated rectangle of the box turned to where the text is
        /// </summary>
        private static void DrawRotated(DrawingContext drawingContext, OcrBox box, Action draw)
        {
            if (!box.IsRotated)
            {
                draw();
                return;
            }
            drawingContext.PushTransform(new RotateTransform(box.Angle, box.Center.X, box.Center.Y));
            draw();
            drawingContext.Pop();
        }

        private List<IOcrLineFeature> GetOcrLines()
        {
            var features = Host.Capture.CaptureDetails.Features;
            lock (features)
            {
                return features.OfType<IOcrLineFeature>().ToList();
            }
        }

        /// <summary>
        /// The line under the pixel: on the rotated text, not only in the rectangle around it
        /// </summary>
        private IOcrLineFeature FindOcrLine(NativePoint location)
        {
            var center = new Point(location.X + 0.5, location.Y + 0.5);
            return GetOcrLines().FirstOrDefault(line => line.Box.Contains(center));
        }

        /// <summary>
        /// Start the OCR when it didn't run yet: the text read from the applications (UI Automation) leaves parts of the capture
        /// without text, the OCR adds those
        /// </summary>
        private void EnsureOcr()
        {
            if (Host.ActiveTool != this)
            {
                return;
            }
            var captureDetails = Host.Capture.CaptureDetails;
            var processingTask = captureDetails.ProcessingTask;
            var ocrProvider = SimpleServiceProvider.Current.GetInstance<IOcrProvider>(isOptional: true);
            if (ocrProvider == null || !OcrLines.TryStartOcr(captureDetails))
            {
                if (processingTask != null && !processingTask.IsCompleted)
                {
                    // Still reading in the background (the application text, the OCR), the features changed event redraws when finished
                    ShowOcrHintAsync(processingTask).FireAndLog("Showing the OCR hint");
                }
                return;
            }
            // Started on the UI thread: the lines of each screen are merged and the window redrawn there
            var ocrTask = RunOcrAsync(ocrProvider);
            captureDetails.ProcessingTask = processingTask != null ? Task.WhenAll(processingTask, ocrTask) : ocrTask;
            ShowOcrHintAsync(ocrTask).FireAndLog("Showing the OCR hint");
        }

        /// <summary>
        /// When the OCR takes longer than a moment, a panel says that the text is being read, until it is done
        /// </summary>
        private async Task ShowOcrHintAsync(Task ocr)
        {
            _pendingOcr = ocr;
            var delay = Task.Delay(OcrHintDelay);
            if (await Task.WhenAny(ocr, delay).ConfigureAwait(true) == delay && _pendingOcr == ocr && Host?.ActiveTool == this)
            {
                _showOcrHint = true;
                StartOcrHintAnimation();
            }
            // Failures are handled where the OCR runs, here only its end counts
            await Task.WhenAny(ocr).ConfigureAwait(true);
            if (_pendingOcr == ocr)
            {
                HideOcrHint();
            }
        }

        private void HideOcrHint()
        {
            _pendingOcr = null;
            if (!_showOcrHint)
            {
                return;
            }
            _showOcrHint = false;
            _ocrHintTimer?.Stop();
            Host?.RedrawForeground();
        }

        /// <summary>
        /// The mark in the hint turns, like the busy mark of the window tool, so it is clear that something happens
        /// </summary>
        private void StartOcrHintAnimation()
        {
            _ocrHintTime.Restart();
            if (_ocrHintTimer == null)
            {
                _ocrHintTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
                _ocrHintTimer.Tick += (_, _) =>
                {
                    if (!_showOcrHint || Host?.ActiveTool != this)
                    {
                        _ocrHintTimer.Stop();
                        return;
                    }
                    Host.RedrawForeground();
                };
            }
            _ocrHintTimer.Start();
            Host.RedrawForeground();
        }

        /// <summary>
        /// The hint next to the cursor, where the user looks: in a corner of the cursor which is on the monitor and not under the zoomer
        /// </summary>
        private void DrawOcrHint(DrawingContext drawingContext)
        {
            var style = Host.ToolStyle;
            // With several screens: which one is read now
            string hint = _ocrParts > 1 ? $"{Texts.Core.OcrRunning} ({Math.Min(_ocrPartsRead + 1, _ocrParts)}/{_ocrParts})" : Texts.Core.OcrRunning;
            var text = style.CreateText(hint, 10, bold: true);
            double padding = style.Scale(8);
            double radius = style.Scale(7);
            double markWidth = 2 * radius + padding;
            var size = new NativeSize((int)Math.Ceiling(markWidth + text.Width + 2 * padding), (int)Math.Ceiling(Math.Max(text.Height, 2 * radius) + 2 * padding));
            var cursor = Host.CursorPosition;
            _ocrHintOffset = ZoomerPlacement.GetOffset(cursor, _ocrHintOffset, size, Host.GetMonitorBounds(), new[] { Host.ZoomerBounds });
            var bounds = new Rect(cursor.X + _ocrHintOffset.X, cursor.Y + _ocrHintOffset.Y, size.Width, size.Height);
            style.DrawPanel(drawingContext, bounds);
            // An accent border: the hint has to be noticed
            double border = style.Scale(2);
            var accentRect = new Rect(bounds.X + border / 2, bounds.Y + border / 2, bounds.Width - border, bounds.Height - border);
            drawingContext.DrawRoundedRectangle(null, new Pen(style.Accent, border), accentRect, style.PanelCornerRadius, style.PanelCornerRadius);

            // The turning arc, once a second; while the lines of a screen are read, a ring which fills up with the lines read
            var center = new Point(bounds.X + padding + radius, bounds.Y + bounds.Height / 2);
            Point OnCircle(double a) => new(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a));
            double start, sweep;
            if (_ocrLinesToRead > 0)
            {
                drawingContext.PushOpacity(0.3);
                drawingContext.DrawEllipse(null, new Pen(style.Accent, style.Scale(2.5)), center, radius, radius);
                drawingContext.Pop();
                start = -Math.PI / 2;
                // A little arc from the start: the ring is there before the first lines are read
                sweep = Math.Max(0.05, Math.Min(1, (double)_ocrLinesRead / _ocrLinesToRead)) * 2 * Math.PI;
            }
            else
            {
                start = _ocrHintTime.ElapsedMilliseconds % 1000 * 2 * Math.PI / 1000;
                sweep = 1.5 * Math.PI;
            }
            if (sweep >= 2 * Math.PI)
            {
                drawingContext.DrawEllipse(null, new Pen(style.Accent, style.Scale(2.5)), center, radius, radius);
            }
            else
            {
                var arc = new StreamGeometry();
                using (var context = arc.Open())
                {
                    context.BeginFigure(OnCircle(start), false, false);
                    context.ArcTo(OnCircle(start + sweep), new Size(radius, radius), 0, sweep > Math.PI, SweepDirection.Clockwise, true, false);
                }
                arc.Freeze();
                drawingContext.DrawGeometry(null, new Pen(style.Accent, style.Scale(2.5)), arc);
            }

            drawingContext.DrawText(text, new Point(bounds.X + padding + markWidth, bounds.Y + (bounds.Height - text.Height) / 2));
        }

        /// <summary>
        /// The OCR screen by screen, the one under the cursor first: the lines are shown while they are read (a few at a time with RapidOCR,
        /// per screen with Windows OCR), the user doesn't wait for all of them and can take a line which is there. Text read from the
        /// application which comes later replaces the OCR lines under it (OcrLines.AddApplicationText).
        /// </summary>
        private async Task RunOcrAsync(IOcrProvider ocrProvider)
        {
            var capture = Host.Capture;
            var captureDetails = capture.CaptureDetails;
            var cropAreaWhenFound = captureDetails.CropArea;
            var parts = ScreensToRead(capture.Image.Width, capture.Image.Height);
            _ocrParts = parts.Count;
            _ocrPartsRead = 0;
            _ocrLinesRead = _ocrLinesToRead = 0;
            NeededArea = null;
            // Created on the UI thread, so the lines are added there; all of them before the await below continues (both are posted in order)
#pragma warning disable RS0030 // R9: UI code, the text capture tool runs on the UI thread, so the reports go there
            var progress = new Progress<OcrProgress>(report =>
            {
                _ocrPartsRead = report.PartsRead;
                _ocrLinesRead = report.LinesRead;
                _ocrLinesToRead = report.LinesToRead;
                // A clicked line was taken: the lines read until the OCR stopped would come back around it
                if (report.Lines.Count == 0 || NeededArea is { IsEmpty: true })
                {
                    return;
                }
                // Cropped to the selection in the meantime: the lines are moved with it
                OcrLines.AddRecognized(captureDetails, report.Lines, cropAreaWhenFound);
                if (captureDetails is CaptureDetails concreteDetails)
                {
                    concreteDetails.NotifyFeaturesChanged();
                }
                if (Host?.ActiveTool != this)
                {
                    return;
                }
                // The line under the cursor can be there now, without a move of the mouse
                if (!IsSelecting)
                {
                    _hoveredLine = FindOcrLine(Host.CursorPosition);
                }
                Host.Redraw();
            });
#pragma warning restore RS0030
            try
            {
                await ocrProvider.DoOcrAsync(capture.Image, parts, progress, () => ApplicationTextAreas(captureDetails, cropAreaWhenFound), () => NeededArea).ConfigureAwait(true);
            }
            finally
            {
                _ocrParts = 0;
            }
            Host?.Redraw();
        }

        /// <summary>
        /// What of the capture the OCR still needs to read, in its pixels: set when the user takes a selection or a line while it reads
        /// </summary>
        private NativeRect? NeededArea
        {
            get
            {
                lock (_neededAreaLock)
                {
                    return _neededArea;
                }
            }
            set
            {
                lock (_neededAreaLock)
                {
                    _neededArea = value;
                }
            }
        }

        /// <summary>
        /// Where the text read from the applications is, in pixels of the image the OCR reads: the OCR doesn't need to read it again. Asked
        /// from the OCR thread.
        /// </summary>
        private static IReadOnlyList<NativeRect> ApplicationTextAreas(Greenshot.Base.Interfaces.ICaptureDetails captureDetails, NativeRect cropAreaWhenFound)
        {
            // Cropped in the meantime: back to the pixels of the image the OCR reads (as OcrLines.AddRecognized)
            int dx = captureDetails.CropArea.X - cropAreaWhenFound.X, dy = captureDetails.CropArea.Y - cropAreaWhenFound.Y;
            return OcrLines.Find(captureDetails)
                .Where(line => line.Source == TextSource.UiAutomation)
                .Select(line => line.Bounds.Offset(dx, dy))
                .ToList();
        }

        /// <summary>
        /// The screens in the capture of the whole screen, the one under the cursor first; any other capture is read as one
        /// </summary>
        private List<NativeRect> ScreensToRead(int width, int height)
        {
            var screenBounds = Host.ScreenBounds;
            if (screenBounds.Width != width || screenBounds.Height != height)
            {
                return OcrParts.Within(null, width, height);
            }
            var screens = DisplayInfo.AllDisplayInfos.Select(display => display.Bounds.Offset(-screenBounds.X, -screenBounds.Y));
            return OcrParts.CursorScreenFirst(screens, Host.CursorPosition, width, height);
        }
    }
}
