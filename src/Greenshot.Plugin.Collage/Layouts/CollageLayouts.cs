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

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// The layouts to choose from. The first, <see cref="AutoId"/>, follows the number of images: every image gets a placeholder.
/// </summary>
public static class CollageLayouts
{
    /// <summary>
    /// The layout which has a placeholder for every image, in a grid which is about as wide as high
    /// </summary>
    public const string AutoId = "auto";

    /// <summary>
    /// The id of the layout which makes a placeholder for every image in the shape of the image, see <see cref="CollageSmartLayout"/>
    /// </summary>
    public const string SmartId = "smart";

    /// <summary>
    /// The id of the layout in which every image can be moved, resized, tilted and put over the others, see <see cref="CollageFrame"/>
    /// </summary>
    public const string FreeformId = "freeform";

    /// <summary>
    /// The id of the layout which puts every image into one row, side by side: it grows with the images
    /// </summary>
    public const string RowId = "row";

    /// <summary>
    /// The id of the layout which puts every image into one column, above each other: it grows with the images
    /// </summary>
    public const string ColumnId = "column";

    /// <summary>
    /// The fixed layouts, ids are stored in greenshot.ini: never change one
    /// </summary>
    public static IReadOnlyList<CollageLayout> Fixed { get; } = new List<CollageLayout>
    {
        CollageLayout.Grid("two_columns", 2, 1),
        CollageLayout.Grid("two_rows", 1, 2),
        CollageLayout.Grid("three_columns", 3, 1),
        new CollageLayout("one_left_two_right", 2, 2, new[] { new CollageCell(0, 0, 1, 2), new CollageCell(1, 0), new CollageCell(1, 1) }),
        new CollageLayout("one_top_two_bottom", 2, 2, new[] { new CollageCell(0, 0, 2), new CollageCell(0, 1), new CollageCell(1, 1) }),
        CollageLayout.Grid("grid_2x2", 2, 2),
        new CollageLayout("one_left_three_right", 3, 3, new[] { new CollageCell(0, 0, 2, 3), new CollageCell(2, 0), new CollageCell(2, 1), new CollageCell(2, 2) }),
        new CollageLayout("one_top_three_bottom", 3, 3, new[] { new CollageCell(0, 0, 3, 2), new CollageCell(0, 2), new CollageCell(1, 2), new CollageCell(2, 2) }),
        CollageLayout.Grid("grid_3x2", 3, 2),
        new CollageLayout("one_center_six_around", 4, 4, new[]
        {
            new CollageCell(1, 1, 2, 2), new CollageCell(0, 0, 1, 2), new CollageCell(3, 0, 1, 2), new CollageCell(0, 2, 1, 2), new CollageCell(3, 2, 1, 2),
            new CollageCell(1, 0, 2), new CollageCell(1, 3, 2)
        }),
        CollageLayout.Grid("grid_3x3", 3, 3),
        CollageLayout.Grid(BeforeAfterId, 2, 1),
    };

    /// <summary>
    /// Two side by side with the captions "Before" and "After"
    /// </summary>
    public const string BeforeAfterId = "before_after";

    /// <summary>
    /// The caption a layout gives a placeholder when its image has none ("Before" and "After"), null for none
    /// </summary>
    /// <param name="id">id of the layout</param>
    /// <param name="index">number of the placeholder, from 0</param>
    /// <param name="texts">the language</param>
    internal static string LabelFor(string id, int index, ICollageLanguage texts)
    {
        if (texts == null || !string.Equals(id, BeforeAfterId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return index switch
        {
            0 => texts.LabelBefore,
            1 => texts.LabelAfter,
            _ => null,
        };
    }

    /// <summary>
    /// The ids of all layouts, the automatic one first
    /// </summary>
    public static IEnumerable<string> Ids => new[] { SmartId, AutoId, RowId, ColumnId, FreeformId }.Concat(Fixed.Select(layout => layout.Id));

    /// <summary>
    /// The layout with the id; the automatic one for an unknown id (e.g. an old greenshot.ini)
    /// </summary>
    /// <param name="id">id of the layout</param>
    /// <param name="imageCount">the number of images, for the automatic layout</param>
    public static CollageLayout Get(string id, int imageCount)
    {
        if (string.Equals(id, RowId, StringComparison.OrdinalIgnoreCase))
        {
            return CollageLayout.Grid(RowId, Math.Max(1, imageCount), 1);
        }

        if (string.Equals(id, ColumnId, StringComparison.OrdinalIgnoreCase))
        {
            return CollageLayout.Grid(ColumnId, 1, Math.Max(1, imageCount));
        }

        return Fixed.FirstOrDefault(layout => string.Equals(layout.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Auto(imageCount);
    }

    /// <summary>
    /// A placeholder for every image: as many columns as needed for a grid about as wide as high, the last row may have fewer placeholders,
    /// which are then wider so the row is filled. The grid has columns * (images in the last row) units, so every row divides it evenly.
    /// </summary>
    /// <param name="imageCount">number of images, at least one placeholder is made</param>
    public static CollageLayout Auto(int imageCount)
    {
        int count = Math.Max(1, imageCount);
        int columns = (int)Math.Ceiling(Math.Sqrt(count));
        int rows = (int)Math.Ceiling(count / (double)columns);
        int inLastRow = count - (rows - 1) * columns;
        if (inLastRow == columns)
        {
            return CollageLayout.Grid(AutoId, columns, rows);
        }

        int units = columns * inLastRow;
        var cells = new List<CollageCell>(count);
        for (int row = 0; row < rows - 1; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                cells.Add(new CollageCell(column * inLastRow, row, inLastRow));
            }
        }

        for (int column = 0; column < inLastRow; column++)
        {
            cells.Add(new CollageCell(column * columns, rows - 1, columns));
        }

        return new CollageLayout(AutoId, units, rows, cells);
    }
}
