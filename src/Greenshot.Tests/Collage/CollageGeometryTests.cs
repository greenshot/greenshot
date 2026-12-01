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
using System.Linq;
using System.Windows;
using Greenshot.Plugin.Collage.Layouts;
using Greenshot.Plugin.Collage.Rendering;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The layouts of the collage and where their placeholders and images are, in pixels. Pure arithmetic, no WPF window.
    /// </summary>
    public sealed class CollageGeometryTests
    {
        [Fact]
        public void Calculate_KeepsTheMarginAndTheSpacing_ExactlyInPixels()
        {
            var rects = CollageGeometry.Calculate(CollageLayout.Grid("test", 3, 1), 1000, 400, 20, 10);

            Assert.Equal(3, rects.Count);
            Assert.Equal(20, rects[0].X);
            Assert.Equal(20, rects[0].Y);
            Assert.Equal(360, rects[0].Height);
            Assert.Equal(10, rects[1].X - (rects[0].X + rects[0].Width));
            Assert.Equal(10, rects[2].X - (rects[1].X + rects[1].Width));
            Assert.Equal(1000 - 20, rects[2].X + rects[2].Width);
        }

        [Fact]
        public void Calculate_SpannedPlaceholder_CoversTheSpacingBetweenItsCells()
        {
            var layout = CollageLayouts.Fixed.Single(l => l.Id == "one_left_two_right");

            var rects = CollageGeometry.Calculate(layout, 1000, 1000, 0, 10);

            // The large one on the left is as high as the two on the right with the spacing between them
            Assert.Equal(rects[1].Y, rects[0].Y);
            Assert.Equal(rects[2].Y + rects[2].Height, rects[0].Y + rects[0].Height);
            Assert.Equal(10, rects[2].Y - (rects[1].Y + rects[1].Height));
        }

        [Fact]
        public void Calculate_TooSmallCollage_KeepsRoomForTheImages()
        {
            var rects = CollageGeometry.Calculate(CollageLayout.Grid("test", 2, 2), 50, 50, 100, 100);

            Assert.All(rects, rect => Assert.True(rect.Width > 0 && rect.Height > 0));
        }

        [Fact]
        public void Auto_HasAPlaceholderForEveryImage_AndFillsTheLastRow()
        {
            foreach (int count in Enumerable.Range(1, 17))
            {
                var layout = CollageLayouts.Auto(count);
                Assert.Equal(count, layout.Cells.Count);
                // Every row is filled from the left to the right edge
                foreach (var row in layout.Cells.GroupBy(cell => cell.Row))
                {
                    Assert.Equal(layout.Columns, row.Sum(cell => cell.ColumnSpan));
                }
            }
        }

        [Fact]
        public void Get_UnknownId_IsTheAutomaticLayout()
        {
            Assert.Equal(CollageLayouts.AutoId, CollageLayouts.Get("from_an_old_version", 3).Id);
            Assert.Equal("grid_2x2", CollageLayouts.Get("GRID_2X2", 3).Id);
        }

        [Fact]
        public void FixedLayouts_HaveUniqueIds_AndCoverTheirGrid()
        {
            Assert.Equal(CollageLayouts.Fixed.Count, CollageLayouts.Fixed.Select(l => l.Id).Distinct().Count());
            foreach (var layout in CollageLayouts.Fixed)
            {
                // No gaps and no overlaps: the placeholders cover every cell of the grid once
                Assert.Equal(layout.Columns * layout.Rows, layout.Cells.Sum(cell => cell.ColumnSpan * cell.RowSpan));
            }
        }

        [Fact]
        public void PlaceImage_Fits_KeepingTheAspectRatio_Centered()
        {
            var cell = new Int32Rect(0, 0, 400, 200);

            var placed = CollageGeometry.PlaceImage(cell, 100, 100);

            Assert.Equal(new Rect(100, 0, 200, 200), placed);
        }

        [Fact]
        public void ClampOffset_ZoomedImage_AlwaysCoversThePlaceholder()
        {
            var cell = new Int32Rect(0, 0, 200, 200);

            // Zoom 2: the image is 400 x 400, it can move 100 pixels to each side
            var offset = CollageGeometry.ClampOffset(cell, 100, 100, 2, 500, -500);

            Assert.Equal(new Vector(100, -100), offset);
        }

        [Fact]
        public void ClampOffset_SmallImage_StaysInsideThePlaceholder()
        {
            var cell = new Int32Rect(0, 0, 400, 200);

            // Fitted the image is 200 x 200: 100 pixels to each side, not up or down
            var offset = CollageGeometry.ClampOffset(cell, 100, 100, 1, 300, 50);

            Assert.Equal(new Vector(100, 0), offset);
        }

        [Fact]
        public void VisibleImage_IsCutAtThePlaceholder()
        {
            var cell = new Int32Rect(10, 10, 100, 100);

            var visible = CollageGeometry.VisibleImage(cell, 100, 100, 2, 0, 0);

            Assert.Equal(new Rect(10, 10, 100, 100), visible);
        }
    
        [Fact]
        public void SizeForOriginal_GivesEveryImageItsOwnSize_TheLargestDecides()
        {
            var layout = CollageLayout.Grid("test", 2, 1);
            var sizes = new Size?[] { new Size(800, 600), new Size(400, 300) };

            var size = CollageGeometry.SizeForOriginal(layout, i => sizes[i], 10, 10, 10000);

            Assert.Equal(new Size(2 * 10 + 10 + 2 * 800, 2 * 10 + 600), size);
            var rects = CollageGeometry.Calculate(layout, (int)size.Value.Width, (int)size.Value.Height, 10, 10);
            Assert.Equal(800, rects[0].Width);
            Assert.Equal(600, rects[0].Height);
            // The other placeholder follows the layout, its smaller image is fitted into it
            Assert.Equal(800, rects[1].Width);
            Assert.Equal(800, CollageGeometry.PlaceImage(rects[1], 400, 300).Width);
        }

        [Fact]
        public void SizeForOriginal_EveryImageFits_AlsoInSpannedPlaceholders()
        {
            var layout = CollageLayouts.Fixed.Single(l => l.Id == "one_left_two_right");
            var sizes = new Size?[] { new Size(333, 1001), new Size(517, 251), null };

            var size = CollageGeometry.SizeForOriginal(layout, i => sizes[i], 7, 13, 10000).Value;

            var rects = CollageGeometry.Calculate(layout, (int)size.Width, (int)size.Height, 7, 13);
            for (int i = 0; i < 2; i++)
            {
                Assert.True(rects[i].Width >= sizes[i].Value.Width && rects[i].Height >= sizes[i].Value.Height, $"placeholder {i} is {rects[i]}");
            }
        }

        [Fact]
        public void SizeForOriginal_WithoutImages_IsNull_AndTooLargeImagesAreLimited()
        {
            var layout = CollageLayout.Grid("test", 2, 2);

            Assert.Null(CollageGeometry.SizeForOriginal(layout, i => null, 10, 10, 10000));
            var size = CollageGeometry.SizeForOriginal(layout, i => new Size(9000, 100), 10, 10, 10000).Value;
            Assert.Equal(10000, size.Width);
        }

        [Fact]
        public void Calculate_WithWeights_ShareTheWidth_MarginAndSpacingStayExact()
        {
            var layout = CollageLayouts.Get("grid_2x2", 4);
            var rects = CollageGeometry.Calculate(layout, 330, 230, 10, 10, new[] { 3d, 1d }, null);
            // 300 pixels for the columns: 225 and 75
            Assert.Equal(10, rects[0].X);
            Assert.Equal(225, rects[0].Width);
            Assert.Equal(245, rects[1].X);
            Assert.Equal(75, rects[1].Width);
            // Rows stay equal
            Assert.Equal(rects[0].Height, rects[2].Height);
        }

        [Fact]
        public void MoveDivider_GrowsOneShrinksTheOther_AndKeepsAMinimum()
        {
            var weights = CollageGeometry.MoveDivider(null, 2, 0, 50, 300);
            Assert.Equal(2, weights.Sum(), 6);
            Assert.True(weights[0] > 1 && weights[1] < 1);
            Assert.Equal(1 + 50 * 2 / 300d, weights[0], 6);

            var squeezed = CollageGeometry.MoveDivider(weights, 2, 0, 10000, 300);
            Assert.Equal(CollageGeometry.MinWeight, squeezed[1], 6);
            // A divider which doesn't exist changes nothing
            Assert.Equal(new[] { 1d, 1d }, CollageGeometry.MoveDivider(null, 2, 1, 50, 300));
        }

        [Fact]
        public void Frame_HasTheShapeOfItsImage_CenteredInTheArea()
        {
            var area = new Int32Rect(10, 20, 400, 200);
            var frame = new CollageFrame(0.5, 0.5, 0.5, 0);

            // The longer side is half of the shorter side of the area: 100 pixels
            var landscape = frame.ToRect(2, area);
            Assert.Equal(new Int32Rect(160, 95, 100, 50), landscape);
            var portrait = frame.ToRect(0.5, area);
            Assert.Equal(50, portrait.Width);
            Assert.Equal(100, portrait.Height);
        }

        [Fact]
        public void Frame_KeepsItsValuesInRange()
        {
            var frame = new CollageFrame(-1, 3, 100, 540);

            Assert.Equal(CollageFrame.MinCenter, frame.CenterX);
            Assert.Equal(CollageFrame.MaxCenter, frame.CenterY);
            Assert.Equal(CollageFrame.MaxSize, frame.Size);
            Assert.Equal(180, frame.Angle);
            Assert.Equal(-90, CollageFrame.NormalizeAngle(270));
            Assert.Equal(0.5, new CollageFrame(double.NaN, 0.5, 0.5, 0).CenterX);
        }

        [Fact]
        public void Frame_CanBeMovedOffTheCollage()
        {
            var area = new Int32Rect(0, 0, 400, 200);

            var moved = new CollageFrame(0.9, 0.5, 0.5, 0).MovedBy(new Vector(100, 0), area);

            Assert.Equal(1.15, moved.CenterX, 6);
            Assert.True(moved.ToRect(1, area).X > area.Width, "the image is off the collage");
        }

        [Fact]
        public void Frame_FittingARectangle_FillsItInTheShapeOfTheImage()
        {
            var area = new Int32Rect(10, 20, 400, 200);
            var rect = new Int32Rect(200, 0, 200, 100);

            var wide = CollageFrame.Fitting(rect, 4, area);
            var tall = CollageFrame.Fitting(rect, 0.5, area);

            Assert.Equal(new Int32Rect(210, 45, 200, 50), wide.ToRect(4, area));
            Assert.Equal(new Int32Rect(285, 20, 50, 100), tall.ToRect(0.5, area));
            Assert.Equal(0, wide.Angle);
        }

        [Fact]
        public void Frame_MovedByPixels_MovesItsCenter()
        {
            var area = new Int32Rect(0, 0, 400, 200);

            var moved = new CollageFrame(0.5, 0.5, 0.5, 10).MovedBy(new Vector(40, -20), area);

            Assert.Equal(0.6, moved.CenterX, 6);
            Assert.Equal(0.4, moved.CenterY, 6);
            Assert.Equal(10, moved.Angle);
        }

        [Fact]
        public void DefaultFrames_AreInsideTheArea_Overlap_AndAreTilted()
        {
            foreach (int count in new[] { 1, 2, 3, 5, 8, 13 })
            {
                var frames = Enumerable.Range(0, count).Select(i => CollageFrame.Default(i, count, 1200, 800)).ToList();
                Assert.All(frames, frame => Assert.InRange(frame.CenterX, 0.05, 0.95));
                Assert.All(frames, frame => Assert.InRange(frame.CenterY, 0.05, 0.95));
                Assert.Equal(count, frames.Select(frame => (frame.CenterX, frame.CenterY)).Distinct().Count());
                if (count > 1)
                {
                    Assert.Contains(frames, frame => frame.Angle != 0);
                }
            }

            // Two images side by side, a bit larger than their half so they overlap
            var area = new Int32Rect(0, 0, 1200, 800);
            var left = CollageFrame.Default(0, 2, 1200, 800).ToRect(1, area);
            var right = CollageFrame.Default(1, 2, 1200, 800).ToRect(1, area);
            Assert.True(left.X + left.Width > right.X, $"{left} and {right} don't overlap");
        }
        [Theory]
        [InlineData(3, 0.75)]
        [InlineData(5, 0.5625)]
        [InlineData(7, 1.5)]
        public void DefaultFrames_WithTheImageRatio_StayInTheArea_AlsoTilted(int count, double ratio)
        {
            var area = new Int32Rect(0, 0, 1888, 1048);
            for (int i = 0; i < count; i++)
            {
                var frame = CollageFrame.Default(i, count, area.Width, area.Height, ratio);
                var rect = frame.ToRect(ratio, area);
                double radians = frame.Angle * System.Math.PI / 180;
                double cos = System.Math.Abs(System.Math.Cos(radians)), sin = System.Math.Abs(System.Math.Sin(radians));
                double halfWidth = (rect.Width * cos + rect.Height * sin) / 2, halfHeight = (rect.Width * sin + rect.Height * cos) / 2;
                double centerX = rect.X + rect.Width / 2d, centerY = rect.Y + rect.Height / 2d;
                Assert.InRange(centerY - halfHeight, -1.5, area.Height);
                Assert.InRange(centerY + halfHeight, 0, area.Height + 1.5);
                Assert.InRange(centerX - halfWidth, -1.5, area.Width);
                Assert.InRange(centerX + halfWidth, 0, area.Width + 1.5);
            }
        }

            [Theory]
        [InlineData(CollageShape.Heart, 60)]
        [InlineData(CollageShape.Heart, 8)]
        [InlineData(CollageShape.Ellipse, 12)]
        [InlineData(CollageShape.Star, 25)]
        [InlineData(CollageShape.Rectangle, 7)]
        [InlineData(CollageShape.Diamond, 1)]
        public void ShapeArrangement_GivesEveryImageItsOwnPlace_InTheBoxOfTheShape(CollageShape shape, int count)
        {
            var frames = CollageShapeArrangement.Arrange(shape, count, 1600, 1000);

            Assert.Equal(count, frames.Count);
            Assert.Equal(count, frames.Select(frame => (Math.Round(frame.CenterX, 6), Math.Round(frame.CenterY, 6))).Distinct().Count());
            foreach (var frame in frames)
            {
                Assert.Equal(0, frame.Angle);
                // The box of the shape: a square in the middle, the whole area for the rectangle
                double boxWidth = shape == CollageShape.Rectangle ? 1600 : 1000;
                double x = (frame.CenterX * 1600 - (1600 - boxWidth) / 2) / boxWidth;
                Assert.InRange(x, 0, 1);
                Assert.InRange(frame.CenterY, 0, 1);
            }
        }

        [Fact]
        public void ShapeArrangement_ManyImagesFillTheShape_AFewLieOnItsOutline()
        {
            var inside = CollageShapeArrangement.Inside(CollageShape.Ellipse);
            var many = CollageShapeArrangement.Arrange(CollageShape.Ellipse, 80, 1000, 1000);
            Assert.All(many, frame => Assert.True(inside(frame.CenterX, frame.CenterY), $"{frame} is outside the circle"));
            Assert.Contains(many, frame => Math.Abs(frame.CenterX - 0.5) < 0.1 && Math.Abs(frame.CenterY - 0.5) < 0.1);

            var few = CollageShapeArrangement.Arrange(CollageShape.Heart, 8, 1000, 1000);
            // Away from the middle: on the outline
            Assert.All(few, frame => Assert.True(Math.Abs(frame.CenterX - 0.5) + Math.Abs(frame.CenterY - 0.5) > 0.15, $"{frame} is in the middle"));
            // The first one is in the dip at the top of the heart
            Assert.Equal(0.5, few[0].CenterX, 2);
        }

        [Fact]
        public void ShapeArrangement_MoreImages_AreSmaller()
        {
            double few = CollageShapeArrangement.Arrange(CollageShape.Heart, 10, 1000, 1000)[0].Size;
            double many = CollageShapeArrangement.Arrange(CollageShape.Heart, 60, 1000, 1000)[0].Size;

            Assert.True(many < few, $"{many} is not smaller than {few}");
            Assert.Empty(CollageShapeArrangement.Arrange(CollageShape.Heart, 0, 1000, 1000));
        }
    }
}
