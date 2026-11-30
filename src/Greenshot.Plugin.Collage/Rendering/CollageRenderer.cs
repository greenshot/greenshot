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
/// Draws a collage with WPF: the background, then every placed image clipped to its placeholder and cut to its shape.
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
    /// <returns>Bitmap, 24 bits when the background is opaque, else 32 bits with alpha; the caller owns it</returns>
    public static System.Drawing.Bitmap Render(CollageDefinition collage)
    {
        if (collage == null) throw new ArgumentNullException(nameof(collage));
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            DrawBackground(context, collage);
            foreach (var placed in collage.Images)
            {
                DrawImage(context, placed, collage, 0, 0);
            }
        }

        return ToBitmap(visual, collage.Width, collage.Height, IsOpaque(collage));
    }

    /// <summary>
    /// The background covers the collage: an opaque color, or a background image without transparency
    /// </summary>
    private static bool IsOpaque(CollageDefinition collage) =>
        collage.Background.A == 255 || (collage.BackgroundImage != null && !HasAlpha(collage.BackgroundImage.Format));

    /// <summary>
    /// The color, and the background image over it: it covers the whole collage keeping its aspect ratio, cut at two sides
    /// </summary>
    private static void DrawBackground(DrawingContext context, CollageDefinition collage)
    {
        var area = new Rect(0, 0, collage.Width, collage.Height);
        context.DrawRectangle(new SolidColorBrush(collage.Background), null, area);
        var image = collage.BackgroundImage;
        if (image == null || image.PixelWidth == 0 || image.PixelHeight == 0)
        {
            return;
        }

        context.PushClip(new RectangleGeometry(area));
        context.DrawImage(image, CoverRect(image.PixelWidth, image.PixelHeight, collage.Width, collage.Height));
        context.Pop();
    }

    /// <summary>
    /// Where an image covers the area: as small as possible while covering it, centered (like UniformToFill)
    /// </summary>
    internal static Rect CoverRect(int imageWidth, int imageHeight, double width, double height)
    {
        double scale = Math.Max(width / imageWidth, height / imageHeight);
        double coverWidth = imageWidth * scale;
        double coverHeight = imageHeight * scale;
        return new Rect((width - coverWidth) / 2, (height - coverHeight) / 2, coverWidth, coverHeight);
    }

    /// <summary>
    /// Only the background, for the editor where every image is an element of its own. A plain color is filled by GDI+: drawing it
    /// with WPF (in software) took seconds for a large collage.
    /// </summary>
    /// <returns>Bitmap, the caller owns it</returns>
    public static System.Drawing.Bitmap RenderBackground(CollageDefinition collage)
    {
        if (collage.BackgroundImage != null)
        {
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                DrawBackground(context, collage);
            }

            return ToBitmap(visual, collage.Width, collage.Height, IsOpaque(collage));
        }

        var color = collage.Background;
        bool opaque = color.A == 255;
        var bitmap = new System.Drawing.Bitmap(collage.Width, collage.Height,
            opaque ? System.Drawing.Imaging.PixelFormat.Format24bppRgb : System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var graphics = System.Drawing.Graphics.FromImage(bitmap);
        graphics.Clear(System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B));
        return bitmap;
    }

    /// <summary>
    /// The visible part of a placed image, for an element of its own in the editor
    /// </summary>
    /// <param name="placed">the image with its placeholder</param>
    /// <param name="collage">the collage, for the corner radius</param>
    /// <param name="bounds">where the result belongs in the collage</param>
    /// <returns>Bitmap with alpha where the shape or the edges need it, else 24 bits; null when nothing is visible; the caller owns it</returns>
    public static System.Drawing.Bitmap RenderElement(PlacedImage placed, CollageDefinition collage, out Int32Rect bounds)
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
        bool opaque = !HasAlpha(placed.Image.Format) && placed.Shape == CollageShape.Rectangle && collage.CornerRadius == 0 && (placed.BorderWidth == 0 || placed.BorderColor.A == 255) && visible.X == left && visible.Y == top && visible.Right == right && visible.Bottom == bottom;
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
        var shape = CollageShapes.Create(placed.Shape, visible, CollageGeometry.ClampRadius(collage.CornerRadius, visible));
        context.PushClip(shape);
        if (IsUnscaled(image, destination))
        {
            // Drawn in its own size on whole pixels (e.g. "1:1"): copying the pixels gives the same result as resampling them, much faster
            var group = new DrawingGroup();
            RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.NearestNeighbor);
            using (var groupContext = group.Open())
            {
                groupContext.DrawImage(image, destination);
            }

            context.DrawDrawing(group);
        }
        else
        {
            context.DrawImage(image, destination);
        }

        // The border lies inside the outline: a pen twice as wide on the outline, the outer half is cut by the clip
        double width = BorderWidth(placed.BorderWidth, visible);
        if (width > 0)
        {
            context.DrawGeometry(null, new Pen(new SolidColorBrush(placed.BorderColor), 2 * width), shape);
        }

        context.Pop();
    }

    /// <summary>
    /// The width of the border, at most half of the shorter side of the visible image
    /// </summary>
    internal static double BorderWidth(int borderWidth, Rect visible) => visible.IsEmpty ? 0 : Math.Max(0, Math.Min(borderWidth, Math.Min(visible.Width, visible.Height) / 2));

    /// <summary>
    /// Can the image have transparent pixels: then its element keeps the transparency (an element has no background behind it)
    /// </summary>
    internal static bool HasAlpha(PixelFormat format) =>
        format == PixelFormats.Bgra32 || format == PixelFormats.Pbgra32 || format == PixelFormats.Rgba64 || format == PixelFormats.Prgba64 ||
        format == PixelFormats.Rgba128Float || format == PixelFormats.Prgba128Float || format.ToString().StartsWith("Indexed", StringComparison.Ordinal);

    /// <summary>
    /// Is the image drawn with one pixel per pixel of the collage, on whole pixels
    /// </summary>
    internal static bool IsUnscaled(BitmapSource image, Rect destination) =>
        Math.Abs(destination.Width - image.PixelWidth) < 0.01 && Math.Abs(destination.Height - image.PixelHeight) < 0.01 &&
        Math.Abs(destination.X - Math.Round(destination.X)) < 0.01 && Math.Abs(destination.Y - Math.Round(destination.Y)) < 0.01;

    /// <summary>
    /// Render and convert straight into the GDI+ bitmap the surface uses: no copy in between (for 10000 x 10000 pixels each copy is 400 MB)
    /// </summary>
    private static System.Drawing.Bitmap ToBitmap(Visual visual, int width, int height, bool opaque)
    {
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        var target = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);
        // GDI+ and the encoders want straight alpha; no alpha at all without transparency
        var converted = new FormatConvertedBitmap(target, opaque ? PixelFormats.Bgr24 : PixelFormats.Bgra32, null, 0);
        var bitmap = new System.Drawing.Bitmap(width, height, opaque ? System.Drawing.Imaging.PixelFormat.Format24bppRgb : System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, width, height), System.Drawing.Imaging.ImageLockMode.WriteOnly, bitmap.PixelFormat);
        try
        {
            converted.CopyPixels(Int32Rect.Empty, data.Scan0, checked(data.Stride * height), data.Stride);
        }
        catch
        {
            bitmap.UnlockBits(data);
            bitmap.Dispose();
            throw;
        }

        bitmap.UnlockBits(data);
        return bitmap;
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
    /// <param name="shape">the shape the visible part is cut to</param>
    public PlacedImage(Int32Rect cell, BitmapSource image, double zoom, Vector offset, int borderWidth = 0, Color borderColor = default,
        CollageShape shape = CollageShape.Rectangle)
    {
        Shape = shape;
        BorderWidth = Math.Max(0, borderWidth);
        BorderColor = borderColor;
        Cell = cell;
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Placed = CollageGeometry.PlaceImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y);
        Visible = CollageGeometry.VisibleImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y);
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

    public CollageShape Shape { get; }
}

/// <summary>
/// Everything that makes the collage: its size and look, and the placed images
/// </summary>
internal sealed class CollageDefinition
{
    /// <param name="backgroundImage">covers the collage over the background color, null for none</param>
    public CollageDefinition(int width, int height, Color background, int cornerRadius, IReadOnlyList<PlacedImage> images, BitmapSource backgroundImage = null)
    {
        BackgroundImage = backgroundImage;
        Width = Math.Max(1, Math.Min(width, CollageRenderer.MaxSide));
        Height = Math.Max(1, Math.Min(height, CollageRenderer.MaxSide));
        Background = background;
        CornerRadius = Math.Max(0, cornerRadius);
        Images = images ?? Array.Empty<PlacedImage>();
    }

    public int Width { get; }

    public int Height { get; }

    public Color Background { get; }

    public BitmapSource BackgroundImage { get; }

    public int CornerRadius { get; }

    public IReadOnlyList<PlacedImage> Images { get; }
}
