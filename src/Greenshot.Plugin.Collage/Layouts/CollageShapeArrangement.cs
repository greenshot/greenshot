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
using Greenshot.Plugin.Collage.Rendering;

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// Images arranged into a shape (a heart, a circle, a star...) in the free layout. A few images go along the outline, so the shape shows
/// already with eight of them; many images fill it on a honeycomb grid, as wide as possible while every image still gets a point.
/// The outline is taken while its images are at most 30 % smaller. Pure arithmetic, the shape is tested point by point.
/// </summary>
public static class CollageShapeArrangement
{
    /// <summary>
    /// The images are a bit larger than the distance between them, so the shape is closed
    /// </summary>
    private const double Overlap = 1.08;

    /// <summary>
    /// The images on the outline may be this much smaller than the ones filling the shape
    /// </summary>
    private const double OutlinePreference = 0.7;

    /// <summary>
    /// The frames of the images in the shape, upright, in the order of the images from the top left
    /// </summary>
    /// <param name="shape">the shape, a rectangle fills the area</param>
    /// <param name="count">number of images</param>
    /// <param name="areaWidth">width of the area of the images in pixels</param>
    /// <param name="areaHeight">height of the area of the images in pixels</param>
    public static IReadOnlyList<CollageFrame> Arrange(CollageShape shape, int count, int areaWidth, int areaHeight)
    {
        if (count <= 0 || areaWidth <= 0 || areaHeight <= 0)
        {
            return Array.Empty<CollageFrame>();
        }

        // The shape keeps its proportions: a square in the middle of the area, a rectangle is the whole area
        double boxWidth = shape == CollageShape.Rectangle ? areaWidth : Math.Min(areaWidth, areaHeight);
        double boxHeight = shape == CollageShape.Rectangle ? areaHeight : boxWidth;
        double boxLeft = (areaWidth - boxWidth) / 2;
        double boxTop = (areaHeight - boxHeight) / 2;
        Func<double, double, bool> inside = Inside(shape);

        // The largest distance which still gives every image a point (the number of points shrinks as the distance grows)
        double low = 0;
        double high = Math.Max(boxWidth, boxHeight);
        List<(double X, double Y)> points = null;
        for (int step = 0; step < 40; step++)
        {
            double distance = (low + high) / 2;
            var candidate = GridPoints(distance, boxWidth, boxHeight, inside);
            if (candidate.Count >= count)
            {
                low = distance;
                points = candidate;
            }
            else
            {
                high = distance;
            }
        }

        if (points == null || low <= 0)
        {
            // Too many images for the area: all in the middle
            points = Enumerable.Repeat((boxWidth / 2, boxHeight / 2), count).ToList();
            low = Math.Min(boxWidth, boxHeight) / Math.Sqrt(count);
        }

        // The outline shows the shape better: taken while its images are not much smaller
        if (shape != CollageShape.Rectangle && Outline(shape, count, boxWidth) is { } outline && outline.Distance >= low * OutlinePreference)
        {
            points = outline.Points;
            low = outline.Distance;
        }
        else
        {
            points = Spread(points, count).ToList();
        }

        // In pixels of the area, from its top left corner
        double length = low * Overlap;
        return points
            .Select(point => new CollageFrame(boxLeft + point.X, boxTop + point.Y, length, 0))
            .ToList();
    }

    /// <summary>
    /// The images evenly along the outline of the shape (drawn a bit inside, so the images stay in the box), from its top
    /// </summary>
    /// <returns>the points and the distance between them, null for a single image</returns>
    private static (List<(double X, double Y)> Points, double Distance)? Outline(CollageShape shape, int count, double side)
    {
        if (count < 2)
        {
            return null;
        }

        var line = OutlineOf(shape);
        double length = Length(line) * side;
        // The images are as large as the distance between them, at most a third of the shape; the outline moves in by half of that
        double distance = Math.Min(length / count, side / 3);
        double inset = Math.Max(0.4, 1 - distance / side);
        var scaled = line.Select(point => (X: (0.5 + (point.X - 0.5) * inset) * side, Y: (0.5 + (point.Y - 0.5) * inset) * side)).ToList();
        distance = Math.Min(Length(scaled) / count, side / 3);
        return (AlongLine(scaled, count), distance);
    }

