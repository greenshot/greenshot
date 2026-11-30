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

    private readonly Dictionary<(CollageEffect Effect, bool Preview), BitmapSource> _withEffect = new();

    /// <summary>
    /// The image or its preview with an effect, made once and kept. On the UI thread.
    /// </summary>
    public BitmapSource WithEffect(CollageEffect effect, bool preview)
    {
        var image = preview ? Preview : Image;
        if (effect == CollageEffect.None)
        {
            return image;
        }

        if (!_withEffect.TryGetValue((effect, preview), out var result))
        {
            result = CollageEffects.Apply(image, effect);
            _withEffect[(effect, preview)] = result;
        }

        return result;
    }

    private readonly Dictionary<(CollageEffect Effect, int Rotation, bool Preview), BitmapSource> _rotated = new();

    /// <summary>
    /// The image or its preview with an effect, turned clockwise by 0, 90, 180 or 270 degrees; made once and kept. On the UI thread.
    /// </summary>
    public BitmapSource Transformed(CollageEffect effect, int rotation, bool preview)
    {
        var image = WithEffect(effect, preview);
        rotation = CollageImages.NormalizeRotation(rotation);
        if (rotation == 0)
        {
            return image;
        }

        if (!_rotated.TryGetValue((effect, rotation, preview), out var result))
        {
            // A real bitmap: the TransformedBitmap would turn the pixels again every time it is drawn
            var turned = new WriteableBitmap(new TransformedBitmap(image, new System.Windows.Media.RotateTransform(rotation)));
            turned.Freeze();
            result = turned;
            _rotated[(effect, rotation, preview)] = result;
        }

        return result;
    }
}

/// <summary>
/// Reads the images of the collage with the file format handlers of Greenshot, so every format Greenshot opens can be used.
/// Thread safe: the results are frozen, files are read on the thread pool.
/// </summary>
internal static class CollageImages
{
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
        using var image = ImageIO.LoadImage(path);
        var result = image == null ? null : FromImage(image, Path.GetFileNameWithoutExtension(path));
        if (result != null)
        {
            result.FilePath = path;
        }

        return result;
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
