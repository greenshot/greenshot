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
using System.Windows.Media;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// The sides of an image where it touches another image
/// </summary>
[Flags]
public enum CollageSides
{
    None = 0,
    Left = 1,
    Top = 2,
    Right = 4,
    Bottom = 8
}

/// <summary>
/// The borders of the images. With "adjacent borders don't add up" an image draws only half of its border where it touches another image,
/// so the line between them is as wide as the border around them. Used by the preview and by the result, so both are the same.
/// </summary>
internal static class CollageBorders
{
    // The placeholders are on whole pixels, the visible part of a fitted image not always
    private const double Touching = 1;

    /// <summary>
    /// The width of the border on every side: half on a shared side, the left and top half rounded down and the right and bottom half
    /// rounded up, so two touching images together draw exactly one border
    /// </summary>
    /// <param name="borderWidth">the border of the image</param>
    /// <param name="outline">the outline of the image, the border is at most half of its shorter side</param>
    /// <param name="shared">the sides where the image touches another one</param>
    public static Thickness Widths(int borderWidth, Rect outline, CollageSides shared)
    {
        double width = CollageRenderer.BorderWidth(borderWidth, outline);
        double first = Math.Floor(width / 2);
        double second = width - first;
        return new Thickness(
            shared.HasFlag(CollageSides.Left) ? first : width,
            shared.HasFlag(CollageSides.Top) ? first : width,
            shared.HasFlag(CollageSides.Right) ? second : width,
            shared.HasFlag(CollageSides.Bottom) ? second : width);
    }

    /// <summary>
    /// The same width on all sides: drawn as a line on the shape, which works for every shape
    /// </summary>
    public static bool IsUniform(Thickness widths) => widths.Left == widths.Top && widths.Top == widths.Right && widths.Right == widths.Bottom;

    /// <summary>
    /// The part of the outline inside the border, where the caption goes
    /// </summary>
    public static Rect Inside(Rect outline, Thickness widths)
    {
        if (outline.IsEmpty)
        {
            return outline;
        }

        return new Rect(outline.X + widths.Left, outline.Y + widths.Top,
            Math.Max(0, outline.Width - widths.Left - widths.Right), Math.Max(0, outline.Height - widths.Top - widths.Bottom));
    }

    /// <summary>
    /// The border with different widths on its sides, only for a rectangle: the shape without the rectangle inside the border
    /// </summary>
    /// <param name="shape">the outline of the image as rectangle, with its rounded corners</param>
    /// <param name="outline">the rectangle of the outline</param>
    /// <param name="widths">the border on every side</param>
    /// <param name="cornerRadius">the radius of the corners of the outline</param>
    /// <returns>frozen geometry to fill</returns>
    public static Geometry Ring(Geometry shape, Rect outline, Thickness widths, double cornerRadius)
    {
        double widest = Math.Max(Math.Max(widths.Left, widths.Right), Math.Max(widths.Top, widths.Bottom));
        var inner = CollageShapes.Create(CollageShape.Rectangle, Inside(outline, widths), Math.Max(0, cornerRadius - widest));
        var ring = new CombinedGeometry(GeometryCombineMode.Exclude, shape, inner);
        ring.Freeze();
        return ring;
    }

    /// <summary>
    /// Which sides of every image touch another image; only rectangles share their border
    /// </summary>
    /// <param name="outlines">the outline of every image in pixels of the collage, empty or not a rectangle: shares nothing</param>
    /// <returns>the shared sides of every image, in the same order</returns>
    public static CollageSides[] SharedSides(IReadOnlyList<Rect> outlines)
    {
        var result = new CollageSides[outlines.Count];
        for (int i = 0; i < outlines.Count; i++)
        {
            var a = outlines[i];
            if (a.IsEmpty)
            {
                continue;
            }

            for (int j = 0; j < outlines.Count; j++)
            {
                var b = outlines[j];
                if (i == j || b.IsEmpty)
                {
                    continue;
                }

                if (Overlap(a.Top, a.Bottom, b.Top, b.Bottom))
                {
                    if (Math.Abs(b.Left - a.Right) <= Touching) result[i] |= CollageSides.Right;
                    if (Math.Abs(a.Left - b.Right) <= Touching) result[i] |= CollageSides.Left;
                }

                if (Overlap(a.Left, a.Right, b.Left, b.Right))
                {
                    if (Math.Abs(b.Top - a.Bottom) <= Touching) result[i] |= CollageSides.Bottom;
                    if (Math.Abs(a.Top - b.Bottom) <= Touching) result[i] |= CollageSides.Top;
                }
            }
        }

        return result;
    }

    private static bool Overlap(double start, double end, double otherStart, double otherEnd) => Math.Min(end, otherEnd) - Math.Max(start, otherStart) > Touching;
}