    private static double Length(IReadOnlyList<(double X, double Y)> line)
    {
        double length = 0;
        for (int i = 1; i < line.Count; i++)
        {
            length += Math.Sqrt(Square(line[i].X - line[i - 1].X) + Square(line[i].Y - line[i - 1].Y));
        }

        return length;
    }

    /// <summary>
    /// count points at equal distances along the closed line, the first at its start
    /// </summary>
    private static List<(double X, double Y)> AlongLine(IReadOnlyList<(double X, double Y)> line, int count)
    {
        double total = Length(line);
        var result = new List<(double X, double Y)>(count);
        double walked = 0;
        int segment = 1;
        for (int i = 0; i < count; i++)
        {
            double target = i * total / count;
            while (segment < line.Count - 1 && walked + SegmentLength(line, segment) < target)
            {
                walked += SegmentLength(line, segment);
                segment++;
            }

            double part = SegmentLength(line, segment) > 0 ? (target - walked) / SegmentLength(line, segment) : 0;
            var a = line[segment - 1];
            var b = line[segment];
            result.Add((a.X + (b.X - a.X) * part, a.Y + (b.Y - a.Y) * part));
        }

        return result;
    }

    private static double SegmentLength(IReadOnlyList<(double X, double Y)> line, int index) =>
        Math.Sqrt(Square(line[index].X - line[index - 1].X) + Square(line[index].Y - line[index - 1].Y));

    /// <summary>
    /// The outline of the shape in the box (0 to 1) as a closed line, starting at the top
    /// </summary>
    internal static IReadOnlyList<(double X, double Y)> OutlineOf(CollageShape shape)
    {
        IEnumerable<(double X, double Y)> points = shape switch
        {
            CollageShape.Ellipse => Enumerable.Range(0, 361).Select(i => i * Math.PI / 180 - Math.PI / 2).Select(t => (0.5 + 0.5 * Math.Cos(t), 0.5 + 0.5 * Math.Sin(t))),
            CollageShape.Diamond => new[] { (0.5, 0d), (1d, 0.5), (0.5, 1d), (0d, 0.5), (0.5, 0d) },
            CollageShape.Hexagon => Hexagon.Concat(new[] { Hexagon[0] }),
            CollageShape.Star => StarPoints.Concat(new[] { StarPoints[0] }),
            CollageShape.Heart => HeartOutline(),
            _ => new[] { (0d, 0d), (1d, 0d), (1d, 1d), (0d, 1d), (0d, 0d) },
        };
        return points.ToList();
    }

    /// <summary>
    /// The heart curve x = 16 sin³t, y = 13 cos t - 5 cos 2t - 2 cos 3t - cos 4t, from the dip at the top, fitted into the box
    /// </summary>
    private static IEnumerable<(double X, double Y)> HeartOutline()
    {
        var raw = Enumerable.Range(0, 361).Select(i => i * Math.PI / 180)
            .Select(t => (X: 16 * Math.Pow(Math.Sin(t), 3), Y: -(13 * Math.Cos(t) - 5 * Math.Cos(2 * t) - 2 * Math.Cos(3 * t) - Math.Cos(4 * t))))
            .ToList();
        double left = raw.Min(p => p.X), right = raw.Max(p => p.X), top = raw.Min(p => p.Y), bottom = raw.Max(p => p.Y);
        return raw.Select(p => ((p.X - left) / (right - left), (p.Y - top) / (bottom - top)));
    }

