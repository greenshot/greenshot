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
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Rendering;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// An image in a placeholder, with its zoom, rotation and where it was moved to. Moves with the image when placeholders are swapped.
/// </summary>
internal sealed class CollagePlacement
{
    public CollagePlacement(CollageImageViewModel image)
    {
        Image = image ?? throw new ArgumentNullException(nameof(image));
    }

    public CollageImageViewModel Image { get; }

    /// <summary>
    /// 1: the image fits into the placeholder
    /// </summary>
    public double Zoom { get; set; } = 1;

    /// <summary>
    /// Moved from the center of the placeholder, in pixels of the collage
    /// </summary>
    public Vector Offset { get; set; }

    public CollageEffect Effect { get; set; }

    /// <summary>
    /// The width of the border on the edge of the image, in pixels of the collage; 0 for none
    /// </summary>
    public int BorderWidth { get; set; }

    public Color BorderColor { get; set; } = Colors.White;

    /// <summary>
    /// Turned clockwise by 0, 90, 180 or 270 degrees
    /// </summary>
    public int Rotation { get; set; }

    /// <summary>
    /// The text on the bottom of the image, null for none; moves with the image
    /// </summary>
    public string Caption { get; set; }

    /// <summary>
    /// The width of the image as it is shown: turned by 90 or 270 degrees width and height change places
    /// </summary>
    public int PixelWidth => Rotation % 180 == 0 ? Image.Data.Image.PixelWidth : Image.Data.Image.PixelHeight;

    public int PixelHeight => Rotation % 180 == 0 ? Image.Data.Image.PixelHeight : Image.Data.Image.PixelWidth;

    /// <summary>
    /// The image with the effect and the rotation, for the result or (smaller) for the window
    /// </summary>
    public BitmapSource Source(bool preview) => Image.Data.Transformed(Effect, Rotation, preview);

    /// <summary>
    /// Effect and border of another placement, e.g. "apply to all"
    /// </summary>
    public void CopyLookFrom(CollagePlacement other)
    {
        Effect = other.Effect;
        BorderWidth = other.BorderWidth;
        BorderColor = other.BorderColor;
    }
}
