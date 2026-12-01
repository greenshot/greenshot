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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Interfaces;

namespace Greenshot.Plugin.GreenBoard;

/// <summary>
/// The icon of GreenBoard: a board on a stand with a green stroke on it, drawn in the size which is needed (like the collage icon),
/// so it is sharp in the tray menu at every DPI. A placeholder until there is a designed one.
/// </summary>
public sealed class GreenBoardIconProvider : ISizedIconProvider
{
    public const string IconKey = "greenboard:icon";
    private const int DefaultSize = 32;

    public bool CanProvide(string iconKey) => iconKey == IconKey;

    public Task<Image> GetIconAsync(string iconKey, CancellationToken cancellationToken) => GetIconAsync(iconKey, DefaultSize, cancellationToken);

    public Task<Image> GetIconAsync(string iconKey, int pixelSize, CancellationToken cancellationToken) =>
        Task.FromResult<Image>(CanProvide(iconKey) ? Draw(pixelSize > 0 ? pixelSize : DefaultSize) : null);

    /// <summary>
    /// The icon in the size, the caller owns it
    /// </summary>
    public static Bitmap Draw(int size)
    {
        size = Math.Max(16, Math.Min(256, size));
        var bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float unit = size / 16f;
        var edge = Color.FromArgb(0x60, 0x60, 0x60);
        // The legs of the stand, behind the board
        using (var legs = new Pen(edge, Math.Max(1f, 1.1f * unit)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            graphics.DrawLine(legs, 8f * unit, 11f * unit, 4f * unit, 15.2f * unit);
            graphics.DrawLine(legs, 8f * unit, 11f * unit, 12f * unit, 15.2f * unit);
        }
        // The board: white with a gray edge, so it shows on light and dark menus
        var board = new RectangleF(0.7f * unit, 0.8f * unit, 14.6f * unit, 10.4f * unit);
        using (var path = RoundedRectangle(board, 1.2f * unit))
        using (var fill = new SolidBrush(Color.White))
        using (var pen = new Pen(edge, Math.Max(1f, 0.75f * unit)))
        {
            graphics.FillPath(fill, path);
            graphics.DrawPath(pen, path);
        }
        // A green marker stroke, like a tick drawn on the board
        using (var stroke = new Pen(Color.FromArgb(0x2E, 0xA0, 0x43), Math.Max(1.5f, 1.6f * unit))
               { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            graphics.DrawLines(stroke, new[]
            {
                new PointF(3.6f * unit, 6.2f * unit),
                new PointF(6.4f * unit, 8.6f * unit),
                new PointF(12.2f * unit, 3.4f * unit)
            });
        }
        return bitmap;
    }

    private static GraphicsPath RoundedRectangle(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(2 * radius, Math.Min(rect.Width, rect.Height));
        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
