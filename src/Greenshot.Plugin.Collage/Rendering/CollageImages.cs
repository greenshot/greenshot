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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Core.FileFormatHandlers;
using Greenshot.Base.Interfaces;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// An image of the collage: the image itself, for the result, and a smaller preview for the window
/// </summary>
internal sealed class CollageImageData
{
    public CollageImageData(string name, BitmapSource image, BitmapSource preview)
    {
        Name = name;
        Image = image ?? throw new ArgumentNullException(nameof(image));
        Preview = preview ?? image;
    }

    public string Name { get; }

    /// <summary>
    /// The file the image was read from or saved to, null for an image which only is in the window (a capture, a pasted or dropped image)
    /// </summary>
    public string FilePath { get; set; }

    /// <summary>
    /// The file in which the image is kept with the collage (a saved or opened collage), null when there is none
    /// </summary>
    public string CollageFilePath { get; set; }

    /// <summary>
    /// The image is in a file: closing the window doesn't lose it
    /// </summary>
    public bool IsKept => FilePath != null || CollageFilePath != null;

    /// <summary>
    /// The file as it was read from a collage, with its extension (e.g. ".png"): saved again as it is; null when it wasn't read from one
    /// </summary>
    public byte[] Encoded { get; set; }

    public string EncodedExtension { get; set; }

    /// <summary>
    /// The image in its own size, frozen
    /// </summary>
    public BitmapSource Image { get; }

    /// <summary>
    /// The image for the window, at most <see cref="CollageImages.PreviewSize"/> pixels on its longer side, frozen
    /// </summary>
    public BitmapSource Preview { get; }

    // Only previews are kept: they are drawn again and again. The image in its own size is only needed to make the collage, a copy of it
    // for every effect and turn would keep many large bitmaps for the whole session.
    private readonly Dictionary<CollageEffect, BitmapSource> _previewWithEffect = new();

    /// <summary>
    /// The image or its preview with an effect; the preview is made once and kept. On the UI thread.
    /// </summary>
    public BitmapSource WithEffect(CollageEffect effect, bool preview)
    {
        var image = preview ? Preview : Image;
        if (effect == CollageEffect.None)
        {
            return image;
        }

        if (!preview)
        {
            return CollageEffects.Apply(image, effect);
        }

        if (!_previewWithEffect.TryGetValue(effect, out var result))
        {
            result = CollageEffects.Apply(image, effect);
            _previewWithEffect[effect] = result;
        }

        return result;
    }

    private readonly Dictionary<(CollageEffect Effect, int Rotation), BitmapSource> _blurred = new();

    /// <summary>
    /// A small, blurred and slightly darker copy of the image with the effect and rotation, for the space around it in its placeholder:
    /// drawn large it is a soft blur. Made once and kept. On the UI thread.
    /// </summary>
    public BitmapSource BlurredFill(CollageEffect effect, int rotation)
    {
        rotation = CollageImages.NormalizeRotation(rotation);
        if (!_blurred.TryGetValue((effect, rotation), out var result))
        {
            result = CollageImages.Blur(Transformed(effect, rotation, preview: true));
            _blurred[(effect, rotation)] = result;
        }

        return result;
    }

    private readonly Dictionary<(CollageEffect Effect, int Rotation), BitmapSource> _previewTransformed = new();

    /// <summary>
    /// The image or its preview with an effect, turned clockwise by 0, 90, 180 or 270 degrees; the preview is made once and kept.
    /// On the UI thread.
    /// </summary>
    public BitmapSource Transformed(CollageEffect effect, int rotation, bool preview)
    {
        rotation = CollageImages.NormalizeRotation(rotation);
        if (rotation == 0)
        {
            return WithEffect(effect, preview);
        }

        if (!preview)
        {
            return Turn(WithEffect(effect, preview: false), rotation);
        }

        if (!_previewTransformed.TryGetValue((effect, rotation), out var result))
        {
            result = Turn(WithEffect(effect, preview: true), rotation);
            _previewTransformed[(effect, rotation)] = result;
        }

        return result;
    }

    /// <summary>
    /// A real bitmap: a TransformedBitmap would turn the pixels again every time it is drawn
    /// </summary>
    private static BitmapSource Turn(BitmapSource image, int rotation)
    {
        var turned = new WriteableBitmap(new TransformedBitmap(image, new System.Windows.Media.RotateTransform(rotation)));
        turned.Freeze();
        return turned;
    }
}

