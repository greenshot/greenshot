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

using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Interfaces.Ocr;
using Xunit;

namespace Greenshot.Tests.Ocr
{
    /// <summary>
    /// The parts the OCR reads one after the other: the screens, the one under the cursor first
    /// </summary>
    public class OcrPartsTests
    {
        // Three screens side by side, the right one lower and smaller
        private static readonly NativeRect Left = new(0, 0, 2560, 1440);
        private static readonly NativeRect Middle = new(2560, 0, 2560, 1440);
        private static readonly NativeRect Right = new(5120, 200, 1920, 1080);

        [Fact]
        public void CursorScreen_IsFirst_ThenTheNearest()
        {
            var parts = OcrParts.CursorScreenFirst(new[] { Left, Middle, Right }, new NativePoint(6000, 600), 7040, 1440);
            Assert.Equal(new[] { Right, Middle, Left }, parts);

            parts = OcrParts.CursorScreenFirst(new[] { Left, Middle, Right }, new NativePoint(100, 100), 7040, 1440);
            Assert.Equal(new[] { Left, Middle, Right }, parts);
        }

        [Fact]
        public void CursorBetweenScreens_NearestFirst()
        {
            // Below the right screen, in the black area of the capture
            var parts = OcrParts.CursorScreenFirst(new[] { Left, Middle, Right }, new NativePoint(5500, 1350), 7040, 1440);
            Assert.Equal(Right, parts[0]);
        }

        [Fact]
        public void MirroredScreens_AreReadOnce()
        {
            var parts = OcrParts.CursorScreenFirst(new[] { Left, Left }, new NativePoint(10, 10), 2560, 1440);
            Assert.Equal(new[] { Left }, parts);
        }

        [Fact]
        public void Parts_AreCutToTheImage()
        {
            var parts = OcrParts.Within(new[] { new NativeRect(-100, -50, 400, 300), new NativeRect(5000, 0, 100, 100) }, 1000, 800);
            Assert.Equal(new[] { new NativeRect(0, 0, 300, 250) }, parts);
        }

        [Fact]
        public void NoParts_IsTheWholeImage()
        {
            Assert.Equal(new[] { new NativeRect(0, 0, 640, 480) }, OcrParts.Within(null, 640, 480));
            Assert.Equal(new[] { new NativeRect(0, 0, 640, 480) }, OcrParts.Within(new[] { new NativeRect(700, 0, 10, 10) }, 640, 480));
        }
    }
}
