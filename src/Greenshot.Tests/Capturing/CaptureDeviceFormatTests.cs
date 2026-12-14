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

using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Greenshot.Base.Capturing;
using Xunit;

namespace Greenshot.Tests.Capturing
{
    /// <summary>
    /// Choosing the format of a camera or capture card, and recognizing a black picture
    /// </summary>
    public class CaptureDeviceFormatTests
    {
        /// <summary>
        /// Part of what a UGREEN CM700 (USB HDMI capture card) reports, as Windows lists it
        /// </summary>
        private static List<CaptureDeviceFormat> CaptureCardFormats() => new List<CaptureDeviceFormat>
        {
            new CaptureDeviceFormat(1920, 1080, 60, "YUY2"),
            new CaptureDeviceFormat(1920, 1080, 30, "YUY2"),
            new CaptureDeviceFormat(1920, 1080, 120.00048, "NV12"),
            new CaptureDeviceFormat(1920, 1080, 60, "NV12"),
            new CaptureDeviceFormat(3840, 2160, 30, "NV12"),
            new CaptureDeviceFormat(3840, 2160, 25, "NV12"),
            new CaptureDeviceFormat(3840, 2160, 60, "MJPG"),
            new CaptureDeviceFormat(2560, 1440, 144.0009, "MJPG"),
            new CaptureDeviceFormat(1920, 1080, 240.0038, "MJPG"),
            new CaptureDeviceFormat(1920, 1080, 60, "P010"),
            new CaptureDeviceFormat(1280, 720, 60, "RGB24"),
            new CaptureDeviceFormat(3840, 2160, 60, "{34363248-0000-0010-8000-00AA00389B71}")
        };

