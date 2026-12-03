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


using System.Linq;
using System.Windows;
using Greenshot.Plugin.Collage.Layouts;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// Snapping of the free layout: edges, centers, borders lying on each other, sizes
    /// </summary>
    public sealed class CollageSnappingTests
    {
        private static readonly CollageSnapTarget[] Other = { new(new Rect(0, 0, 100, 200), 0) };

        [Fact]
        public void Move_NearTheEdgeOfAnother_LiesBesideIt()
        {
            // 3 pixels right of the other image, a bit lower
            var offset = CollageSnapping.Move(new Rect(103, 50, 80, 80), Other, Rect.Empty, 5, out var lines);

            Assert.Equal(-3, offset.X, 6);
            Assert.Equal(0, offset.Y, 6);
            var line = Assert.Single(lines);
            Assert.True(line.IsVertical);
            Assert.Equal(100, line.Position, 6);
            // From the top of the other to the bottom of the larger one
            Assert.Equal(0, line.From, 6);
            Assert.Equal(200, line.To, 6);
        }

        [Fact]
        public void Move_FarFromEverything_StaysWhereItIs()
        {
            var offset = CollageSnapping.Move(new Rect(150, 260, 80, 80), Other, Rect.Empty, 5, out var lines);

            Assert.Equal(new Vector(), offset);
            Assert.Empty(lines);
        }

        [Fact]
        public void Move_WithSpacing_LiesBesideTheOtherWithTheSpacingBetween()
        {
            // 18 pixels right of the other image, the spacing is 16
            var offset = CollageSnapping.Move(new Rect(118, 50, 80, 80), Other, Rect.Empty, 5, out var lines, 16);

            Assert.Equal(-2, offset.X, 6);
            Assert.Contains(lines, line => line.IsVertical && line.Position == 116);
        }

        [Fact]
        public void Move_WithABorder_LiesOnTheBorderOfTheOther()
        {
            var bordered = new[] { new CollageSnapTarget(new Rect(0, 0, 100, 200), 4) };

            // 3 pixels over the other image: the 4 pixel border of the other is nearer than its edge
            var offset = CollageSnapping.Move(new Rect(97, 50, 80, 80), bordered, Rect.Empty, 5, out var lines);

            Assert.Equal(-1, offset.X, 6);
            Assert.Contains(lines, line => line.IsVertical && line.Position == 96);
        }

        [Fact]
        public void Move_NearTheMiddleOfTheCollage_IsCentered()
        {
            var area = new Rect(0, 0, 1000, 500);

            var offset = CollageSnapping.Move(new Rect(462, 300, 80, 80), new CollageSnapTarget[0], area, 5, out var lines);

            // The center 502 goes to 500
            Assert.Equal(-2, offset.X, 6);
            Assert.Contains(lines, line => line.IsVertical && line.Position == 500);
        }

        [Fact]
        public void Move_TheNearestPlaceWins()
        {
            // The left edge 2 right of the right edge of the other, the top 1 below its top
            var offset = CollageSnapping.Move(new Rect(102, 1, 80, 80), Other, Rect.Empty, 5, out _);

            Assert.Equal(-2, offset.X, 6);
            Assert.Equal(-1, offset.Y, 6);
        }

        [Fact]
        public void Resize_NearTheHeightOfAnother_GetsItsHeight()
        {
            // 300 to the right, so no edge is near: 196 high, the other is 200
            double factor = CollageSnapping.Resize(new Rect(400, 2, 98, 196), Other, Rect.Empty, 5, out _);

            Assert.Equal(200 / 196.0, factor, 6);
        }

        [Fact]
        public void Resize_NearAnEdge_ReachesIt()
        {
            // Center 150, left edge 103: grown so the left edge lies on the right edge of the other
            double factor = CollageSnapping.Resize(new Rect(103, 300, 94, 50), Other, Rect.Empty, 5, out var lines);

            Assert.Equal(50 / 47.0, factor, 6);
            Assert.Contains(lines, line => line.IsVertical && line.Position == 100);
        }

        [Fact]
        public void Resize_FarFromEverything_StaysAsItIs()
        {
            double factor = CollageSnapping.Resize(new Rect(400, 400, 30, 30), Other, Rect.Empty, 5, out var lines);

            Assert.Equal(1, factor);
            Assert.Empty(lines);
        }

        [Fact]
        public void ToCollage_ImagesWhichTouch_TouchInTheCollage()
        {
            var view = new CollageFreeformView(0.37, 3.3, 0);

            var left = view.ToCollage(new Rect(0, 0, 101.3, 50));
            var right = view.ToCollage(new Rect(101.3, 0, 77.7, 50));

            Assert.Equal(left.X + left.Width, right.X);
        }
    }
}
