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
/// A guide line the image of the free layout snapped to, in pixels of the arrangement
/// </summary>
public readonly struct CollageSnapLine : IEquatable<CollageSnapLine>
{
    public CollageSnapLine(bool isVertical, double position, double from, double to)
    {
        IsVertical = isVertical;
        Position = position;
        From = Math.Min(from, to);
        To = Math.Max(from, to);
    }

    /// <summary>
    /// True: a vertical line at X = <see cref="Position"/>, from Y = <see cref="From"/> to <see cref="To"/>; else a horizontal one
    /// </summary>
    public bool IsVertical { get; }

    public double Position { get; }

    public double From { get; }

    public double To { get; }

    public bool Equals(CollageSnapLine other) => IsVertical == other.IsVertical && Position.Equals(other.Position) && From.Equals(other.From) && To.Equals(other.To);

    public override bool Equals(object obj) => obj is CollageSnapLine other && Equals(other);

    public override int GetHashCode() => (IsVertical, Position, From, To).GetHashCode();
}

/// <summary>
/// Another image of the free layout an image can snap to
/// </summary>
public readonly struct CollageSnapTarget
{
    /// <param name="bounds">the area it covers (tilted), in pixels of the arrangement</param>
    /// <param name="border">its border, in pixels of the arrangement: an image can lie that far over it, so both borders are one</param>
    public CollageSnapTarget(Rect bounds, double border)
    {
        Bounds = bounds;
        Border = border;
    }

    public Rect Bounds { get; }

    public double Border { get; }
}

/// <summary>
/// Snapping in the free layout: an image which is moved or resized near an edge or center of another image (or of the collage) jumps
/// onto it. Images can be placed side by side, edge to edge, or so far over each other that their borders become one.
/// </summary>
public static class CollageSnapping
{
    [Flags]
    private enum Edges
    {
        Start = 1,
        Center = 2,
        End = 4,
        All = Start | Center | End
    }

    // A place on one axis to snap to, which edges of the image may snap to it, and the guide line across it
    private readonly struct Candidate
    {
        public Candidate(double value, Edges edges, double from, double to)
        {
            Value = value;
            Edges = edges;
            From = from;
            To = to;
        }

        public double Value { get; }

        public Edges Edges { get; }

        public double From { get; }

        public double To { get; }
    }

    /// <summary>
    /// The image moved to its bounds: how much further it moves to snap, and the guide lines
    /// </summary>
    /// <param name="moving">the bounds of the moved image as the mouse put it, in pixels of the arrangement</param>
    /// <param name="others">the other images</param>
    /// <param name="area">the area of the images in the collage, in pixels of the arrangement; empty for none</param>
    /// <param name="tolerance">how near (in pixels of the arrangement) an edge has to be to snap</param>
    /// <param name="lines">the guide lines of what it snapped to, empty when it didn't snap</param>
    /// <param name="gap">the spacing between images side by side, in pixels of the arrangement; 0 for edge to edge only</param>
    public static Vector Move(Rect moving, IReadOnlyList<CollageSnapTarget> others, Rect area, double tolerance, out IReadOnlyList<CollageSnapLine> lines, double gap = 0)
    {
        if (moving.IsEmpty || !(tolerance > 0))
        {
            lines = Array.Empty<CollageSnapLine>();
            return new Vector();
        }

        var horizontal = Candidates(others, area, true, gap);
        var vertical = Candidates(others, area, false, gap);
        double dx = Nearest(moving.Left, moving.Right, horizontal, tolerance);
        double dy = Nearest(moving.Top, moving.Bottom, vertical, tolerance);
        var snapped = new Rect(moving.X + dx, moving.Y + dy, moving.Width, moving.Height);
        // Also an image which already lies exactly on a line shows it
        var result = new List<CollageSnapLine>();
        AddLines(result, snapped, horizontal, true);
        AddLines(result, snapped, vertical, false);
        lines = result;
        return new Vector(dx, dy);
    }

    /// <summary>
    /// The image resized around its center to its bounds: the factor which makes it snap (1 when nothing is near), and the guide lines.
    /// It snaps with its edges to the edges and centers of the others, and to the width or height of another image.
    /// </summary>
    /// <param name="resized">the bounds of the resized image as the mouse made it, in pixels of the arrangement</param>
    /// <param name="others">the other images</param>
    /// <param name="area">the area of the images in the collage, in pixels of the arrangement; empty for none</param>
    /// <param name="tolerance">how near (in pixels of the arrangement) an edge has to be to snap</param>
    /// <param name="lines">the guide lines of what it snapped to, empty when it didn't snap</param>
    /// <param name="gap">the spacing between images side by side, in pixels of the arrangement; 0 for edge to edge only</param>
    public static double Resize(Rect resized, IReadOnlyList<CollageSnapTarget> others, Rect area, double tolerance, out IReadOnlyList<CollageSnapLine> lines, double gap = 0)
    {
        lines = Array.Empty<CollageSnapLine>();
        if (resized.IsEmpty || resized.Width <= 0 || resized.Height <= 0 || !(tolerance > 0))
        {
            return 1;
        }

        double centerX = resized.X + resized.Width / 2, centerY = resized.Y + resized.Height / 2;
        double best = 1, bestDistance = tolerance;
        bool found = false;

        void Consider(double factor, double halfSide)
        {
            if (!(factor > 0) || double.IsInfinity(factor))
            {
                return;
            }

            // How far the edge moves to get there
            double distance = Math.Abs(factor - 1) * halfSide;
            if (distance <= bestDistance)
            {
                best = factor;
                bestDistance = distance;
                found = true;
            }
        }

        foreach (var horizontal in new[] { true, false })
        {
            double center = horizontal ? centerX : centerY;
            double half = horizontal ? resized.Width / 2 : resized.Height / 2;
            foreach (var candidate in Candidates(others, area, horizontal, gap))
            {
                // The center stays, so only the edges can reach it
                if (candidate.Edges.HasFlag(Edges.Start) && candidate.Value < center)
                {
                    Consider((center - candidate.Value) / half, half);
                }

                if (candidate.Edges.HasFlag(Edges.End) && candidate.Value > center)
                {
                    Consider((candidate.Value - center) / half, half);
                }
            }

            // As wide or as high as another image
            foreach (var other in others)
            {
                double side = horizontal ? other.Bounds.Width : other.Bounds.Height;
                if (!other.Bounds.IsEmpty && side > 0)
                {
                    Consider(side / (2 * half), half);
                }
            }
        }

        if (!found)
        {
            return 1;
        }

        var snapped = new Rect(centerX - resized.Width * best / 2, centerY - resized.Height * best / 2, resized.Width * best, resized.Height * best);
        var result = new List<CollageSnapLine>();
        AddLines(result, snapped, Candidates(others, area, true, gap), true);
        AddLines(result, snapped, Candidates(others, area, false, gap), false);
        lines = result;
        return best;
    }

