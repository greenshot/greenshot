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

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// A guide line in the preview: an image of the free layout snapped to it while it is dragged
/// </summary>
public sealed class CollageSnapGuide
{
    internal CollageSnapGuide(double x1, double y1, double x2, double y2)
    {
        // A line of one pixel of the preview
        Left = Math.Min(x1, x2);
        Top = Math.Min(y1, y2);
        Width = Math.Max(1, Math.Abs(x2 - x1));
        Height = Math.Max(1, Math.Abs(y2 - y1));
    }

    /// <summary>
    /// Where it is in the preview, in pixels of the preview
    /// </summary>
    public double Left { get; }

    public double Top { get; }

    public double Width { get; }

    public double Height { get; }
}
