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
/// Where an image of the free layout is: its center, its size and how far it is tilted. Relative to the area of the images (the collage
/// without margin and title), so a frame stays where it is when the collage gets another size. The frame has the shape of its image.
/// </summary>
public readonly struct CollageFrame : IEquatable<CollageFrame>
{
    /// <summary>
    /// The smallest size, so an image can still be grabbed
    /// </summary>
    public const double MinSize = 0.05;

    /// <summary>
    /// The largest size: an image can cover the collage twice
    /// </summary>
    public const double MaxSize = 2;

    /// <summary>
    /// How far the center can be left of or above the area: an image can be moved off the collage, mostly to be cut off at the edge,
    /// but it can't get lost
    /// </summary>
    public const double MinCenter = -0.5;

    /// <summary>
    /// How far the center can be right of or below the area
    /// </summary>
    public const double MaxCenter = 1.5;

    /// <param name="centerX">the center from the left edge of the area, 0 to 1 inside it</param>
    /// <param name="centerY">the center from the top edge of the area, 0 to 1 inside it</param>
    /// <param name="size">the longer side of the image compared to the shorter side of the area</param>
    /// <param name="angle">tilted clockwise, in degrees</param>
    public CollageFrame(double centerX, double centerY, double size, double angle)
    {
        CenterX = Clamp(centerX, MinCenter, MaxCenter, 0.5);
        CenterY = Clamp(centerY, MinCenter, MaxCenter, 0.5);
        Size = Clamp(size, MinSize, MaxSize, 0.5);
        Angle = NormalizeAngle(angle);
    }

    public double CenterX { get; }

    public double CenterY { get; }

    public double Size { get; }

    public double Angle { get; }

    /// <summary>
    /// Between -180 (excluded) and 180 degrees
    /// </summary>
    public static double NormalizeAngle(double angle)
    {
        if (double.IsNaN(angle) || double.IsInfinity(angle))
        {
            return 0;
        }

        angle %= 360;
        if (angle > 180)
        {
            angle -= 360;
        }
        else if (angle <= -180)
        {
            angle += 360;
        }

        return angle;
    }

    private static double Clamp(double value, double min, double max, double fallback) =>
        double.IsNaN(value) || double.IsInfinity(value) ? fallback : Math.Max(min, Math.Min(max, value));

    /// <summary>
    /// The rectangle of the image before it is tilted, in pixels of the collage; it may reach over the edge of the collage
    /// </summary>
    /// <param name="ratio">width / height of the image (turned), 1 for an empty placeholder</param>
    /// <param name="area">the area of the images in pixels of the collage</param>
    public Int32Rect ToRect(double ratio, Int32Rect area)
    {
        if (double.IsNaN(ratio) || ratio <= 0)
        {
            ratio = 1;
        }

        double longer = Math.Max(8, Size * Math.Min(area.Width, area.Height));
        double width = ratio >= 1 ? longer : longer * ratio;
        double height = ratio >= 1 ? longer / ratio : longer;
        width = Math.Max(1, Math.Round(width));
        height = Math.Max(1, Math.Round(height));
        double centerX = area.X + CenterX * area.Width;
        double centerY = area.Y + CenterY * area.Height;
        return new Int32Rect((int)Math.Round(centerX - width / 2), (int)Math.Round(centerY - height / 2), (int)width, (int)height);
    }

    /// <summary>
    /// The same frame moved by pixels of the collage
    /// </summary>
    public CollageFrame MovedBy(Vector pixels, Int32Rect area) =>
        new(CenterX + (area.Width > 0 ? pixels.X / area.Width : 0), CenterY + (area.Height > 0 ? pixels.Y / area.Height : 0), Size, Angle);

    public CollageFrame WithSize(double size) => new(CenterX, CenterY, size, Angle);

    public CollageFrame WithAngle(double angle) => new(CenterX, CenterY, Size, angle);

    /// <summary>
    /// The untilted frame of an image which fills a rectangle in its own shape, centered
    /// </summary>
    /// <param name="rect">the rectangle, in the area of the images (from its top left corner)</param>
    /// <param name="ratio">width / height of the image (turned), 1 for an empty placeholder</param>
    /// <param name="area">the area of the images in pixels of the collage</param>
    public static CollageFrame Fitting(Int32Rect rect, double ratio, Int32Rect area)
    {
        if (double.IsNaN(ratio) || ratio <= 0)
        {
            ratio = 1;
        }

        double width = Math.Min(rect.Width, rect.Height * ratio);
        double height = width / ratio;
        double shorter = Math.Max(1, Math.Min(area.Width, area.Height));
        double centerX = (rect.X + rect.Width / 2d) / Math.Max(1, area.Width);
        double centerY = (rect.Y + rect.Height / 2d) / Math.Max(1, area.Height);
        return new CollageFrame(centerX, centerY, Math.Max(width, height) / shorter, 0);
    }

    // A slight tilt for every image, alternating, like photos thrown on a table
    private static readonly double[] Tilts = { -6, 5, -3, 7, -5, 4, -7, 3, -4, 6 };

    /// <summary>
    /// Where an image of the free layout is before it was moved: on a grid about as wide as high, a bit larger than its cell so the images
    /// overlap, slightly tilted. The last row is centered.
    /// </summary>
    /// <param name="index">number of the image, from 0</param>
    /// <param name="count">number of images</param>
    /// <param name="areaWidth">width of the area of the images in pixels</param>
    /// <param name="areaHeight">height of the area of the images in pixels</param>
    /// <param name="ratio">width / height of the image (turned): the outer rows and columns are moved in so the tilted image stays in the
    /// area, a tall image in the top row would stick out over the edge otherwise; NaN when it isn't known</param>
    public static CollageFrame Default(int index, int count, int areaWidth, int areaHeight, double ratio = double.NaN)
    {
        count = Math.Max(1, count);
        index = Math.Max(0, Math.Min(index, count - 1));
        double aspect = areaHeight > 0 ? Math.Max(0.1, areaWidth / (double)areaHeight) : 1;
        // Columns and rows so the cells are about square
        int columns = Math.Max(1, Math.Min(count, (int)Math.Round(Math.Sqrt(count * aspect))));
        int rows = (int)Math.Ceiling(count / (double)columns);
        int row = index / columns;
        int column = index % columns;
        int inRow = row == rows - 1 ? count - row * columns : columns;
        double centerX = (column + 0.5 + (columns - inRow) / 2d) / columns;
        double centerY = (row + 0.5) / rows;
        double cellShorter = Math.Min(1d / columns * aspect, 1d / rows);
        double shorterSide = Math.Min(aspect, 1);
        double size = count == 1 ? 0.8 : 1.15 * cellShorter / shorterSide;
        double angle = count == 1 ? 0 : Tilts[index % Tilts.Length];
        if (ratio > 0 && areaWidth > 0 && areaHeight > 0)
        {
            // The box around the tilted image, in pixels of the area
            double longer = size * Math.Min(areaWidth, areaHeight);
            double width = ratio >= 1 ? longer : longer * ratio;
            double height = ratio >= 1 ? longer / ratio : longer;
            double radians = angle * Math.PI / 180;
            double cos = Math.Abs(Math.Cos(radians)), sin = Math.Abs(Math.Sin(radians));
            centerX = Inside(centerX, (width * cos + height * sin) / 2 / areaWidth);
            centerY = Inside(centerY, (width * sin + height * cos) / 2 / areaHeight);
        }

        return new CollageFrame(centerX, centerY, size, angle);
    }

    /// <summary>
    /// The center moved so half the size on both sides stays in 0 to 1; an image larger than the area stays centered
    /// </summary>
    private static double Inside(double center, double half) => half >= 0.5 ? 0.5 : Math.Max(half, Math.Min(1 - half, center));

    /// <summary>
    /// The frames of all images, the moved ones as they are
    /// </summary>
    /// <param name="ratios">width / height of the images (turned), see <see cref="Default"/>; null when they aren't known</param>
    public static IReadOnlyList<CollageFrame> All(IReadOnlyList<CollageFrame?> frames, int count, int areaWidth, int areaHeight, IReadOnlyList<double> ratios = null)
    {
        var result = new CollageFrame[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = (i < frames.Count ? frames[i] : null) ?? Default(i, count, areaWidth, areaHeight, ratios != null && i < ratios.Count ? ratios[i] : double.NaN);
        }

        return result;
    }

    public bool Equals(CollageFrame other) => CenterX.Equals(other.CenterX) && CenterY.Equals(other.CenterY) && Size.Equals(other.Size) && Angle.Equals(other.Angle);

    public override bool Equals(object obj) => obj is CollageFrame other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = CenterX.GetHashCode();
            hash = hash * 397 ^ CenterY.GetHashCode();
            hash = hash * 397 ^ Size.GetHashCode();
            return hash * 397 ^ Angle.GetHashCode();
        }
    }

    public override string ToString() => $"{CenterX:0.###},{CenterY:0.###} size {Size:0.###} angle {Angle:0.#}";
}
