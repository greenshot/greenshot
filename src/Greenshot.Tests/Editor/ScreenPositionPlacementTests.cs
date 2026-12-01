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

using System.Drawing;
using System.Linq;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Core;
using Greenshot.Editor.Drawing;
using Xunit;

namespace Greenshot.Tests.Editor
{
    /// <summary>
    /// A capture sent to an editor goes where it was on the screen, relative to the capture of the editor
    /// </summary>
    public class ScreenPositionPlacementTests
    {
        private const string Display = @"\\?\DISPLAY#DEL41D9#7&16b25611&0&UID1028#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";
        private static readonly NativeRect DisplayBounds = new NativeRect(0, 0, 2560, 1440);

        public ScreenPositionPlacementTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        private static Surface CreateSurface(NativeRect screenArea)
        {
            var surface = new Surface(new Bitmap(screenArea.Width, screenArea.Height));
            surface.CaptureDetails.ScreenPosition = new ScreenPosition(screenArea, Display, DisplayBounds);
            return surface;
        }

        private static ScreenPosition At(int x, int y, int width, int height) => new ScreenPosition(new NativeRect(x, y, width, height), Display, DisplayBounds);

        [Fact]
        public void AddNextImageContainer_WithScreenPositions_PlacesWhereItWasOnTheScreen()
        {
            using var surface = CreateSurface(new NativeRect(0, 0, 100, 100));

            var container = surface.AddNextImageContainer(new Bitmap(50, 50), At(50, 50, 50, 50));

            Assert.Equal(50, container.Left);
            Assert.Equal(50, container.Top);
        }

        [Fact]
        public void AddNextImageContainer_EditorCaptureNotAtTheOrigin_PlacesRelativeToIt()
        {
            using var surface = CreateSurface(new NativeRect(200, 300, 400, 300));

            var container = surface.AddNextImageContainer(new Bitmap(100, 80), At(250, 420, 100, 80));

            Assert.Equal(50, container.Left);
            Assert.Equal(120, container.Top);
        }

        [Fact]
        public void AddNextImageContainer_NotInsideTheEditorCapture_PlacesAtTheNextPlace()
        {
            using var surface = CreateSurface(new NativeRect(0, 0, 100, 100));

            var container = surface.AddNextImageContainer(new Bitmap(50, 50), At(80, 80, 50, 50));

            Assert.Equal(ImageContainerPlacement.Margin, container.Left);
            Assert.Equal(ImageContainerPlacement.Margin, container.Top);
        }

        [Fact]
        public void AddNextImageContainer_EditorWithoutScreenPosition_PlacesAtTheNextPlace()
        {
            // E.g. a file opened in the editor
            using var surface = new Surface(new Bitmap(100, 100));

            var container = surface.AddNextImageContainer(new Bitmap(50, 50), At(50, 50, 50, 50));

            Assert.Equal(ImageContainerPlacement.Margin, container.Left);
            Assert.Equal(ImageContainerPlacement.Margin, container.Top);
        }

        [Fact]
        public void ApplyCrop_MovesTheScreenPosition_UndoAndRedoFollow()
        {
            using var surface = CreateSurface(new NativeRect(0, 0, 100, 100));

            Assert.True(surface.ApplyCrop(new NativeRect(20, 30, 60, 50)));
            Assert.Equal(new NativeRect(20, 30, 60, 50), surface.CaptureDetails.ScreenPosition.Area);
            Assert.Equal(Display, surface.CaptureDetails.ScreenPosition.DisplayDevicePath);

            // Still placed where it was on the screen
            var container = surface.AddNextImageContainer(new Bitmap(10, 10), At(50, 50, 10, 10));
            Assert.Equal(30, container.Left);
            Assert.Equal(20, container.Top);
            surface.Undo();

            surface.Undo();
            Assert.Equal(new NativeRect(0, 0, 100, 100), surface.CaptureDetails.ScreenPosition.Area);

            surface.Redo();
            Assert.Equal(new NativeRect(20, 30, 60, 50), surface.CaptureDetails.ScreenPosition.Area);
        }

        [Fact]
        public void ResizeCanvas_MovesTheScreenPosition_UndoFollows()
        {
            using var surface = CreateSurface(new NativeRect(100, 100, 100, 100));

            surface.ResizeCanvas(10, 0, 20, 0);
            Assert.Equal(new NativeRect(90, 80, 110, 120), surface.CaptureDetails.ScreenPosition.Area);

            surface.Undo();
            Assert.Equal(new NativeRect(100, 100, 100, 100), surface.CaptureDetails.ScreenPosition.Area);
        }

        [Fact]
        public void ApplyCutOut_InTheMiddle_LosesTheScreenPosition_UndoBringsItBack()
        {
            using var surface = CreateSurface(new NativeRect(0, 0, 100, 100));

            Assert.True(surface.ApplyCutOut(new NativeRect(0, 30, 100, 30), CropContainer.CropModes.Horizontal));
            Assert.Null(surface.CaptureDetails.ScreenPosition);

            surface.Undo();
            Assert.Equal(new NativeRect(0, 0, 100, 100), surface.CaptureDetails.ScreenPosition.Area);
        }
    }
}
