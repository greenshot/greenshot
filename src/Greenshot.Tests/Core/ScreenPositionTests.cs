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
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Core;
using Xunit;

namespace Greenshot.Tests.Core
{
    /// <summary>
    /// Where a capture was on the screen, and where another capture goes in it
    /// </summary>
    public class ScreenPositionTests
    {
        private const string Left = @"\\?\DISPLAY#DEL41D9#7&16b25611&0&UID1028#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        private const string Right = @"\\?\DISPLAY#DEL41D9#7&16b25611&0&UID1032#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        private static readonly NativeRect LeftBounds = new NativeRect(0, 0, 2560, 1440);
        private static readonly NativeRect RightBounds = new NativeRect(2560, 0, 2560, 1440);

        [Fact]
        public void LocationIn_RegionOfARegion_IsTheDifference()
        {
            var editor = new ScreenPosition(new NativeRect(0, 0, 100, 100), Left, LeftBounds);
            var capture = new ScreenPosition(new NativeRect(50, 50, 50, 50), Left, LeftBounds);

            Assert.Equal(new NativePoint(50, 50), capture.LocationIn(editor));
        }

        [Fact]
        public void LocationIn_WindowOfTheDesktop_UsesScreenCoordinates()
        {
            var desktop = new ScreenPosition(new NativeRect(0, 0, 5120, 1440), Left, LeftBounds);
            var window = new ScreenPosition(new NativeRect(2660, 100, 800, 600), Right, RightBounds);

            Assert.Equal(new NativePoint(2660, 100), window.LocationIn(desktop));
        }

        [Fact]
        public void LocationIn_SameDisplayWhichMoved_UsesThePositionOnTheDisplay()
        {
            // Captured on the right display, then the left one was disabled: the right display is at 0,0 now
            var editor = new ScreenPosition(new NativeRect(2600, 40, 400, 300), Right, RightBounds);
            var capture = new ScreenPosition(new NativeRect(140, 90, 50, 50), Right, new NativeRect(0, 0, 2560, 1440));

            Assert.Equal(new NativePoint(100, 50), capture.LocationIn(editor));
        }

        [Fact]
        public void LocationIn_DisplayPath_IgnoresCase()
        {
            var editor = new ScreenPosition(new NativeRect(2600, 40, 400, 300), Right.ToUpperInvariant(), RightBounds);
            var capture = new ScreenPosition(new NativeRect(140, 90, 50, 50), Right, new NativeRect(0, 0, 2560, 1440));

            Assert.Equal(new NativePoint(100, 50), capture.LocationIn(editor));
        }

        [Fact]
        public void LocationIn_UnknownDisplays_UsesScreenCoordinates()
        {
            var editor = new ScreenPosition(new NativeRect(10, 10, 400, 300), string.Empty, new NativeRect(0, 0, 1920, 1080));
            var capture = new ScreenPosition(new NativeRect(60, 30, 50, 50), string.Empty, new NativeRect(-1920, 0, 1920, 1080));

            Assert.Equal(new NativePoint(50, 20), capture.LocationIn(editor));
        }

        [Fact]
        public void LocationIn_WithoutTarget_IsNull()
        {
            var capture = new ScreenPosition(new NativeRect(50, 50, 50, 50), Left, LeftBounds);

            Assert.Null(capture.LocationIn(null));
        }

        [Fact]
        public void Move_ContentMovedRight_AreaStartsEarlier()
        {
            var position = new ScreenPosition(new NativeRect(100, 100, 50, 50), Left, LeftBounds);

            // Room of 10 on the left and 20 on top
            var moved = position.Move(10, 20, new NativeSize(60, 70));

            Assert.Equal(new NativeRect(90, 80, 60, 70), moved.Area);
            Assert.Equal(Left, moved.DisplayDevicePath);
            Assert.Equal(LeftBounds, moved.DisplayBounds);
        }

        [Fact]
        public void Transform_Translation_MovesTheArea()
        {
            var position = new ScreenPosition(new NativeRect(100, 100, 50, 50), Left, LeftBounds);
            using var matrix = new Matrix();
            // A crop of the top left 5x5 pixels
            matrix.Translate(-5, -5);

            Assert.Equal(new NativeRect(105, 105, 45, 45), position.Transform(matrix, new NativeSize(45, 45)).Area);
        }

        [Fact]
        public void Transform_WithoutMatrix_KeepsTheLocation()
        {
            var position = new ScreenPosition(new NativeRect(100, 100, 50, 50), Left, LeftBounds);

            Assert.Equal(new NativeRect(100, 100, 50, 50), position.Transform(null, new NativeSize(50, 50)).Area);
        }

        [Fact]
        public void Transform_Scale_HasNoScreenPosition()
        {
            var position = new ScreenPosition(new NativeRect(100, 100, 50, 50), Left, LeftBounds);
            using var matrix = new Matrix();
            matrix.Scale(2, 2);

            Assert.Null(position.Transform(matrix, new NativeSize(100, 100)));
        }

        [Fact]
        public void Transform_Rotation_HasNoScreenPosition()
        {
            var position = new ScreenPosition(new NativeRect(100, 100, 50, 30), Left, LeftBounds);
            using var matrix = new Matrix();
            matrix.Rotate(90);
            matrix.Translate(30, 0, MatrixOrder.Append);

            Assert.Null(position.Transform(matrix, new NativeSize(30, 50)));
        }
    }
}
