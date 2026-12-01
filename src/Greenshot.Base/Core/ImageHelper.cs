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
using System.Buffers;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Gdi32;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Effects;
using Greenshot.ImageSharpDrawing;
using log4net;
using SixLabors.ImageSharp.PixelFormats;
using Brush = System.Drawing.Brush;
using Color = System.Drawing.Color;
using Matrix = System.Drawing.Drawing2D.Matrix;
using Pen = System.Drawing.Pen;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// Description of ImageHelper.
    /// </summary>
    public static class ImageHelper
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(ImageHelper));

        /// <summary>
        /// Create a Thumbnail
        /// </summary>
        /// <param name="image"></param>
        /// <param name="thumbWidth"></param>
        /// <param name="thumbHeight"></param>
        /// <param name="maxWidth"></param>
        /// <param name="maxHeight"></param>
        /// <returns></returns>
        public static Image CreateThumbnail(Image image, int thumbWidth, int thumbHeight, int maxWidth = -1, int maxHeight = -1)
        {
            int srcWidth = image.Width;
            int srcHeight = image.Height;
            if (thumbHeight < 0)
            {
                thumbHeight = (int) (thumbWidth * (srcHeight / (float) srcWidth));
            }

            if (thumbWidth < 0)
            {
                thumbWidth = (int) (thumbHeight * (srcWidth / (float) srcHeight));
            }

            if (maxWidth > 0 && thumbWidth > maxWidth)
            {
                thumbWidth = Math.Min(thumbWidth, maxWidth);
                thumbHeight = (int) (thumbWidth * (srcHeight / (float) srcWidth));
            }

            if (maxHeight > 0 && thumbHeight > maxHeight)
            {
                thumbHeight = Math.Min(thumbHeight, maxHeight);
                thumbWidth = (int) (thumbHeight * (srcWidth / (float) srcHeight));
            }

            Bitmap bmp = new Bitmap(thumbWidth, thumbHeight);
            using (Graphics graphics = Graphics.FromImage(bmp))
            {
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                NativeRect rectDestination = new NativeRect(0, 0, thumbWidth, thumbHeight);
                graphics.DrawImage(image, rectDestination, 0, 0, srcWidth, srcHeight, GraphicsUnit.Pixel);
            }

            return bmp;
        }

        /// <summary>
        /// Crops the image to the specified NativeRect
        /// </summary>
        /// <param name="image">Image to crop</param>
        /// <param name="cropNativeRect">NativeRect with bitmap coordinates, will be "intersected" to the bitmap</param>
        public static bool Crop(ref Image image, ref NativeRect cropNativeRect)
        {
            if (image is Bitmap && (image.Width * image.Height > 0))
            {
                cropNativeRect = cropNativeRect.Intersect(new NativeRect(0, 0, image.Width, image.Height));
                if (cropNativeRect.Width != 0 || cropNativeRect.Height != 0)
                {
                    Image returnImage = CloneArea(image, cropNativeRect, PixelFormat.DontCare);
                    image.Dispose();
                    image = returnImage;
                    return true;
                }
            }

            Log.Warn("Can't crop a null/zero size image!");
            return false;
        }

        /// <summary>
        /// Find the content in the area: every pixel which differs more than cropDifference from the reference color.
        /// With cropDifference 0 only the exact reference color is cropped away.
        /// </summary>
        /// <param name="pixels">BitmapPixelAccessor</param>
        /// <param name="referenceColor">Bgra32 with the color to crop away</param>
        /// <param name="cropDifference">int, the allowed difference per channel (average of R, G and B)</param>
        /// <param name="area">NativeRect with the area to scan in</param>
        /// <returns>NativeRect with the content, empty if there is nothing to crop</returns>
        private static NativeRect FindAutoCropNativeRect(BitmapPixelAccessor<Bgra32> pixels, Bgra32 referenceColor, int cropDifference, NativeRect area)
        {
            int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
            for (int y = area.Top; y < area.Bottom; y++)
            {
                var row = pixels.GetRowSpan(y);
                for (int x = area.Left; x < area.Right; x++)
                {
                    Bgra32 color = row[x];
                    int difference = (Math.Abs(color.R - referenceColor.R) + Math.Abs(color.G - referenceColor.G) + Math.Abs(color.B - referenceColor.B)) / 3;
                    if (difference <= cropDifference && Math.Abs(color.A - referenceColor.A) <= cropDifference)
                    {
                        continue;
                    }

                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    top = Math.Min(top, y);
                    bottom = Math.Max(bottom, y);
                }
            }

            if (left == int.MaxValue)
            {
                // Only the reference color
                return NativeRect.Empty;
            }

            var content = new NativeRect(left, top, right - left + 1, bottom - top + 1);
            return content == area ? NativeRect.Empty : content;
        }

        /// <summary>
        /// Get the content of the image, cropping away the color of one of the corners (the one which crops the least)
        /// </summary>
        /// <param name="image">Image</param>
        /// <param name="cropDifference">int, 0 crops only the exact color of the corner</param>
        /// <param name="area">NativeRect with optional area</param>
        /// <returns>NativeRect, empty if there is nothing to crop</returns>
        public static NativeRect FindAutoCropRectangle(Image image, int cropDifference, NativeRect? area = null)
        {
            var scanArea = area ?? new NativeRect(0, 0, image.Width, image.Height);
            NativeRect cropNativeRect = NativeRect.Empty;
            BitmapPixels.ProcessPixelRows<Bgra32>((Bitmap) image, pixels =>
            {
                var top = pixels.GetRowSpan(scanArea.Top);
                var bottom = pixels.GetRowSpan(scanArea.Bottom - 1);
                Bgra32[] corners = { top[scanArea.Left], top[scanArea.Right - 1], bottom[scanArea.Left], bottom[scanArea.Right - 1] };
                // Corners with the same color give the same result
                foreach (var corner in corners.Distinct())
                {
                    var currentNativeRect = FindAutoCropNativeRect(pixels, corner, cropDifference, scanArea);
                    if (currentNativeRect.Width * currentNativeRect.Height > cropNativeRect.Width * cropNativeRect.Height)
                    {
                        cropNativeRect = currentNativeRect;
                    }
                }
            }, ImageLockMode.ReadOnly);

            return cropNativeRect;
        }

        /// <summary>
        /// Apply the effect to the bitmap
        /// </summary>
        /// <param name="sourceImage">Bitmap</param>
        /// <param name="effect">IEffect</param>
        /// <param name="matrix">Matrix</param>
        /// <returns>Bitmap</returns>
        public static Image ApplyEffect(Image sourceImage, IEffect effect, Matrix matrix)
        {
            var effects = new List<IEffect>
            {
                effect
            };
            return ApplyEffects(sourceImage, effects, matrix);
        }

        /// <summary>
        /// Apply the effects in the supplied order to the bitmap
        /// </summary>
        /// <param name="sourceImage">Bitmap</param>
        /// <param name="effects">List of IEffect</param>
        /// <param name="matrix"></param>
        /// <returns>Bitmap</returns>
        public static Image ApplyEffects(Image sourceImage, IEnumerable<IEffect> effects, Matrix matrix)
        {
            var currentImage = sourceImage;
            bool disposeImage = false;
            foreach (var effect in effects)
            {
                var tmpImage = effect.Apply(currentImage, matrix);
                if (tmpImage != null)
                {
                    if (disposeImage)
                    {
                        currentImage.Dispose();
                    }

                    currentImage = tmpImage;
                    // Make sure the "new" image is disposed
                    disposeImage = true;
                }
            }

            return currentImage;
        }

        /// <summary>
        /// Helper method for the tornedge
        /// </summary>
        /// <param name="path">Path to draw to</param>
        /// <param name="points">Points for the lines to draw</param>
        private static void DrawLines(GraphicsPath path, List<NativePoint> points)
        {
            path.AddLine(points[0], points[1]);
            for (int i = 0; i < points.Count - 1; i++)
            {
                path.AddLine(points[i], points[i + 1]);
            }
        }

        /// <summary>
        /// The outline of what stays of an image with torn edges (see CreateTornEdge): the same seed gives the same teeth, e.g. for the HDR image
        /// </summary>
        /// <param name="width">The width of the image</param>
        /// <param name="height">The height of the image</param>
        /// <param name="toothHeight">How large (height) is each tooth</param>
        /// <param name="horizontalToothRange">How wide is a horizontal tooth</param>
        /// <param name="verticalToothRange">How wide is a vertical tooth</param>
        /// <param name="edges">Which edges are torn, clockwise: 0=top,1=right,2=bottom,3=left</param>
        /// <param name="seed">The seed of the teeth, null for random ones</param>
        public static List<NativePoint> CreateTornEdgeOutline(int width, int height, int toothHeight, int horizontalToothRange, int verticalToothRange, bool[] edges, int? seed = null)
        {
            Random random = seed.HasValue ? new Random(seed.Value) : new Random();
            int horizontalRegions = (int) Math.Round((float) width / horizontalToothRange);
            int verticalRegions = (int) Math.Round((float) height / verticalToothRange);

            var topLeft = new NativePoint(0, 0);
            var topRight = new NativePoint(width, 0);
            var bottomLeft = new NativePoint(0, height);
            var bottomRight = new NativePoint(width, height);

            var points = new List<NativePoint>();

            if (edges[0])
            {
                // calculate starting point only if the left edge is torn
                if (!edges[3])
                {
                    points.Add(topLeft);
                }
                else
                {
                    points.Add(new NativePoint(random.Next(1, toothHeight), random.Next(1, toothHeight)));
                }

                for (int i = 1; i < horizontalRegions - 1; i++)
                {
                    points.Add(new NativePoint(i * horizontalToothRange, random.Next(1, toothHeight)));
                }

                points.Add(new NativePoint(width - random.Next(1, toothHeight), random.Next(1, toothHeight)));
            }
            else
            {
                // set start & endpoint to be the default "whole-line"
                points.Add(topLeft);
                points.Add(topRight);
            }

            // Right
            if (edges[1])
            {
                for (int i = 1; i < verticalRegions - 1; i++)
                {
                    points.Add(new NativePoint(width - random.Next(1, toothHeight), i * verticalToothRange));
                }

                points.Add(new NativePoint(width - random.Next(1, toothHeight), height - random.Next(1, toothHeight)));
            }
            else
            {
                // correct previous ending point
                points[points.Count - 1] = topRight;
                // set endpoint to be the default "whole-line"
                points.Add(bottomRight);
            }

            // Bottom
            if (edges[2])
            {
                for (int i = 1; i < horizontalRegions - 1; i++)
                {
                    points.Add(new NativePoint(width - i * horizontalToothRange, height - random.Next(1, toothHeight)));
                }

                points.Add(new NativePoint(random.Next(1, toothHeight), height - random.Next(1, toothHeight)));
            }
            else
            {
                // correct previous ending point
                points[points.Count - 1] = bottomRight;
                // set endpoint to be the default "whole-line"
                points.Add(bottomLeft);
            }

            // Left
            if (edges[3])
            {
                // One fewer as the end point is the starting point
                for (int i = 1; i < verticalRegions - 1; i++)
                {
                    points.Add(new NativePoint(random.Next(1, toothHeight), points[points.Count - 1].Y - verticalToothRange));
                }
            }
            else
            {
                // correct previous ending point
                points[points.Count - 1] = bottomLeft;
                // set endpoint to be the default "whole-line"
                points.Add(topLeft);
            }

            // End point always is the starting point
            points[points.Count - 1] = points[0];
            return points;
        }

        /// <summary>
        /// Make the picture look like it's torn
        /// </summary>
        /// <param name="sourceImage">Bitmap to make torn edge off</param>
        /// <param name="toothHeight">How large (height) is each tooth</param>
        /// <param name="horizontalToothRange">How wide is a horizontal tooth</param>
        /// <param name="verticalToothRange">How wide is a vertical tooth</param>
        /// <param name="edges">bool[] with information on if the edge needs torn or not. Order is clockwise: 0=top,1=right,2=bottom,3=left</param>
        /// <returns>Changed bitmap</returns>
        public static Image CreateTornEdge(Image sourceImage, int toothHeight, int horizontalToothRange, int verticalToothRange, bool[] edges, int? seed = null)
        {
            Image returnImage = CreateEmpty(sourceImage.Width, sourceImage.Height, PixelFormat.Format32bppArgb, Color.Empty, sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
            using (var path = new GraphicsPath())
            {
                var points = CreateTornEdgeOutline(sourceImage.Width, sourceImage.Height, toothHeight, horizontalToothRange, verticalToothRange, edges, seed);

                DrawLines(path, points);

                path.CloseFigure();

                // Draw the created figure with the original image by using a TextureBrush so we have anti-aliasing
                using Graphics graphics = Graphics.FromImage(returnImage);
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using Brush brush = new TextureBrush(sourceImage);
                // Important note: If the target wouldn't be at 0,0 we need to translate-transform!!
                graphics.FillPath(brush, path);
            }

            return returnImage;
        }

        /// <summary>
        /// Apply BoxBlur to the destinationBitmap
        /// </summary>
        /// <param name="destinationBitmap">Bitmap to blur, with alpha it should be Format32bppPArgb (otherwise the color of transparent pixels bleeds into the visible ones)</param>
        /// <param name="range">Must be ODD!</param>
        public static void ApplyBoxBlur(Bitmap destinationBitmap, int range)
        {
            // Range must be odd!
            if ((range & 1) == 0)
            {
                range++;
            }

            if (range <= 1)
            {
                return;
            }

            // Box blurs are frequently used to approximate a Gaussian blur.
            // By the central limit theorem, if applied 3 times on the same image, a box blur approximates the Gaussian kernel to within about 3%, yielding the same result as a quadratic convolution kernel.
            // This might be true, but the GDI+ BlurEffect doesn't look the same, a 2x blur is more similar and we only make 2x Box-Blur.
            // (Might also be a mistake in our blur, but for now it looks great)
            // Every byte of a pixel is blurred, that keeps the inner loops free of a loop over the channels.
            if (destinationBitmap.PixelFormat == PixelFormat.Format24bppRgb)
            {
                BitmapPixels.ProcessPixelRows<Bgr24>(destinationBitmap, pixels => BoxBlur(pixels, 3, range));
            }
            else
            {
                BitmapPixels.ProcessPixelRows<Bgra32>(destinationBitmap, pixels => BoxBlur(pixels, 4, range));
            }
        }

        private static void BoxBlur<TPixel>(BitmapPixelAccessor<TPixel> pixels, int bytesPerPixel, int range) where TPixel : unmanaged
        {
            BoxBlurHorizontal(pixels, bytesPerPixel, range);
            BoxBlurVertical(pixels, bytesPerPixel, range);
            BoxBlurHorizontal(pixels, bytesPerPixel, range);
            BoxBlurVertical(pixels, bytesPerPixel, range);
        }

        /// <summary>
        /// Horizontal box blur pass: every byte becomes the average of the same byte of the pixels within range / 2 left and right of it
        /// (only those inside the row). The row is copied first, so the sliding sums use the original values; the bytes of a pixel are done one after the other.
        /// </summary>
        private static void BoxBlurHorizontal<TPixel>(BitmapPixelAccessor<TPixel> pixels, int bytesPerPixel, int range) where TPixel : unmanaged
        {
            int halfRange = range / 2;
            int width = pixels.Width;
            int height = pixels.Height;
            int rowBytes = width * bytesPerPixel;
            byte[] original = ArrayPool<byte>.Shared.Rent(rowBytes);
            try
            {
                for (int y = 0; y < height; y++)
                {
                    var row = MemoryMarshal.AsBytes(pixels.GetRowSpan(y));
                    row.CopyTo(original);
                    for (int channel = 0; channel < bytesPerPixel; channel++)
                    {
                        int sum = 0;
                        int hits = 0;
                        for (int x = -halfRange; x < width; x++)
                        {
                            int oldPixel = x - halfRange - 1;
                            if (oldPixel >= 0)
                            {
                                sum -= original[oldPixel * bytesPerPixel + channel];
                                hits--;
                            }

                            int newPixel = x + halfRange;
                            if (newPixel < width)
                            {
                                sum += original[newPixel * bytesPerPixel + channel];
                                hits++;
                            }

                            if (x >= 0)
                            {
                                row[x * bytesPerPixel + channel] = (byte)(sum / hits);
                            }
                        }
                    }
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(original);
            }
        }

        /// <summary>
        /// Vertical box blur pass, like <see cref="BoxBlurHorizontal"/> but with rows: it sweeps the rows in memory order with a sum per byte of a row,
        /// instead of walking down every column. A row is written as soon as its average is known, so the last range / 2 + 1 original rows
        /// are kept in a ring buffer for subtracting them from the sums later.
        /// </summary>
        private static void BoxBlurVertical<TPixel>(BitmapPixelAccessor<TPixel> pixels, int bytesPerPixel, int range) where TPixel : unmanaged
        {
            int halfRange = range / 2;
            int height = pixels.Height;
            int rowBytes = pixels.Width * bytesPerPixel;
            int ringRows = halfRange + 1;
            int[] sums = ArrayPool<int>.Shared.Rent(rowBytes);
            byte[] ring = ArrayPool<byte>.Shared.Rent(ringRows * rowBytes);
            try
            {
                Array.Clear(sums, 0, rowBytes);
                int hits = 0;
                for (int y = -halfRange; y < height; y++)
                {
                    int oldRow = y - halfRange - 1;
                    if (oldRow >= 0)
                    {
                        var original = new ReadOnlySpan<byte>(ring, oldRow % ringRows * rowBytes, rowBytes);
                        for (int i = 0; i < rowBytes; i++)
                        {
                            sums[i] -= original[i];
                        }
                        hits--;
                    }

                    // Rows below y are not written yet, so they still have their original values
                    int newRow = y + halfRange;
                    if (newRow < height)
                    {
                        var added = MemoryMarshal.AsBytes(pixels.GetRowSpan(newRow));
                        for (int i = 0; i < rowBytes; i++)
                        {
                            sums[i] += added[i];
                        }
                        hits++;
                    }

                    if (y >= 0)
                    {
                        var row = MemoryMarshal.AsBytes(pixels.GetRowSpan(y));
                        row.CopyTo(new Span<byte>(ring, y % ringRows * rowBytes, rowBytes));
                        for (int i = 0; i < rowBytes; i++)
                        {
                            row[i] = (byte)(sums[i] / hits);
                        }
                    }
                }
            }
            finally
            {
                ArrayPool<int>.Shared.Return(sums);
                ArrayPool<byte>.Shared.Return(ring);
            }
        }

        /// <summary>
        /// This method fixes the problem that we can't apply a filter outside the target bitmap,
        /// therefore the filtered-bitmap will be shifted if we try to draw it outside the target bitmap.
        /// It will also account for the Invert flag.
        /// </summary>
        /// <param name="applySize"></param>
        /// <param name="rect"></param>
        /// <param name="invert"></param>
        /// <returns>NativeRect</returns>
        public static NativeRect CreateIntersectRectangle(NativeSize applySize, NativeRect rect, bool invert)
        {
            NativeRect myRect;
            if (invert)
            {
                myRect = new NativeRect(0, 0, applySize.Width, applySize.Height);
            }
            else
            {
                NativeRect applyRect = new NativeRect(0, 0, applySize.Width, applySize.Height);
                myRect = new NativeRect(rect.X, rect.Y, rect.Width, rect.Height).Intersect(applyRect);
            }

            return myRect;
        }

        /// <summary>
        /// Create a new bitmap where the sourceBitmap has a shadow
        /// </summary>
        /// <param name="sourceBitmap">Bitmap to make a shadow on</param>
        /// <param name="darkness">How dark is the shadow</param>
        /// <param name="shadowSize">Size of the shadow</param>
        /// <param name="targetPixelformat">What pixel format must the returning bitmap have</param>
        /// <param name="shadowOffset"></param>
        /// <param name="matrix">The transform matrix which describes how the elements need to be transformed to stay at the same location</param>
        /// <returns>Bitmap with the shadow, is bigger than the sourceBitmap!!</returns>
        public static Bitmap CreateShadow(Image sourceBitmap, float darkness, int shadowSize, NativePoint shadowOffset, Matrix matrix, PixelFormat targetPixelformat)
        {
            NativePoint offset = shadowOffset.Offset(shadowSize - 1, shadowSize - 1);
            matrix.Translate(offset.X, offset.Y, MatrixOrder.Append);
            // Create a new "clean" image
            Bitmap returnImage = CreateEmpty(sourceBitmap.Width + shadowSize * 2, sourceBitmap.Height + shadowSize * 2, targetPixelformat, Color.Empty,
                sourceBitmap.HorizontalResolution, sourceBitmap.VerticalResolution);
            // Make sure the shadow is odd, there is no reason for an even blur!
            if ((shadowSize & 1) == 0)
            {
                shadowSize++;
            }

            bool useGdiBlur = GdiPlusApi.IsBlurPossible(shadowSize);
            // Create "mask" for the shadow
            ColorMatrix maskMatrix = new ColorMatrix
            {
                Matrix00 = 0,
                Matrix11 = 0,
                Matrix22 = 0
            };
            if (useGdiBlur)
            {
                maskMatrix.Matrix33 = darkness + 0.1f;
            }
            else
            {
                maskMatrix.Matrix33 = darkness;
            }

            NativeRect shadowNativeRect = new NativeRect(new NativePoint(shadowSize, shadowSize), sourceBitmap.Size);
            ApplyColorMatrix((Bitmap) sourceBitmap, NativeRect.Empty, returnImage, shadowNativeRect, maskMatrix);

            // blur "shadow", apply to whole new image
            if (useGdiBlur)
            {
                // Use GDI Blur
                NativeRect newImageNativeRect = new NativeRect(0, 0, returnImage.Width, returnImage.Height);
                GdiPlusApi.ApplyBlur(returnImage, newImageNativeRect, shadowSize + 1, false);
            }
            else
            {
                // try normal software blur
                //returnImage = CreateBlur(returnImage, newImageNativeRect, true, shadowSize, 1d, false, newImageNativeRect);
                ApplyBoxBlur(returnImage, shadowSize);
            }

            // Draw the original image over the shadow
            using (Graphics graphics = Graphics.FromImage(returnImage))
            {
                // Make sure we draw with the best quality!
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                // draw original with a TextureBrush so we have nice antialiasing!
                using Brush textureBrush = new TextureBrush(sourceBitmap, WrapMode.Clamp);
                // We need to do a translate-transform otherwise the image is wrapped
                graphics.TranslateTransform(offset.X, offset.Y);
                graphics.FillRectangle(textureBrush, 0, 0, sourceBitmap.Width, sourceBitmap.Height);
            }

            return returnImage;
        }

        /// <summary>
        /// Return negative of Bitmap
        /// </summary>
        /// <param name="sourceImage">Bitmap to create a negative off</param>
        /// <returns>Negative bitmap</returns>
        public static Bitmap CreateNegative(Image sourceImage)
        {
            Bitmap clone = (Bitmap) Clone(sourceImage);
            ColorMatrix invertMatrix = new ColorMatrix(new[]
            {
                new float[]
                {
                    -1, 0, 0, 0, 0
                },
                new float[]
                {
                    0, -1, 0, 0, 0
                },
                new float[]
                {
                    0, 0, -1, 0, 0
                },
                new float[]
                {
                    0, 0, 0, 1, 0
                },
                new float[]
                {
                    // No offset for the alpha: transparent stays transparent (BUG-2397)
                    1, 1, 1, 0, 1
                }
            });
            ApplyColorMatrix(clone, invertMatrix);
            return clone;
        }

        /// <summary>
        /// Apply a color matrix to the image
        /// </summary>
        /// <param name="source">Image to apply matrix to</param>
        /// <param name="colorMatrix">ColorMatrix to apply</param>
        public static void ApplyColorMatrix(Bitmap source, ColorMatrix colorMatrix)
        {
            ApplyColorMatrix(source, NativeRect.Empty, source, NativeRect.Empty, colorMatrix);
        }

        /// <summary>
        /// Apply a color matrix by copying from the source to the destination
        /// </summary>
        /// <param name="source">Image to copy from</param>
        /// <param name="sourceRect">NativeRect to copy from</param>
        /// <param name="destRect">NativeRect to copy to</param>
        /// <param name="dest">Image to copy to</param>
        /// <param name="colorMatrix">ColorMatrix to apply</param>
        public static void ApplyColorMatrix(Bitmap source, NativeRect sourceRect, Bitmap dest, NativeRect destRect, ColorMatrix colorMatrix)
        {
            using ImageAttributes imageAttributes = new ImageAttributes();
            imageAttributes.ClearColorMatrix();
            imageAttributes.SetColorMatrix(colorMatrix);
            ApplyImageAttributes(source, sourceRect, dest, destRect, imageAttributes);
        }

        /// <summary>
        /// Apply a color matrix by copying from the source to the destination
        /// </summary>
        /// <param name="source">Image to copy from</param>
        /// <param name="sourceRect">NativeRect to copy from</param>
        /// <param name="destRect">NativeRect to copy to</param>
        /// <param name="dest">Image to copy to</param>
        /// <param name="imageAttributes">ImageAttributes to apply</param>
        public static void ApplyImageAttributes(Bitmap source, NativeRect sourceRect, Bitmap dest, NativeRect destRect, ImageAttributes imageAttributes)
        {
            if (sourceRect == NativeRect.Empty)
            {
                sourceRect = new NativeRect(0, 0, source.Width, source.Height);
            }

            if (dest == null)
            {
                dest = source;
            }

            if (destRect == NativeRect.Empty)
            {
                destRect = new NativeRect(0, 0, dest.Width, dest.Height);
            }

            using Graphics graphics = Graphics.FromImage(dest);
            // Make sure we draw with the best quality!
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.CompositingQuality = CompositingQuality.HighQuality;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.CompositingMode = CompositingMode.SourceCopy;

            graphics.DrawImage(source, destRect, sourceRect.X, sourceRect.Y, sourceRect.Width, sourceRect.Height, GraphicsUnit.Pixel, imageAttributes);
        }

        /// <summary>
        /// Returns a b/w of Bitmap
        /// </summary>
        /// <param name="sourceImage">Bitmap to create a b/w of</param>
        /// <param name="threshold">Threshold for monochrome filter (0 - 255), lower value means less black</param>
        /// <returns>b/w bitmap</returns>
        public static Bitmap CreateMonochrome(Image sourceImage, byte threshold)
        {
            Bitmap monochrome = CloneArea(sourceImage, NativeRect.Empty, sourceImage.PixelFormat);
            BitmapPixels.ProcessPixelRows<Bgra32>(monochrome, pixels =>
            {
                for (int y = 0; y < pixels.Height; y++)
                {
                    var row = pixels.GetRowSpan(y);
                    for (int x = 0; x < row.Length; x++)
                    {
                        ref Bgra32 pixel = ref row[x];
                        byte colorBrightness = (byte)((pixel.R + pixel.G + pixel.B) / 3 > threshold ? 255 : 0);
                        pixel.R = colorBrightness;
                        pixel.G = colorBrightness;
                        pixel.B = colorBrightness;
                    }
                }
            });

            return monochrome;
        }

        /// <summary>
        /// Create a new bitmap where the sourceBitmap has a Simple border around it
        /// </summary>
        /// <param name="sourceImage">Bitmap to make a border on</param>
        /// <param name="borderSize">Size of the border</param>
        /// <param name="borderColor">Color of the border</param>
        /// <param name="targetPixelformat">What pixel format must the returning bitmap have</param>
        /// <param name="matrix">The transform matrix which describes how the elements need to be transformed to stay at the same location</param>
        /// <returns>Bitmap with the shadow, is bigger than the sourceBitmap!!</returns>
        public static Image CreateBorder(Image sourceImage, int borderSize, Color borderColor, PixelFormat targetPixelformat, Matrix matrix)
        {
            // "return" the shifted offset, so the caller can e.g. move elements
            NativePoint offset = new NativePoint(borderSize, borderSize);
            matrix.Translate(offset.X, offset.Y, MatrixOrder.Append);

            // Create a new "clean" image
            Bitmap newImage = CreateEmpty(sourceImage.Width + borderSize * 2, sourceImage.Height + borderSize * 2, targetPixelformat, Color.Empty, sourceImage.HorizontalResolution,
                sourceImage.VerticalResolution);
            using (Graphics graphics = Graphics.FromImage(newImage))
            {
                // Make sure we draw with the best quality!
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using (GraphicsPath path = new GraphicsPath())
                {
                    // The pen is centered on the path, so the path runs along the middle of the border.
                    // With an odd borderSize this is on a half pixel, an integer shift (borderSize >> 1) would move the border
                    // by half a pixel: blurred on the left and top, and the last column and row at the right and bottom stay empty.
                    float halfBorder = borderSize / 2f;
                    path.AddRectangle(new RectangleF(halfBorder, halfBorder, newImage.Width - borderSize, newImage.Height - borderSize));
                    using Pen pen = new Pen(borderColor, borderSize)
                    {
                        LineJoin = LineJoin.Round,
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    graphics.DrawPath(pen, path);
                }

                // draw original with a TextureBrush so we have nice antialiasing!
                using Brush textureBrush = new TextureBrush(sourceImage, WrapMode.Clamp);
                // We need to do a translate-tranform otherwise the image is wrapped
                graphics.TranslateTransform(offset.X, offset.Y);
                graphics.FillRectangle(textureBrush, 0, 0, sourceImage.Width, sourceImage.Height);
            }

            return newImage;
        }

        /// <summary>
        /// Create ImageAttributes to modify
        /// </summary>
        /// <param name="brightness"></param>
        /// <param name="contrast"></param>
        /// <param name="gamma"></param>
        /// <returns>ImageAttributes</returns>
        public static ImageAttributes CreateAdjustAttributes(float brightness, float contrast, float gamma)
        {
            float adjustedBrightness = brightness - 1.0f;
            ColorMatrix applyColorMatrix = new ColorMatrix(
                new[]
                {
                    new[]
                    {
                        contrast, 0, 0, 0, 0
                    }, // scale red
                    new[]
                    {
                        0, contrast, 0, 0, 0
                    }, // scale green
                    new[]
                    {
                        0, 0, contrast, 0, 0
                    }, // scale blue
                    new[]
                    {
                        0, 0, 0, 1.0f, 0
                    }, // don't scale alpha
                    new[]
                    {
                        adjustedBrightness, adjustedBrightness, adjustedBrightness, 0, 1
                    }
                });

            //create some image attributes
            ImageAttributes attributes = new ImageAttributes();
            attributes.ClearColorMatrix();
            attributes.SetColorMatrix(applyColorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            attributes.SetGamma(gamma, ColorAdjustType.Bitmap);
            return attributes;
        }

        /// <summary>
        /// Adjust the brightness, contract or gamma of an image.
        /// Use the value "1.0f" for no changes.
        /// </summary>
        /// <param name="sourceImage">Original bitmap</param>
        /// <param name="brightness"></param>
        /// <param name="contrast"></param>
        /// <param name="gamma"></param>
        /// <returns>Bitmap with grayscale</returns>
        public static Image Adjust(Image sourceImage, float brightness, float contrast, float gamma)
        {
            //create a blank bitmap the same size as original
            // If using 8bpp than the following exception comes: A Graphics object cannot be created from an image that has an indexed pixel format.
            Bitmap newBitmap = CreateEmpty(sourceImage.Width, sourceImage.Height, PixelFormat.Format24bppRgb, Color.Empty, sourceImage.HorizontalResolution,
                sourceImage.VerticalResolution);
            using (ImageAttributes adjustAttributes = CreateAdjustAttributes(brightness, contrast, gamma))
            {
                ApplyImageAttributes((Bitmap) sourceImage, NativeRect.Empty, newBitmap, NativeRect.Empty, adjustAttributes);
            }

            return newBitmap;
        }

        /// <summary>
        /// Create a new bitmap where the sourceBitmap is in grayscale
        /// </summary>
        /// <param name="sourceImage">Original bitmap</param>
        /// <returns>Bitmap with grayscale</returns>
        public static Image CreateGrayscale(Image sourceImage)
        {
            Bitmap clone = (Bitmap) Clone(sourceImage);
            ApplyGrayscale(clone);
            return clone;
        }

        /// <summary>
        /// Make the bitmap gray of the same brightness, like the HDR image (LinearColorEffects.LinearGrayscale): the luminance of BT.709 in linear light
        /// </summary>
        /// <param name="bitmap">Bitmap to change</param>
        public static unsafe void ApplyGrayscale(Bitmap bitmap)
        {
            // ImageSharp works on the pixels of the bitmap, locked as 32 bit ARGB
            var bitmapData = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                if (bitmapData.Stride == bitmap.Width * 4)
                {
                    // The rows have no gaps: one image
                    using var pixels = SixLabors.ImageSharp.Image.WrapMemory<Bgra32>(bitmapData.Scan0.ToPointer(), bitmap.Width, bitmap.Height);
                    SixLabors.ImageSharp.Processing.ProcessingExtensions.Mutate(pixels, context => context.LinearGrayscale(srgbEncoded: true));
                    return;
                }
                // Rows with gaps or bottom-up (a bitmap on memory of its own): row by row
                for (int y = 0; y < bitmap.Height; y++)
                {
                    using var row = SixLabors.ImageSharp.Image.WrapMemory<Bgra32>(((byte*)bitmapData.Scan0 + (long)y * bitmapData.Stride), bitmap.Width, 1);
                    SixLabors.ImageSharp.Processing.ProcessingExtensions.Mutate(row, context => context.LinearGrayscale(srgbEncoded: true));
                }
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }
        }

        /// <summary>
        /// Checks if we support the pixel format
        /// </summary>
        /// <param name="pixelformat">PixelFormat to check</param>
        /// <returns>bool if we support it</returns>
        public static bool SupportsPixelFormat(PixelFormat pixelformat)
        {
            return pixelformat.Equals(PixelFormat.Format32bppArgb) ||
                   pixelformat.Equals(PixelFormat.Format32bppPArgb) ||
                   pixelformat.Equals(PixelFormat.Format32bppRgb) ||
                   pixelformat.Equals(PixelFormat.Format24bppRgb);
        }

        /// <summary>
        /// Wrapper for just cloning which calls the CloneArea
        /// </summary>
        /// <param name="sourceImage">Image to clone</param>
        /// <returns>Bitmap with clone image data</returns>
        public static Image Clone(Image sourceImage)
        {
            if (sourceImage is Metafile)
            {
                return (Image) sourceImage.Clone();
            }

            return CloneArea(sourceImage, NativeRect.Empty, PixelFormat.DontCare);
        }

        /// <summary>
        /// Wrapper for just cloning & TargetFormat which calls the CloneArea
        /// </summary>
        /// <param name="sourceBitmap">Image to clone</param>
        /// <param name="targetFormat">Target Format, use PixelFormat.DontCare if you want the original (or a default if the source PixelFormat is not supported)</param>
        /// <returns>Bitmap with clone image data</returns>
        public static Bitmap Clone(Image sourceBitmap, PixelFormat targetFormat)
        {
            return CloneArea(sourceBitmap, NativeRect.Empty, targetFormat);
        }

        /// <summary>
        /// Clone an image, taking some rules into account:
        /// 1) When sourceRect is the whole bitmap there is a GDI+ bug in Clone
        ///    Clone will than return the same PixelFormat as the source
        ///    a quick workaround is using new Bitmap which uses a default of Format32bppArgb
        /// 2) When going from a transparent to a non transparent bitmap, we draw the background white!
        /// </summary>
        /// <param name="sourceImage">Source bitmap to clone</param>
        /// <param name="sourceRect">NativeRect to copy from the source, use NativeRect.Empty for all</param>
        /// <param name="targetFormat">Target Format, use PixelFormat.DontCare if you want the original (or a default if the source PixelFormat is not supported)</param>
        /// <returns></returns>
        public static Bitmap CloneArea(Image sourceImage, NativeRect sourceRect, PixelFormat targetFormat)
        {
            Bitmap newImage;
            NativeRect bitmapRect = new NativeRect(0, 0, sourceImage.Width, sourceImage.Height);

            // Make sure the source is not NativeRect.Empty
            if (NativeRect.Empty.Equals(sourceRect))
            {
                sourceRect = new NativeRect(0, 0, sourceImage.Width, sourceImage.Height);
            }
            else
            {
                sourceRect = sourceRect.Intersect(bitmapRect);
            }

            // If no pixelformat is supplied
            if (targetFormat is PixelFormat.DontCare or PixelFormat.Undefined)
            {
                if (SupportsPixelFormat(sourceImage.PixelFormat))
                {
                    targetFormat = sourceImage.PixelFormat;
                }
                else if (Image.IsAlphaPixelFormat(sourceImage.PixelFormat))
                {
                    targetFormat = PixelFormat.Format32bppArgb;
                }
                else
                {
                    targetFormat = PixelFormat.Format24bppRgb;
                }
            }

            // check the target format
            if (!SupportsPixelFormat(targetFormat))
            {
                targetFormat = Image.IsAlphaPixelFormat(targetFormat) ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;
            }

            bool destinationIsTransparent = Image.IsAlphaPixelFormat(targetFormat);
            bool sourceIsTransparent = Image.IsAlphaPixelFormat(sourceImage.PixelFormat);
            bool fromTransparentToNon = !destinationIsTransparent && sourceIsTransparent;
            bool isBitmap = sourceImage is Bitmap;
            bool isAreaEqual = sourceRect.Equals(bitmapRect);
            if (isAreaEqual || fromTransparentToNon || !isBitmap)
            {
                // Rule 1: if the areas are equal, always copy ourselves
                newImage = new Bitmap(bitmapRect.Width, bitmapRect.Height, targetFormat);
                // Make sure both images have the same resolution
                newImage.SetResolution(sourceImage.HorizontalResolution, sourceImage.VerticalResolution);

                using Graphics graphics = Graphics.FromImage(newImage);
                if (fromTransparentToNon)
                {
                    // Rule 2: Make sure the background color is white
                    graphics.Clear(Color.White);
                }
                else
                {
                    // Nothing to blend with, copy the pixels as they are: the default SourceOver blends every pixel
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                }

                // decide fastest copy method
                if (isAreaEqual)
                {
                    graphics.DrawImageUnscaled(sourceImage, 0, 0);
                }
                else
                {
                    graphics.DrawImage(sourceImage, 0, 0, sourceRect, GraphicsUnit.Pixel);
                }
            }
            else
            {
                // Let GDI+ decide how to convert, need to test what is quicker...
                var sourceBitmap = sourceImage as Bitmap;
                if (sourceBitmap == null)
                {
                    throw new InvalidOperationException($"Expected Bitmap but got {sourceImage?.GetType().Name}");
                }
                newImage = sourceBitmap.Clone(sourceRect, targetFormat);
                // Make sure both images have the same resolution
                newImage.SetResolution(sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
            }

            // In WINE someone getting the PropertyItems doesn't work
            try
            {
                // Clone property items (EXIF information etc)
                foreach (var propertyItem in sourceImage.PropertyItems)
                {
                    try
                    {
                        newImage.SetPropertyItem(propertyItem);
                    }
                    catch (Exception innerEx)
                    {
                        Log.Warn("Problem cloning a propertyItem.", innerEx);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Problem cloning a propertyItem.", ex);
            }

            return newImage;
        }

        /// <summary>
        /// Rotate the bitmap
        /// </summary>
        /// <param name="sourceImage"></param>
        /// <param name="rotateFlipType"></param>
        /// <returns></returns>
        public static Image RotateFlip(Image sourceImage, RotateFlipType rotateFlipType)
        {
            Image returnImage = Clone(sourceImage);
            returnImage.RotateFlip(rotateFlipType);
            return returnImage;
        }

        /// <summary>
        /// A generic way to create an empty image
        /// </summary>
        /// <param name="sourceImage">the source bitmap as the specifications for the new bitmap</param>
        /// <param name="backgroundColor">The color to fill with, or Color.Empty to take the default depending on the pixel format</param>
        /// <param name="pixelFormat">PixelFormat</param>
        /// <returns>Bitmap</returns>
        public static Bitmap CreateEmptyLike(Image sourceImage, Color backgroundColor, PixelFormat? pixelFormat = null)
        {
            pixelFormat ??= sourceImage.PixelFormat;
            if (backgroundColor.A < 255)
            {
                pixelFormat = PixelFormat.Format32bppArgb;
            }

            return CreateEmpty(sourceImage.Width, sourceImage.Height, pixelFormat.Value, backgroundColor, sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
        }

        /// <summary>
        /// A generic way to create an empty image
        /// </summary>
        /// <param name="width"></param>
        /// <param name="height"></param>
        /// <param name="format"></param>
        /// <param name="backgroundColor">The color to fill with, or Color.Empty to take the default depending on the pixel format</param>
        /// <param name="horizontalResolution">float</param>
        /// <param name="verticalResolution">float</param>
        /// <returns>Bitmap</returns>
        public static Bitmap CreateEmpty(int width, int height, PixelFormat format, Color backgroundColor, float horizontalResolution = 96f, float verticalResolution = 96f)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentException($"Cannot create a bitmap with non-positive dimensions ({width}x{height}).");
            }
            // Create a new "clean" image
            Bitmap newImage = new Bitmap(width, height, format);
            newImage.SetResolution(horizontalResolution, verticalResolution);
            if (format != PixelFormat.Format8bppIndexed)
            {
                using Graphics graphics = Graphics.FromImage(newImage);
                // Make sure the background color is what we want (transparent or white, depending on the pixel format)
                if (!Color.Empty.Equals(backgroundColor))
                {
                    graphics.Clear(backgroundColor);
                }
                else if (Image.IsAlphaPixelFormat(format))
                {
                    graphics.Clear(Color.Transparent);
                }
                else
                {
                    graphics.Clear(Color.White);
                }
            }

            return newImage;
        }

        /// <summary>
        /// Resize canvas with pixel to the left, right, top and bottom
        /// </summary>
        /// <param name="sourceImage"></param>
        /// <param name="backgroundColor">The color to fill with, or Color.Empty to take the default depending on the pixel format</param>
        /// <param name="left"></param>
        /// <param name="right"></param>
        /// <param name="top"></param>
        /// <param name="bottom"></param>
        /// <param name="matrix"></param>
        /// <returns>a new bitmap with the source copied on it</returns>
        public static Image ResizeCanvas(Image sourceImage, Color backgroundColor, int left, int right, int top, int bottom, Matrix matrix)
        {
            matrix.Translate(left, top, MatrixOrder.Append);
            Bitmap newBitmap = CreateEmpty(sourceImage.Width + left + right, sourceImage.Height + top + bottom, sourceImage.PixelFormat, backgroundColor,
                sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
            using (Graphics graphics = Graphics.FromImage(newBitmap))
            {
                graphics.DrawImageUnscaled(sourceImage, left, top);
            }

            return newBitmap;
        }

        /// <summary>
        /// Wrapper for the more complex Resize, this resize could be used for e.g. Thumbnails
        /// </summary>
        /// <param name="sourceImage"></param>
        /// <param name="maintainAspectRatio">true to maintain the aspect ratio</param>
        /// <param name="newWidth"></param>
        /// <param name="newHeight"></param>
        /// <param name="matrix"></param>
        /// <returns></returns>
        public static Image ResizeImage(Image sourceImage, bool maintainAspectRatio, int newWidth, int newHeight, Matrix matrix)
        {
            return ResizeImage(sourceImage, maintainAspectRatio, false, Color.Empty, newWidth, newHeight, matrix);
        }

        /// <summary>
        /// Scale the bitmap, keeping aspect ratio, but the canvas will always have the specified size.
        /// </summary>
        /// <param name="sourceImage">Image to scale</param>
        /// <param name="maintainAspectRatio">true to maintain the aspect ratio</param>
        /// <param name="canvasUseNewSize">Makes the image maintain aspect ratio, but the canvas gets the specified size</param>
        /// <param name="backgroundColor">The color to fill with, or Color.Empty to take the default depending on the pixel format</param>
        /// <param name="newWidth">new width</param>
        /// <param name="newHeight">new height</param>
        /// <param name="matrix"></param>
        /// <returns>a new bitmap with the specified size, the source-Image scaled to fit with aspect ratio locked</returns>
        public static Image ResizeImage(Image sourceImage, bool maintainAspectRatio, bool canvasUseNewSize, Color backgroundColor, int newWidth, int newHeight, Matrix matrix)
        {
            int destX = 0;
            int destY = 0;

            // A width or height of 0 (or less) means: not given.
            // With the aspect ratio kept it is calculated from the other one, without it the side keeps its size.
            bool hasWidth = newWidth > 0;
            bool hasHeight = newHeight > 0;
            var nPercentW = hasWidth ? newWidth / (float) sourceImage.Width : 1f;
            var nPercentH = hasHeight ? newHeight / (float) sourceImage.Height : 1f;
            if (maintainAspectRatio)
            {
                float nPercent;
                if (hasWidth && hasHeight)
                {
                    // Fit into the given size
                    nPercent = Math.Min(nPercentW, nPercentH);
                }
                else if (hasWidth)
                {
                    nPercent = nPercentW;
                }
                else if (hasHeight)
                {
                    nPercent = nPercentH;
                }
                else
                {
                    nPercent = 1f;
                }

                if (canvasUseNewSize)
                {
                    if (hasWidth)
                    {
                        destX = Math.Max(0, Convert.ToInt32((newWidth - sourceImage.Width * nPercent) / 2));
                    }

                    if (hasHeight)
                    {
                        destY = Math.Max(0, Convert.ToInt32((newHeight - sourceImage.Height * nPercent) / 2));
                    }
                }

                nPercentW = nPercent;
                nPercentH = nPercent;
            }

            int destWidth = Math.Max(1, (int) Math.Round(sourceImage.Width * nPercentW));
            int destHeight = Math.Max(1, (int) Math.Round(sourceImage.Height * nPercentH));
            if (!hasWidth)
            {
                newWidth = destWidth;
            }

            if (!hasHeight)
            {
                newHeight = destHeight;
            }

            Image newImage;
            if (maintainAspectRatio && canvasUseNewSize)
            {
                newImage = CreateEmpty(newWidth, newHeight, sourceImage.PixelFormat, backgroundColor, sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
                matrix?.Scale((float) newWidth / sourceImage.Width, (float) newHeight / sourceImage.Height, MatrixOrder.Append);
            }
            else
            {
                newImage = CreateEmpty(destWidth, destHeight, sourceImage.PixelFormat, backgroundColor, sourceImage.HorizontalResolution, sourceImage.VerticalResolution);
                matrix?.Scale((float) destWidth / sourceImage.Width, (float) destHeight / sourceImage.Height, MatrixOrder.Append);
            }

            using (Graphics graphics = Graphics.FromImage(newImage))
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                using ImageAttributes wrapMode = new ImageAttributes();
                wrapMode.SetWrapMode(WrapMode.TileFlipXY);
                graphics.DrawImage(sourceImage, new NativeRect(destX, destY, destWidth, destHeight), 0, 0, sourceImage.Width, sourceImage.Height, GraphicsUnit.Pixel, wrapMode);
            }

            return newImage;
        }
        
        /// <summary>
        /// Rotate the image
        /// </summary>
        /// <param name="image">Input image</param>
        /// <param name="rotationAngle">Angle in degrees</param>
        /// <returns>Rotated image</returns>
        public static Image Rotate(this Image image, float rotationAngle)
        {
            var bitmap = CreateEmptyLike(image, Color.Transparent);

            using var graphics = Graphics.FromImage(bitmap);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;

            graphics.TranslateTransform((float)bitmap.Width / 2, (float)bitmap.Height / 2);
            graphics.RotateTransform(rotationAngle);
            graphics.TranslateTransform(-(float)bitmap.Width / 2, -(float)bitmap.Height / 2);

            graphics.DrawImage(image, new NativePoint(0, 0));

            return bitmap;
        }

        /// <summary>
        /// Map a System.Drawing.Imaging.PixelFormat to a System.Windows.Media.PixelFormat
        /// </summary>
        /// <param name="pixelFormat">System.Drawing.Imaging.PixelFormat</param>
        /// <returns>System.Windows.Media.PixelFormat</returns>
        /// <exception cref="NotSupportedException"></exception>
        public static System.Windows.Media.PixelFormat Map(this PixelFormat pixelFormat) =>
            pixelFormat switch
            {
                PixelFormat.Format32bppArgb => PixelFormats.Bgra32,
                PixelFormat.Format24bppRgb => PixelFormats.Bgr24,
                PixelFormat.Format32bppRgb => PixelFormats.Bgr32,
                _ => throw new NotSupportedException($"Can't map {pixelFormat}.")
            };

        /// <summary>
        /// Map a System.Windows.Media.PixelFormat to a System.Drawing.Imaging.PixelFormat
        /// </summary>
        /// <param name="pixelFormat">System.Windows.Media.PixelFormat</param>
        /// <returns>System.Drawing.Imaging.PixelFormat</returns>
        /// <exception cref="NotSupportedException"></exception>
        public static PixelFormat Map(this System.Windows.Media.PixelFormat pixelFormat)
        {
            if (pixelFormat == PixelFormats.Bgra32)
            {
                return PixelFormat.Format32bppArgb;
            }
            if (pixelFormat == PixelFormats.Bgr24)
            {
                return PixelFormat.Format24bppRgb;
            }
            if (pixelFormat == PixelFormats.Bgr32)
            {
                return PixelFormat.Format32bppRgb;
            }

            throw new NotSupportedException($"Can't map {pixelFormat}.");
        }

        /// <summary>
        /// Convert a Bitmap to a BitmapSource
        /// </summary>
        /// <param name="bitmap">Bitmap</param>
        /// <returns>BitmapSource</returns>
        public static BitmapSource ToBitmapSource(this Bitmap bitmap)
        {
            var bitmapData = bitmap.LockBits(new NativeRect(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, bitmap.PixelFormat);

            BitmapSource bitmapSource;
            try
            {
                bitmapSource = BitmapSource.Create(
                    bitmapData.Width, bitmapData.Height,
                    bitmap.HorizontalResolution, bitmap.VerticalResolution,
                    bitmap.PixelFormat.Map(), null,
                    bitmapData.Scan0, bitmapData.Stride * bitmapData.Height, bitmapData.Stride);
                bitmapSource.Freeze();
            }
            finally
            {
                bitmap.UnlockBits(bitmapData);
            }

            return bitmapSource;
        }

        /// <summary>
        /// Convert an Image to a BitmapSource
        /// </summary>
        /// <param name="image">Image</param>
        /// <returns>BitmapSource</returns>
        public static BitmapSource ToBitmapSource(this Image image)
        {
            if (image == null)
            {
                return null;
            }

            if (image is Bitmap bitmap)
            {
                try
                {
                    return ToBitmapSource(bitmap);
                }
                catch (Exception)
                {
                    // Fall back to 32bpp conversion if pixel format is not directly mappable or LockBits fails
                }
            }

            try
            {
                using var bmp = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.DrawImage(image, 0, 0, image.Width, image.Height);
                }
                return ToBitmapSource(bmp);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Convert an Icon to a BitmapSource
        /// </summary>
        /// <param name="icon">Icon</param>
        /// <returns>BitmapSource</returns>
        public static BitmapSource ToBitmapSource(this Icon icon)
        {
            if (icon == null)
            {
                return null;
            }

            using var bmp = icon.ToBitmap();
            return ToBitmapSource(bmp);
        }

        /// <summary>
        /// A smaller copy of the image which fits in a square of maxSide pixels, e.g. a preview: scaled by WIC (the scaler of
        /// TransformedBitmap), premultiplied so transparent pixels don't color the edges
        /// </summary>
        /// <param name="image">BitmapSource</param>
        /// <param name="maxSide">the longer side of the result in pixels</param>
        /// <returns>the copy, frozen; the image itself when it already fits</returns>
        public static BitmapSource ScaleToFit(this BitmapSource image, int maxSide)
        {
            if (image == null) throw new ArgumentNullException(nameof(image));
            if (maxSide <= 0) throw new ArgumentOutOfRangeException(nameof(maxSide), maxSide, "The size must be at least 1 pixel");

            double factor = Math.Min(maxSide / (double)image.PixelWidth, maxSide / (double)image.PixelHeight);
            if (factor >= 1)
            {
                return image;
            }

            BitmapSource source = image.Format == PixelFormats.Pbgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
            // The scale of each direction gives whole pixels: a thin image keeps at least one
            int width = Math.Max(1, (int)Math.Round(image.PixelWidth * factor));
            int height = Math.Max(1, (int)Math.Round(image.PixelHeight * factor));
            var scaled = new TransformedBitmap(source, new ScaleTransform(width / (double)image.PixelWidth, height / (double)image.PixelHeight));
            // Scaled once now: a TransformedBitmap would scale again every time it is drawn
            var result = new CachedBitmap(scaled, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            result.Freeze();
            return result;
        }

        /// <summary>
        /// Convert a BitmapSource to a Bitmap
        /// </summary>
        /// <param name="bitmapSource">BitmapSource</param>
        /// <returns>Bitmap</returns>
        public static Bitmap ToBitmap(this BitmapSource bitmapSource)
        {
            var pixelFormat = bitmapSource.Format.Map();

            Bitmap bitmap = new Bitmap(bitmapSource.PixelWidth, bitmapSource.PixelHeight, pixelFormat);
            BitmapData data = bitmap.LockBits(new NativeRect(NativePoint.Empty, bitmap.Size), ImageLockMode.WriteOnly, pixelFormat);
            bitmapSource.CopyPixels(Int32Rect.Empty, data.Scan0, data.Height * data.Stride, data.Stride);
            bitmap.UnlockBits(data);
            return bitmap;
        }
    }
}