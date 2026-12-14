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

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// How the placeholders of a collage are arranged: a grid of equal columns and rows, each placeholder covers one or more of its cells.
/// The space between the placeholders and around them comes from the settings, see <see cref="CollageGeometry"/>.
/// </summary>
public sealed class CollageLayout
{
    public CollageLayout(string id, int columns, int rows, IReadOnlyList<CollageCell> cells)
    {
        if (columns < 1) throw new ArgumentOutOfRangeException(nameof(columns));
        if (rows < 1) throw new ArgumentOutOfRangeException(nameof(rows));
        Id = id ?? throw new ArgumentNullException(nameof(id));
        Columns = columns;
        Rows = rows;
        Cells = cells ?? throw new ArgumentNullException(nameof(cells));
        foreach (var cell in cells)
        {
            if (cell.Column < 0 || cell.Row < 0 || cell.ColumnSpan < 1 || cell.RowSpan < 1 || cell.Column + cell.ColumnSpan > columns || cell.Row + cell.RowSpan > rows)
            {
                throw new ArgumentException($"The placeholder at column {cell.Column}, row {cell.Row} is outside the {columns}x{rows} grid of layout {id}", nameof(cells));
            }
        }
    }

    /// <summary>
    /// Stored in greenshot.ini, the key of its name in the language pack is layout_ and the id
    /// </summary>
    public string Id { get; }

    public int Columns { get; }

    public int Rows { get; }

    /// <summary>
    /// The placeholders, in the order they are filled
    /// </summary>
    public IReadOnlyList<CollageCell> Cells { get; }

    /// <summary>
    /// A grid of equal placeholders, row by row
    /// </summary>
    public static CollageLayout Grid(string id, int columns, int rows)
    {
        var cells = new List<CollageCell>(columns * rows);
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                cells.Add(new CollageCell(column, row));
            }
        }

        return new CollageLayout(id, columns, rows, cells);
    }
}
