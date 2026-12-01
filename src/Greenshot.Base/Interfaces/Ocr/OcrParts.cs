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
using Dapplo.Windows.Common.Structs;

namespace Greenshot.Base.Interfaces.Ocr
{
    /// <summary>
    /// The parts of an image which the OCR reads one after the other, e.g. the screens of a capture of the whole desktop
    /// </summary>
    public static class OcrParts
    {
        /// <summary>
        /// The parts within the image, in the given order: cut to the image, empty and repeated ones (mirrored screens) left out.
        /// No parts, or none within the image: the whole image.
        /// </summary>
        /// <param name="parts">the parts in pixels of the image, null for the whole image</param>
        /// <param name="width">the width of the image</param>
        /// <param name="height">the height of the image</param>
        public static List<NativeRect> Within(IEnumerable<NativeRect> parts, int width, int height)
        {
            var image = new NativeRect(0, 0, width, height);
            var result = new List<NativeRect>();
            foreach (var part in parts ?? Enumerable.Empty<NativeRect>())
            {
                var inImage = Intersect(part, image);
                if (!inImage.IsEmpty && !result.Contains(inImage))
                {
                    result.Add(inImage);
                }
            }
            if (result.Count == 0 && width > 0 && height > 0)
            {
                result.Add(image);
            }
            return result;
        }

        /// <summary>
        /// The screens in the order the user reads them: the one under the cursor first, then the others by their distance to the cursor
        /// </summary>
        /// <param name="screens">the bounds of the screens in pixels of the image</param>
        /// <param name="cursor">where the cursor is, in pixels of the image</param>
        /// <param name="width">the width of the image</param>
        /// <param name="height">the height of the image</param>
        public static List<NativeRect> CursorScreenFirst(IEnumerable<NativeRect> screens, NativePoint cursor, int width, int height) =>
            Within(screens, width, height)
                .Select((screen, index) => (Screen: screen, Index: index))
                .OrderBy(entry => DistanceSquared(entry.Screen, cursor))
                .ThenBy(entry => entry.Index)
                .Select(entry => entry.Screen)
                .ToList();

        /// <summary>
        /// 0 when the point is in the rectangle, else the squared distance to its nearest edge
        /// </summary>
        private static long DistanceSquared(NativeRect rect, NativePoint point)
        {
            long dx = point.X < rect.X ? rect.X - point.X : point.X >= rect.X + rect.Width ? point.X - (rect.X + rect.Width - 1) : 0;
            long dy = point.Y < rect.Y ? rect.Y - point.Y : point.Y >= rect.Y + rect.Height ? point.Y - (rect.Y + rect.Height - 1) : 0;
            return dx * dx + dy * dy;
        }

        private static NativeRect Intersect(NativeRect a, NativeRect b)
        {
            int left = Math.Max(a.X, b.X), top = Math.Max(a.Y, b.Y);
            int right = Math.Min(a.X + a.Width, b.X + b.Width), bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
            return right > left && bottom > top ? new NativeRect(left, top, right - left, bottom - top) : NativeRect.Empty;
        }
    }
}
