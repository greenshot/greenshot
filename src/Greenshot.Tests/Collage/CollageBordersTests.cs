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
using Greenshot.Plugin.Collage.Rendering;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// Adjacent borders don't add up, the caption lies inside the border, the row and column layouts grow with the images
    /// </summary>
    public sealed class CollageBordersTests
    {
        [Fact]
        public void TouchingImages_ShareTheSidesBetweenThem()
        {
            // Two side by side, one below both
            var outlines = new[] { new Rect(0, 0, 100, 100), new Rect(100, 0, 100, 100), new Rect(0, 100, 200, 50) };

            var sides = CollageBorders.SharedSides(outlines);

            Assert.Equal(CollageSides.Right | CollageSides.Bottom, sides[0]);
            Assert.Equal(CollageSides.Left | CollageSides.Bottom, sides[1]);
            Assert.Equal(CollageSides.Top, sides[2]);
        }

        [Fact]
        public void ImagesWithSpaceBetween_ShareNothing()
        {
            var sides = CollageBorders.SharedSides(new[] { new Rect(0, 0, 100, 100), new Rect(110, 0, 100, 100), Rect.Empty });

            Assert.All(sides, side => Assert.Equal(CollageSides.None, side));
        }

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(7)]
        public void SharedSides_TogetherDrawOneBorder(int border)
        {
            var outline = new Rect(0, 0, 100, 100);
            var left = CollageBorders.Widths(border, outline, CollageSides.Right);
            var right = CollageBorders.Widths(border, outline, CollageSides.Left);

            Assert.Equal(border, left.Right + right.Left);
            Assert.Equal(border, left.Left);
            Assert.False(CollageBorders.IsUniform(left));
            Assert.True(CollageBorders.IsUniform(CollageBorders.Widths(border, outline, CollageSides.None)));
        }

        [Fact]
        public void Caption_LiesInsideTheBorder()
        {
            var outline = new Rect(0, 0, 400, 300);
            var widths = CollageBorders.Widths(10, outline, CollageSides.None);

            var band = CollageText.CaptionBand(outline, 100, widths);

            Assert.Equal(10, band.Left);
            Assert.Equal(390, band.Right);
            Assert.Equal(290, band.Bottom);
        }

        [Theory]
        [InlineData(CollageLayouts.RowId, 5, 5, 1)]
        [InlineData(CollageLayouts.ColumnId, 4, 1, 4)]
        [InlineData(CollageLayouts.RowId, 0, 1, 1)]
        public void RowAndColumn_GrowWithTheImages(string id, int images, int columns, int rows)
        {
            var layout = CollageLayouts.Get(id, images);

            Assert.Equal(id, layout.Id);
            Assert.Equal(columns, layout.Columns);
            Assert.Equal(rows, layout.Rows);
            Assert.Contains(id, CollageLayouts.Ids.ToList());
        }
    }
}
