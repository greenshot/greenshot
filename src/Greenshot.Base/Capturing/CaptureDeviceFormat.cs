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
using System.Globalization;
using System.Linq;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// A video format of a capture device (camera, capture card, document camera): size, frame rate and the format the device sends
    /// </summary>
    public sealed class CaptureDeviceFormat
    {
        /// <summary>
        /// Formats the device sends uncompressed: the frame reader converts them to BGRA without decoding.
        /// RGB formats (RGB24, RGB32, ARGB32) are left out: devices send them bottom-up (a negative stride, like a DIB), which
        /// SoftwareBitmap can't read ("Negative stride not supported", seen with the Elgato Virtual Camera). Every device
        /// which offers RGB offers a YUV format too.
        /// </summary>
        private static readonly HashSet<string> Uncompressed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "NV12", "YUY2", "UYVY", "YV12", "I420", "IYUV"
        };

        /// <summary>
        /// Compressed formats the frame reader decodes
        /// </summary>
        private static readonly HashSet<string> Decodable = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "MJPG"
        };

        public CaptureDeviceFormat(int width, int height, double frameRate, string subtype)
        {
            Width = width;
            Height = height;
            FrameRate = frameRate;
            Subtype = subtype ?? string.Empty;
        }

        public int Width { get; }

        public int Height { get; }

        /// <summary>
        /// Frames per second, devices report e.g. 59.94 or 120.00048
        /// </summary>
        public double FrameRate { get; }

        /// <summary>
        /// The format the device sends, e.g. NV12, YUY2 or MJPG
        /// </summary>
        public string Subtype { get; }

        /// <summary>
        /// The frame rate as it is shown and written, rounded: 59.94 stays 59.94, 120.00048 is 120
        /// </summary>
        public string FrameRateText => Math.Round(FrameRate, 2).ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// Greenshot can show and capture it: 8-bit YUV or MJPEG. 10-bit (P010) and video codecs (H264, HEVC) are left out,
        /// the converter of Windows would cut the 10-bit values or can't decode the codec; RGB see <see cref="Uncompressed"/>.
        /// </summary>
        public bool IsUsable => Width > 0 && Height > 0 && (Uncompressed.Contains(Subtype) || Decodable.Contains(Subtype));

        /// <summary>
        /// Uncompressed: no decoding, no compression artifacts
        /// </summary>
        public bool IsUncompressed => Uncompressed.Contains(Subtype);

        /// <summary>
        /// How it is shown in a list: "1920 x 1080, 60 fps"
        /// </summary>
        public string DisplayText => $"{Width} x {Height}, {FrameRateText} fps";

        /// <summary>
        /// How it is written in a recipe or greenshot.ini: "1920x1080@60"
        /// </summary>
        public override string ToString() => $"{Width}x{Height}@{FrameRateText}";

        /// <summary>
        /// Parse "1920x1080", "1920x1080@60" or "1920x1080@59.94", the subtype isn't part of it
        /// </summary>
        /// <param name="text">The format as written</param>
        /// <param name="width">Width in pixels</param>
        /// <param name="height">Height in pixels</param>
        /// <param name="frameRate">Frames per second, 0 when not given</param>
        /// <returns>true when it could be parsed</returns>
        public static bool TryParse(string text, out int width, out int height, out double frameRate)
        {
            width = 0;
            height = 0;
            frameRate = 0;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            string sizeText = text.Trim();
            int at = sizeText.IndexOf('@');
            if (at >= 0)
            {
                if (!double.TryParse(sizeText.Substring(at + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out frameRate) || frameRate <= 0)
                {
                    return false;
                }
                sizeText = sizeText.Substring(0, at).Trim();
            }
            var parts = sizeText.Split('x', 'X');
            return parts.Length == 2 &&
                   int.TryParse(parts[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out width) && width > 0 &&
                   int.TryParse(parts[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out height) && height > 0;
        }

        /// <summary>
        /// Choose the format to use from what the device offers.
        /// With a wanted format: that size, the frame rate closest to the wanted one (or the highest), uncompressed before MJPEG.
        /// Without one, or when the device doesn't offer that size: the largest picture with 25 to 60 frames per second (else the largest),
        /// uncompressed before MJPEG (a screenshot without compression artifacts), then the highest frame rate up to 60.
        /// With a largest size only the formats which fit into it count, when the device has any: a live picture on a monitor
        /// needs no more pixels than the monitor has, every frame more is work for nothing.
        /// </summary>
        /// <param name="formats">The formats of the device</param>
        /// <param name="wanted">e.g. "1920x1080@60", null or empty for the best</param>
        /// <param name="maxWidth">The largest width which is useful, 0 for any</param>
        /// <param name="maxHeight">The largest height which is useful, 0 for any</param>
        /// <returns>CaptureDeviceFormat, null when the device offers nothing Greenshot can use</returns>
        public static CaptureDeviceFormat Choose(IEnumerable<CaptureDeviceFormat> formats, string wanted = null, int maxWidth = 0, int maxHeight = 0)
        {
            var usable = (formats ?? Enumerable.Empty<CaptureDeviceFormat>()).Where(f => f != null && f.IsUsable).ToList();
            if (usable.Count == 0)
            {
                return null;
            }
            if (maxWidth > 0 && maxHeight > 0)
            {
                var fitting = usable.Where(f => f.Width <= maxWidth && f.Height <= maxHeight).ToList();
                if (fitting.Count > 0)
                {
                    usable = fitting;
                }
            }
            if (TryParse(wanted, out int width, out int height, out double frameRate))
            {
                var sameSize = usable.Where(f => f.Width == width && f.Height == height).ToList();
                if (sameSize.Count > 0)
                {
                    return sameSize
                        .OrderBy(f => frameRate > 0 ? Math.Abs(f.FrameRate - frameRate) : -f.FrameRate)
                        .ThenByDescending(f => f.IsUncompressed)
                        .First();
                }
            }
            // Smooth, but not more than a monitor shows: 144 or 240 frames per second only cost time
            var smooth = usable.Where(f => f.FrameRate >= 24.9 && f.FrameRate <= 60.5).ToList();
            var candidates = smooth.Count > 0 ? smooth : usable;
            return candidates
                .OrderByDescending(f => (long)f.Width * f.Height)
                .ThenByDescending(f => f.IsUncompressed)
                .ThenByDescending(f => f.FrameRate <= 60.5 ? f.FrameRate : 0)
                .First();
        }

        /// <summary>
        /// The formats once each as shown to the user: one entry per size and frame rate, the best format for it first
        /// </summary>
        public static IReadOnlyList<CaptureDeviceFormat> Distinct(IEnumerable<CaptureDeviceFormat> formats)
        {
            return (formats ?? Enumerable.Empty<CaptureDeviceFormat>())
                .Where(f => f != null && f.IsUsable)
                .GroupBy(f => f.ToString())
                .Select(g => g.OrderByDescending(f => f.IsUncompressed).First())
                .OrderByDescending(f => (long)f.Width * f.Height)
                .ThenByDescending(f => f.FrameRate)
                .ToList();
        }
    }
}
