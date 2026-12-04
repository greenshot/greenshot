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
using System.Drawing;
using System.Drawing.Imaging;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// Quick checks of a picture from a device
    /// </summary>
    public static class PictureCheck
    {
        /// <summary>
        /// A colour channel up to this value counts as black: the noise of a black frame from a capture card or camera stays below it
        /// </summary>
        internal const int BlackLevel = 24;

        /// <summary>
        /// Up to 64 x 64 pixels are looked at, spread over the picture
        /// </summary>
        private const int Samples = 64;

        /// <summary>
        /// True when the picture is (nearly) black: less than one in a hundred of the looked at pixels is brighter than <see cref="BlackLevel"/>.
        /// A "no signal" picture of a capture card (blue, with text) isn't black.
        /// </summary>
        /// <param name="picture">Bitmap</param>
        /// <returns>bool</returns>
        public static unsafe bool IsBlack(Bitmap picture)
        {
            if (picture == null || picture.Width <= 0 || picture.Height <= 0)
            {
                return true;
            }
            int width = picture.Width;
            int height = picture.Height;
            var data = picture.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int stepsX = Math.Min(Samples, width);
                int stepsY = Math.Min(Samples, height);
                int bright = 0;
                for (int sy = 0; sy < stepsY; sy++)
                {
                    int y = (int)((sy + 0.5) * height / stepsY);
                    var row = (byte*)data.Scan0 + (long)y * data.Stride;
                    for (int sx = 0; sx < stepsX; sx++)
                    {
                        int x = (int)((sx + 0.5) * width / stepsX);
                        byte* pixel = row + x * 4L;
                        if (pixel[0] > BlackLevel || pixel[1] > BlackLevel || pixel[2] > BlackLevel)
                        {
                            bright++;
                        }
                    }
                }
                return bright * 100 < stepsX * stepsY;
            }
            finally
            {
                picture.UnlockBits(data);
            }
        }
    }
}
