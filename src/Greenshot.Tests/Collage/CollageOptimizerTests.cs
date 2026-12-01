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
using Greenshot.Plugin.Collage.Layouts;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// Optimize: images into the placeholders of their shape, columns and rows sized for them, the shorter side as long as needed.
    /// Pure arithmetic, no WPF window.
    /// </summary>
    public sealed class CollageOptimizerTests
    {
        private static double Coverage(CollageLayout layout, double?[] ratios, CollageOptimization result, int margin, int spacing)
        {
            var rects = CollageGeometry.Calculate(layout, result.Width, result.Height, margin, spacing, result.ColumnWeights, result.RowWeights);
            double covered = 0;
            for (int i = 0; i < rects.Count; i++)
            {
                if (ratios[result.Order[i]] is not { } ratio)
                {
                    continue;
                }

                var rect = rects[i];
                covered += rect.Width / (double)rect.Height > ratio ? rect.Height * rect.Height * ratio : rect.Width * (double)rect.Width / ratio;
            }

            return covered / (result.Width * (double)result.Height);
        }

        private static CollageLayout CenterAndSix => CollageLayouts.Fixed.First(layout => layout.Id == "one_center_six_around");

        [Fact]
        public void Optimize_PutsPortraitsIntoTallPlaceholders_AndLandscapesIntoWideOnes()
        {
            // In the order the user placed them: the landscapes in the tall corners, the portraits in the wide bands
            var ratios = new double?[] { 1.5, 1.5, 1.5, 1.5, 1.5, 0.75, 0.75 };
            var layout = CenterAndSix;

            var result = CollageOptimizer.Optimize(layout, ratios, 1920, 1080, 20, 10, 16, 8000);

            var rects = CollageGeometry.Calculate(layout, result.Width, result.Height, 20, 10, result.ColumnWeights, result.RowWeights);
            // A portrait image is in a placeholder taller than wide
            for (int i = 0; i < rects.Count; i++)
            {
                if (ratios[result.Order[i]] < 1)
                {
                    Assert.True(rects[i].Height > rects[i].Width, $"Placeholder {i} ({rects[i].Width}x{rects[i].Height}) got a portrait");
                }
            }
            Assert.True(result.Coverage > Coverage(layout, ratios, new CollageOptimization(Enumerable.Range(0, 7).ToList(), null, null, 1920, 1080, 0), 20, 10));
        }

        [Fact]
        public void Optimize_CoversMore_AndKeepsTheLongerSide()
        {
            var ratios = new double?[] { 1.5, 0.75, 1.33, 0.66, 1.5, 1.5, 0.75 };
            var layout = CenterAndSix;
            double before = Coverage(layout, ratios, new CollageOptimization(Enumerable.Range(0, 7).ToList(), null, null, 1920, 1080, 0), 20, 10);

            var result = CollageOptimizer.Optimize(layout, ratios, 1920, 1080, 20, 10, 16, 8000);

            Assert.Equal(1920, result.Width);
            double after = Coverage(layout, ratios, result, 20, 10);
            Assert.True(after > before + 0.05, $"Coverage {before:P0} became {after:P0}");
            // What the optimizer says is what the geometry gives (whole pixels round a little)
            Assert.InRange(after, result.Coverage - 0.02, result.Coverage + 0.02);
            // Every image is placed once
            Assert.Equal(Enumerable.Range(0, 7), result.Order.OrderBy(i => i));
        }

        [Fact]
        public void Optimize_ARowOfLandscapes_GetsTheHeightOfTheImages()
        {
            // Three 3:2 images side by side in a square: the height shrinks to the images
            var ratios = new double?[] { 1.5, 1.5, 1.5 };
            var layout = CollageLayout.Grid("row", 3, 1);

            var result = CollageOptimizer.Optimize(layout, ratios, 1000, 1000, 0, 0, 16, 8000);

            Assert.Equal(1000, result.Width);
            // 1000 / 3 wide, 2/3 of that high
            Assert.InRange(result.Height, 218, 226);
            Assert.True(result.Coverage > 0.97);
        }

        [Fact]
        public void Optimize_EmptyPlaceholders_StayEmpty()
        {
            var ratios = new double?[] { 1.5, null, 0.75, null };
            var result = CollageOptimizer.Optimize(CollageLayout.Grid("grid", 2, 2), ratios, 1000, 800, 10, 10, 16, 8000);

            Assert.Equal(2, result.Order.Count(index => ratios[index] == null));
            Assert.Equal(Enumerable.Range(0, 4), result.Order.OrderBy(i => i));
        }
    }
}
