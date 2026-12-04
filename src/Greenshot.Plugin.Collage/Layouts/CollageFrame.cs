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
/// Where an image of the free layout is: its center, its size and how far it is tilted, in pixels of the arrangement. The arrangement is
/// the collage in full resolution: an image whose frame is as long as the longer side of the image is shown 1:1. The collage is the area
/// the images cover (plus margin), every other size of the collage shows the same arrangement scaled down (or up) evenly, see
/// <see cref="CollageFreeformView"/>. The frame has the shape of its image.
/// </summary>
public readonly struct CollageFrame : IEquatable<CollageFrame>
{
    /// <summary>
    /// The shortest longer side, so an image can still be grabbed
    /// </summary>
    public const double MinLength = 8;

    /// <summary>
    /// The longest longer side, twice as long as the largest collage
    /// </summary>
    public const double MaxLength = 2 * 16383;

    // The center stays near the arrangement, so it can't get lost
    private const double MaxCenter = 16 * 16383;

    /// <param name="centerX">the center in pixels of the arrangement</param>
    /// <param name="centerY">the center in pixels of the arrangement</param>
    /// <param name="length">the longer side of the image in pixels of the arrangement</param>
    /// <param name="angle">tilted clockwise, in degrees</param>
    public CollageFrame(double centerX, double centerY, double length, double angle)
    {
        CenterX = Clamp(centerX, -MaxCenter, MaxCenter, 0);
        CenterY = Clamp(centerY, -MaxCenter, MaxCenter, 0);
        Length = Clamp(length, MinLength, MaxLength, 512);
        Angle = NormalizeAngle(angle);
    }

    public double CenterX { get; }

    public double CenterY { get; }

    /// <summary>
    /// The longer side of the image in pixels of the arrangement: the longer side of the image itself is 1:1
    /// </summary>
    public double Length { get; }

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
    /// The rectangle of the image before it is tilted, in pixels of the arrangement
    /// </summary>
    /// <param name="ratio">width / height of the image (turned), 1 for an empty placeholder</param>
    public Rect ToRect(double ratio)
    {
        if (double.IsNaN(ratio) || ratio <= 0)
        {
            ratio = 1;
        }

        double width = ratio >= 1 ? Length : Length * ratio;
        double height = ratio >= 1 ? Length / ratio : Length;
        return new Rect(CenterX - width / 2, CenterY - height / 2, width, height);
    }

    /// <summary>
    /// The box around the tilted image, in pixels of the arrangement
    /// </summary>
    /// <param name="ratio">width / height of the image (turned), 1 for an empty placeholder</param>
    public Rect Bounds(double ratio)
    {
        var rect = ToRect(ratio);
        if (Math.Abs(Angle) < 0.001)
        {
            return rect;
        }

        double radians = Angle * Math.PI / 180;
        double cos = Math.Abs(Math.Cos(radians)), sin = Math.Abs(Math.Sin(radians));
        double width = rect.Width * cos + rect.Height * sin;
        double height = rect.Width * sin + rect.Height * cos;
        return new Rect(CenterX - width / 2, CenterY - height / 2, width, height);
    }

    /// <summary>
    /// The same frame moved by pixels of the arrangement
    /// </summary>
    public CollageFrame MovedBy(Vector pixels) => new(CenterX + pixels.X, CenterY + pixels.Y, Length, Angle);

    public CollageFrame WithLength(double length) => new(CenterX, CenterY, length, Angle);

    public CollageFrame WithAngle(double angle) => new(CenterX, CenterY, Length, angle);

    /// <summary>
    /// A frame given relative to an area: the center from 0 to 1 in it, the longer side compared to the shorter side of the area (how
    /// collage files of version 1 stored a frame)
    /// </summary>
    /// <param name="centerX">the center from the left edge of the area, 0 to 1 inside it</param>
    /// <param name="centerY">the center from the top edge of the area, 0 to 1 inside it</param>
    /// <param name="size">the longer side of the image compared to the shorter side of the area</param>
    /// <param name="angle">tilted clockwise, in degrees</param>
    /// <param name="area">the area in pixels of the arrangement</param>
    public static CollageFrame InArea(double centerX, double centerY, double size, double angle, Int32Rect area) =>
        new(area.X + Finite(centerX, 0.5) * area.Width, area.Y + Finite(centerY, 0.5) * area.Height, Finite(size, 0.5) * Math.Max(1, Math.Min(area.Width, area.Height)), angle);

    private static double Finite(double value, double fallback) => double.IsNaN(value) || double.IsInfinity(value) ? fallback : value;

    /// <summary>
    /// The untilted frame of an image which fills a rectangle in its own shape, centered
    /// </summary>
    /// <param name="rect">the rectangle, in the area (from its top left corner)</param>
    /// <param name="ratio">width / height of the image (turned), 1 for an empty placeholder</param>
    /// <param name="area">the area in pixels of the arrangement</param>
    public static CollageFrame Fitting(Int32Rect rect, double ratio, Int32Rect area)
    {
        if (double.IsNaN(ratio) || ratio <= 0)
        {
            ratio = 1;
        }

        double width = Math.Min(rect.Width, rect.Height * ratio);
        double height = width / ratio;
        return new CollageFrame(area.X + rect.X + rect.Width / 2d, area.Y + rect.Y + rect.Height / 2d, Math.Max(width, height), 0);
    }

    // A slight tilt for every image, alternating, like photos thrown on a table
    private static readonly double[] Tilts = { -6, 5, -3, 7, -5, 4, -7, 3, -4, 6 };

    /// <summary>
    /// The longer side of the images on the starting grid, compared to the shorter side of the area
    /// </summary>
    /// <param name="count">number of images</param>
    /// <param name="aspect">width / height of the area</param>
    public static double DefaultSize(int count, double aspect)
    {
        count = Math.Max(1, count);
        aspect = double.IsNaN(aspect) || aspect <= 0 ? 1 : Math.Max(0.1, aspect);
        if (count == 1)
        {
            return 0.8;
        }

        int columns = Math.Max(1, Math.Min(count, (int)Math.Round(Math.Sqrt(count * aspect))));
        int rows = (int)Math.Ceiling(count / (double)columns);
        double cellShorter = Math.Min(1d / columns * aspect, 1d / rows);
        double shorterSide = Math.Min(aspect, 1);
        return 1.15 * cellShorter / shorterSide;
    }

    /// <summary>
    /// Where an image of the free layout is before it was moved: on a grid about as wide as high, a bit larger than its cell so the images
    /// overlap, slightly tilted. The last row is centered.
    /// </summary>
    /// <param name="index">number of the image, from 0</param>
    /// <param name="count">number of images</param>
    /// <param name="area">the area of the starting grid in pixels of the arrangement</param>
    /// <param name="ratio">width / height of the image (turned): the outer rows and columns are moved in so the tilted image stays in the
    /// area, a tall image in the top row would stick out over the edge otherwise; NaN when it isn't known</param>
    public static CollageFrame Default(int index, int count, Int32Rect area, double ratio = double.NaN)
    {
        count = Math.Max(1, count);
        index = Math.Max(0, Math.Min(index, count - 1));
        int areaWidth = Math.Max(1, area.Width), areaHeight = Math.Max(1, area.Height);
        double aspect = Math.Max(0.1, areaWidth / (double)areaHeight);
        // Columns and rows so the cells are about square
        int columns = Math.Max(1, Math.Min(count, (int)Math.Round(Math.Sqrt(count * aspect))));
        int rows = (int)Math.Ceiling(count / (double)columns);
        int row = index / columns;
        int column = index % columns;
        int inRow = row == rows - 1 ? count - row * columns : columns;
        double centerX = (column + 0.5 + (columns - inRow) / 2d) / columns;
        double centerY = (row + 0.5) / rows;
        double size = DefaultSize(count, aspect);
        double angle = count == 1 ? 0 : Tilts[index % Tilts.Length];
        if (ratio > 0)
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

        return InArea(centerX, centerY, size, angle, area);
    }

    /// <summary>
    /// The center moved so half the size on both sides stays in 0 to 1; an image larger than the area stays centered
    /// </summary>
    private static double Inside(double center, double half) => half >= 0.5 ? 0.5 : Math.Max(half, Math.Min(1 - half, center));

    /// <summary>
    /// The frames of all images, the moved ones as they are
    /// </summary>
    /// <param name="area">the area of the starting grid, see <see cref="Default"/></param>
    /// <param name="ratios">width / height of the images (turned), see <see cref="Default"/>; null when they aren't known</param>
    public static IReadOnlyList<CollageFrame> All(IReadOnlyList<CollageFrame?> frames, int count, Int32Rect area, IReadOnlyList<double> ratios = null)
    {
        var result = new CollageFrame[count];
        for (int i = 0; i < count; i++)
        {
            result[i] = (i < frames.Count ? frames[i] : null) ?? Default(i, count, area, ratios != null && i < ratios.Count ? ratios[i] : double.NaN);
        }

        return result;
    }

    public bool Equals(CollageFrame other) => CenterX.Equals(other.CenterX) && CenterY.Equals(other.CenterY) && Length.Equals(other.Length) && Angle.Equals(other.Angle);

    public override bool Equals(object obj) => obj is CollageFrame other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            int hash = CenterX.GetHashCode();
            hash = hash * 397 ^ CenterY.GetHashCode();
            hash = hash * 397 ^ Length.GetHashCode();
            return hash * 397 ^ Angle.GetHashCode();
        }
    }

    public override string ToString() => $"{CenterX:0.#},{CenterY:0.#} length {Length:0.#} angle {Angle:0.#}";
}