    /// <summary>
    /// The points of a honeycomb grid inside the shape, symmetric to the middle of the box, row by row
    /// </summary>
    internal static List<(double X, double Y)> GridPoints(double distance, double width, double height, Func<double, double, bool> inside)
    {
        var points = new List<(double X, double Y)>();
        if (distance <= 0)
        {
            return points;
        }

        double rowHeight = distance * Math.Sqrt(3) / 2;
        int rows = (int)Math.Ceiling(height / 2 / rowHeight);
        int columns = (int)Math.Ceiling(width / 2 / distance) + 1;
        if ((long)(2 * rows + 1) * (2 * columns + 1) > 100000)
        {
            // Far more points than images could ever need
            return Enumerable.Repeat((width / 2, height / 2), 100000).ToList();
        }

        for (int row = -rows; row <= rows; row++)
        {
            double y = height / 2 + row * rowHeight;
            // Every other row is moved by half the distance: still symmetric to the middle
            double shift = Math.Abs(row) % 2 == 1 ? distance / 2 : 0;
            for (int column = -columns; column <= columns; column++)
            {
                double x = width / 2 + column * distance + shift;
                if (x >= 0 && x <= width && y >= 0 && y <= height && inside(x / width, y / height))
                {
                    points.Add((x, y));
                }
            }
        }

        return points;
    }

    /// <summary>
    /// Take count of the points: the ones too many are taken from the middle, the outline makes the shape. Row by row as before.
    /// </summary>
    private static IEnumerable<(double X, double Y)> Spread(IReadOnlyList<(double X, double Y)> points, int count)
    {
        if (points.Count <= count)
        {
            return points.Take(count);
        }

        double centerX = points.Average(point => point.X);
        double centerY = points.Average(point => point.Y);
        var dropped = new HashSet<int>(Enumerable.Range(0, points.Count)
            .OrderBy(i => Square(points[i].X - centerX) + Square(points[i].Y - centerY))
            .Take(points.Count - count));
        return points.Where((_, index) => !dropped.Contains(index));
    }

    /// <summary>
    /// Is a point (0 to 1 in the box) inside the shape; the same shapes as the placeholders, see <see cref="CollageShapes"/>
    /// </summary>
    internal static Func<double, double, bool> Inside(CollageShape shape) => shape switch
    {
        CollageShape.Ellipse => (x, y) => Square(x - 0.5) + Square(y - 0.5) <= 0.25,
        CollageShape.Diamond => (x, y) => Math.Abs(x - 0.5) + Math.Abs(y - 0.5) <= 0.5,
        CollageShape.Hexagon => (x, y) => InPolygon(x, y, Hexagon),
        CollageShape.Star => (x, y) => InPolygon(x, y, StarPoints),
        CollageShape.Heart => InHeart,
        _ => (_, _) => true,
    };

    private static double Square(double value) => value * value;

    private static readonly (double X, double Y)[] Hexagon = { (0.25, 0), (0.75, 0), (1, 0.5), (0.75, 1), (0.25, 1), (0, 0.5) };

    // A star with five points, stretched to the box like the placeholder shape
    private static readonly (double X, double Y)[] StarPoints = CreateStar();

    private static (double X, double Y)[] CreateStar()
    {
        var points = new (double X, double Y)[10];
        for (int i = 0; i < points.Length; i++)
        {
            double radius = i % 2 == 0 ? 0.5 : 0.2;
            double angle = -Math.PI / 2 + i * Math.PI / 5;
            points[i] = (0.5 + radius * Math.Cos(angle), 0.5 + radius * Math.Sin(angle));
        }

        double top = points[0].Y;
        double bottom = points[4].Y;
        double left = points[8].X;
        double right = points[2].X;
        return points.Select(point => ((point.X - left) / (right - left), (point.Y - top) / (bottom - top))).ToArray();
    }

    /// <summary>
    /// The heart curve (x² + y² - 1)³ - x²y³ ≤ 0, which reaches from -1.14 to 1.14 across and from -1 to 1.24 up, fitted into the box
    /// </summary>
    private static bool InHeart(double x, double y)
    {
        double hx = (x - 0.5) * 2.28;
        double hy = 1.24 - y * 2.24;
        double a = hx * hx + hy * hy - 1;
        return a * a * a - hx * hx * hy * hy * hy <= 0;
    }

    /// <summary>
    /// Even-odd test: a ray to the right crosses the edges an odd number of times
    /// </summary>
    private static bool InPolygon(double x, double y, IReadOnlyList<(double X, double Y)> polygon)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i];
            var b = polygon[j];
            if (a.Y > y != b.Y > y && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }
}
