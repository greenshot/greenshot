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
using Greenshot.Plugin.GreenBoard.Views;
using Xunit;

namespace Greenshot.Tests.GreenBoard
{
    /// <summary>
    /// What the clock of GreenBoard takes as time of day and as duration
    /// </summary>
    public class ClockParsingTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 1, 14, 0, 0);

        [Theory]
        [InlineData("15:15", 15, 15)]
        [InlineData(" 9:05 ", 9, 5)]
        [InlineData("15.15", 15, 15)]
        public void TimeOfDay_Later_IsToday(string text, int hours, int minutes)
        {
            Assert.True(ClockWidget.TryParseTimeOfDay(text, Now, out var end));
            var expected = Now.Date + new TimeSpan(hours, minutes, 0);
            Assert.Equal(expected <= Now ? expected.AddDays(1) : expected, end);
        }

        [Fact]
        public void TimeOfDay_Passed_IsTomorrow()
        {
            Assert.True(ClockWidget.TryParseTimeOfDay("13:30", Now, out var end));
            Assert.Equal(new DateTime(2026, 12, 2, 13, 30, 0), end);
        }

        [Theory]
        [InlineData("")]
        [InlineData("25:00")]
        [InlineData("15")]
        [InlineData("abc")]
        public void TimeOfDay_Invalid(string text)
        {
            Assert.False(ClockWidget.TryParseTimeOfDay(text, Now, out _));
        }

        [Theory]
        [InlineData(15, 7, 15, 30, 16, 0)]
        [InlineData(15, 30, 16, 0, 16, 30)]
        [InlineData(15, 40, 16, 0, 16, 30)]
        [InlineData(23, 50, 24, 0, 24, 30)]
        public void NextHalfHours(int hour, int minute, int firstHour, int firstMinute, int secondHour, int secondMinute)
        {
            var now = new DateTime(2026, 12, 1, hour, minute, 12);
            var marks = ClockWidget.NextHalfHours(now, 2);
            Assert.Equal(now.Date.AddHours(firstHour).AddMinutes(firstMinute), marks[0]);
            Assert.Equal(now.Date.AddHours(secondHour).AddMinutes(secondMinute), marks[1]);
        }

        [Theory]
        [InlineData("10", 0, 10, 0)]
        [InlineData("10:30", 0, 10, 30)]
        [InlineData("1:00:00", 1, 0, 0)]
        public void Duration(string text, int hours, int minutes, int seconds)
        {
            Assert.True(ClockWidget.TryParseDuration(text, out var duration));
            Assert.Equal(new TimeSpan(hours, minutes, seconds), duration);
        }

        [Theory]
        [InlineData("")]
        [InlineData("0")]
        [InlineData("10:75")]
        [InlineData("-5")]
        [InlineData("1:2:3:4")]
        public void Duration_Invalid(string text)
        {
            Assert.False(ClockWidget.TryParseDuration(text, out _));
        }
    }
}
