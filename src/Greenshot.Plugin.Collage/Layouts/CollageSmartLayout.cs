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
using System.Windows;

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// The "smart" layout: placeholders with the aspect ratio of their image, so every image fills its placeholder without being cut and
/// without bars. The collage is cut again and again, horizontally or vertically (a slicing tree, as in "Blocked Recursive Image
/// Composition" of HP Labs), keeping the order of the images; of all cuts the one which fills the collage best is taken.
/// What the collage can't fill (its shape differs from what the images make) stays as background around the images, equal on both sides.
/// </summary>
public static class CollageSmartLayout
{
    // The cuts kept for every run of images: more find a better fit, but take longer (runs * splits * kept² combinations)
    private const int KeptPerRun = 12;

    /// <summary>
    /// The placeholders for images with these aspect ratios, in their order
    /// </summary>
    /// <param name="aspectRatios">width / height of every image; 0 or less is taken as a square</param>
    /// <param name="width">width of the collage in pixels</param>
    /// <param name="height">height of the collage in pixels</param>
    /// <param name="margin">pixels around the images, made smaller when the collage is too small for it</param>
    /// <param name="spacing">pixels between the images, made smaller when the collage is too small for it</param>
    public static IReadOnlyList<Int32Rect> Calculate(IReadOnlyList<double> aspectRatios, int width, int height, int margin, int spacing)
    {
        if (aspectRatios == null) throw new ArgumentNullException(nameof(aspectRatios));
        int count = aspectRatios.Count;
        if (count == 0)
        {
            return Array.Empty<Int32Rect>();
        }

        width = Math.Max(1, width);
        height = Math.Max(1, height);
        LimitGaps(count, width, height, ref margin, ref spacing);
        double innerWidth = Math.Max(1, width - 2 * margin);
        double innerHeight = Math.Max(1, height - 2 * margin);
        var best = Arrange(Clean(aspectRatios), innerWidth, innerHeight, spacing);
        var rects = new Rect[count];
        best.Node.Place(new Rect(margin + (innerWidth - best.Width) / 2, margin + (innerHeight - best.Height) / 2, best.Width, best.Height), spacing, rects);
        return rects.Select(ToPixels).ToList();
    }

