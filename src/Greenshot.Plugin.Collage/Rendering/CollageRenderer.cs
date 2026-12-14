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
    /// The largest side of a collage, larger values are cut: 16383 is the largest side WebP can save, and each copy of a bitmap this large already takes about 1 GB
    /// </summary>
    public const int MaxSide = 16383;

    /// <summary>
    /// The whole collage as one image
    /// </summary>
    /// <returns>Bitmap, 24 bits when the background is opaque, else 32 bits with alpha; the caller owns it</returns>
    public static System.Drawing.Bitmap Render(CollageDefinition collage)
    {
        if (collage == null) throw new ArgumentNullException(nameof(collage));
        var root = new ContainerVisual();
        var background = new DrawingVisual();
        using (var context = background.RenderOpen())
        {
            DrawBackground(context, collage);
            DrawTitle(context, collage);
        }

        root.Children.Add(background);
        if (collage.Shadow <= 0)
        {
            // One visual for all images: faster
            var images = new DrawingVisual();
            using (var context = images.RenderOpen())
            {
                foreach (var placed in collage.Images)
                {
                    DrawImage(context, placed, collage, 0, 0, withTexts: true);
                }
            }

            root.Children.Add(images);
        }
        else
        {
            // Every image casts its own shadow, an image over another one shadows it
            foreach (var placed in collage.Images)
            {
                var image = new DrawingVisual { Effect = CreateShadow(collage.Shadow) };
                using (var context = image.RenderOpen())
                {
                    DrawImage(context, placed, collage, 0, 0, withTexts: true);
                }

                root.Children.Add(image);
            }
        }

        return ToBitmap(root, collage.Width, collage.Height, IsOpaque(collage));
    }

    /// <summary>
    /// The shadow behind an image: soft, to the bottom right, half transparent black
    /// </summary>
    /// <param name="size">in pixels, the blur; the shadow is moved by half of it</param>
    /// <param name="direction">counterclockwise from the right in degrees, 315 is to the bottom right</param>
    internal static System.Windows.Media.Effects.DropShadowEffect CreateShadow(double size, double direction = 315)
    {
        var shadow = new System.Windows.Media.Effects.DropShadowEffect
        {
            Color = Colors.Black,
            Direction = direction,
            ShadowDepth = ShadowDepth(size),
            BlurRadius = size,
            Opacity = 0.5,
            RenderingBias = System.Windows.Media.Effects.RenderingBias.Quality,
        };
        shadow.Freeze();
        return shadow;
    }

    internal static double ShadowDepth(double size) => size / 2;

    /// <summary>
    /// How far the shadow reaches outside the image
    /// </summary>
    internal static int ShadowExtent(int size) => size <= 0 ? 0 : (int)Math.Ceiling(size + ShadowDepth(size));

    /// <summary>
    /// The background covers the collage: an opaque color, or a background image without transparency
    /// </summary>
    private static bool IsOpaque(CollageDefinition collage) =>
        collage.Background.A == 255 || (collage.BackgroundImage != null && !HasAlpha(collage.BackgroundImage.Format) && collage.Canvas == new Rect(0, 0, collage.Width, collage.Height));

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

        // The background image covers the collage as it was set, also when the result grew to fit the images
        var canvas = collage.Canvas;
        var cover = CoverRect(image.PixelWidth, image.PixelHeight, canvas.Width, canvas.Height);
        cover.Offset(canvas.X, canvas.Y);
        context.PushClip(new RectangleGeometry(canvas));
        context.DrawImage(image, cover);
        context.Pop();
    }

    /// <summary>
    /// The title in the band above the placeholders, readable on the background color (with a shadow on a background image)
    /// </summary>
    private static void DrawTitle(DrawingContext context, CollageDefinition collage)
    {
        var band = collage.TitleBand;
        if (band.IsEmpty || band.Height <= 0)
        {
            return;
        }

        var color = collage.BackgroundImage != null ? Colors.White : CollageText.TextColorOn(collage.Background);
        Color? shadow = collage.BackgroundImage != null ? Color.FromArgb(0xB0, 0, 0, 0) : null;
        CollageText.DrawCentered(context, collage.Title, band, CollageText.TitleFontSize((int)collage.Canvas.Width, (int)collage.Canvas.Height), color, true, shadow, collage.Font);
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
        var visible = placed.Outline;
        if (visible.IsEmpty)
        {
            bounds = Int32Rect.Empty;
            return null;
        }

        // A tilted image takes the space of its tilted outline
        var outline = placed.Rotation is { } rotation ? rotation.TransformBounds(visible) : visible;
        // With a shadow the element is larger than the image, the shadow is part of it
        int extent = ShadowExtent(collage.Shadow);
        int left = (int)Math.Floor(outline.X) - extent;
        int top = (int)Math.Floor(outline.Y) - extent;
        int right = (int)Math.Ceiling(outline.Right) + extent;
        int bottom = (int)Math.Ceiling(outline.Bottom) + extent;
        bounds = new Int32Rect(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
        if (bounds.Width == 0 || bounds.Height == 0)
        {
            return null;
        }

        var visual = new DrawingVisual();
        if (extent > 0)
        {
            visual.Effect = CreateShadow(collage.Shadow);
        }

        using (var context = visual.RenderOpen())
        {
            // The texts are elements of their own in the editor, on a tilted image they are tilted with it
            DrawImage(context, placed, collage, -left, -top, withTexts: placed.Rotation != null);
        }

        // Fitted images are not always on whole pixels: the edge pixels are partly transparent then, also without rounded corners
        bool opaque = extent == 0 && (placed.BlurredFill != null || !HasAlpha(placed.Image.Format)) && placed.Rotation == null && placed.Shape == CollageShape.Rectangle && collage.CornerRadius == 0 && (placed.BorderWidth == 0 || placed.BorderColor.A == 255) && visible.X == left && visible.Y == top && visible.Right == right && visible.Bottom == bottom;
        return ToBitmap(visual, bounds.Width, bounds.Height, opaque);
    }

    private static void DrawImage(DrawingContext context, PlacedImage placed, CollageDefinition collage, double offsetX, double offsetY, bool withTexts)
    {
        var destination = placed.Placed;
        // The outline: the visible part of the image, or the whole placeholder with the blurred fill around the image
        var visible = placed.Outline;
        if (visible.IsEmpty)
        {
            return;
        }

        if (placed.Rotation is { } rotation)
        {
            // Tilted around the center of its placeholder, with everything on it
            var transform = new TransformGroup();
            transform.Children.Add(rotation);
            transform.Children.Add(new TranslateTransform(offsetX, offsetY));
            context.PushTransform(transform);
            DrawImageCore(context, placed, collage, destination, visible, withTexts);
            context.Pop();
            return;
        }

        destination.Offset(offsetX, offsetY);
        visible.Offset(offsetX, offsetY);
        DrawImageCore(context, placed, collage, destination, visible, withTexts);
    }

    private static void DrawImageCore(DrawingContext context, PlacedImage placed, CollageDefinition collage, Rect destination, Rect visible, bool withTexts)
    {
        var image = placed.Image;
        double radius = CollageGeometry.ClampRadius(collage.CornerRadius, visible);
        var shape = CollageShapes.Create(placed.Shape, visible, radius);
        context.PushClip(shape);
        if (placed.BlurredFill is { } fill)
        {
            var cover = CoverRect(fill.PixelWidth, fill.PixelHeight, visible.Width, visible.Height);
            cover.Offset(visible.X, visible.Y);
            context.DrawImage(fill, cover);
        }

        if (placed.Rotation == null && IsUnscaled(image, destination))
        {
            // Drawn in its own size on whole pixels (e.g. "1:1"), not tilted: copying the pixels gives the same result as resampling them, much faster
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

        // The border lies inside the outline: a pen twice as wide on the outline, the outer half is cut by the clip.
        // Where the image touches another one and their borders don't add up, the sides have different widths: the ring is filled.
        var borders = placed.BorderWidths;
        if (!CollageBorders.IsUniform(borders))
        {
            context.DrawGeometry(new SolidColorBrush(placed.BorderColor), null, CollageBorders.Ring(shape, visible, borders, radius));
        }
        else if (borders.Left > 0)
        {
            context.DrawGeometry(null, new Pen(new SolidColorBrush(placed.BorderColor), 2 * borders.Left), shape);
        }

        // The caption is cut to the shape like the image, it lies inside the border
        if (withTexts && CollageText.HasText(placed.Caption))
        {
            var band = CollageText.CaptionBand(visible, collage.CaptionSize, borders);
            context.DrawRectangle(new SolidColorBrush(CollageText.CaptionBandColor), null, band);
            CollageText.DrawCentered(context, placed.Caption, band, CollageText.CaptionFontSize(visible, collage.CaptionSize), Colors.White, false, font: collage.Font);
        }

        context.Pop();
        if (withTexts && placed.Step > 0)
        {
            DrawStep(context, placed.Step, CollageText.StepBadge(visible), collage.Font);
        }
    }

    private static void DrawStep(DrawingContext context, int step, Rect badge, string font)
    {
        var center = new Point(badge.X + badge.Width / 2, badge.Y + badge.Height / 2);
        double ring = Math.Max(1, badge.Width / 14);
        context.DrawEllipse(new SolidColorBrush(CollageText.StepFillColor), new Pen(Brushes.White, ring), center, badge.Width / 2 - ring / 2, badge.Height / 2 - ring / 2);
        CollageText.DrawCentered(context, step.ToString(System.Globalization.CultureInfo.InvariantCulture), badge, CollageText.StepFontSize(badge), Colors.White, true, font: font);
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
        if (visual is ContainerVisual container)
        {
            foreach (var child in container.Children)
            {
                RenderOptions.SetBitmapScalingMode(child, BitmapScalingMode.HighQuality);
            }
        }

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
    /// <param name="caption">the text on the bottom of the image, null for none</param>
    /// <param name="step">the step number on the top left corner, 0 for none</param>
    /// <param name="blurredFill">fills the space around the image in its placeholder, null for none</param>
    /// <param name="angle">tilted clockwise around the center of the placeholder in degrees (free layout)</param>
    public PlacedImage(Int32Rect cell, BitmapSource image, double zoom, Vector offset, int borderWidth = 0, Color borderColor = default,
        CollageShape shape = CollageShape.Rectangle, string caption = null, int step = 0, BitmapSource blurredFill = null, double angle = 0)
    {
        Angle = Layouts.CollageFrame.NormalizeAngle(angle);
        if (Math.Abs(Angle) > 0.001)
        {
            var rotation = new RotateTransform(Angle, cell.X + cell.Width / 2d, cell.Y + cell.Height / 2d);
            rotation.Freeze();
            Rotation = rotation;
        }

        BlurredFill = blurredFill;
        Caption = caption;
        Step = Math.Max(0, step);
        Shape = shape;
        BorderWidth = Math.Max(0, borderWidth);
        BorderColor = borderColor;
        Cell = cell;
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Placed = CollageGeometry.PlaceImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y);
        Visible = CollageGeometry.VisibleImage(cell, image.PixelWidth, image.PixelHeight, zoom, offset.X, offset.Y);
    }

    public Int32Rect Cell { get; }

    /// <summary>
    /// Tilted clockwise in degrees, 0 for not tilted
    /// </summary>
    public double Angle { get; }

    /// <summary>
    /// The tilt around the center of the placeholder, null when not tilted
    /// </summary>
    public RotateTransform Rotation { get; }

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

    /// <summary>
    /// The sides where the image touches another one and draws only half of its border (adjacent borders don't add up)
    /// </summary>
    public CollageSides SharedSides { get; internal set; }

    /// <summary>
    /// The border on every side of the outline: half on a shared side, only on a rectangle which isn't tilted
    /// </summary>
    public Thickness BorderWidths => CollageBorders.Widths(BorderWidth, Outline, Rotation == null && Shape == CollageShape.Rectangle ? SharedSides : CollageSides.None);

    public Color BorderColor { get; }

    public CollageShape Shape { get; }

    public string Caption { get; }

    public int Step { get; }

    /// <summary>
    /// Fills the space around the image in its placeholder, null for the background
    /// </summary>
    public BitmapSource BlurredFill { get; }

    /// <summary>
    /// What is drawn and cut to the shape: the visible part of the image, with the blurred fill the whole placeholder
    /// </summary>
    public Rect Outline => BlurredFill != null && Cell.Width > 0 && Cell.Height > 0 ? new Rect(Cell.X, Cell.Y, Cell.Width, Cell.Height) : Visible;
}

/// <summary>
/// Everything that makes the collage: its size and look, and the placed images
/// </summary>
internal sealed class CollageDefinition
{
    /// <param name="backgroundImage">covers the collage over the background color, null for none</param>
    /// <param name="title">the title above the placeholders, null for none</param>
    /// <param name="font">the font of the texts, null for the default one</param>
    /// <param name="captionSize">the caption size in percent</param>
    /// <param name="canvas">where the collage as it was set is in the result (larger when it grows to fit the images); null for all of it.
    /// The background image and the title stay in it.</param>
    public CollageDefinition(int width, int height, Color background, int cornerRadius, IReadOnlyList<PlacedImage> images, BitmapSource backgroundImage = null,
        string title = null, int shadow = 0, string font = null, int captionSize = 100, Rect? canvas = null)
    {
        Font = string.IsNullOrWhiteSpace(font) ? CollageText.DefaultFontName : font;
        CaptionSize = captionSize;
        Title = title;
        Shadow = Math.Max(0, shadow);
        BackgroundImage = backgroundImage;
        Width = Math.Max(1, Math.Min(width, CollageRenderer.MaxSide));
        Height = Math.Max(1, Math.Min(height, CollageRenderer.MaxSide));
        Background = background;
        CornerRadius = Math.Max(0, cornerRadius);
        Images = images ?? Array.Empty<PlacedImage>();
        Canvas = canvas ?? new Rect(0, 0, Width, Height);
    }

    public string Font { get; }

    public int CaptionSize { get; }

    /// <summary>
    /// The collage as it was set, in the result: the background image covers it, the title is on its top
    /// </summary>
    public Rect Canvas { get; }

    public int Width { get; }

    public int Height { get; }

    public Color Background { get; }

    public BitmapSource BackgroundImage { get; }

    public int CornerRadius { get; }

    public IReadOnlyList<PlacedImage> Images { get; }

    public string Title { get; }

    /// <summary>
    /// The size of the shadow behind every image in pixels, 0 for none
    /// </summary>
    public int Shadow { get; }

    /// <summary>
    /// Where the title is: the full width, above the placeholders; empty without a title
    /// </summary>
    public Rect TitleBand => CollageText.HasText(Title)
        ? new Rect(Canvas.X, Canvas.Y, Canvas.Width, CollageText.TitleHeight(Title, (int)Canvas.Width, (int)Canvas.Height))
        : Rect.Empty;
}