        [Fact]
        public void Choose_WithLargestSize_TakesTheBestWhichFits()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), null, 1920, 1080);

            Assert.Equal("1920x1080@60", chosen.ToString());
            Assert.True(chosen.IsUncompressed);
        }

        [Fact]
        public void Choose_WithLargestSize_IgnoresAWishWhichDoesNotFit()
        {
            // 2560x1440 only comes with 144 frames per second, more than needed
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "3840x2160@60", 2560, 1440);

            Assert.Equal("1920x1080@60", chosen.ToString());
        }

        [Fact]
        public void Choose_WithLargestSizeNothingFits_TakesTheBestOfAll()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), null, 640, 480);

            Assert.Equal("3840x2160@30", chosen.ToString());
        }

        [Fact]
        public void Choose_WithoutWish_TakesTheLargestUncompressedPicture()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats());

            Assert.Equal("3840x2160@30", chosen.ToString());
            Assert.Equal("NV12", chosen.Subtype);
        }

        [Fact]
        public void Choose_WithSizeAndRate_TakesThatOne()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "3840x2160@60");

            Assert.Equal("3840x2160@60", chosen.ToString());
            Assert.Equal("MJPG", chosen.Subtype);
        }

        [Fact]
        public void Choose_SameSizeAndRate_PrefersUncompressed()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "1920x1080@60");

            Assert.Equal("1920x1080@60", chosen.ToString());
            Assert.NotEqual("MJPG", chosen.Subtype);
            Assert.NotEqual("P010", chosen.Subtype);
        }

        [Fact]
        public void Choose_RateNotOffered_TakesTheClosest()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "1920x1080@100");

            Assert.Equal("1920x1080@120", chosen.ToString());
        }

        [Fact]
        public void Choose_SizeWithoutRate_TakesTheHighestRate()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "2560x1440");

            Assert.Equal("2560x1440@144", chosen.ToString());
        }

        [Fact]
        public void Choose_SizeNotOffered_TakesTheBest()
        {
            var chosen = CaptureDeviceFormat.Choose(CaptureCardFormats(), "800x600@60");

            Assert.Equal("3840x2160@30", chosen.ToString());
        }

        [Fact]
        public void Choose_OnlyUnusableFormats_GivesNull()
        {
            var formats = new[] { new CaptureDeviceFormat(1920, 1080, 60, "P010"), new CaptureDeviceFormat(1920, 1080, 60, "H264") };

            Assert.Null(CaptureDeviceFormat.Choose(formats));
            Assert.Null(CaptureDeviceFormat.Choose(null));
        }

        [Theory]
        [InlineData("RGB24")]
        [InlineData("RGB32")]
        [InlineData("ARGB32")]
        public void IsUsable_RgbFormats_AreLeftOut(string subtype)
        {
            // Sent bottom-up (negative stride), SoftwareBitmap can't read them
            Assert.False(new CaptureDeviceFormat(1920, 1080, 60, subtype).IsUsable);
        }

        [Fact]
        public void Choose_VirtualCamera_TakesYuvInsteadOfArgb()
        {
            var formats = new[] { new CaptureDeviceFormat(1920, 1080, 60, "ARGB32"), new CaptureDeviceFormat(1920, 1080, 60, "NV12"), new CaptureDeviceFormat(1920, 1080, 60, "YUY2") };

            Assert.NotEqual("ARGB32", CaptureDeviceFormat.Choose(formats, "1920x1080@60").Subtype);
        }

        [Fact]
        public void Choose_OnlySlowFormats_TakesTheLargest()
        {
            var formats = new[] { new CaptureDeviceFormat(4000, 3000, 5, "YUY2"), new CaptureDeviceFormat(1600, 1200, 15, "YUY2") };

            Assert.Equal("4000x3000@5", CaptureDeviceFormat.Choose(formats).ToString());
        }

        [Theory]
        [InlineData("1920x1080", true, 1920, 1080, 0)]
        [InlineData("1920x1080@60", true, 1920, 1080, 60)]
        [InlineData(" 1280 X 720 @ 59.94 ", true, 1280, 720, 59.94)]
        [InlineData("1920x1080@", false, 0, 0, 0)]
        [InlineData("1920x1080@0", false, 0, 0, 0)]
        [InlineData("1920", false, 0, 0, 0)]
        [InlineData("x1080", false, 0, 0, 0)]
        [InlineData("-1920x1080", false, 0, 0, 0)]
        [InlineData("", false, 0, 0, 0)]
        [InlineData(null, false, 0, 0, 0)]
        public void TryParse_ReadsWhatIsWritten(string text, bool expected, int width, int height, double frameRate)
        {
            bool parsed = CaptureDeviceFormat.TryParse(text, out int parsedWidth, out int parsedHeight, out double parsedRate);

            Assert.Equal(expected, parsed);
            if (expected)
            {
                Assert.Equal(width, parsedWidth);
                Assert.Equal(height, parsedHeight);
                Assert.Equal(frameRate, parsedRate, 3);
            }
        }

        [Fact]
        public void ToString_RoundsTheFrameRate()
        {
            Assert.Equal("1920x1080@120", new CaptureDeviceFormat(1920, 1080, 120.00048, "NV12").ToString());
            Assert.Equal("1920x1080@59.94", new CaptureDeviceFormat(1920, 1080, 60000.0 / 1001, "NV12").ToString());
        }

        [Fact]
        public void Distinct_ListsEachSizeAndRateOnce_LargestFirst_WithoutUnusable()
        {
            var formats = CaptureDeviceFormat.Distinct(CaptureCardFormats());

            Assert.Equal(formats.Select(f => f.ToString()).Distinct().Count(), formats.Count);
            Assert.DoesNotContain(formats, f => f.Subtype == "P010" || f.Subtype.StartsWith("{"));
            Assert.Equal(3840, formats[0].Width);
            Assert.True(formats.First(f => f.ToString() == "1920x1080@60").IsUncompressed);
        }

        [Fact]
        public void IsBlack_BlackAndNoise_IsBlack()
        {
            using var picture = new Bitmap(320, 180);
            using (var graphics = Graphics.FromImage(picture))
            {
                graphics.Clear(Color.FromArgb(255, 8, 10, 6));
            }

            Assert.True(PictureCheck.IsBlack(picture));
        }

        [Fact]
        public void IsBlack_NoSignalPicture_IsNotBlack()
        {
            using var picture = new Bitmap(320, 180);
            using (var graphics = Graphics.FromImage(picture))
            {
                graphics.Clear(Color.Black);
                graphics.FillRectangle(Brushes.Blue, 100, 60, 120, 60);
            }

            Assert.False(PictureCheck.IsBlack(picture));
        }

        [Fact]
        public void IsBlack_NoPicture_IsBlack()
        {
            Assert.True(PictureCheck.IsBlack(null));
        }
    }
}