    /// <summary>
    /// Good orders of the images, the best first: changing places of two images as long as that makes it better, starting from the
    /// current order, from the images sorted by their shape and from shuffled orders. Orders which give the same arrangement (images of
    /// the same shape changing places) count once. Takes at most about a quarter second.
    /// </summary>
    /// <param name="aspectRatios">width / height of every image</param>
    /// <param name="width">width of the collage in pixels</param>
    /// <param name="height">height of the collage in pixels</param>
    /// <param name="margin">pixels around the images</param>
    /// <param name="spacing">pixels between the images</param>
    /// <param name="maxOrders">the number of orders to return at most</param>
    /// <returns>orders, each with the index of the image for every placeholder</returns>
    public static IReadOnlyList<IReadOnlyList<int>> BestOrders(IReadOnlyList<double> aspectRatios, int width, int height, int margin, int spacing, int maxOrders = 8)
    {
        if (aspectRatios == null) throw new ArgumentNullException(nameof(aspectRatios));
        int count = aspectRatios.Count;
        var identity = Enumerable.Range(0, count).ToArray();
        if (count < 2)
        {
            return new[] { identity };
        }

        width = Math.Max(1, width);
        height = Math.Max(1, height);
        LimitGaps(count, width, height, ref margin, ref spacing);
        double innerWidth = Math.Max(1, width - 2 * margin);
        double innerHeight = Math.Max(1, height - 2 * margin);
        var ratios = Clean(aspectRatios);
        double ScoreOf(int[] order) => Arrange(order.Select(index => ratios[index]).ToArray(), innerWidth, innerHeight, spacing).Score;
        // The same shapes in the same order are the same arrangement
        string ShapeKey(int[] order) => string.Join(";", order.Select(index => Math.Round(ratios[index], 2).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        var watch = System.Diagnostics.Stopwatch.StartNew();
        const int budget = 250;
        var byShape = identity.OrderBy(index => ratios[index]).ToArray();
        // Wide and tall images taking turns often fill a rectangle well
        var alternating = new int[count];
        for (int i = 0, low = 0, high = count - 1; i < count; i++)
        {
            alternating[i] = i % 2 == 0 ? byShape[high--] : byShape[low++];
        }

        var found = new Dictionary<string, (int[] Order, double Score)>();
        var starts = new List<int[]> { identity, byShape, alternating };
        // Always the same shuffles: pressing the button again gives the same orders
        var random = new Random(count);
        int attempt = 0;
        while (watch.ElapsedMilliseconds < budget && attempt < 64)
        {
            int[] order;
            if (attempt < starts.Count)
            {
                order = (int[])starts[attempt].Clone();
            }
            else
            {
                order = identity.OrderBy(_ => random.Next()).ToArray();
            }

            attempt++;
            double score = ScoreOf(order);
            bool improved = true;
            while (improved && watch.ElapsedMilliseconds < budget)
            {
                improved = false;
                for (int i = 0; i < count - 1 && watch.ElapsedMilliseconds < budget; i++)
                {
                    for (int j = i + 1; j < count; j++)
                    {
                        (order[i], order[j]) = (order[j], order[i]);
                        double changed = ScoreOf(order);
                        if (changed < score - 1e-9)
                        {
                            score = changed;
                            improved = true;
                        }
                        else
                        {
                            (order[i], order[j]) = (order[j], order[i]);
                        }
                    }
                }
            }

            string key = ShapeKey(order);
            if (!found.TryGetValue(key, out var known) || score < known.Score)
            {
                found[key] = (order, score);
            }

            // Two or three images have only a few arrangements
            if (count <= 3 && attempt >= 6)
            {
                break;
            }
        }

        return found.Values.OrderBy(value => value.Score).Take(Math.Max(1, maxOrders)).Select(value => (IReadOnlyList<int>)value.Order).ToList();
    }

    /// <summary>
    /// Margin and spacing never take more than half of the shorter side, like in the grid layouts
    /// </summary>
    private static void LimitGaps(int count, int width, int height, ref int margin, ref int spacing)
    {
        margin = Math.Max(0, margin);
        spacing = Math.Max(0, spacing);
        int gaps = 2 * margin + (count - 1) * spacing;
        int shorter = Math.Min(width, height);
        if (gaps > shorter / 2 && gaps > 0)
        {
            double factor = shorter / 2d / gaps;
            margin = (int)Math.Floor(margin * factor);
            spacing = (int)Math.Floor(spacing * factor);
        }
    }

    private static double[] Clean(IReadOnlyList<double> ratios) =>
        ratios.Select(ratio => ratio > 0 && !double.IsInfinity(ratio) && !double.IsNaN(ratio) ? ratio : 1).ToArray();

    private static Int32Rect ToPixels(Rect rect)
    {
        int left = (int)Math.Round(rect.X, MidpointRounding.AwayFromZero);
        int top = (int)Math.Round(rect.Y, MidpointRounding.AwayFromZero);
        int right = (int)Math.Round(rect.Right, MidpointRounding.AwayFromZero);
        int bottom = (int)Math.Round(rect.Bottom, MidpointRounding.AwayFromZero);
        return new Int32Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    /// <summary>
    /// The best slicing tree for the area: for every run of images the cuts with the most different shapes are kept and combined
    /// </summary>
    private static (Node Node, double Width, double Height, double Score) Arrange(double[] ratios, double width, double height, int spacing)
    {
        int count = ratios.Length;
        var runs = new List<Node>[count, count + 1];
        for (int i = 0; i < count; i++)
        {
            runs[i, i + 1] = new List<Node> { Node.Leaf(i, ratios[i]) };
        }

        for (int length = 2; length <= count; length++)
        {
            for (int start = 0; start + length <= count; start++)
            {
                int end = start + length;
                var candidates = new List<Node>();
                for (int split = start + 1; split < end; split++)
                {
                    foreach (var first in runs[start, split])
                    {
                        foreach (var second in runs[split, end])
                        {
                            candidates.Add(Node.Row(first, second, spacing));
                            candidates.Add(Node.Column(first, second, spacing));
                        }
                    }
                }

                runs[start, end] = length == count ? candidates : Spread(candidates, width);
            }
        }

        (Node Node, double Width, double Height, double Score) best = (null, 0, 0, double.MaxValue);
        double bestScore = double.MaxValue;
        foreach (var candidate in runs[0, count])
        {
            // As wide as the area, or as high when it would be too high
            double blockWidth = width;
            double blockHeight = candidate.HeightFor(width);
            if (blockHeight > height || blockHeight <= 0)
            {
                blockHeight = height;
                blockWidth = candidate.WidthFor(height);
            }

            if (blockWidth <= 0 || blockHeight <= 0)
            {
                continue;
            }

            double score = Score(candidate, blockWidth, blockHeight, width, height, spacing);
            if (score < bestScore)
            {
                bestScore = score;
                best = (candidate, blockWidth, blockHeight, score);
            }
        }

        // Only when every arrangement is impossible (a tiny collage with much spacing): the first one, whatever it looks like
        return best.Node != null ? best : (runs[0, count][0], width, height, double.MaxValue);
    }

    /// <summary>
    /// Lower is better: the background which isn't covered, and images of very different sizes
    /// </summary>
    private static double Score(Node node, double blockWidth, double blockHeight, double width, double height, int spacing)
    {
        double unused = 1 - blockWidth * blockHeight / (width * height);
        var rects = new Rect[node.Count];
        node.Place(new Rect(0, 0, blockWidth, blockHeight), spacing, rects);
        if (rects.Any(rect => rect.Width < 1 || rect.Height < 1))
        {
            return double.MaxValue;
        }

        var logs = rects.Select(rect => Math.Log(rect.Width * rect.Height)).ToList();
        double mean = logs.Average();
        double deviation = Math.Sqrt(logs.Sum(value => (value - mean) * (value - mean)) / logs.Count);
        return unused + 0.15 * deviation;
    }

    /// <summary>
    /// Keep the candidates with the most different shapes: the run will be combined with others into the shape the collage needs
    /// </summary>
    private static List<Node> Spread(List<Node> candidates, double width)
    {
        var sorted = candidates.Where(node => node.HeightFor(width) > 0)
            .OrderBy(node => Math.Log(node.HeightFor(width)))
            .ToList();
        if (sorted.Count <= KeptPerRun)
        {
            return sorted.Count > 0 ? sorted : candidates.Take(1).ToList();
        }

        var kept = new List<Node>(KeptPerRun);
        for (int i = 0; i < KeptPerRun; i++)
        {
            kept.Add(sorted[(int)Math.Round(i * (sorted.Count - 1) / (double)(KeptPerRun - 1))]);
        }

        return kept;
    }

    /// <summary>
    /// A slicing tree: an image, or two parts side by side (row) or above each other (column), with the spacing between them.
    /// For every part the height follows from the width: height = width * P + Q.
    /// </summary>
    private sealed class Node
    {
        private int _image;
        private Node _first;
        private Node _second;
        private bool _isRow;

        public double P { get; private set; }

        public double Q { get; private set; }

        public int Count { get; private set; }

        public static Node Leaf(int image, double ratio) => new() { _image = image, P = 1 / ratio, Q = 0, Count = 1 };

        public static Node Row(Node first, Node second, int spacing)
        {
            // Same height h: width = (h - Q1) / P1 + spacing + (h - Q2) / P2
            double inverse = 1 / first.P + 1 / second.P;
            double p = 1 / inverse;
            return new Node
            {
                _first = first, _second = second, _isRow = true, Count = first.Count + second.Count,
                P = p,
                Q = p * (first.Q / first.P + second.Q / second.P - spacing)
            };
        }

        public static Node Column(Node first, Node second, int spacing) => new()
        {
            // Same width w: height = w * P1 + Q1 + spacing + w * P2 + Q2
            _first = first, _second = second, _isRow = false, Count = first.Count + second.Count,
            P = first.P + second.P,
            Q = first.Q + second.Q + spacing
        };

        public double HeightFor(double width) => width * P + Q;

        public double WidthFor(double height) => (height - Q) / P;

        /// <summary>
        /// The rectangles of the images in this part
        /// </summary>
        public void Place(Rect rect, int spacing, Rect[] result)
        {
            if (_first == null)
            {
                result[_image] = rect;
                return;
            }

            if (_isRow)
            {
                double firstWidth = Math.Max(0, Math.Min(rect.Width, _first.WidthFor(rect.Height)));
                _first.Place(new Rect(rect.X, rect.Y, firstWidth, rect.Height), spacing, result);
                _second.Place(new Rect(rect.X + firstWidth + spacing, rect.Y, Math.Max(0, rect.Width - firstWidth - spacing), rect.Height), spacing, result);
            }
            else
            {
                double firstHeight = Math.Max(0, Math.Min(rect.Height, _first.HeightFor(rect.Width)));
                _first.Place(new Rect(rect.X, rect.Y, rect.Width, firstHeight), spacing, result);
                _second.Place(new Rect(rect.X, rect.Y + firstHeight + spacing, rect.Width, Math.Max(0, rect.Height - firstHeight - spacing)), spacing, result);
            }
        }
    }
}
