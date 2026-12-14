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
using System.Windows.Media;

namespace Greenshot.Base.Interfaces.Capture
{
    /// <summary>
    /// One row of the key help: the keys which do the same, and what they do
    /// </summary>
    public sealed class KeyHelpRow
    {
        public KeyHelpRow(IList<string> keys, string description)
        {
            Keys = keys ?? throw new ArgumentNullException(nameof(keys));
            Description = description ?? string.Empty;
        }

        /// <summary>
        /// The key texts (e.g. "Ctrl+Z", "↑"), each shown as a key cap
        /// </summary>
        public IList<string> Keys { get; }

        /// <summary>
        /// What the keys do
        /// </summary>
        public string Description { get; }
    }

    /// <summary>
    /// The key help (F1): key caps in a column, right aligned, with the descriptions next to them, drawn with the
    /// <see cref="CaptureToolStyle"/>. The capture window shows it in its panel (HelpOverlay), plugin windows with
    /// <see cref="Greenshot.Base.Wpf.KeyHelpView"/>. The rows come from the registered keys (<see cref="GetRows"/>), so the help
    /// can't say something else than the keys do.
    /// </summary>
    public static class CaptureKeyHelp
    {
        /// <summary>
        /// One row per description: keys which do the same (e.g. the arrow keys, or left and right Shift) share a row
        /// </summary>
        /// <param name="bindings">The registered keys</param>
        /// <param name="activeTool">The active tool, its keys first; null for a window without tools</param>
        public static IList<KeyHelpRow> GetRows(IEnumerable<CaptureKeyBinding> bindings, ICaptureTool activeTool)
        {
            var rows = new List<KeyHelpRow>();
            // The key which switches to the active tool (e.g. F for the fixed size) does nothing new while it is active
            var active = (bindings ?? Enumerable.Empty<CaptureKeyBinding>())
                .Where(binding => binding.IsActiveFor(activeTool) && !(binding.Tool == null && activeTool != null && binding.Owner == activeTool))
                .ToList();
            // The keys of the tool first, they change with the tool; OrderBy is stable, so the order of registration stays
            foreach (var binding in active.OrderBy(binding => binding.Tool == null ? 1 : 0))
            {
                string description = binding.Description;
                var row = rows.FirstOrDefault(existing => existing.Description == description);
                if (row == null)
                {
                    rows.Add(new KeyHelpRow(new List<string> { binding.KeyText }, description));
                }
                else if (!row.Keys.Contains(binding.KeyText))
                {
                    row.Keys.Add(binding.KeyText);
                }
            }
            // Many keys which do the same (the number keys which pick a size) show as a range, e.g. 1–9
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Keys.Count > 4)
                {
                    rows[i] = new KeyHelpRow(CollapseRuns(rows[i].Keys), rows[i].Description);
                }
            }
            return rows;
        }

        /// <summary>
        /// Runs of more than four keys which count up (1, 2, 3...) as one range, the other keys as they are: 1–9 and 0
        /// </summary>
        private static IList<string> CollapseRuns(IList<string> keys)
        {
            var result = new List<string>();
            int start = 0;
            for (int i = 1; i <= keys.Count; i++)
            {
                bool continues = i < keys.Count && int.TryParse(keys[i - 1], out int previous) && int.TryParse(keys[i], out int current) && current == previous + 1;
                if (continues)
                {
                    continue;
                }
                if (i - start > 4)
                {
                    result.Add($"{keys[start]}–{keys[i - 1]}");
                }
                else
                {
                    result.AddRange(keys.Skip(start).Take(i - start));
                }
                start = i;
            }
            return result;
        }

        /// <summary>
        /// Measure the help and get what draws it: the title, then the rows, in more than one column when there are more rows than
        /// <paramref name="maxRowsPerColumn"/>
        /// </summary>
        /// <param name="style">The style, its scale is the one of the target</param>
        /// <param name="title">The title</param>
        /// <param name="rows">The rows</param>
        /// <param name="maxRowsPerColumn">Rows per column, 0 for one column</param>
        /// <param name="draw">Draws the help with its top left at 0,0, without the panel</param>
        /// <returns>The size of the help, without the padding of the panel</returns>
        public static Size Layout(CaptureToolStyle style, string title, IList<KeyHelpRow> rows, int maxRowsPerColumn, out Action<DrawingContext> draw)
        {
            if (style == null)
            {
                throw new ArgumentNullException(nameof(style));
            }
            rows ??= Array.Empty<KeyHelpRow>();
            double gap = style.Scale(8);
            double keyGap = style.Scale(3);
            double columnGap = style.Scale(24);
            var titleText = style.CreateText(title, 10, bold: true);

            int perColumn = maxRowsPerColumn > 0 ? maxRowsPerColumn : Math.Max(1, rows.Count);
            var columns = new List<(double KeyWidth, double TextWidth, double Height, List<(IList<string> Keys, double KeysWidth, FormattedText Text, double Height)> Rows)>();
            for (int start = 0; start < rows.Count; start += perColumn)
            {
                double keyColumnWidth = 0, textWidth = 0, height = 0;
                var measured = new List<(IList<string> Keys, double KeysWidth, FormattedText Text, double Height)>();
                foreach (var row in rows.Skip(start).Take(perColumn))
                {
                    double keysWidth = 0, keysHeight = 0;
                    foreach (var key in row.Keys)
                    {
                        var keyCap = style.MeasureKeyCap(key);
                        keysWidth += keyCap.Width + (keysWidth > 0 ? keyGap : 0);
                        keysHeight = Math.Max(keysHeight, keyCap.Height);
                    }
                    var text = style.CreateText(row.Description, 9, style.MutedForeground);
                    double rowHeight = Math.Max(keysHeight, text.Height) + style.Scale(4);
                    keyColumnWidth = Math.Max(keyColumnWidth, keysWidth);
                    textWidth = Math.Max(textWidth, text.Width);
                    measured.Add((row.Keys, keysWidth, text, rowHeight));
                    height += rowHeight;
                }
                columns.Add((keyColumnWidth, textWidth, height, measured));
            }

            double width = columns.Sum(column => column.KeyWidth + gap + column.TextWidth) + columnGap * Math.Max(0, columns.Count - 1);
            double contentHeight = columns.Count == 0 ? 0 : columns.Max(column => column.Height);
            draw = dc =>
            {
                dc.DrawText(titleText, new Point(0, 0));
                double left = 0;
                foreach (var column in columns)
                {
                    double y = titleText.Height + gap;
                    foreach (var (keys, keysWidth, text, rowHeight) in column.Rows)
                    {
                        double x = left + column.KeyWidth - keysWidth;
                        foreach (var key in keys)
                        {
                            var keyCap = style.MeasureKeyCap(key);
                            style.DrawKeyCap(dc, key, new Point(x, y + (rowHeight - keyCap.Height) / 2));
                            x += keyCap.Width + keyGap;
                        }
                        dc.DrawText(text, new Point(left + column.KeyWidth + gap, y + (rowHeight - text.Height) / 2));
                        y += rowHeight;
                    }
                    left += column.KeyWidth + gap + column.TextWidth + columnGap;
                }
            };
            return new Size(Math.Max(width, titleText.Width), titleText.Height + gap + contentHeight);
        }
    }
}