/// <summary>
/// Reads the images of the collage with the file format handlers of Greenshot, so every format Greenshot opens can be used.
/// Thread safe: the results are frozen, files are read on the thread pool.
/// </summary>
internal static class CollageImages
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(CollageImages));

    /// <summary>
    /// The longer side of the preview: sharp enough for a large collage window, small enough to draw fast
    /// </summary>
    public const int PreviewSize = 640;

    /// <summary>
    /// 0, 90, 180 or 270 for any number of quarter turns, also negative ones
    /// </summary>
    public static int NormalizeRotation(int rotation) => ((rotation / 90 % 4) + 4) % 4 * 90;

    /// <summary>
    /// The extensions of the image files which can be added, e.g. ".png"
    /// </summary>
    public static IReadOnlyCollection<string> SupportedExtensions() =>
        SimpleServiceProvider.Current.GetAllInstances<IFileFormatHandler>().ExtensionsFor(FileFormatHandlerActions.LoadFromStream).ToList();

    /// <summary>
    /// Read an image file
    /// </summary>
    /// <returns>the image, null when the file has no image Greenshot can read</returns>
    public static CollageImageData FromFile(string path)
    {
        // Read at once, then decoded from memory: a file which is only in the cloud (e.g. OneDrive) is downloaded once, and the log
        // tells reading and decoding apart
        var watch = System.Diagnostics.Stopwatch.StartNew();
        byte[] bytes = File.ReadAllBytes(path);
        long read = watch.ElapsedMilliseconds;
        using var image = ImageIO.FromStream(new MemoryStream(bytes, writable: false), Path.GetExtension(path));
        var result = image == null ? null : FromImage(image, Path.GetFileNameWithoutExtension(path));
        Log.InfoFormat("Collage: read {0} ({1} bytes) in {2} ms, decoded and prepared in {3} ms", path, bytes.Length, read, watch.ElapsedMilliseconds - read);
        if (result != null)
        {
            result.FilePath = path;
        }

        return result;
    }

    /// <summary>
    /// The file is only a placeholder of a file in the cloud (e.g. OneDrive "online only"): reading it downloads it first
    /// </summary>
    public static bool IsOnlyInTheCloud(string path)
    {
        const FileAttributes recallOnDataAccess = (FileAttributes)0x400000;
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & (recallOnDataAccess | FileAttributes.Offline)) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Read an image from the bytes of a file, e.g. from a saved collage
    /// </summary>
    /// <param name="bytes">the file</param>
    /// <param name="extension">the extension of the file, e.g. ".png", it helps to find the format</param>
    /// <param name="name">the name of the image</param>
    /// <returns>the image, null when the bytes have no image Greenshot can read</returns>
    public static CollageImageData FromBytes(byte[] bytes, string extension, string name)
    {
        // FromStream disposes the stream
        using var image = ImageIO.FromStream(new MemoryStream(bytes, writable: false), extension);
        var result = image == null ? null : FromImage(image, name);
        if (result != null)
        {
            result.Encoded = bytes;
            result.EncodedExtension = extension;
        }

        return result;
    }

    /// <summary>
    /// The longer side of the blurred fill: drawn large it gives a soft blur
    /// </summary>
    private const int BlurSize = 32;

    /// <summary>
    /// A small blurred, slightly darker copy of the image, frozen
    /// </summary>
    internal static BitmapSource Blur(BitmapSource image)
    {
        double factor = Math.Min(1, BlurSize / (double)Math.Max(image.PixelWidth, image.PixelHeight));
        BitmapSource small = factor < 1 ? new TransformedBitmap(image, new System.Windows.Media.ScaleTransform(factor, factor)) : image;
        var converted = new FormatConvertedBitmap(small, System.Windows.Media.PixelFormats.Bgra32, null, 0);
        int width = converted.PixelWidth;
        int height = converted.PixelHeight;
        var pixels = new byte[width * height * 4];
        converted.CopyPixels(pixels, width * 4, 0);
        // Three box blurs are close to a gaussian blur
        for (int pass = 0; pass < 3; pass++)
        {
            pixels = BoxBlur(pixels, width, height, 2, horizontal: true);
            pixels = BoxBlur(pixels, width, height, 2, horizontal: false);
        }

        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = (byte)(pixels[i] * 0.85);
            pixels[i + 1] = (byte)(pixels[i + 1] * 0.85);
            pixels[i + 2] = (byte)(pixels[i + 2] * 0.85);
            // Opaque: the blur fills the space
            pixels[i + 3] = 255;
        }

        var result = BitmapSource.Create(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, pixels, width * 4);
        result.Freeze();
        return result;
    }

    private static byte[] BoxBlur(byte[] source, int width, int height, int radius, bool horizontal)
    {
        var target = new byte[source.Length];
        int length = horizontal ? width : height;
        int lines = horizontal ? height : width;
        for (int line = 0; line < lines; line++)
        {
            for (int position = 0; position < length; position++)
            {
                int b = 0, g = 0, r = 0, count = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    // The edge pixels repeat
                    int p = Math.Max(0, Math.Min(length - 1, position + k));
                    int index = horizontal ? (line * width + p) * 4 : (p * width + line) * 4;
                    b += source[index];
                    g += source[index + 1];
                    r += source[index + 2];
                    count++;
                }

                int targetIndex = horizontal ? (line * width + position) * 4 : (position * width + line) * 4;
                target[targetIndex] = (byte)(b / count);
                target[targetIndex + 1] = (byte)(g / count);
                target[targetIndex + 2] = (byte)(r / count);
                target[targetIndex + 3] = 255;
            }
        }

        return target;
    }

    /// <summary>
    /// The image as PNG file, e.g. for a capture which has no file
    /// </summary>
    public static byte[] EncodePng(BitmapSource image)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    /// <summary>
    /// Copy an image, the caller keeps and disposes it
    /// </summary>
    public static CollageImageData FromImage(Image image, string name)
    {
        if (image == null || image.Width == 0 || image.Height == 0)
        {
            return null;
        }

        var full = image.ToBitmapSource() ?? throw new InvalidDataException($"The image {name} can't be converted");
        return new CollageImageData(name, full, CreatePreview(image));
    }

    private static BitmapSource CreatePreview(Image image)
    {
        double factor = Math.Min(PreviewSize / (double)image.Width, PreviewSize / (double)image.Height);
        if (factor >= 1)
        {
            return null;
        }

        int width = Math.Max(1, (int)Math.Round(image.Width * factor));
        int height = Math.Max(1, (int)Math.Round(image.Height * factor));
        using var preview = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(preview))
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingMode = CompositingMode.SourceCopy;
            using var attributes = new ImageAttributes();
            // No half transparent border from the pixels outside the image
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            graphics.DrawImage(image, new Rectangle(0, 0, width, height), 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
        }

        preview.SetResolution(96, 96);
        return preview.ToBitmapSource();
    }
}
