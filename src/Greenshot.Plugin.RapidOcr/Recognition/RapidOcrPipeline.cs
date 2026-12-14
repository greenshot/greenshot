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

/*
 * Parts of this file are ported from RapidOCR (https://github.com/RapidAI/RapidOCR),
 * Copyright (c) 2021 RapidOCR Authors, licensed under the Apache License, Version 2.0
 * (see Licenses/RapidOCR-LICENSE.txt and Licenses/NOTICE.txt of this plug-in).
 * Changed by the Greenshot developers: the steps of RapidOCR 3.10: ported to C#, detection at the size of the capture, lines cut from the capture, tiles for large captures, no orientation model.
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Kernel32;
using SixLabors.ImageSharp.PixelFormats;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Microsoft.ML.OnnxRuntime;
using Point = System.Windows.Point;

namespace Greenshot.Plugin.RapidOcr.Recognition;

/// <summary>
/// The RapidOCR steps (Apache 2.0, https://github.com/RapidAI/RapidOCR) with the PaddleOCR models: bring the image into bounds,
/// find the text lines, cut them out, read them. No orientation step: text on the screen isn't upside down.
/// </summary>
internal sealed class RapidOcrPipeline : IDisposable
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(RapidOcrPipeline));
    private const int MaxSideLength = 2000;
    private const int MinSideLength = 30;
    private const int MinHeight = 30;
    private const double WidthHeightRatio = 8;
    private const double TextScore = 0.5;

    /// <summary>
    /// The largest side found in one go: shrunk to MaxSideLength the lines are found as well as at full size (a 4K screen), smaller
    /// they get lost (three screens side by side shrunk to a quarter: 22 of about 600 lines)
    /// </summary>
    private const int MaxTileSide = 2 * MaxSideLength;

    /// <summary>The overlap of the tiles of a large capture: more than the height of a line, so a line across an edge is found in both</summary>
    private const int TileOverlap = 400;

    // How much of a text box must be known text before it isn't read: the boxes are larger than the text (grown by the detection)
    private const double KnownTextShare = 0.8;
    private readonly TextDetector _detector;

    /// <summary>The timings of the last read which found text, as logged</summary>
    internal string LastTimings { get; private set; }
    private readonly TextRecognizer _recognizer;

    public RapidOcrPipeline(string detectionModel, string recognitionModel) : this(detectionModel, recognitionModel, DefaultThreads, TextRecognizer.DefaultBatchSize)
    {
    }

    /// <summary>
    /// The threads of ONNX Runtime: on a CPU with performance and efficiency cores one per performance core, else its default (one per
    /// physical core). The efficiency cores slow the shared work down: on an i5-13600K (6 + 8 cores) a 2560x1440 screen took 2.2 s with
    /// the default and 1.8 s with 6 threads; fewer than the performance cores were slower again (4 threads 2.2 s, 2 threads 3.7 s).
    /// </summary>
    internal static int DefaultThreads
    {
        get
        {
            try
            {
                return ProcessorCores.IsHybrid ? ProcessorCores.PerformanceCoreCount : 0;
            }
            catch (Exception ex)
            {
                // Not Windows (the tests on Linux) or no processor information: ONNX Runtime decides
                Log.Debug("No processor cores information", ex);
                return 0;
            }
        }
    }

    /// <summary>
    /// For the timing test: the threads of ONNX Runtime (0: its default, one per physical core) and the lines per recognition run
    /// </summary>
    internal RapidOcrPipeline(string detectionModel, string recognitionModel, int threads, int batchSize)
    {
        var options = new SessionOptions
        {
            // The threads are left to ONNX Runtime: one per physical core. The user waits for the text, half of them took 1.7 times as long
            GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
            // Memory patterns are planned per input shape, and every capture has another one; the memory arena stays, but each run
            // gives it back at its end (TextModels.Run), else it keeps the largest working memory of all runs (three screens: 1.5 GB)
            EnableMemoryPattern = false
        };
        if (threads > 0)
        {
            options.IntraOpNumThreads = threads;
        }
        _detector = new TextDetector(new InferenceSession(detectionModel, options));
        try
        {
            _recognizer = new TextRecognizer(new InferenceSession(recognitionModel, options), batchSize);
        }
        catch
        {
            _detector.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The lines of text with their words, in pixels of the image
    /// </summary>
    public List<IOcrLineFeature> Read(Bitmap bitmap)
    {
        using var image = FromBitmap(bitmap);
        return Read(image);
    }

    /// <summary>
    /// The lines of text in one part of the image, in pixels of the whole image
    /// </summary>
    /// <param name="original">the whole image</param>
    /// <param name="area">the part, in pixels of the whole image</param>
    /// <param name="knownText">the areas whose text is known, in pixels of the whole image: boxes there aren't read. May be null.</param>
    /// <param name="neededArea">only boxes touching it are read, in pixels of the whole image; null: all. May be null.</param>
    /// <param name="linesRead">see <see cref="Read(BgrImage, Func{IReadOnlyList{NativeRect}}, Func{NativeRect?}, Action{IReadOnlyList{IOcrLineFeature}, int, int}, NativePoint)"/>, in pixels of the whole image</param>
    internal List<IOcrLineFeature> Read(BgrImage original, NativeRect area, Func<IReadOnlyList<NativeRect>> knownText = null, Func<NativeRect?> neededArea = null,
        Action<IReadOnlyList<IOcrLineFeature>, int, int> linesRead = null)
    {
        if (area.X == 0 && area.Y == 0 && area.Width == original.Width && area.Height == original.Height) return Read(original, knownText, neededArea, linesRead);

        Func<IReadOnlyList<NativeRect>> knownInPart = knownText == null ? null : () => knownText()?.Select(rect => rect.Offset(-area.X, -area.Y)).ToList();
        Func<NativeRect?> neededInPart = neededArea == null ? null : () => neededArea()?.Offset(-area.X, -area.Y);
        using var part = original.Crop(new PointD(area.X, area.Y), new PointD(area.X + area.Width, area.Y), new PointD(area.X, area.Y + area.Height), area.Width, area.Height);
        return Read(part, knownInPart, neededInPart, linesRead, new NativePoint(area.X, area.Y));
    }

    /// <summary>
    /// The lines of text, in pixels of the image
    /// </summary>
    /// <param name="original">the image</param>
    /// <param name="knownText">asked after the detection and after each batch of lines: the areas whose text is known (read from the
    /// application), in pixels of the image; boxes which are nearly all known text aren't read, their lines would be dropped anyway. May be null.</param>
    /// <param name="neededArea">asked with the known text: only boxes touching this area are read (e.g. the selection the user took), in
    /// pixels of the image; null: all, empty: none. May be null.</param>
    /// <param name="linesRead">after the detection and after each batch of lines: the new lines, how many boxes are done (read or left
    /// out) and how many there are to read; each line is moved by the offset first. May be null.</param>
    /// <param name="offset">where the image is in the image the caller wants the lines in</param>
    internal List<IOcrLineFeature> Read(BgrImage original, Func<IReadOnlyList<NativeRect>> knownText = null, Func<NativeRect?> neededArea = null,
        Action<IReadOnlyList<IOcrLineFeature>, int, int> linesRead = null, NativePoint offset = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var boxes = Math.Max(original.Width, original.Height) > MaxTileSide ? FindBoxesInTiles(original) : FindBoxes(original);
        long detection = stopwatch.ElapsedMilliseconds;
        int found = boxes.Count;
        // Only boxes which are nearly all known text: of a box partly under it, OcrLines.AddRecognized keeps the other words
        // (an application often gives only a link or a code span of a line)
        IReadOnlyList<NativeRect> known = null;
        NativeRect? needed = null;
        bool NotNeeded(TextBox box)
        {
            var bounds = BoxOf(box);
            return (needed is { } area && (area.IsEmpty || !bounds.IntersectsWith(area))) || (known is { Count: > 0 } && OcrLines.IsCovered(bounds.Bounds, known, KnownTextShare));
        }
        if (found > 0)
        {
            known = knownText?.Invoke();
            needed = neededArea?.Invoke();
            boxes.RemoveAll(NotNeeded);
        }
        if (boxes.Count == 0)
        {
            Log.InfoFormat("RapidOCR {0}x{1}: {2} boxes found in {3} ms, none to read", original.Width, original.Height, found, detection);
            linesRead?.Invoke(Array.Empty<IOcrLineFeature>(), 0, 0);
            return new List<IOcrLineFeature>();
        }
        linesRead?.Invoke(Array.Empty<IOcrLineFeature>(), 0, boxes.Count);

        var crops = new List<BgrImage>(boxes.Count);
        // The corners in reading direction (top left, top right, bottom left, bottom right) and the length along the text, in pixels of
        // the capture: the lines are cut out of the capture itself, at its full resolution
        var reading = new List<(PointD TopLeft, PointD TopRight, PointD BottomLeft, PointD BottomRight, double Length)>(boxes.Count);
        foreach (var box in boxes)
        {
            PointD topLeft = box.TopLeft, topRight = box.TopRight, bottomRight = box.BottomRight, bottomLeft = box.BottomLeft;
            int width = Math.Max(1, (int)Math.Max(topLeft.DistanceTo(topRight), bottomRight.DistanceTo(bottomLeft)));
            int height = Math.Max(1, (int)Math.Max(topLeft.DistanceTo(bottomLeft), topRight.DistanceTo(bottomRight)));
            var crop = original.Crop(topLeft, topRight, bottomLeft, width, height);
            if ((double)crop.Height / crop.Width >= 1.5)
            {
                // Read turned counter clockwise: the text runs from the top to the bottom of the box, its top is the right edge
                using (crop)
                {
                    crops.Add(crop.RotateCounterClockwise());
                }
                reading.Add((topRight, bottomRight, topLeft, bottomLeft, height));
            }
            else
            {
                crops.Add(crop);
                reading.Add((topLeft, topRight, bottomLeft, bottomRight, width));
            }
        }

        long cut = stopwatch.ElapsedMilliseconds;
        // By box, in the order of the detection (the batches are sorted by the width of the lines)
        var lines = new IOcrLineFeature[boxes.Count];
        int notRead = boxes.Count;
        RecognitionTimes times;
        try
        {
            _recognizer.Recognize(crops, out times, index => !NotNeeded(boxes[index]), (batch, done) =>
            {
                var newLines = new List<IOcrLineFeature>(batch.Count);
                foreach (var (index, recognized) in batch)
                {
                    notRead--;
                    lines[index] = LineOf(index, recognized);
                    if (lines[index] == null) continue;
                    lines[index].Offset(offset.X, offset.Y);
                    newLines.Add(lines[index]);
                }
                linesRead?.Invoke(newLines, done, boxes.Count);
                // Text read from the application or a selection taken in the meantime: those boxes aren't read anymore
                known = knownText?.Invoke();
                needed = neededArea?.Invoke();
            });
        }
        finally
        {
            foreach (var crop in crops) crop.Dispose();
        }

        IOcrLineFeature LineOf(int i, RecognizedLine line)
        {
            if (string.IsNullOrWhiteSpace(line.Text) || line.Score < TextScore) return null;

            var (topLeft, topRight, bottomLeft, bottomRight, length) = reading[i];
            Point ToPoint(PointD point) => new Point(point.X, point.Y);
            PointD Along(PointD a, PointD b, double fraction) => new PointD(a.X + (b.X - a.X) * fraction, a.Y + (b.Y - a.Y) * fraction);
            var lineBox = OcrBox.FromCorners(ToPoint(topLeft), ToPoint(topRight), ToPoint(bottomLeft));
            var words = new List<OcrWordInfo>();
            foreach (var (text, start, end, score) in line.Words)
            {
                // Along the top and bottom edge of the box
                double from = Math.Min(1, start / length), to = Math.Min(1, end / length);
                var wordBox = OcrBox.FromCorners(ToPoint(Along(topLeft, topRight, from)), ToPoint(Along(topLeft, topRight, to)),
                    ToPoint(Along(bottomLeft, bottomRight, from)));
                words.Add(new OcrWordInfo(text, wordBox, score));
            }

            return new DetectedOcrLine(lineBox, string.Join(" ", words.Select(word => word.Text)), words, line.Score);
        }

        var result = lines.Where(line => line != null).ToList();
        // The time of each step, to see where it goes on other computers
        LastTimings = string.Format("RapidOCR {0}x{1}: {2} boxes found in {3} ms, {4} not read (known text or not needed), {5} more left out while reading; {6} lines read in {7} ms (cutting out {8} ms, " +
            "preparing {9} ms, model {10} ms in {11} batches, decoding {12} ms)", original.Width, original.Height, found, detection, found - boxes.Count, notRead,
            result.Count, stopwatch.ElapsedMilliseconds - detection, cut - detection, times.Preparing, times.Model, times.Batches, times.Decoding);
        Log.Info(LastTimings);
        return result;
    }

    /// <summary>
    /// The text lines of an image of at most MaxSideLength per side, in its pixels: kept within 30..2000 pixels, low or very wide
    /// images get black rows above and below (as RapidOCR)
    /// </summary>
    private List<TextBox> FindBoxes(BgrImage original)
    {
        // The resized and padded images are new ones, the original belongs to the caller
        var owned = new List<BgrImage>();
        try
        {
            var image = original;
            if (Math.Max(image.Width, image.Height) > MaxSideLength)
            {
                image = ResizeTo(image, (double)MaxSideLength / Math.Max(image.Width, image.Height));
                owned.Add(image);
            }
            if (Math.Min(image.Width, image.Height) < MinSideLength)
            {
                image = ResizeTo(image, (double)MinSideLength / Math.Min(image.Width, image.Height));
                owned.Add(image);
            }
            double ratioX = (double)original.Width / image.Width, ratioY = (double)original.Height / image.Height;

            int padding = 0;
            if (image.Height <= MinHeight || (double)image.Width / image.Height > WidthHeightRatio)
            {
                int paddedHeight = Math.Max((int)(image.Width / WidthHeightRatio), MinHeight) * 2;
                padding = Math.Abs(paddedHeight - image.Height) / 2;
                image = image.PadVertically(padding, padding);
                owned.Add(image);
            }

            PointD ToOriginal(PointD point) => new PointD(point.X * ratioX, (point.Y - padding) * ratioY);
            return _detector.Detect(image)
                .Select(box => new TextBox(ToOriginal(box.TopLeft), ToOriginal(box.TopRight), ToOriginal(box.BottomRight), ToOriginal(box.BottomLeft), box.Score))
                .ToList();
        }
        finally
        {
            foreach (var image in owned) image.Dispose();
        }
    }

    /// <summary>
    /// The text lines of a very large capture (several screens side by side): RapidOCR shrinks it to MaxSideLength, which loses small
    /// text (three screens: a quarter of the size, most lines are gone). Instead the lines are found in overlapping tiles of at most
    /// MaxTileSide, each shrunk at most to half; a line in the overlap or across the edge of a tile is found twice and joined.
    /// </summary>
    private List<TextBox> FindBoxesInTiles(BgrImage original)
    {
        var found = new List<(TextBox Box, int Tile)>();
        int tile = 0;
        foreach (var (x, y, width, height) in Tiles(original.Width, original.Height, MaxTileSide, TileOverlap))
        {
            using var part = original.Crop(new PointD(x, y), new PointD(x + width, y), new PointD(x, y + height), width, height);
            found.AddRange(FindBoxes(part).Select(box => (Move(box, x, y), tile)));
            tile++;
        }
        return JoinAcrossTiles(found);
    }

    /// <summary>
    /// Tiles of at most size per side which overlap by overlap pixels, covering the image
    /// </summary>
    internal static IEnumerable<(int X, int Y, int Width, int Height)> Tiles(int width, int height, int size, int overlap)
    {
        IEnumerable<(int Start, int Length)> Split(int length)
        {
            if (length <= size)
            {
                yield return (0, length);
                yield break;
            }
            // Evenly: n tiles of the same size with the overlap between them
            int count = (int)Math.Ceiling((double)(length - overlap) / (size - overlap));
            int tileLength = (int)Math.Ceiling((double)(length + (count - 1) * overlap) / count);
            for (int i = 0; i < count; i++)
            {
                int start = Math.Min(i * (tileLength - overlap), length - tileLength);
                yield return (start, tileLength);
            }
        }

        foreach (var (y, h) in Split(height))
        {
            foreach (var (x, w) in Split(width))
            {
                yield return (x, y, w, h);
            }
        }
    }

    /// <summary>
    /// Boxes of different tiles which are parts of the same line (they overlap and lie on the same height, at the same angle) become
    /// one box around both; the same line found in two tiles becomes one
    /// </summary>
    internal static List<TextBox> JoinAcrossTiles(List<(TextBox Box, int Tile)> found)
    {
        var result = new List<(TextBox Box, HashSet<int> Tiles)>();
        foreach (var (box, tile) in found)
        {
            var current = box;
            var tiles = new HashSet<int> { tile };
            bool joined;
            do
            {
                joined = false;
                for (int i = 0; i < result.Count; i++)
                {
                    if (result[i].Tiles.Overlaps(tiles) || !SameLine(result[i].Box, current)) continue;
                    current = Around(result[i].Box, current);
                    tiles.UnionWith(result[i].Tiles);
                    result.RemoveAt(i);
                    joined = true;
                    break;
                }
            } while (joined);
            result.Add((current, tiles));
        }
        return result.Select(entry => entry.Box).ToList();
    }

    private static bool SameLine(TextBox a, TextBox b)
    {
        double angleA = AngleOf(a), angleB = AngleOf(b);
        if (Math.Abs(angleA - angleB) > 3) return false;
        // In the frame of a: b's corners turned back
        double radians = -angleA * Math.PI / 180, cos = Math.Cos(radians), sin = Math.Sin(radians);
        (double X, double Y) Turn(PointD p) => (p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
        var ca = a.Corners.Select(Turn).ToList();
        var cb = b.Corners.Select(Turn).ToList();
        double aLeft = ca.Min(p => p.X), aRight = ca.Max(p => p.X), aTop = ca.Min(p => p.Y), aBottom = ca.Max(p => p.Y);
        double bLeft = cb.Min(p => p.X), bRight = cb.Max(p => p.X), bTop = cb.Min(p => p.Y), bBottom = cb.Max(p => p.Y);
        double vertical = Math.Min(aBottom, bBottom) - Math.Max(aTop, bTop);
        double horizontal = Math.Min(aRight, bRight) - Math.Max(aLeft, bLeft);
        return horizontal > 0 && vertical >= 0.6 * Math.Min(aBottom - aTop, bBottom - bTop);
    }

    private static double AngleOf(TextBox box) => Math.Atan2(box.TopRight.Y - box.TopLeft.Y, box.TopRight.X - box.TopLeft.X) * 180 / Math.PI;

    /// <summary>
    /// The box around both, at the angle of the first
    /// </summary>
    private static TextBox Around(TextBox a, TextBox b)
    {
        double radians = AngleOf(a) * Math.PI / 180, cos = Math.Cos(radians), sin = Math.Sin(radians);
        // Along the text (u) and down (v)
        (double U, double V) ToFrame(PointD p) => (p.X * cos + p.Y * sin, -p.X * sin + p.Y * cos);
        PointD FromFrame(double u, double v) => new PointD(u * cos - v * sin, u * sin + v * cos);
        var points = a.Corners.Concat(b.Corners).Select(ToFrame).ToList();
        double left = points.Min(p => p.U), right = points.Max(p => p.U), top = points.Min(p => p.V), bottom = points.Max(p => p.V);
        return new TextBox(FromFrame(left, top), FromFrame(right, top), FromFrame(right, bottom), FromFrame(left, bottom), Math.Max(a.Score, b.Score));
    }

    private static OcrBox BoxOf(TextBox box) =>
        OcrBox.FromCorners(new Point(box.TopLeft.X, box.TopLeft.Y), new Point(box.TopRight.X, box.TopRight.Y), new Point(box.BottomLeft.X, box.BottomLeft.Y));

    private static TextBox Move(TextBox box, int x, int y)
    {
        PointD Offset(PointD p) => new PointD(p.X + x, p.Y + y);
        return new TextBox(Offset(box.TopLeft), Offset(box.TopRight), Offset(box.BottomRight), Offset(box.BottomLeft), box.Score);
    }

    private static BgrImage ResizeTo(BgrImage image, double ratio)
    {
        int width = Math.Max(32, (int)Math.Round((int)(image.Width * ratio) / 32.0) * 32);
        int height = Math.Max(32, (int)Math.Round((int)(image.Height * ratio) / 32.0) * 32);
        return image.Resize(width, height);
    }

    /// <summary>
    /// The pixels as blue, green, red; transparent pixels on white
    /// </summary>
    internal static BgrImage FromBitmap(Bitmap bitmap)
    {
        var result = new BgrImage(bitmap.Width, bitmap.Height);
        // Premultiplied pixels come as they are, the others are straight alpha (or converted to it by GDI+)
        bool premultiplied = bitmap.PixelFormat == PixelFormat.Format32bppPArgb;
        try
        {
            BitmapPixels.ProcessPixelRows<Bgra32>(bitmap, pixels =>
            {
                var target = result.Data;
                for (int y = 0; y < pixels.Height; y++)
                {
                    var row = pixels.GetRowSpan(y);
                    var targetRow = target.Slice(y * pixels.Width * 3, pixels.Width * 3);
                    for (int x = 0; x < row.Length; x++)
                    {
                        var pixel = row[x];
                        int alpha = pixel.A;
                        int white = 255 * (255 - alpha);
                        targetRow[x * 3] = (byte)(premultiplied ? Math.Min(255, pixel.B + 255 - alpha) : (pixel.B * alpha + white) / 255);
                        targetRow[x * 3 + 1] = (byte)(premultiplied ? Math.Min(255, pixel.G + 255 - alpha) : (pixel.G * alpha + white) / 255);
                        targetRow[x * 3 + 2] = (byte)(premultiplied ? Math.Min(255, pixel.R + 255 - alpha) : (pixel.R * alpha + white) / 255);
                    }
                }
            }, ImageLockMode.ReadOnly);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _detector.Dispose();
        _recognizer.Dispose();
    }
}
