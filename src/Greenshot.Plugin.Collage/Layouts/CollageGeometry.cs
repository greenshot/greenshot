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
    public static IReadOnlyList<Int32Rect> Calculate(CollageLayout layout, int width, int height, int margin, int spacing)
    {
        if (layout == null) throw new ArgumentNullException(nameof(layout));
        var columnEdges = Edges(layout.Columns, width, margin, spacing, out int columnSpacing);
        var rowEdges = Edges(layout.Rows, height, margin, spacing, out int rowSpacing);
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
    private static int[] Edges(int count, int length, int margin, int spacing, out int usedSpacing)
    {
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
        for (int i = 0; i <= count; i++)
        {
            edges[i] = margin + i * usedSpacing + (int)Math.Round(available * (double)i / count, MidpointRounding.AwayFromZero);
        }

        return edges;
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
    /// <param name="originalSize">true: zoom 1 is the image in its own size (made smaller only when it doesn't fit), see <see cref="BaseScale"/></param>
    /// <returns>the rectangle of the whole image, it can be larger than the placeholder</returns>
    public static Rect PlaceImage(Int32Rect cell, int imageWidth, int imageHeight, double zoom = 1, double offsetX = 0, double offsetY = 0, bool originalSize = false)
    {
        if (imageWidth <= 0 || imageHeight <= 0 || cell.Width <= 0 || cell.Height <= 0)
        {
            return new Rect(cell.X, cell.Y, cell.Width, cell.Height);
        }

        var size = ImageSize(cell, imageWidth, imageHeight, zoom, originalSize);
        return new Rect(cell.X + (cell.Width - size.Width) / 2 + offsetX, cell.Y + (cell.Height - size.Height) / 2 + offsetY, size.Width, size.Height);
    }

    /// <summary>
    /// The scale of the image at zoom 1: fitted into the placeholder; in its own size when <paramref name="originalSize"/> is set and it fits
    /// </summary>
    public static double BaseScale(Int32Rect cell, int imageWidth, int imageHeight, bool originalSize = false)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            return 1;
        }

        double fit = Math.Min(cell.Width / (double)imageWidth, cell.Height / (double)imageHeight);
        return originalSize ? Math.Min(1, fit) : fit;
    }

    /// <summary>
    /// The size of the image in the placeholder: fitted (or in its own size), times the zoom
    /// </summary>
    public static Size ImageSize(Int32Rect cell, int imageWidth, int imageHeight, double zoom, bool originalSize = false)
    {
        if (imageWidth <= 0 || imageHeight <= 0)
        {
            return new Size(cell.Width, cell.Height);
        }

        double scale = BaseScale(cell, imageWidth, imageHeight, originalSize) * ClampZoom(zoom);
        return new Size(imageWidth * scale, imageHeight * scale);
    }

    public static double ClampZoom(double zoom) => double.IsNaN(zoom) ? 1 : Math.Max(MinZoom, Math.Min(MaxZoom, zoom));

    /// <summary>
    /// How far the image can be moved: a larger image always covers the placeholder in that direction, a smaller one stays inside it
    /// </summary>
    /// <returns>the offset which keeps the image there</returns>
    public static Vector ClampOffset(Int32Rect cell, int imageWidth, int imageHeight, double zoom, double offsetX, double offsetY, bool originalSize = false)
    {
        var size = ImageSize(cell, imageWidth, imageHeight, zoom, originalSize);
        double maxX = Math.Abs(size.Width - cell.Width) / 2;
        double maxY = Math.Abs(size.Height - cell.Height) / 2;
        return new Vector(Math.Max(-maxX, Math.Min(maxX, offsetX)), Math.Max(-maxY, Math.Min(maxY, offsetY)));
    }

    /// <summary>
    /// The visible part of the image: where it is in the placeholder, cut at the placeholder
    /// </summary>
    public static Rect VisibleImage(Int32Rect cell, int imageWidth, int imageHeight, double zoom = 1, double offsetX = 0, double offsetY = 0, bool originalSize = false)
    {
        var placed = PlaceImage(cell, imageWidth, imageHeight, zoom, offsetX, offsetY, originalSize);
        placed.Intersect(new Rect(cell.X, cell.Y, cell.Width, cell.Height));
        return placed.IsEmpty ? Rect.Empty : placed;
    }

    /// <summary>
    /// The corner radius, at most half of the shorter side
    /// </summary>
    public static double ClampRadius(double radius, Rect rect) => rect.IsEmpty ? 0 : Math.Max(0, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2));

    /// <summary>
    /// The size of a collage in which every image fits into its placeholder in its own size ("1:1"): the largest image decides the size of the
    /// columns and rows, the other placeholders follow the layout.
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
