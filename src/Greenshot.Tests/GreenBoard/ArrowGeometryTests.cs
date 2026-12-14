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

using System.Windows;
using System.Windows.Media;
using Greenshot.Plugin.GreenBoard.Views;
using Xunit;

namespace Greenshot.Tests.GreenBoard
{
    public class ArrowGeometryTests
    {
        [Fact]
        public void ArrowGeometry_EndsAtTheTip_AndStartsAtTheStart()
        {
            var geometry = ArrowGeometry(new Point(10, 50), new Point(210, 50), 4);
            var bounds = geometry.Bounds;
            Assert.Equal(10, bounds.Left, 3);
            Assert.Equal(210, bounds.Right, 3);
            // The head is as wide as it is long: 4 * 4 + 10 = 26
            Assert.Equal(26, bounds.Height, 3);
        }

        [Fact]
        public void ArrowGeometry_ShortArrow_HeadNotLongerThanTheArrow()
        {
            var geometry = ArrowGeometry(new Point(0, 0), new Point(0, 8), 10);
            Assert.Equal(0, geometry.Bounds.Top, 3);
            Assert.Equal(8, geometry.Bounds.Bottom, 3);
        }

        [Fact]
        public void ArrowGeometry_NoLength_NoException()
        {
            var geometry = ArrowGeometry(new Point(5, 5), new Point(5, 5), 4);
            Assert.NotNull(geometry);
        }

        private static Geometry ArrowGeometry(Point from, Point to, double thickness) => GreenBoardWindow.ArrowGeometry(from, to, thickness);
    }
}
