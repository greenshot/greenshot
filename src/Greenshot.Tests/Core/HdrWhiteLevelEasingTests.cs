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
using Greenshot.Base.Hdr;
using Xunit;

namespace Greenshot.Tests.Core
{
    public class HdrWhiteLevelEasingTests
    {
        [Fact]
        public void Next_FirstMeasurement_IsTakenAsItIs()
        {
            var easing = new HdrWhiteLevelEasing();

            Assert.Equal(240f, easing.Next(240f, TimeSpan.FromMilliseconds(16)));
        }

        [Fact]
        public void Next_AfterHalfTime_IsHalfwayInLogSpace()
        {
            var easing = new HdrWhiteLevelEasing();
            easing.Next(100f, TimeSpan.Zero);

            float shown = easing.Next(400f, HdrWhiteLevelEasing.HalfTime);

            // Halfway between 100 and 400 in log space is their geometric mean
            Assert.Equal(200f, shown, 2);
        }

        [Fact]
        public void Next_ManySmallSteps_EqualOneLargeStep()
        {
            var stepped = new HdrWhiteLevelEasing();
            var once = new HdrWhiteLevelEasing();
            stepped.Next(240f, TimeSpan.Zero);
            once.Next(240f, TimeSpan.Zero);

            for (int i = 0; i < 50; i++)
            {
                stepped.Next(418f, TimeSpan.FromMilliseconds(16));
            }
            float direct = once.Next(418f, TimeSpan.FromMilliseconds(800));

            Assert.Equal(direct, stepped.Current, 1);
        }

        [Fact]
        public void Next_NoTimePassed_KeepsTheShownValue()
        {
            var easing = new HdrWhiteLevelEasing();
            easing.Next(240f, TimeSpan.Zero);

            Assert.Equal(240f, easing.Next(418f, TimeSpan.Zero));
        }

        [Theory]
        [InlineData(0f)]
        [InlineData(-5f)]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        public void Next_InvalidMeasurement_KeepsTheShownValue(float measured)
        {
            var easing = new HdrWhiteLevelEasing();
            easing.Next(240f, TimeSpan.Zero);

            Assert.Equal(240f, easing.Next(measured, TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Next_LongTime_ReachesTheMeasurement()
        {
            var easing = new HdrWhiteLevelEasing();
            easing.Next(80f, TimeSpan.Zero);

            Assert.Equal(1000f, easing.Next(1000f, TimeSpan.FromSeconds(30)), 1);
        }
    }
}
