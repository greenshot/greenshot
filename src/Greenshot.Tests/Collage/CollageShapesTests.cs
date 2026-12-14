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
using Greenshot.Plugin.Collage.Rendering;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The shapes of the placeholders fill the visible part of the image
    /// </summary>
    public sealed class CollageShapesTests
    {
        [Theory]
        [InlineData(CollageShape.Rectangle)]
        [InlineData(CollageShape.Ellipse)]
        [InlineData(CollageShape.Diamond)]
        [InlineData(CollageShape.Hexagon)]
        [InlineData(CollageShape.Star)]
        [InlineData(CollageShape.Heart)]
        public void Shape_FillsTheRectangle(CollageShape shape)
        {
            var rect = new Rect(10, 20, 300, 200);

            var bounds = CollageShapes.Create(shape, rect, 0).Bounds;

            Assert.True(Math.Abs(bounds.Left - rect.Left) < 2 && Math.Abs(bounds.Right - rect.Right) < 2, $"{shape}: {bounds}");
            Assert.True(Math.Abs(bounds.Top - rect.Top) < 2 && Math.Abs(bounds.Bottom - rect.Bottom) < 2, $"{shape}: {bounds}");
        }

        [Fact]
        public void EmptyRectangle_HasNoShape()
        {
            Assert.True(CollageShapes.Create(CollageShape.Heart, Rect.Empty, 0).IsEmpty());
        }
    }
}
