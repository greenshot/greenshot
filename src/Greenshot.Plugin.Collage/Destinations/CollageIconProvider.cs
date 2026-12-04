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

namespace Greenshot.Plugin.Collage.Destinations;

/// <summary>
/// The icon of the collage: three pictures in a frame, a tall one on the left and two on the right, as the layouts of the window.
/// Drawn in the size which is needed, so it is sharp in every menu and at every DPI.
/// </summary>
public sealed class CollageIconProvider : ISizedIconProvider
{
    public const string IconKey = "collage:icon";

    /// <summary>
    /// The size when the caller doesn't ask for one
    /// </summary>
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
        // The frame: white with a gray edge, so it shows on light and dark menus
        var frame = new RectangleF(0.5f * unit, 1.5f * unit, 15f * unit, 13f * unit);
        using (var path = RoundedRectangle(frame, 1.5f * unit))
        using (var fill = new SolidBrush(Color.White))
        using (var pen = new Pen(Color.FromArgb(0x60, 0x60, 0x60), Math.Max(1f, 0.75f * unit)))
        {
            graphics.FillPath(fill, path);
            graphics.DrawPath(pen, path);
        }

        float gap = Math.Max(1f, unit);
        float inner = 1.5f * unit;
        var area = RectangleF.Inflate(frame, -inner, -inner);
        float leftWidth = (area.Width - gap) * 0.55f;
        float rightWidth = area.Width - gap - leftWidth;
        float topHeight = (area.Height - gap) / 2;
        float radius = 0.75f * unit;
        // The tall picture: sky with a hill
        var left = new RectangleF(area.Left, area.Top, leftWidth, area.Height);
        FillPicture(graphics, left, radius, Color.FromArgb(0x3D, 0x8F, 0xD6), Color.FromArgb(0x5A, 0xB0, 0x3C));
        // The two pictures on the right
        FillPicture(graphics, new RectangleF(left.Right + gap, area.Top, rightWidth, topHeight), radius, Color.FromArgb(0xF2, 0xA9, 0x3B), null);
        FillPicture(graphics, new RectangleF(left.Right + gap, area.Top + topHeight + gap, rightWidth, area.Height - topHeight - gap), radius,
            Color.FromArgb(0x8B, 0xC3, 0x4A), null);
        return bitmap;
    }

    private static void FillPicture(Graphics graphics, RectangleF rect, float radius, Color color, Color? hill)
    {
        using var path = RoundedRectangle(rect, radius);
        using (var brush = new SolidBrush(color))
        {
            graphics.FillPath(brush, path);
        }

        if (hill is not { } hillColor)
        {
            return;
        }

        var state = graphics.Save();
        graphics.SetClip(path);
        using (var brush = new SolidBrush(hillColor))
        {
            graphics.FillEllipse(brush, rect.Left - rect.Width * 0.4f, rect.Top + rect.Height * 0.62f, rect.Width * 1.8f, rect.Height);
        }

        using (var sun = new SolidBrush(Color.FromArgb(0xFF, 0xE0, 0x66)))
        {
            float d = rect.Width * 0.32f;
            graphics.FillEllipse(sun, rect.Left + rect.Width * 0.18f, rect.Top + rect.Height * 0.14f, d, d);
        }

        graphics.Restore(state);
    }

    private static GraphicsPath RoundedRectangle(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(2 * radius, Math.Min(rect.Width, rect.Height));
        if (d <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
