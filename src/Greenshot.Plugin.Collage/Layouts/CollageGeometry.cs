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
/// Where the placeholders of a layout are in the collage, in whole pixels: the margin around them and the spacing between them are
/// exactly the configured number of pixels, the rest is divided evenly over the columns and rows of the layout.
/// </summary>
public static class CollageGeometry
{
    /// <summary>
    /// The rectangles of the placeholders, in the order of the layout
    /// </summary>
    /// <param name="layout">CollageLayout</param>
    /// <param name="width">width of the collage in pixels</param>
    /// <param name="height">height of the collage in pixels</param>
    /// <param name="margin">pixels around the placeholders, made smaller when the collage is too small for it</param>
    /// <param name="spacing">pixels between the placeholders, made smaller when the collage is too small for it</param>
    /// <param name="columnWeights">the share of every column (moved dividers), null or another count for equal columns</param>
    /// <param name="rowWeights">the share of every row, null or another count for equal rows</param>
    public static IReadOnlyList<Int32Rect> Calculate(CollageLayout layout, int width, int height, int margin, int spacing,
        IReadOnlyList<double> columnWeights = null, IReadOnlyList<double> rowWeights = null)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        var columnEdges = Edges(layout.Columns, width, margin, spacing, out int columnSpacing, columnWeights);
        var rowEdges = Edges(layout.Rows, height, margin, spacing, out int rowSpacing, rowWeights);
        var result = new List<Int32Rect>(layout.Cells.Count);
        foreach (var cell in layout.Cells)
        {
            int left = columnEdges[cell.Column];
            int right = columnEdges[cell.Column + cell.ColumnSpan] - columnSpacing;
            int top = rowEdges[cell.Row];
            int bottom = rowEdges[cell.Row + cell.RowSpan] - rowSpacing;
            result.Add(new Int32Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top)));
        }

        return result;
    }

    /// <summary>
    /// The start of every column (or row), plus the end of the last one with the spacing behind it
    /// </summary>
    private static int[] Edges(int count, int length, int margin, int spacing, out int usedSpacing, IReadOnlyList<double> weights = null)
    {
        weights = ValidWeights(weights, count);
        length = Math.Max(0, length);
        margin = Math.Max(0, margin);
        usedSpacing = Math.Max(0, spacing);
        // Margin and spacing never take more than half of the length, the images keep the rest
        int gaps = 2 * margin + (count - 1) * usedSpacing;
        if (gaps > length / 2 && gaps > 0)
        {
            double factor = length / 2d / gaps;
            margin = (int)Math.Floor(margin * factor);
            usedSpacing = (int)Math.Floor(usedSpacing * factor);
        }

        int available = Math.Max(0, length - 2 * margin - (count - 1) * usedSpacing);
        var edges = new int[count + 1];
        double total = weights?.Sum() ?? count;
        double sum = 0;
        for (int i = 0; i <= count; i++)
        {
            edges[i] = margin + i * usedSpacing + (int)Math.Round(available * sum / total, MidpointRounding.AwayFromZero);
            if (i < count)
            {
                sum += weights?[i] ?? 1;
            }
        }

        return edges;
    }

    /// <summary>
    /// The start of every column (or row) plus the end of the last one with the spacing behind it, as <see cref="Calculate"/> uses them
    /// </summary>
    public static int[] EdgesOf(int count, int length, int margin, int spacing, IReadOnlyList<double> weights, out int usedSpacing) =>
        Edges(count, length, margin, spacing, out usedSpacing, weights);

    /// <summary>
    /// The smallest share of a column or row compared to the average one
    /// </summary>
    public const double MinWeight = 0.1;

    /// <summary>
    /// The weights when they fit the count and are all positive, else null (equal)
    /// </summary>
    public static IReadOnlyList<double> ValidWeights(IReadOnlyList<double> weights, int count) =>
        weights != null && weights.Count == count && count > 0 && weights.All(weight => weight > 0 && !double.IsNaN(weight) && !double.IsInfinity(weight)) ? weights : null;

    /// <summary>
    /// Move the divider after column (or row) <paramref name="index"/> by pixels: that one gets larger, the next one smaller, both keep
    /// at least <see cref="MinWeight"/> of the average
    /// </summary>
    /// <param name="weights">the current weights, null for equal</param>
    /// <param name="count">the number of columns (or rows)</param>
    /// <param name="index">the column before the divider</param>
    /// <param name="pixels">how far the divider moves</param>
    /// <param name="available">the pixels the columns share (without margin and spacing)</param>
    /// <returns>the new weights</returns>
    public static double[] MoveDivider(IReadOnlyList<double> weights, int count, int index, double pixels, double available)
    {
        var result = (ValidWeights(weights, count) ?? Enumerable.Repeat(1d, count).ToList()).ToArray();
        if (index < 0 || index >= count - 1 || available <= 0)
        {
            return result;
        }

        double total = result.Sum();
        double min = MinWeight * total / count;
        double delta = pixels * total / available;
        double pair = result[index] + result[index + 1];
        double first = Math.Max(min, Math.Min(pair - min, result[index] + delta));
        result[index] = first;
        result[index + 1] = pair - first;
        return result;
    }

    /// <summary>
    /// The pixels the columns (or rows) share: the length without margin and spacing, as <see cref="Calculate"/> divides it
    /// </summary>
    public static int Available(int count, int length, int margin, int spacing)
    {
        var edges = Edges(count, length, margin, spacing, out int usedSpacing);
        return edges[count] - edges[0] - count * usedSpacing;
    }

    /// <summary>
    /// The smallest and largest zoom of an image in its placeholder, 1 is fitting into it
    /// </summary>
    public const double MinZoom = 0.2;

    public const double MaxZoom = 20;

    /// <summary>
    /// Where the image is drawn in its placeholder: fitted into it (keeping its aspect ratio), times the zoom, moved by the offset
    /// </summary>
    /// <param name="cell">the placeholder</param>
    /// <param name="imageWidth">width of the image in pixels</param>
    /// <param name="imageHeight">height of the image in pixels</param>
    /// <param name="zoom">1: the image fits into the placeholder, larger values make it bigger</param>
    /// <param name="offsetX">pixels the image is moved from the center of the placeholder, see <see cref="ClampOffset"/></param>
    /// <param name="offsetY">pixels the image is moved from the center of the placeholder</param>
    /// <returns>the rectangle of the whole image, it can be larger than the placeholder</returns>
    public static Rect PlaceImage(Int32Rect cell, int imageWidth, int imageHeight, double zoom = 1, double offsetX = 0, double offsetY = 0)
    {
        if (imageWidth <= 0 || imageHeight <= 0 || cell.Width <= 0 || cell.Height <= 0)
        {
            return new Rect(cell.X, cell.Y, cell.Width, cell.Height);
        }

        var size = ImageSize(cell, imageWidth, imageHeight, zoom);
        return new Rect(cell.X + (cell.Width - size.Width) / 2 + offsetX, cell.Y + (cell.Height - size.Height) / 2 + offsetY, size.Width, size.Height);
    }

    /// <summary>
    /// The scale of the image at zoom 1: fitted into the placeholder
    /// </summary>
    public static double FitScale(Int32Rect cell, int imageWidth, int imageHeight) =>
        imageWidth <= 0 || imageHeight <= 0 ? 1 : Math.Min(cell.Width / (double)imageWidth, cell.Height / (double)imageHeight);

    /// <summary>
    /// The size of the image in the placeholder: fitted, times the zoom
    /// </summary>
    public static Size ImageSize(Int32Rect cell, int imageWidth, int imageHeight, double zoom)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            return new Size(cell.Width, cell.Height);
        }

        double scale = FitScale(cell, imageWidth, imageHeight) * ClampZoom(zoom);
        return new Size(imageWidth * scale, imageHeight * scale);
    }

    public static double ClampZoom(double zoom) => double.IsNaN(zoom) ? 1 : Math.Max(MinZoom, Math.Min(MaxZoom, zoom));

    /// <summary>
    /// How far the image can be moved: a larger image always covers the placeholder in that direction, a smaller one stays inside it
    /// </summary>
    /// <returns>the offset which keeps the image there</returns>
    public static Vector ClampOffset(Int32Rect cell, int imageWidth, int imageHeight, double zoom, double offsetX, double offsetY)
    {
        var size = ImageSize(cell, imageWidth, imageHeight, zoom);
        double maxX = Math.Abs(size.Width - cell.Width) / 2;
        double maxY = Math.Abs(size.Height - cell.Height) / 2;
        return new Vector(Math.Max(-maxX, Math.Min(maxX, offsetX)), Math.Max(-maxY, Math.Min(maxY, offsetY)));
    }

    /// <summary>
    /// The visible part of the image: where it is in the placeholder, cut at the placeholder
    /// </summary>
    public static Rect VisibleImage(Int32Rect cell, int imageWidth, int imageHeight, double zoom = 1, double offsetX = 0, double offsetY = 0)
    {
        var placed = PlaceImage(cell, imageWidth, imageHeight, zoom, offsetX, offsetY);
        placed.Intersect(new Rect(cell.X, cell.Y, cell.Width, cell.Height));
        return placed.IsEmpty ? Rect.Empty : placed;
    }

    /// <summary>
    /// The corner radius, at most half of the shorter side
    /// </summary>
    /// <summary>
    /// A value of the look (margin, spacing, corners, border, shadow) as entered, in pixels of a collage which is <paramref name="scale"/>
    /// times the screen size; at least 1 pixel when it is set at all
    /// </summary>
    public static int ScaleLook(int value, double scale) =>
        value <= 0 ? 0 : Math.Max(1, (int)Math.Round(value * (scale > 0 && !double.IsInfinity(scale) ? scale : 1)));

    public static double ClampRadius(double radius, Rect rect) => rect.IsEmpty ? 0 : Math.Max(0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));

    /// <summary>
    /// The size of a collage in which the images keep their own size ("1:1"): the largest image decides the size of the columns and rows,
    /// the other placeholders follow the layout and their (smaller) images are fitted into them as always.
    /// </summary>
    /// <param name="layout">CollageLayout</param>
    /// <param name="imageSize">the size of the image of a placeholder by its index, null for an empty placeholder</param>
    /// <param name="margin">pixels around the placeholders</param>
    /// <param name="spacing">pixels between the placeholders</param>
    /// <param name="maxSide">the largest width or height</param>
    /// <returns>the size, null when no placeholder has an image</returns>
    public static Size? SizeForOriginal(CollageLayout layout, Func<int, Size?> imageSize, int margin, int spacing, int maxSide)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        if (imageSize == null) throw new ArgumentNullException(nameof(imageSize));
        margin = Math.Max(0, margin);
        spacing = Math.Max(0, spacing);
        // The width of one column and the height of one row which every image needs
        double column = 0;
        double row = 0;
        var sizes = new Size?[layout.Cells.Count];
        for (int i = 0; i < layout.Cells.Count; i++)
        {
            sizes[i] = imageSize(i);
            if (sizes[i] is not { } size || size.Width <= 0 || size.Height <= 0)
            {
                sizes[i] = null;
                continue;
            }

            var cell = layout.Cells[i];
            column = Math.Max(column, (size.Width - (cell.ColumnSpan - 1) * spacing) / cell.ColumnSpan);
            row = Math.Max(row, (size.Height - (cell.RowSpan - 1) * spacing) / cell.RowSpan);
        }

        if (column <= 0 || row <= 0)
        {
            return null;
        }

        int width = Math.Min(maxSide, 2 * margin + (layout.Columns - 1) * spacing + (int)Math.Ceiling(column * layout.Columns));
        int height = Math.Min(maxSide, 2 * margin + (layout.Rows - 1) * spacing + (int)Math.Ceiling(row * layout.Rows));
        // Rounding the edges to whole pixels can take a pixel from a placeholder: grow until every image fits
        for (int attempt = 0; attempt < 2 * (layout.Columns + layout.Rows); attempt++)
        {
            var rects = Calculate(layout, width, height, margin, spacing);
            bool wider = false;
            bool higher = false;
            for (int i = 0; i < rects.Count; i++)
            {
                if (sizes[i] is not { } size)
                {
                    continue;
                }

                wider |= rects[i].Width < size.Width;
                higher |= rects[i].Height < size.Height;
            }

            if ((!wider || width >= maxSide) && (!higher || height >= maxSide))
            {
                break;
            }

            width = wider ? Math.Min(maxSide, width + 1) : width;
            height = higher ? Math.Min(maxSide, height + 1) : height;
        }

        return new Size(width, height);
    }
}
