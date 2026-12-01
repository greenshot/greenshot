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

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// The arrangement <see cref="CollageOptimizer"/> found: which image goes where, the shares of the columns and rows and the size
/// </summary>
public sealed class CollageOptimization
{
    public CollageOptimization(IReadOnlyList<int> order, IReadOnlyList<double> columnWeights, IReadOnlyList<double> rowWeights, int width, int height, double coverage)
    {
        Order = order;
        ColumnWeights = columnWeights;
        RowWeights = rowWeights;
        Width = width;
        Height = height;
        Coverage = coverage;
    }

    /// <summary>
    /// For every placeholder: the placeholder whose image goes there now (its own index when it stays)
    /// </summary>
    public IReadOnlyList<int> Order { get; }

    public IReadOnlyList<double> ColumnWeights { get; }

    public IReadOnlyList<double> RowWeights { get; }

    /// <summary>
    /// The size of the area of the placeholders (without a title band)
    /// </summary>
    public int Width { get; }

    public int Height { get; }

    /// <summary>
    /// The share of the area the images cover, 0 to 1
    /// </summary>
    public double Coverage { get; }
}

/// <summary>
/// Makes a layout with columns and rows fit its images: every image goes into the placeholder of the shape closest to its own, the
/// columns and rows get the sizes in which the images fill their placeholders best, and the side of the collage which isn't the
/// longer one is made as long as the images need. Nothing is cut: the images are still fitted into their placeholders, the margin and
/// spacing stay. The longer side keeps its length.
/// </summary>
public static class CollageOptimizer
{
    /// <param name="layout">the layout</param>
    /// <param name="ratios">width / height of the image in every placeholder, null for an empty placeholder</param>
    /// <param name="width">width of the area of the placeholders</param>
    /// <param name="height">height of the area of the placeholders</param>
    /// <param name="margin">pixels around the placeholders</param>
    /// <param name="spacing">pixels between the placeholders</param>
    /// <param name="minSide">the shortest side the result may get</param>
    /// <param name="maxSide">the longest side the result may get</param>
    public static CollageOptimization Optimize(CollageLayout layout, IReadOnlyList<double?> ratios, int width, int height, int margin, int spacing, int minSide, int maxSide)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        if (ratios == null) throw new ArgumentNullException(nameof(ratios));
        if (ratios.Count != layout.Cells.Count) throw new ArgumentException("A ratio (or null) is needed for every placeholder", nameof(ratios));

        var problem = new Problem(layout, ratios, width, height, Math.Max(0, margin), Math.Max(0, spacing), minSide, maxSide);
        // From the arrangement as it is, and from one where the widest images go into the widest placeholders
        var starts = new List<int[]> { Enumerable.Range(0, ratios.Count).ToArray() };
        var byShape = problem.WidestIntoWidest();
        if (!byShape.SequenceEqual(starts[0]))
        {
            starts.Add(byShape);
        }

        // The search only finds the best nearby: it also starts from every length of the free side at which one image fits its
        // placeholder exactly
        Solution best = null;
        foreach (var start in starts)
        {
            foreach (double freeSide in problem.FreeSideStarts(start))
            {
                var solution = problem.Solve(start, freeSide);
                if (best == null || solution.Score > best.Score + 1e-9)
                {
                    best = solution;
                }
            }
        }

