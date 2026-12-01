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


using System.Drawing.Drawing2D;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.User32;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// Where an image was on the screen when it was captured: its area in screen coordinates and the display which showed (most of) it.
    /// The display is kept by its device path, which stays the same when displays are disabled and enabled or Windows restarts, so a later
    /// capture of the same display can be placed relative to it even when the screen coordinates of the displays changed in between.
    /// </summary>
    public sealed class ScreenPosition
    {
        /// <summary>
        /// Create a screen position
        /// </summary>
        /// <param name="area">The area of the image in screen coordinates</param>
        /// <param name="displayDevicePath">The device path of the display, empty when it isn't known</param>
        /// <param name="displayBounds">The bounds of that display in screen coordinates at the moment of the capture</param>
        public ScreenPosition(NativeRect area, string displayDevicePath, NativeRect displayBounds)
        {
            Area = area;
            DisplayDevicePath = displayDevicePath ?? string.Empty;
            DisplayBounds = displayBounds;
        }

        /// <summary>
        /// The area of the image in screen coordinates, at the moment it was captured
        /// </summary>
        public NativeRect Area { get; }

        /// <summary>
        /// The device path of the display which showed most of the area (see DisplayInfo.DevicePath), empty when it isn't known
        /// </summary>
        public string DisplayDevicePath { get; }

        /// <summary>
        /// The bounds of the display of DisplayDevicePath in screen coordinates, at the moment of the capture
        /// </summary>
        public NativeRect DisplayBounds { get; }

        /// <summary>
        /// The screen position of an area of the screen as it is now, with the display which shows most of it
        /// </summary>
        /// <param name="area">NativeRect in screen coordinates</param>
        /// <returns>ScreenPosition, null for an empty area</returns>
        public static ScreenPosition FromArea(NativeRect area)
        {
            if (area.IsEmpty)
            {
                return null;
            }
            DisplayInfo display = null;
            long largest = 0;
            foreach (var candidate in DisplayInfo.AllDisplayInfos)
            {
                var part = candidate.Bounds.Intersect(area);
                long size = (long)part.Width * part.Height;
                if (size > largest)
                {
                    largest = size;
                    display = candidate;
                }
            }
            return display == null
                ? new ScreenPosition(area, string.Empty, NativeRect.Empty)
                : new ScreenPosition(area, display.DevicePath, display.Bounds);
        }

        /// <summary>
        /// The image was cropped right after the capture, while the displays are still as they were: the part of the area which is left,
        /// with the display which shows most of it
        /// </summary>
        /// <param name="cropRectangle">The new image, in coordinates of the image before the crop</param>
        /// <returns>ScreenPosition</returns>
        public ScreenPosition Crop(NativeRect cropRectangle) =>
            FromArea(new NativeRect(Area.Location.Offset(cropRectangle.X, cropRectangle.Y), cropRectangle.Size));

        /// <summary>
        /// The image was changed later (e.g. in the editor) and its content moved by the matrix: the area of the new image on the screen of the
        /// moment of the capture. Only a move keeps the content where it was on the screen, after any other change it has no screen position.
        /// </summary>
        /// <param name="matrix">Matrix with which the content of the image moved, null when it didn't move</param>
        /// <param name="newSize">The size of the new image</param>
        /// <returns>ScreenPosition, null when the content was scaled, rotated or flipped</returns>
        public ScreenPosition Transform(Matrix matrix, NativeSize newSize)
        {
            if (matrix == null)
            {
                return Move(0, 0, newSize);
            }
            var elements = matrix.Elements;
            if (elements[0] != 1 || elements[1] != 0 || elements[2] != 0 || elements[3] != 1)
            {
                return null;
            }
            return Move((int)System.Math.Round(elements[4]), (int)System.Math.Round(elements[5]), newSize);
        }

        /// <summary>
        /// The content of the image moved by dx, dy in the new image (e.g. it got room on the left, or the left part was cropped off)
        /// </summary>
        /// <param name="dx">How far the content moved to the right</param>
        /// <param name="dy">How far the content moved down</param>
        /// <param name="newSize">The size of the new image</param>
        /// <returns>ScreenPosition on the same display</returns>
        public ScreenPosition Move(int dx, int dy, NativeSize newSize) =>
            new ScreenPosition(new NativeRect(Area.Location.Offset(-dx, -dy), newSize), DisplayDevicePath, DisplayBounds);

        /// <summary>
        /// Where this image goes in an image with the target position, so it shows what was at that place on the screen.
        /// When both are of the same display, its position on that display counts: the display may have moved in the screen coordinates
        /// between the two captures (another display was disabled, the primary display changed).
        /// </summary>
        /// <param name="target">ScreenPosition of the image to place this one in</param>
        /// <returns>NativePoint in coordinates of the target image, null when the target has no screen position</returns>
        public NativePoint? LocationIn(ScreenPosition target)
        {
            if (target == null)
            {
                return null;
            }
            var location = Area.Location;
            var targetLocation = target.Area.Location;
            if (DisplayDevicePath.Length > 0 && string.Equals(DisplayDevicePath, target.DisplayDevicePath, System.StringComparison.OrdinalIgnoreCase))
            {
                location = location.Offset(-DisplayBounds.X, -DisplayBounds.Y);
                targetLocation = targetLocation.Offset(-target.DisplayBounds.X, -target.DisplayBounds.Y);
            }
            return new NativePoint(location.X - targetLocation.X, location.Y - targetLocation.Y);
        }

        /// <inheritdoc />
        public override string ToString() => $"{Area} on {(DisplayDevicePath.Length > 0 ? DisplayDevicePath : "an unknown display")} at {DisplayBounds}";
    }
}