    /// <summary>
    /// The places on one axis: edges and centers of the others and of the area, an edge touching another image, the spacing away from it,
    /// or lying on its border
    /// </summary>
    private static List<Candidate> Candidates(IReadOnlyList<CollageSnapTarget> others, Rect area, bool horizontal, double gap)
    {
        var candidates = new List<Candidate>();
        foreach (var other in others ?? Array.Empty<CollageSnapTarget>())
        {
            var bounds = other.Bounds;
            if (bounds.IsEmpty)
            {
                continue;
            }

            double start = horizontal ? bounds.Left : bounds.Top;
            double end = horizontal ? bounds.Right : bounds.Bottom;
            double from = horizontal ? bounds.Top : bounds.Left;
            double to = horizontal ? bounds.Bottom : bounds.Right;
            // Aligned edges, side by side (the start of one on the end of the other) and aligned centers
            candidates.Add(new Candidate(start, Edges.All, from, to));
            candidates.Add(new Candidate(end, Edges.All, from, to));
            candidates.Add(new Candidate((start + end) / 2, Edges.Center, from, to));
            if (gap > 0)
            {
                // Beside the other with the spacing of the collage between them
                candidates.Add(new Candidate(end + gap, Edges.Start, from, to));
                candidates.Add(new Candidate(start - gap, Edges.End, from, to));
            }

            double border = Math.Min(other.Border, (end - start) / 2);
            if (border > 0)
            {
                // Over the border of the other: the borders lie on each other, one line between the images
                candidates.Add(new Candidate(end - border, Edges.Start, from, to));
                candidates.Add(new Candidate(start + border, Edges.End, from, to));
            }
        }

        if (!area.IsEmpty)
        {
            double start = horizontal ? area.Left : area.Top;
            double end = horizontal ? area.Right : area.Bottom;
            double from = horizontal ? area.Top : area.Left;
            double to = horizontal ? area.Bottom : area.Right;
            candidates.Add(new Candidate(start, Edges.Start, from, to));
            candidates.Add(new Candidate(end, Edges.End, from, to));
            candidates.Add(new Candidate((start + end) / 2, Edges.Center, from, to));
        }

        return candidates;
    }

    /// <summary>
    /// The smallest move which puts an edge (or the center) on a candidate, 0 when none is within the tolerance
    /// </summary>
    private static double Nearest(double start, double end, List<Candidate> candidates, double tolerance)
    {
        double best = 0, bestDistance = double.MaxValue;
        foreach (var candidate in candidates)
        {
            foreach (var (edge, value) in EdgesOf(start, end))
            {
                if (!candidate.Edges.HasFlag(edge))
                {
                    continue;
                }

                double move = candidate.Value - value;
                if (Math.Abs(move) <= tolerance && Math.Abs(move) < bestDistance)
                {
                    best = move;
                    bestDistance = Math.Abs(move);
                }
            }
        }

        return best;
    }

    // Edges closer than this are on the same line
    private const double Exact = 0.01;

    private static (Edges Edge, double Value)[] EdgesOf(double start, double end) =>
        new[] { (Edges.Start, start), (Edges.Center, (start + end) / 2), (Edges.End, end) };

    /// <summary>
    /// A guide line for every candidate an edge of the snapped image lies on, from the image to what it snapped to
    /// </summary>
    private static void AddLines(List<CollageSnapLine> lines, Rect snapped, List<Candidate> candidates, bool horizontal)
    {
        double start = horizontal ? snapped.Left : snapped.Top;
        double end = horizontal ? snapped.Right : snapped.Bottom;
        double from = horizontal ? snapped.Top : snapped.Left;
        double to = horizontal ? snapped.Bottom : snapped.Right;
        foreach (var candidate in candidates)
        {
            foreach (var (edge, value) in EdgesOf(start, end))
            {
                if (candidate.Edges.HasFlag(edge) && Math.Abs(candidate.Value - value) <= Exact)
                {
                    var line = new CollageSnapLine(horizontal, candidate.Value, Math.Min(from, candidate.From), Math.Max(to, candidate.To));
                    if (!lines.Contains(line))
                    {
                        lines.Add(line);
                    }
                }
            }
        }
    }
}
