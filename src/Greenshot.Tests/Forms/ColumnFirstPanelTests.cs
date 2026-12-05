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

using Greenshot.Base.Wpf;
using Xunit;

namespace Greenshot.Tests.Forms
{
    public class ColumnFirstPanelTests
    {
        [Theory]
        // 10 tiles of 236 in 750: 3 columns, 4 rows (1-4, 5-8, 9-10)
        [InlineData(10, 750, 236, 3, 4)]
        // 4 tiles in 3 possible columns: 2 rows, so only 2 columns are used
        [InlineData(4, 750, 236, 2, 2)]
        // Narrower than one tile: one column
        [InlineData(3, 100, 236, 1, 3)]
        [InlineData(0, 750, 236, 0, 0)]
        [InlineData(5, double.PositiveInfinity, 236, 5, 1)]
        public void Layout_FillsTheColumnsFirst(int count, double width, double cellWidth, int columns, int rows)
        {
            Assert.Equal((columns, rows), ColumnFirstPanel.Layout(count, width, cellWidth));
        }
    }
}