        var (resultWidth, resultHeight) = problem.Size(best.FreeSide);
        return new CollageOptimization(best.Order, Normalize(best.Columns), Normalize(best.Rows), resultWidth, resultHeight, problem.Coverage(best));
    }

    /// <summary>
    /// Weights with an average of 1
    /// </summary>
    private static double[] Normalize(double[] weights)
    {
        double average = weights.Average();
        return weights.Select(weight => weight / average).ToArray();
    }

    private sealed class Solution
    {
        public int[] Order;
        public double[] Columns;
        public double[] Rows;
        public double FreeSide;
        public double Score;
    }

    private sealed class Problem
    {
        private readonly CollageLayout _layout;
        private readonly IReadOnlyList<double?> _ratios;
        private readonly int _margin;
        private readonly int _spacing;
        private readonly bool _widthIsFixed;
        private readonly double _fixedSide;
        private readonly double _freeStart;
        private readonly double _freeMin;
        private readonly double _freeMax;
        private readonly double[] _layoutShares;

        public Problem(CollageLayout layout, IReadOnlyList<double?> ratios, int width, int height, int margin, int spacing, int minSide, int maxSide)
        {
            _layout = layout;
            _ratios = ratios;
            _margin = margin;
            _spacing = spacing;
            // The longer side stays, the other one follows the images
            _widthIsFixed = width >= height;
            _fixedSide = _widthIsFixed ? width : height;
            _freeStart = _widthIsFixed ? height : width;
            _freeMin = Math.Max(1, minSide);
            _freeMax = Math.Max(_freeMin, maxSide);
            // The share of the collage every placeholder has in the layout: equal columns and rows of a square
            var spans = layout.Cells.Select(cell => cell.ColumnSpan / (double)layout.Columns * cell.RowSpan / layout.Rows).ToArray();
            _layoutShares = spans.Select(span => span / spans.Sum()).ToArray();
        }

        public (int Width, int Height) Size(double freeSide)
        {
            int free = (int)Math.Round(Math.Max(_freeMin, Math.Min(_freeMax, freeSide)));
            int fixedSide = (int)Math.Round(_fixedSide);
            return _widthIsFixed ? (fixedSide, free) : (free, fixedSide);
        }

        /// <summary>
        /// The widest images into the widest placeholders of equal columns and rows
        /// </summary>
        public int[] WidestIntoWidest()
        {
            var (width, height) = Size(_freeStart);
            var cells = Enumerable.Range(0, _layout.Cells.Count)
                .OrderByDescending(index => CellWidth(index, Ones(_layout.Columns), width) / Math.Max(1e-9, CellHeight(index, Ones(_layout.Rows), height)))
                .ToList();
            var images = Enumerable.Range(0, _ratios.Count)
                .OrderBy(index => _ratios[index] == null ? 1 : 0)
                .ThenByDescending(index => _ratios[index] ?? 0)
                .ToList();
            var order = new int[_ratios.Count];
            for (int i = 0; i < cells.Count; i++)
            {
                order[cells[i]] = images[i];
            }

            return order;
        }

        private static double[] Ones(int count) => Enumerable.Repeat(1d, count).ToArray();

        /// <summary>
        /// The free side as it is, and every length at which the image of a placeholder fits it exactly with equal columns and rows
        /// </summary>
        public IEnumerable<double> FreeSideStarts(int[] order)
        {
            var result = new List<double> { Math.Max(_freeMin, Math.Min(_freeMax, _freeStart)) };
            var columns = Ones(_layout.Columns);
            var rows = Ones(_layout.Rows);
            for (int cell = 0; cell < order.Length; cell++)
            {
                if (_ratios[order[cell]] is not { } ratio || ratio <= 0)
                {
                    continue;
                }

                // The cell length along the free side grows linearly with it: solve for the length which gives the ratio
                double free = _widthIsFixed
                    ? SolveLength(length => CellHeight(cell, rows, length), CellWidth(cell, columns, _fixedSide) / ratio)
                    : SolveLength(length => CellWidth(cell, columns, length), CellHeight(cell, rows, _fixedSide) * ratio);
                if (free >= _freeMin && free <= _freeMax && result.All(known => Math.Abs(known - free) > 1))
                {
                    result.Add(free);
                }
            }

            return result;
        }

        /// <summary>
        /// The length of the side at which the placeholder gets the wanted length, the placeholder grows linearly with the side
        /// </summary>
        private double SolveLength(Func<double, double> cellLength, double wanted)
        {
            double a = cellLength(_freeMax);
            double b = cellLength(_freeMax / 2);
            double slope = (a - b) / (_freeMax / 2);
            return slope <= 0 ? -1 : _freeMax - (a - wanted) / slope;
        }

        public Solution Solve(int[] start, double freeSide)
        {
            var solution = new Solution
            {
                Order = (int[])start.Clone(),
                Columns = Ones(_layout.Columns),
                Rows = Ones(_layout.Rows),
                FreeSide = freeSide
            };
            solution.Score = Score(solution);
            // Sizes for the order, then a better order for the sizes, until the order stays
            for (int round = 0; round < 10; round++)
            {
                FitSizes(solution);
                if (!ImproveOrder(solution))
                {
                    break;
                }
            }

            return solution;
        }

        /// <summary>
        /// Swap the images of two placeholders while that covers more
        /// </summary>
        private bool ImproveOrder(Solution solution)
        {
            bool changed = false;
            for (int pass = 0; pass < 50; pass++)
            {
                int bestA = -1, bestB = -1;
                double best = solution.Score;
                for (int a = 0; a < solution.Order.Length; a++)
                {
                    for (int b = a + 1; b < solution.Order.Length; b++)
                    {
                        Swap(solution.Order, a, b);
                        double coverage = Score(solution);
                        Swap(solution.Order, a, b);
                        if (coverage > best + 1e-9)
                        {
                            best = coverage;
                            bestA = a;
                            bestB = b;
                        }
                    }
                }

                if (bestA < 0)
                {
                    break;
                }

                Swap(solution.Order, bestA, bestB);
                solution.Score = best;
                changed = true;
            }

            return changed;
        }

        private static void Swap(int[] order, int a, int b) => (order[a], order[b]) = (order[b], order[a]);

        /// <summary>
        /// Pattern search over the shares of the columns and rows and the free side, in factors: larger steps first, then smaller ones
        /// </summary>
        private void FitSizes(Solution solution)
        {
            int parameters = _layout.Columns + _layout.Rows + 1;
            for (double step = 1.5; step > 1.002; step = Math.Sqrt(step))
            {
                bool improved = true;
                for (int iteration = 0; improved && iteration < 200; iteration++)
                {
                    improved = false;
                    for (int p = 0; p < parameters; p++)
                    {
                        foreach (double factor in new[] { step, 1 / step })
                        {
                            double old = Get(solution, p);
                            double value = old * factor;
                            if (!Allowed(solution, p, value))
                            {
                                continue;
                            }

                            Set(solution, p, value);
                            double score = Score(solution);
                            if (score > solution.Score + 1e-9)
                            {
                                solution.Score = score;
                                improved = true;
                                break;
                            }

                            Set(solution, p, old);
                        }
                    }
                }
            }
        }

        private double Get(Solution solution, int p) =>
            p < _layout.Columns ? solution.Columns[p] : p < _layout.Columns + _layout.Rows ? solution.Rows[p - _layout.Columns] : solution.FreeSide;

        private void Set(Solution solution, int p, double value)
        {
            if (p < _layout.Columns)
            {
                solution.Columns[p] = value;
            }
            else if (p < _layout.Columns + _layout.Rows)
            {
                solution.Rows[p - _layout.Columns] = value;
            }
            else
            {
                solution.FreeSide = value;
            }
        }

        /// <summary>
        /// A column or row keeps at least <see cref="CollageGeometry.MinWeight"/> of the average (like a moved divider), the free side stays in its bounds
        /// </summary>
        private bool Allowed(Solution solution, int p, double value)
        {
            if (p == _layout.Columns + _layout.Rows)
            {
                return value >= _freeMin && value <= _freeMax;
            }

            var weights = p < _layout.Columns ? (double[])solution.Columns.Clone() : (double[])solution.Rows.Clone();
            int index = p < _layout.Columns ? p : p - _layout.Columns;
            weights[index] = value;
            double average = weights.Average();
            return weights.All(weight => weight >= CollageGeometry.MinWeight * average);
        }

        /// <summary>
        /// How much the placeholders may grow or shrink compared to each other: the layout decides how large the images are (e.g. the
        /// one in the middle), the optimization mainly gives the placeholders the shape of their images
        /// </summary>
        private const double SizeChangePenalty = 1;

        /// <summary>
        /// What the search improves: how well each image fills its own placeholder (the average, so no image gets large at the cost of
        /// the others), minus a part for placeholders which got another share of the collage than the layout gives them
        /// </summary>
        private double Score(Solution solution)
        {
            var (width, height) = _widthIsFixed ? (_fixedSide, solution.FreeSide) : (solution.FreeSide, _fixedSide);
            double fill = 0;
            double change = 0;
            int images = 0;
            var areas = new double[solution.Order.Length];
            double total = 0;
            for (int cell = 0; cell < areas.Length; cell++)
            {
                double cellWidth = CellWidth(cell, solution.Columns, width);
                double cellHeight = CellHeight(cell, solution.Rows, height);
                if (cellWidth <= 0 || cellHeight <= 0)
                {
                    return double.MinValue;
                }

                areas[cell] = cellWidth * cellHeight;
                total += areas[cell];
                if (_ratios[solution.Order[cell]] is { } ratio && ratio > 0)
                {
                    // The share of the placeholder its fitted image covers
                    double cellRatio = cellWidth / cellHeight;
                    fill += cellRatio > ratio ? ratio / cellRatio : cellRatio / ratio;
                    images++;
                }
            }

            if (images == 0)
            {
                return 0;
            }

            for (int cell = 0; cell < areas.Length; cell++)
            {
                change += Math.Pow(Math.Log(areas[cell] / total / _layoutShares[cell]), 2);
            }

            return fill / images - SizeChangePenalty * change / areas.Length;
        }

        /// <summary>
        /// The share of the collage the fitted images cover
        /// </summary>
        public double Coverage(Solution solution)
        {
            var (width, height) = _widthIsFixed ? (_fixedSide, solution.FreeSide) : (solution.FreeSide, _fixedSide);
            double covered = 0;
            for (int cell = 0; cell < solution.Order.Length; cell++)
            {
                if (_ratios[solution.Order[cell]] is not { } ratio || ratio <= 0)
                {
                    continue;
                }

                double cellWidth = CellWidth(cell, solution.Columns, width);
                double cellHeight = CellHeight(cell, solution.Rows, height);
                if (cellWidth <= 0 || cellHeight <= 0)
                {
                    return 0;
                }

                // Fitted: the image touches two sides of its placeholder
                covered += cellWidth / cellHeight > ratio ? cellHeight * cellHeight * ratio : cellWidth * cellWidth / ratio;
            }

            return covered / (width * height);
        }

        private double CellWidth(int cell, double[] columns, double width) =>
            Span(columns, _layout.Cells[cell].Column, _layout.Cells[cell].ColumnSpan, width);

        private double CellHeight(int cell, double[] rows, double height) =>
            Span(rows, _layout.Cells[cell].Row, _layout.Cells[cell].RowSpan, height);

        /// <summary>
        /// The length of tracks [first, first + count) without the margin and spacing around them, with the spacing between them
        /// </summary>
        private double Span(double[] weights, int first, int count, double length)
        {
            double available = length - 2 * _margin - (weights.Length - 1) * _spacing;
            if (available <= 0)
            {
                return 0;
            }

            double total = weights.Sum();
            double share = 0;
            for (int i = first; i < first + count; i++)
            {
                share += weights[i];
            }

            return available * share / total + (count - 1) * _spacing;
        }
    }
}
