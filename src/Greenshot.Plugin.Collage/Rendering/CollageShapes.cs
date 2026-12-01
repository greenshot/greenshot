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
using System.Windows;
using System.Windows.Media;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// The shape of a placeholder: the visible part of its image is cut to it, the border follows it
/// </summary>
public enum CollageShape
{
    Rectangle,
    Ellipse,
    Diamond,
    Hexagon,
    Star,
    Heart
}

/// <summary>
/// The outlines of the shapes, used by the preview and by the result, so both are the same
/// </summary>
public static class CollageShapes
{
    /// <summary>
    /// The outline of the shape in the rectangle
    /// </summary>
    /// <param name="shape">CollageShape</param>
    /// <param name="rect">the visible part of the image</param>
    /// <param name="cornerRadius">the radius of the corners of a rectangle, at most half of the shorter side</param>
    /// <returns>frozen geometry, empty for an empty rectangle</returns>
    public static Geometry Create(CollageShape shape, Rect rect, double cornerRadius)
    {
        if (rect.IsEmpty || rect.Width <= 0 || rect.Height <= 0)
        {
            return Geometry.Empty;
        }

        Geometry geometry = shape switch
        {
            CollageShape.Ellipse => new EllipseGeometry(rect),
            CollageShape.Diamond => Polygon(rect, (0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)),
            CollageShape.Hexagon => Polygon(rect, (0.25, 0), (0.75, 0), (1, 0.5), (0.75, 1), (0.25, 1), (0, 0.5)),
            CollageShape.Star => Star(rect),
            CollageShape.Heart => Heart(rect),
            _ => new RectangleGeometry(rect, Math.Max(0, cornerRadius), Math.Max(0, cornerRadius)),
        };
        geometry.Freeze();
        return geometry;
    }

    /// <summary>
    /// A polygon through points given relative to the rectangle (0..1)
    /// </summary>
    private static Geometry Polygon(Rect rect, params (double X, double Y)[] points)
    {
        var figure = new PathFigure { StartPoint = At(rect, points[0].X, points[0].Y), IsClosed = true, IsFilled = true };
        for (int i = 1; i < points.Length; i++)
        {
            figure.Segments.Add(new LineSegment(At(rect, points[i].X, points[i].Y), true));
        }

        return new PathGeometry(new[] { figure });
    }

    /// <summary>
    /// A star with five points, the top point up, stretched to the rectangle
    /// </summary>
    private static Geometry Star(Rect rect)
    {
        var points = new (double X, double Y)[10];
        for (int i = 0; i < points.Length; i++)
        {
            // Inner points at 0.4 of the outer radius make the classic star
            double radius = i % 2 == 0 ? 0.5 : 0.2;
            double angle = -Math.PI / 2 + i * Math.PI / 5;
            points[i] = (0.5 + radius * Math.Cos(angle), 0.5 + radius * Math.Sin(angle));
        }

        // The outer points don't reach the edges of the rectangle: stretch the star so it fills its width and height
        double top = points[0].Y;
        double bottom = points[4].Y;
        double left = points[8].X;
        double right = points[2].X;
        for (int i = 0; i < points.Length; i++)
        {
            points[i].X = (points[i].X - left) / (right - left);
            points[i].Y = (points[i].Y - top) / (bottom - top);
        }

        return Polygon(rect, points);
    }

    /// <summary>
    /// A heart filling the rectangle
    /// </summary>
    private static Geometry Heart(Rect rect)
    {
        // Designed in a square from y 0.15 to 0.95, stretched to the whole height
        Point P(double x, double y) => At(rect, x, (y - 0.15) / 0.8);
        var figure = new PathFigure { StartPoint = P(0.5, 0.3), IsClosed = true, IsFilled = true };
        figure.Segments.Add(new BezierSegment(P(0.5, 0.27), P(0.45, 0.15), P(0.25, 0.15), true));
        figure.Segments.Add(new BezierSegment(P(0.05, 0.15), P(0, 0.3), P(0, 0.4), true));
        figure.Segments.Add(new BezierSegment(P(0, 0.55), P(0.1, 0.75), P(0.5, 0.95), true));
        figure.Segments.Add(new BezierSegment(P(0.9, 0.75), P(1, 0.55), P(1, 0.4), true));
        figure.Segments.Add(new BezierSegment(P(1, 0.3), P(0.95, 0.15), P(0.75, 0.15), true));
        figure.Segments.Add(new BezierSegment(P(0.55, 0.15), P(0.5, 0.27), P(0.5, 0.3), true));
        return new PathGeometry(new[] { figure });
    }

    private static Point At(Rect rect, double x, double y) => new(rect.X + x * rect.Width, rect.Y + y * rect.Height);
}
