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
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// Like a WrapPanel, but the items go down a column first and then to the next column, e.g. 1 2 3 in the first column.
    /// As many columns of the widest item as fit, every cell has the size of the largest item; collapsed items take no cell.
    /// </summary>
    public class ColumnFirstPanel : Panel
    {
        private List<UIElement> VisibleChildren() => InternalChildren.Cast<UIElement>().Where(child => child != null && child.Visibility != Visibility.Collapsed).ToList();

        /// <summary>
        /// The columns and rows for the items in the width
        /// </summary>
        internal static (int Columns, int Rows) Layout(int count, double width, double cellWidth)
        {
            if (count <= 0)
            {
                return (0, 0);
            }

            int columns = double.IsInfinity(width) || cellWidth <= 0 ? count : Math.Max(1, Math.Min(count, (int)Math.Floor(width / cellWidth)));
            int rows = (count + columns - 1) / columns;
            // With fewer rows some columns can stay empty, e.g. 4 items in 3 columns need 2 rows and 2 columns
            columns = (count + rows - 1) / rows;
            return (columns, rows);
        }

        private Size CellSize()
        {
            double width = 0, height = 0;
            foreach (var child in VisibleChildren())
            {
                width = Math.Max(width, child.DesiredSize.Width);
                height = Math.Max(height, child.DesiredSize.Height);
            }
            return new Size(width, height);
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (UIElement child in InternalChildren)
            {
                child?.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }

            var cell = CellSize();
            var (columns, rows) = Layout(VisibleChildren().Count, availableSize.Width, cell.Width);
            return new Size(columns * cell.Width, rows * cell.Height);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var cell = CellSize();
            var visible = VisibleChildren();
            var (_, rows) = Layout(visible.Count, finalSize.Width, cell.Width);
            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].Arrange(new Rect(i / rows * cell.Width, i % rows * cell.Height, cell.Width, cell.Height));
            }

            foreach (UIElement child in InternalChildren)
            {
                if (child != null && child.Visibility == Visibility.Collapsed)
                {
                    child.Arrange(new Rect());
                }
            }
            return finalSize;
        }
    }
}
