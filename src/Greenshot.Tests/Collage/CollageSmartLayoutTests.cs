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
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The smart layout: placeholders in the shape of their images, inside the collage, not overlapping. Pure arithmetic.
    /// </summary>
    public sealed class CollageSmartLayoutTests
    {
        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(5)]
        [InlineData(9)]
        [InlineData(16)]
        public void EveryPlaceholder_HasTheShapeOfItsImage_InsideTheCollage_WithoutOverlap(int count)
        {
            var random = new Random(count);
            var ratios = Enumerable.Range(0, count).Select(i => 0.5 + random.NextDouble() * 1.5).ToList();

            var rects = CollageSmartLayout.Calculate(ratios, 1920, 1080, 16, 12);

            Assert.Equal(count, rects.Count);
            for (int i = 0; i < count; i++)
            {
                var rect = rects[i];
                Assert.True(rect.X >= 16 && rect.Y >= 16 && rect.X + rect.Width <= 1920 - 16 && rect.Y + rect.Height <= 1080 - 16, $"{rect} is outside");
                // Rounding to whole pixels changes the shape a little
                Assert.InRange(rect.Width / (double)rect.Height, ratios[i] * 0.95 - 0.02, ratios[i] * 1.05 + 0.02);
                for (int j = i + 1; j < count; j++)
                {
                    var a = new Rect(rect.X, rect.Y, rect.Width, rect.Height);
                    var b = new Rect(rects[j].X, rects[j].Y, rects[j].Width, rects[j].Height);
                    a.Intersect(b);
                    Assert.True(a.IsEmpty || a.Width * a.Height < 1, $"{i} and {j} overlap");
                }
            }
        }

        [Fact]
        public void TwoWideImages_InATallCollage_AreAboveEachOther_AndFillTheWidth()
        {
            var rects = CollageSmartLayout.Calculate(new[] { 2.0, 2.0 }, 1000, 1000, 0, 0);

            Assert.Equal(rects[0].X, rects[1].X);
            Assert.True(rects[1].Y >= rects[0].Y + rects[0].Height);
            Assert.Equal(1000, rects[0].Width);
            Assert.Equal(500, rects[0].Height);
        }

        [Fact]
        public void SpacedImages_KeepTheSpacing_AndFillTheCollageInOneDirection()
        {
            var rects = CollageSmartLayout.Calculate(new[] { 1.0, 1.0, 1.0 }, 1000, 400, 0, 20);

            // Three squares side by side fill the width (1000 - 2 x 20 spacing = 3 x 320), the rest of the height is shared above and below
            Assert.All(rects, rect => Assert.Equal(320, rect.Height));
            Assert.All(rects, rect => Assert.Equal(40, rect.Y));
            Assert.Equal(0, rects[0].X);
            Assert.Equal(20, rects[1].X - (rects[0].X + rects[0].Width));
            Assert.Equal(1000, rects[2].X + rects[2].Width);
        }
    
        [Fact]
        public void BestOrders_AreOrdersOfAllImages_TheFirstCoversAtLeastAsMuch()
        {
            var ratios = new[] { 3.0, 3.0, 0.4, 1.0, 0.4, 3.0, 1.5 };

            var orders = CollageSmartLayout.BestOrders(ratios, 1600, 1000, 0, 0);
            Assert.True(orders.Count > 1);
            var order = orders[0];

            Assert.Equal(Enumerable.Range(0, ratios.Length), order.OrderBy(index => index));
            double Covered(double[] r) => CollageSmartLayout.Calculate(r, 1600, 1000, 0, 0).Sum(rect => (double)rect.Width * rect.Height);
            // The score also weighs similar sizes, so a little less area is allowed
            Assert.True(Covered(order.Select(index => ratios[index]).ToArray()) >= Covered(ratios) * 0.95);
        }
    }
}
