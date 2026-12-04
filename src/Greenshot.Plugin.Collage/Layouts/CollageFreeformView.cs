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
/// How the arrangement of the free layout (see <see cref="CollageFrame"/>) is shown in the collage: scaled evenly and centered in the
/// area of the images. In full resolution the collage is as large as the arrangement and nothing is scaled.
/// </summary>
public readonly struct CollageFreeformView
{
    public CollageFreeformView(double scale, double offsetX, double offsetY)
    {
        Scale = double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0 ? 1 : scale;
        OffsetX = offsetX;
        OffsetY = offsetY;
    }

    /// <summary>
    /// Pixels of the collage per pixel of the arrangement, 1 in full resolution
    /// </summary>
    public double Scale { get; }

    public double OffsetX { get; }

    public double OffsetY { get; }

    /// <summary>
    /// The area all images cover, tilted, in pixels of the arrangement; empty without images
    /// </summary>
    /// <param name="frames">the frames of the images</param>
    /// <param name="ratios">width / height of the images (turned), 1 for an empty placeholder</param>
    public static Rect Extent(IReadOnlyList<CollageFrame> frames, IReadOnlyList<double> ratios)
    {
        var extent = Rect.Empty;
        for (int i = 0; i < frames.Count; i++)
        {
            extent.Union(frames[i].Bounds(ratios != null && i < ratios.Count ? ratios[i] : 1));
        }

        return extent;
    }

    /// <summary>
    /// The arrangement as large as fits into the area, centered
    /// </summary>
    /// <param name="extent">the area the images cover, see <see cref="Extent"/></param>
    /// <param name="area">the area of the images in pixels of the collage</param>
    /// <param name="maxScale">the largest scale: 1 in full resolution, so the images stay 1:1 when the collage is a fraction larger</param>
    public static CollageFreeformView Fit(Rect extent, Int32Rect area, double maxScale = double.MaxValue)
    {
        if (extent.IsEmpty || extent.Width <= 0 || extent.Height <= 0)
        {
            return new CollageFreeformView(1, area.X, area.Y);
        }

        double scale = Math.Min(maxScale, Math.Min(Math.Max(1, area.Width) / extent.Width, Math.Max(1, area.Height) / extent.Height));
        return new CollageFreeformView(scale,
            area.X + (area.Width - extent.Width * scale) / 2 - extent.X * scale,
            area.Y + (area.Height - extent.Height * scale) / 2 - extent.Y * scale);
    }

    /// <summary>
    /// A rectangle of the arrangement in pixels of the collage
    /// </summary>
    /// <remarks>The edges are rounded, not the size: images which touch in the arrangement touch in the collage</remarks>
    public Int32Rect ToCollage(Rect rect)
    {
        int left = (int)Math.Round(rect.X * Scale + OffsetX), top = (int)Math.Round(rect.Y * Scale + OffsetY);
        int right = (int)Math.Round(rect.Right * Scale + OffsetX), bottom = (int)Math.Round(rect.Bottom * Scale + OffsetY);
        return new Int32Rect(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));
    }

    /// <summary>
    /// A point of the arrangement in pixels of the collage
    /// </summary>
    public Point ToCollage(Point point) => new(point.X * Scale + OffsetX, point.Y * Scale + OffsetY);

    /// <summary>
    /// A rectangle in pixels of the collage in pixels of the arrangement
    /// </summary>
    public Rect ToArrangement(Int32Rect collage) => new((collage.X - OffsetX) / Scale, (collage.Y - OffsetY) / Scale, collage.Width / Scale, collage.Height / Scale);

    /// <summary>
    /// A distance in pixels of the collage in pixels of the arrangement
    /// </summary>
    public Vector ToArrangement(Vector collagePixels) => collagePixels / Scale;
}
