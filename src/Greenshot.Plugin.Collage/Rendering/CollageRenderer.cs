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
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Layouts;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// Draws a collage with WPF: the background, then every placed image clipped to its placeholder with the rounded corners.
/// The preview in the collage window uses the same geometry (<see cref="CollageGeometry"/>), so what is shown is what is made.
/// Runs on the UI thread (WPF drawing).
/// </summary>
internal static class CollageRenderer
{
    /// <summary>
    /// The largest side of a collage, larger values are cut: a bigger bitmap takes too much memory
    /// </summary>
    public const int MaxSide = 10000;

    /// <summary>
    /// The whole collage as one image
    /// </summary>
    /// <returns>frozen BitmapSource, Bgr24 when the background is opaque, else Bgra32</returns>
    public static BitmapSource Render(CollageDefinition collage)
    {
        if (collage == null) throw new ArgumentNullException(nameof(collage));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(collage.Background), null, new Rect(0, 0, collage.Width, collage.Height));
            foreach (var placed in collage.Images)
            {
                DrawImage(context, placed, collage, 0, 0);
            }
        }

        return ToBitmap(visual, collage.Width, collage.Height, collage.Background.A == 255);
    }

    /// <summary>
    /// Only the background, for the editor where every image is an element of its own
    /// </summary>
    public static BitmapSource RenderBackground(CollageDefinition collage)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(collage.Background), null, new Rect(0, 0, collage.Width, collage.Height));
        }

        return ToBitmap(visual, collage.Width, collage.Height, collage.Background.A == 255);
    }

    /// <summary>
    /// The visible part of a placed image, for an element of its own in the editor
    /// </summary>
    /// <param name="placed">the image with its placeholder</param>
    /// <param name="collage">the collage, for the corner radius</param>
    /// <param name="bounds">where the result belongs in the collage</param>
    /// <returns>frozen BitmapSource, Bgra32 with rounded corners, else Bgr24; null when nothing is visible</returns>
    public static BitmapSource RenderElement(PlacedImage placed, CollageDefinition collage, out Int32Rect bounds)
    {
        var visible = placed.Visible;
        if (visible.IsEmpty)
        {
            bounds = Int32Rect.Empty;
            return null;
        }

        int left = (int)Math.Floor(visible.X);
        int top = (int)Math.Floor(visible.Y);
        int right = (int)Math.Ceiling(visible.Right);
        int bottom = (int)Math.Ceiling(visible.Bottom);
        bounds = visible.IsEmpty ? Int32Rect.Empty : new Int32Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        if (bounds.Width == 0 || bounds.Height == 0)
        {
            return null;
        }

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            DrawImage(context, placed, collage, -left, -top);
        }

        // Fitted images are not always on whole pixels: the edge pixels are partly transparent then, also without rounded corners
        bool opaque = !HasAlpha(placed.Image.Format) && collage.CornerRadius == 0 && (placed.BorderWidth == 0 || placed.BorderColor.A == 255) && visible.X == left && visible.Y == top && visible.Right == right && visible.Bottom == bottom;
        return ToBitmap(visual, bounds.Width, bounds.Height, opaque);
    }

    private static void DrawImage(DrawingContext context, PlacedImage placed, CollageDefinition collage, double offsetX, double offsetY)
    {
        var image = placed.Image;
        var destination = placed.Placed;
        var visible = placed.Visible;
        if (visible.IsEmpty)
        {
            return;
        }

        destination.Offset(offsetX, offsetY);
        visible.Offset(offsetX, offsetY);
        double radius = CollageGeometry.ClampRadius(collage.CornerRadius, visible);
        context.PushClip(new RectangleGeometry(visible, radius, radius));
        context.DrawImage(image, destination);
        context.Pop();
        DrawBorder(context, placed, visible, radius);
    }

    /// <summary>
    /// The border lies inside the edge of the visible image, like the border of a WPF Border in the preview
    /// </summary>
    private static void DrawBorder(DrawingContext context, PlacedImage placed, Rect visible, double radius)
    {
        double width = Math.Min(placed.BorderWidth, Math.Min(visible.Width, visible.Height) / 2);
        if (width <= 0)
        {
            return;
        }

        var inner = new Rect(visible.X + width / 2, visible.Y + width / 2, visible.Width - width, visible.Height - width);
        double innerRadius = Math.Max(0, radius - width / 2);
        var pen = new Pen(new SolidColorBrush(placed.BorderColor), width);
        context.DrawRoundedRectangle(null, pen, inner, innerRadius, innerRadius);
    }

    /// <summary>
    /// Can the image have transparent pixels: then its element keeps the transparency (an element has no background behind it)
    /// </summary>
    internal static bool HasAlpha(PixelFormat format) =>
        format == PixelFormats.Bgra32 || format == PixelFormats.Pbgra32 || format == PixelFormats.Rgba64 || format == PixelFormats.Prgba64 ||
        format == PixelFormats.Rgba128Float || format == PixelFormats.Prgba128Float || format.ToString().StartsWith("Indexed", StringComparison.Ordinal);

    private static BitmapSource ToBitmap(Visual visual, int width, int height, bool opaque)
    {
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        // GDI+ and the encoders want straight alpha; no alpha at all without transparency
        var converted = new FormatConvertedBitmap(target, opaque ? PixelFormats.Bgr24 : PixelFormats.Bgra32, null, 0);
        var result = new WriteableBitmap(converted);
        result.Freeze();
        return result;
    }
}

/// <summary>
/// An image in its placeholder, in pixels of the collage
/// </summary>
internal sealed class PlacedImage
{
    /// <param name="cell">the placeholder</param>
    /// <param name="image">the image</param>
    /// <param name="zoom">1: fitted into the placeholder</param>
    /// <param name="offset">moved from the center of the placeholder, in pixels of the collage</param>
    /// <param name="borderWidth">the border on the edge of the image in pixels, 0 for none</param>
    /// <param name="borderColor">the color of the border</param>
    /// <param name="originalSize">true: zoom 1 is the image in its own size, see <see cref="CollageGeometry.BaseScale"/></param>
    public PlacedImage(Int32Rect cell, BitmapSource image, double zoom, Vector offset, int borderWidth = 0, Color borderColor = default, bool originalSize = false)
    {
        BorderWidth = Math.Max(0, borderWidth);
        BorderColor = borderColor;
        Cell = cell;
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Placed = CollageGeometry.PlaceImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y, originalSize);
        Visible = CollageGeometry.VisibleImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y, originalSize);
    }

    public Int32Rect Cell { get; }

    public BitmapSource Image { get; }

    /// <summary>
    /// The rectangle of the whole image
    /// </summary>
    public Rect Placed { get; }

    /// <summary>
    /// The part of the image in the placeholder, empty when it is outside
    /// </summary>
    public Rect Visible { get; }

    public int BorderWidth { get; }

    public Color BorderColor { get; }
}

/// <summary>
/// Everything that makes the collage: its size and look, and the placed images
/// </summary>
internal sealed class CollageDefinition
{
    public CollageDefinition(int width, int height, Color background, int cornerRadius, IReadOnlyList<PlacedImage> images)
    {
        Width = Math.Max(1, Math.Min(width, CollageRenderer.MaxSide));
        Height = Math.Max(1, Math.Min(height, CollageRenderer.MaxSide));
        Background = background;
        CornerRadius = Math.Max(0, cornerRadius);
        Images = images ?? Array.Empty<PlacedImage>();
    }

    public int Width { get; }

    public int Height { get; }

    public Color Background { get; }

    public int CornerRadius { get; }

    public IReadOnlyList<PlacedImage> Images { get; }
}
