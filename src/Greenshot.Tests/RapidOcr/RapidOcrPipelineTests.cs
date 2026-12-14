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
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Plugin.RapidOcr.Recognition;
using Xunit;

namespace Greenshot.Tests.RapidOcr
{
    /// <summary>
    /// The steps of RapidOCR around the models: text boxes from the probability map, cutting out lines
    /// </summary>
    public class RapidOcrPipelineTests
    {
        private const string ModelsVariable = "GREENSHOT_RAPIDOCR_MODELS";
        private const string SamplesVariable = "GREENSHOT_OCR_SAMPLES";

        [Fact]
        public void TextBoxes_AreFoundGrownAndScaled()
        {
            // A map of 64 x 32 with two "lines" of text, the image is twice as large
            int width = 64, height = 32;
            var map = new float[width * height];
            Fill(map, width, 4, 4, 30, 10, 0.9f);
            Fill(map, width, 4, 18, 50, 24, 0.9f);

            var boxes = TextBoxFinder.Find(map, width, height, 128, 64);

            Assert.Equal(2, boxes.Count);
            var first = boxes[0];
            // Grown around the area (4..30 x 4..10), then scaled by 2
            Assert.True(first.TopLeft.X < 8 && first.TopLeft.Y < 8, first.TopLeft.ToString());
            Assert.True(first.BottomRight.X > 60 && first.BottomRight.Y > 20, first.BottomRight.ToString());
            Assert.True(boxes[1].TopLeft.Y > first.TopLeft.Y);
        }

        [Fact]
        public void TextBoxes_WeakAreasAreIgnored()
        {
            int width = 64, height = 32;
            var map = new float[width * height];
            // Above the threshold for the mask, but the mean is below the box threshold
            Fill(map, width, 4, 4, 30, 10, 0.4f);
            Assert.Empty(TextBoxFinder.Find(map, width, height, 64, 32));
        }

        [Fact]
        public void TextBoxes_OnOneLineAreSortedLeftToRight()
        {
            var right = new TextBox(new PointD(100, 12), new PointD(150, 12), new PointD(150, 30), new PointD(100, 30), 1);
            var left = new TextBox(new PointD(10, 15), new PointD(50, 15), new PointD(50, 30), new PointD(10, 30), 1);
            var below = new TextBox(new PointD(10, 40), new PointD(50, 40), new PointD(50, 60), new PointD(10, 60), 1);
            var sorted = TextBoxFinder.Sort(new[] { below, right, left }.ToList());
            Assert.Equal(new[] { left, right, below }, sorted);
        }

        [Fact]
        public void Crop_IsUprightAndResizeKeepsColors()
        {
            using var image = new BgrImage(4, 2, new byte[] { 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3, 1, 2, 3 });
            using var crop = image.Crop(new PointD(0, 0), new PointD(4, 0), new PointD(0, 2), 4, 2);
            Assert.Equal(image.Data.ToArray(), crop.Data.ToArray());
            using var resized = image.Resize(8, 4);
            var resizedData = resized.Data.ToArray();
            Assert.All(Enumerable.Range(0, 8 * 4), i => Assert.Equal(new byte[] { 1, 2, 3 }, resizedData.Skip(i * 3).Take(3).ToArray()));
            using var source = new BgrImage(2, 1, new byte[] { 10, 10, 10, 20, 20, 20 });
            using var turned = source.RotateCounterClockwise();
            Assert.Equal((1, 2), (turned.Width, turned.Height));
            Assert.Equal(20, turned.Data[0]);
            // Into a model input: the same values as resized, normalized, one plane per channel
            var tensor = new float[3 * 4 * 8];
            image.WriteNormalized(tensor, 0, 4 * 8, 8, 8, 4);
            Assert.All(Enumerable.Range(0, 8 * 4), i =>
            {
                Assert.Equal((1 / 255f - 0.5f) / 0.5f, tensor[i]);
                Assert.Equal((3 / 255f - 0.5f) / 0.5f, tensor[2 * 32 + i]);
            });
        }

