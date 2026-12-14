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
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// An effect on the image of a placeholder. Stored as name: never rename a value.
/// </summary>
public enum CollageEffect
{
    None,
    Grayscale,
    Sepia
}

/// <summary>
/// Applies the effects to images, pixel by pixel. Thread safe, the results are frozen.
/// </summary>
internal static class CollageEffects
{
    /// <summary>
    /// The image with the effect, the image itself for none
    /// </summary>
    /// <returns>frozen BitmapSource: Bgra32 when the image can have transparency (it is kept), else Bgr32</returns>
    public static BitmapSource Apply(BitmapSource image, CollageEffect effect)
    {
        if (image == null || effect == CollageEffect.None)
        {
            return image;
        }

        var source = image.Format == PixelFormats.Bgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        int width = source.PixelWidth;
        int height = source.PixelHeight;
        int stride = width * 4;
        var pixels = new byte[stride * height];
        source.CopyPixels(pixels, stride, 0);
        for (int i = 0; i < pixels.Length; i += 4)
        {
            Transform(effect, ref pixels[i], ref pixels[i + 1], ref pixels[i + 2]);
        }

        // Bgr32 has the same layout, its fourth byte is ignored: an opaque image stays opaque, e.g. as element in the editor
        var format = CollageRenderer.HasAlpha(image.Format) ? PixelFormats.Bgra32 : PixelFormats.Bgr32;
        var result = BitmapSource.Create(width, height, image.DpiX, image.DpiY, format, null, pixels, stride);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// One pixel, the channels in the order of Bgra32
    /// </summary>
    internal static void Transform(CollageEffect effect, ref byte blue, ref byte green, ref byte red)
    {
        switch (effect)
        {
            case CollageEffect.Grayscale:
                // The weights of Rec. 709 on the stored (gamma) values: fast, close enough for a collage
                byte gray = ToByte(0.2126 * red + 0.7152 * green + 0.0722 * blue);
                red = green = blue = gray;
                break;
            case CollageEffect.Sepia:
                // The commonly used sepia matrix
                double r = red, g = green, b = blue;
                red = ToByte(0.393 * r + 0.769 * g + 0.189 * b);
                green = ToByte(0.349 * r + 0.686 * g + 0.168 * b);
                blue = ToByte(0.272 * r + 0.534 * g + 0.131 * b);
                break;
        }
    }

    private static byte ToByte(double value) => (byte)Math.Max(0, Math.Min(255, Math.Round(value)));
}