        /// <summary>
        /// Text drawn rotated: the line has the angle of the text, its box is on the text and its words follow it in reading order
        /// </summary>
        [Theory]
        [InlineData(0f)]
        [InlineData(15f)]
        [InlineData(-30f)]
        [InlineData(90f)]
        public void RotatedText_BoxFollowsTheText(float angle)
        {
            string models = Environment.GetEnvironmentVariable(ModelsVariable);
            Assert.SkipWhen(string.IsNullOrEmpty(models), $"Set {ModelsVariable}");
            const int centerX = 300, centerY = 300;

            using var image = new Bitmap(600, 600, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(image))
            using (var font = new Font("Arial", 28, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                graphics.Clear(Color.White);
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.TranslateTransform(centerX, centerY);
                // Positive is clockwise on the screen
                graphics.RotateTransform(angle);
                graphics.DrawString("Secret jumps over", font, Brushes.Black, 0, 0, format);
            }

            using var pipeline = new RapidOcrPipeline(Path.Combine(models, "det.onnx"), Path.Combine(models, "rec.onnx"));
            var line = Assert.Single(pipeline.Read(image));

            Assert.Equal("Secret jumps over", line.Text);
            Assert.InRange(line.Box.Angle, angle - 3, angle + 3);
            Assert.True(line.Box.Contains(new System.Windows.Point(centerX, centerY)), $"{line.Box} isn't on the text");
            Assert.InRange(line.Box.Height, 20, 50);
            Assert.InRange(line.Score.GetValueOrDefault(), 0.8, 1);
            Assert.Equal(new[] { "Secret", "jumps", "over" }, line.Words.Select(word => word.Text));
            Assert.All(line.Words, word => Assert.InRange(word.Box.Angle, angle - 3, angle + 3));
            Assert.All(line.Words, word => Assert.InRange(word.Score.GetValueOrDefault(), 0.5, 1));
            // In reading direction: the centre of each word is further along the line than the one before
            var direction = new System.Windows.Vector(Math.Cos(line.Box.Angle * Math.PI / 180), Math.Sin(line.Box.Angle * Math.PI / 180));
            var along = line.Words.Select(word => (word.Box.Center - line.Box.Center) * direction).ToList();
            Assert.Equal(along.OrderBy(value => value), along);
        }

        [Theory]
        [InlineData(4500, 2000)]
        [InlineData(7640, 2493)]
        [InlineData(15360, 8640)]
        public void Tiles_CoverTheImageAndOverlap(int width, int height)
        {
            var tiles = RapidOcrPipeline.Tiles(width, height, 4000, 400).ToList();
            Assert.All(tiles, tile =>
            {
                Assert.InRange(tile.Width, 1, 4000);
                Assert.InRange(tile.Height, 1, 4000);
                Assert.True(tile.X >= 0 && tile.Y >= 0 && tile.X + tile.Width <= width && tile.Y + tile.Height <= height);
            });
            // Every pixel column and row lies in a tile, neighbours share at least the overlap
            var columns = tiles.Select(tile => (Start: tile.X, Length: tile.Width)).Distinct().OrderBy(tile => tile.Start).ToList();
            var rows = tiles.Select(tile => (Start: tile.Y, Length: tile.Height)).Distinct().OrderBy(tile => tile.Start).ToList();
            Assert.Equal(columns.Count * rows.Count, tiles.Count);
            foreach (var (list, length) in new[] { (columns, width), (rows, height) })
            {
                Assert.Equal(0, list[0].Start);
                for (int i = 1; i < list.Count; i++)
                {
                    Assert.True(list[i - 1].Start + list[i - 1].Length - list[i].Start >= 400);
                }
                Assert.Equal(length, list[list.Count - 1].Start + list[list.Count - 1].Length);
            }
        }

        [Fact]
        public void Tiles_SmallImageIsOneTile()
        {
            Assert.Equal(new[] { (0, 0, 3000, 2000) }, RapidOcrPipeline.Tiles(3000, 2000, 4000, 400).ToArray());
        }

        [Fact]
        public void JoinAcrossTiles_JoinsPartsOfOneLineOnly()
        {
            // A line cut by the tile border, found in parts in tile 0 and 1
            var leftPart = Box(3500, 100, 4000, 120);
            var rightPart = Box(3990, 101, 4300, 121);
            // Another line in tile 1 just below: not joined
            var below = Box(3990, 130, 4300, 150);
            // Two boxes next to each other in the same tile stay two
            var first = Box(100, 300, 200, 320);
            var second = Box(150, 300, 260, 320);

            var joined = RapidOcrPipeline.JoinAcrossTiles(new() { (leftPart, 0), (rightPart, 1), (below, 1), (first, 0), (second, 0) });

            Assert.Equal(4, joined.Count);
            var line = joined.Single(box => box.TopLeft.X > 3000 && box.TopLeft.Y < 125);
            Assert.Equal(3500, line.TopLeft.X, 3);
            Assert.Equal(4300, line.TopRight.X, 3);
            Assert.Equal(100, line.TopLeft.Y, 3);
            Assert.Equal(121, line.BottomLeft.Y, 3);
            Assert.Contains(joined, box => Math.Abs(box.TopLeft.Y - 130) < 0.001);
        }

        private static TextBox Box(double left, double top, double right, double bottom) =>
            new(new PointD(left, top), new PointD(right, top), new PointD(right, bottom), new PointD(left, bottom), 1);

        /// <summary>
        /// With the models (GREENSHOT_RAPIDOCR_MODELS: a folder with det.onnx and rec.onnx, onnxruntime findable) and captures
        /// (GREENSHOT_OCR_SAMPLES): writes &lt;name&gt;.rapidocr.txt next to each capture
        /// </summary>
        [Fact]
        public void Parts_LinesAreInPixelsOfTheWholeImage()
        {
            string models = Environment.GetEnvironmentVariable(ModelsVariable);
            Assert.SkipWhen(string.IsNullOrEmpty(models), $"Set {ModelsVariable}");

            // Two "screens" side by side, the text on the right one
            using var image = new Bitmap(1200, 300, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(image))
            using (var font = new Font("Arial", 28, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                graphics.Clear(Color.White);
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                graphics.DrawString("Secret jumps over", font, Brushes.Black, 700, 130);
            }

            using var pipeline = new RapidOcrPipeline(Path.Combine(models, "det.onnx"), Path.Combine(models, "rec.onnx"));
            using var pixels = RapidOcrPipeline.FromBitmap(image);
            Assert.Empty(pipeline.Read(pixels, new Dapplo.Windows.Common.Structs.NativeRect(0, 0, 600, 300)));
            var line = Assert.Single(pipeline.Read(pixels, new Dapplo.Windows.Common.Structs.NativeRect(600, 0, 600, 300)));

            Assert.Equal("Secret jumps over", line.Text);
            Assert.InRange(line.Bounds.X, 680, 720);
            Assert.InRange(line.Bounds.Y, 120, 150);
            Assert.All(line.Words, word => Assert.InRange(word.Box.Center.X, 700, 1000));

            // The text is known (read from the application): its box isn't read (only one which is nearly all known text is left out)
            var known = new[] { new Dapplo.Windows.Common.Structs.NativeRect(680, 115, 300, 60) };
            Assert.Empty(pipeline.Read(pixels, new Dapplo.Windows.Common.Structs.NativeRect(600, 0, 600, 300), () => known));
        }

        /// <summary>
        /// The lines are passed on batch by batch, in pixels of the whole image; a needed area taken while reading leaves out the rest
        /// </summary>
        [Fact]
        public void Lines_AreReportedWhileReading_OnlyTheNeededAreaIsRead()
        {
            string models = Environment.GetEnvironmentVariable(ModelsVariable);
            Assert.SkipWhen(string.IsNullOrEmpty(models), $"Set {ModelsVariable}");

            // Ten lines on the right "screen": two batches of the recognition
            using var image = new Bitmap(1200, 700, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(image))
            using (var font = new Font("Arial", 28, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                graphics.Clear(Color.White);
                graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                for (int i = 0; i < 10; i++)
                {
                    graphics.DrawString($"Line number {i} jumps", font, Brushes.Black, 650, 20 + i * 66);
                }
            }

            using var pipeline = new RapidOcrPipeline(Path.Combine(models, "det.onnx"), Path.Combine(models, "rec.onnx"));
            using var pixels = RapidOcrPipeline.FromBitmap(image);
            var right = new Dapplo.Windows.Common.Structs.NativeRect(600, 0, 600, 700);
            var reports = new List<(List<IOcrLineFeature> Lines, int Read, int ToRead)>();
            var lines = pipeline.Read(pixels, right, null, null, (newLines, read, toRead) => reports.Add((newLines.ToList(), read, toRead)));

            Assert.Equal(10, lines.Count);
            // First the number of lines found, then the batches
            Assert.Equal((0, 10), (reports[0].Read, reports[0].ToRead));
            Assert.Empty(reports[0].Lines);
            Assert.True(reports.Count >= 3, $"{reports.Count} reports");
            Assert.Equal(10, reports.Last().Read);
            Assert.Equal(lines.OrderBy(line => line.Bounds.Y).Select(line => line.Text), reports.SelectMany(report => report.Lines).OrderBy(line => line.Bounds.Y).Select(line => line.Text));
            Assert.All(lines, line => Assert.InRange(line.Bounds.X, 630, 700));

            // The user took the first line after the first batch: the second batch only reads what touches it
            Dapplo.Windows.Common.Structs.NativeRect? needed = null;
            var firstLine = new Dapplo.Windows.Common.Structs.NativeRect(640, 15, 400, 40);
            int batches = 0;
            var taken = pipeline.Read(pixels, right, null, () => needed, (_, read, _) =>
            {
                if (read > 0 && ++batches == 1) needed = firstLine;
            });
            Assert.InRange(taken.Count, 1, 7);
            Assert.Contains(taken, line => line.Text == "Line number 0 jumps");

            // Nothing needed anymore: nothing is read
            Assert.Empty(pipeline.Read(pixels, right, null, () => Dapplo.Windows.Common.Structs.NativeRect.Empty));
        }

        [Theory]
        [InlineData(3)]
        [InlineData(8)]
        [InlineData(17)]
        [InlineData(18385)]
        public void ArgMax_FindsTheFirstLargest(int length)
        {
            var random = new Random(length);
            var values = new float[length];
            for (int i = 0; i < length; i++)
            {
                values[i] = (float)random.NextDouble() - 20;
            }
            // The largest twice: the first counts, also in the part after the last full vector
            int index = length * 2 / 3;
            values[index] = 5;
            values[length - 1] = 5;

            Assert.Equal(index == length - 1 ? length - 1 : index, TextRecognizer.ArgMax(values, out float max));
            Assert.Equal(5, max);
        }

        /// <summary>
        /// The time of the batch sizes and thread counts on one capture of the screen: set GREENSHOT_OCR_BENCHMARK to a PNG, the results are
        /// written next to it (.benchmark.txt). Run it in Release.
        /// </summary>
        [Fact]
        public void Benchmark_BatchSizesAndThreads()
        {
            string models = Environment.GetEnvironmentVariable(ModelsVariable);
            string sample = Environment.GetEnvironmentVariable("GREENSHOT_OCR_BENCHMARK");
            Assert.SkipWhen(string.IsNullOrEmpty(models) || string.IsNullOrEmpty(sample), $"Set {ModelsVariable} and GREENSHOT_OCR_BENCHMARK");

            using var bitmap = new Bitmap(sample);
            using var pixels = RapidOcrPipeline.FromBitmap(bitmap);
            var report = new StringBuilder();
            report.AppendLine($"{bitmap.Width}x{bitmap.Height}, {Environment.ProcessorCount} logical processors, vectors of {System.Numerics.Vector<float>.Count} floats");
            string threadsVariable = Environment.GetEnvironmentVariable("GREENSHOT_OCR_BENCHMARK_THREADS");
            var threadCounts = string.IsNullOrEmpty(threadsVariable) ? new[] { 0 } : threadsVariable.Split(',').Select(int.Parse).ToArray();
            foreach (int threads in threadCounts)
            {
                foreach (int batchSize in new[] { 6, 12, 24 })
                {
                    using var pipeline = new RapidOcrPipeline(Path.Combine(models, "det.onnx"), Path.Combine(models, "rec.onnx"), threads, batchSize);
                    // The first run warms up ONNX Runtime
                    pipeline.Read(pixels);
                    var times = new System.Collections.Generic.List<long>();
                    int lines = 0;
                    for (int run = 0; run < 3; run++)
                    {
                        var watch = System.Diagnostics.Stopwatch.StartNew();
                        lines = pipeline.Read(pixels).Count;
                        times.Add(watch.ElapsedMilliseconds);
                        report.AppendLine($"threads {threads}, batch {batchSize}, run {run + 1}: {watch.ElapsedMilliseconds} ms, {pipeline.LastTimings}");
                    }
                    report.AppendLine($"threads {threads}, batch {batchSize}: best {times.Min()} ms, {lines} lines");
                }
            }
            File.WriteAllText(Path.ChangeExtension(sample, ".benchmark.txt"), report.ToString(), Encoding.UTF8);
        }

        [Fact]
        public void Samples_AreRead()
        {
            string models = Environment.GetEnvironmentVariable(ModelsVariable);
            string samples = Environment.GetEnvironmentVariable(SamplesVariable);
            Assert.SkipWhen(string.IsNullOrEmpty(models) || string.IsNullOrEmpty(samples), $"Set {ModelsVariable} and {SamplesVariable}");

            using var pipeline = new RapidOcrPipeline(Path.Combine(models, "det.onnx"), Path.Combine(models, "rec.onnx"));
            foreach (var file in Directory.GetFiles(samples, "*.png"))
            {
                using var bitmap = new Bitmap(file);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var lines = pipeline.Read(bitmap);
                var report = new StringBuilder();
                foreach (var line in lines)
                {
                    report.AppendLine(line.Text);
                }
                report.AppendLine($"--- {lines.Count} lines in {watch.ElapsedMilliseconds} ms");
                foreach (var line in lines)
                {
                    report.AppendLine($"{line.Box} {line.Score:0.00}: " + string.Join(" | ", line.Words.Select(word => $"{word.Text} {word.Box} {word.Score:0.00}")));
                }
                File.WriteAllText(Path.ChangeExtension(file, ".rapidocr.txt"), report.ToString(), Encoding.UTF8);
            }
        }

        private static void Fill(float[] map, int width, int left, int top, int right, int bottom, float value)
        {
            for (int y = top; y <= bottom; y++)
            {
                for (int x = left; x <= right; x++)
                {
                    map[y * width + x] = value;
                }
            }
        }
    }
}
