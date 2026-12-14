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
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using BitmapData = System.Drawing.Imaging.BitmapData;
using WinRtRect = Windows.Foundation.Rect;
using WpfPoint = System.Windows.Point;
using WpfRect = System.Windows.Rect;

namespace Greenshot.Plugin.Win10
{
    /// <summary>
    /// This uses the Windows OcrEngine to perform OCR on the captured image.
    /// The pixels are copied straight into the SoftwareBitmap the engine reads, there is no encoding to a file format in between.
    /// </summary>
    public class Win10OcrProvider : IOcrEngine
    {
        /// <summary>
        /// The id of Windows OCR in the setting OcrEngine
        /// </summary>
        public const string EngineId = "Windows";

        private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(Win10OcrProvider));
        // Very small images are padded to this size, the engine finds no text on them otherwise
        private const int MinWidth = 130;
        private const int MinHeight = 130;

        /// <summary>
        /// Constructor, logs the available languages when debug logging is on (the provider is created at startup)
        /// </summary>
        /// <inheritdoc />
        public string Id => EngineId;

        /// <inheritdoc />
        public string DisplayName => Texts.Settings.OcrEngineWindows;

        /// <inheritdoc />
        public bool IsReady => true;

        /// <inheritdoc />
        public Task<bool> PrepareAsync(IntPtr owner, bool isChosen, System.Threading.CancellationToken cancellationToken) => Task.FromResult(true);

        public Win10OcrProvider()
        {
            if (Log.IsDebugEnabled)
            {
                LogAvailableLanguages();
            }
        }

        /// <summary>
        /// Separate method, so the OCR engine isn't loaded at startup when nothing is logged
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LogAvailableLanguages()
        {
            foreach (var language in OcrEngine.AvailableRecognizerLanguages)
            {
                Log.DebugFormat("Found language {0} {1}", language.NativeName, language.LanguageTag);
            }
        }

        /// <inheritdoc />
        public IList<OcrLanguage> GetAvailableLanguages() =>
            OcrEngine.AvailableRecognizerLanguages
                .Select(language => new OcrLanguage(language.LanguageTag, language.DisplayName))
                .ToList();

        /// <summary>
        /// Scan the surface for text: only its image (the background) is read, the elements drawn on it are not
        /// </summary>
        /// <param name="surface">ISurface</param>
        /// <param name="languageTag">Optional OCR language tag (e.g. en-US, de-DE)</param>
        /// <returns>List of IOcrLineFeature, null when there is no OCR language</returns>
        public Task<List<IOcrLineFeature>> DoOcrAsync(ISurface surface, string languageTag = null) => DoOcrAsync(surface?.Image, languageTag);

        /// <summary>
        /// Scan the Image for text. The pixels are copied before this returns, the image can change while the OCR runs.
        /// </summary>
        /// <param name="image">Image</param>
        /// <param name="languageTag">Optional OCR language tag (e.g. en-US, de-DE)</param>
        /// <returns>List of IOcrLineFeature, null when there is no OCR language</returns>
        public Task<List<IOcrLineFeature>> DoOcrAsync(Image image, string languageTag = null) => DoOcrAsync(image, null, null, null, null, languageTag);

        /// <summary>
        /// Scan the parts of the image one after the other. The pixels of all parts are copied before this returns. The engine reads a
        /// whole part in one call: its lines are reported together, the known text isn't used, a part is only left out when none of its
        /// text is needed anymore.
        /// </summary>
        /// <returns>List of IOcrLineFeature in pixels of the whole image, null when there is no OCR language</returns>
        public async Task<List<IOcrLineFeature>> DoOcrAsync(Image image, IReadOnlyList<NativeRect> parts, IProgress<OcrProgress> progress,
            Func<IReadOnlyList<NativeRect>> knownText, Func<NativeRect?> neededArea, string languageTag = null, CancellationToken cancellationToken = default)
        {
            if (image == null)
            {
                return null;
            }

            var ocrEngine = CreateOcrEngine(languageTag);
            if (ocrEngine is null)
            {
                return null;
            }

            bool withoutSpaces = IsWrittenWithoutSpaces(ocrEngine.RecognizerLanguage?.LanguageTag);
            var ocrImages = new List<(NativeRect Area, OcrImage Image)>();
            try
            {
                foreach (var area in OcrParts.Within(parts, image.Width, image.Height))
                {
                    ocrImages.Add((area, OcrImage.Create(image, area)));
                }

                var result = new List<IOcrLineFeature>();
                int partsRead = 0;
                foreach (var (area, ocrImage) in ocrImages)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (neededArea?.Invoke() is { } needed && !needed.IntersectsWith(area))
                    {
                        progress?.Report(new OcrProgress(new List<IOcrLineFeature>(), ++partsRead, 0, 0));
                        continue;
                    }
                    var ocrResult = await ocrEngine.RecognizeAsync(ocrImage.Bitmap).AsTask(cancellationToken).ConfigureAwait(false);
                    var lines = CreateOcrLines(ocrResult, ocrImage, withoutSpaces);
                    foreach (var line in lines)
                    {
                        line.Offset(area.X, area.Y);
                    }
                    result.AddRange(lines);
                    progress?.Report(new OcrProgress(lines, ++partsRead, 0, 0));
                }
                return result;
            }
            finally
            {
                foreach (var (_, ocrImage) in ocrImages)
                {
                    ocrImage.Bitmap.Dispose();
                }
            }
        }

        /// <summary>
        /// The engine for the requested language, the configured language, or the languages of the user profile
        /// </summary>
        private static OcrEngine CreateOcrEngine(string languageTag)
        {
            if (string.IsNullOrWhiteSpace(languageTag))
            {
                var win10Config = Dapplo.Ini.IniConfigRegistry.GetSection<Greenshot.Configuration.IWin10Configuration>();
                languageTag = win10Config?.OcrLanguage;
            }

            if (!string.IsNullOrWhiteSpace(languageTag))
            {
                try
                {
                    var winLang = new Windows.Globalization.Language(languageTag.Trim());
                    if (OcrEngine.IsLanguageSupported(winLang))
                    {
                        var ocrEngine = OcrEngine.TryCreateFromLanguage(winLang);
                        if (ocrEngine != null)
                        {
                            return ocrEngine;
                        }
                    }
                    else
                    {
                        Log.WarnFormat("Requested OCR language '{0}' is not currently installed or supported in Windows.", languageTag);
                    }
                }
                catch (Exception ex)
                {
                    Log.Warn($"Failed to create OCR engine for language '{languageTag}'", ex);
                }
            }

            return OcrEngine.TryCreateFromUserProfileLanguages();
        }

        /// <summary>
        /// Chinese and Japanese are written without spaces, the engine still puts a space between the words of a line
        /// </summary>
        private static bool IsWrittenWithoutSpaces(string languageTag) =>
            languageTag != null && (languageTag.StartsWith("zh", StringComparison.OrdinalIgnoreCase) || languageTag.StartsWith("ja", StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Create the list of IOcrLineFeature, with the bounds in the coordinates of the original image
        /// </summary>
        /// <param name="ocrResult">OcrResult</param>
        /// <param name="ocrImage">OcrImage, how the original image was scaled and padded</param>
        /// <param name="withoutSpaces">true to join the words of a line without spaces</param>
        /// <returns>List of IOcrLineFeature</returns>
        private static List<IOcrLineFeature> CreateOcrLines(OcrResult ocrResult, OcrImage ocrImage, bool withoutSpaces)
        {
            var result = new List<IOcrLineFeature>();
            // For rotated text the engine reports the rects deskewed, as if the text were horizontal: the text is where the rect
            // is after turning it by TextAngle (degrees, clockwise, one for the whole result) around the centre of the bitmap it read.
            // A reported angle is used even when small (1.5 degrees): without it the rects are off by about angle x distance to the
            // centre (35 pixels for 3 degrees, 650 pixels from it). Text at 0.7 or 1 degree is reported as 0.
            double angle = ocrResult.TextAngle ?? 0d;
            var rotationCenter = ocrImage.RotationCenter;

            foreach (var ocrLine in ocrResult.Lines)
            {
                var words = ocrLine.Words
                    .Select(ocrWord => new OcrWordInfo(ocrWord.Text, OcrBox.FromRect(ocrImage.ToImageRect(ocrWord.BoundingRect), angle, rotationCenter)))
                    .ToList();
                var text = withoutSpaces ? string.Concat(words.Select(word => word.Text)) : ocrLine.Text;
                // Windows OCR has no score; the box of the line is the one around its words
                var line = new DetectedOcrLine(default(OcrBox), text, words);
                if (!line.Box.IsEmpty)
                {
                    result.Add(line);
                }
            }

            return result;
        }

        /// <summary>
        /// Map a rect reported by the engine to the coordinates of the original image, removing the padding and the scale
        /// </summary>
        internal static WpfRect ToImageRect(double x, double y, double width, double height, double scale, int paddingX, int paddingY) =>
            new((x - paddingX) / scale, (y - paddingY) / scale, width / scale, height / scale);

        /// <summary>
        /// The centre of the bitmap the engine read, around which it deskews rotated text, in the coordinates of the original image.
        /// Removing the padding and the scale doesn't change the rotation.
        /// </summary>
        internal static WpfPoint ToImageRotationCenter(double bitmapWidth, double bitmapHeight, double scale, int paddingX, int paddingY) =>
            new((bitmapWidth / 2d - paddingX) / scale, (bitmapHeight / 2d - paddingY) / scale);

        /// <summary>
        /// The image the engine reads: a copy of the pixels, scaled down when larger than the engine supports and padded when very small
        /// </summary>
        private sealed class OcrImage
        {
            private OcrImage(SoftwareBitmap bitmap, double scale, int paddingX, int paddingY)
            {
                Bitmap = bitmap;
                Scale = scale;
                PaddingX = paddingX;
                PaddingY = paddingY;
            }

            public SoftwareBitmap Bitmap { get; }

            private double Scale { get; }

            private int PaddingX { get; }

            private int PaddingY { get; }

            /// <summary>
            /// A rect reported by the engine, in the coordinates of the original image
            /// </summary>
            public WpfRect ToImageRect(WinRtRect rect) => Win10OcrProvider.ToImageRect(rect.X, rect.Y, rect.Width, rect.Height, Scale, PaddingX, PaddingY);

            /// <summary>
            /// The centre of the rotation of rotated text, in the coordinates of the original image
            /// </summary>
            public WpfPoint RotationCenter => ToImageRotationCenter(Bitmap.PixelWidth, Bitmap.PixelHeight, Scale, PaddingX, PaddingY);

            /// <summary>
            /// The image of one part of the image, in pixels of that part
            /// </summary>
            public static OcrImage Create(Image image, NativeRect area)
            {
                if (area.X == 0 && area.Y == 0 && area.Width == image.Width && area.Height == image.Height)
                {
                    return Create(image);
                }

                using var part = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb);
                using (var graphics = Graphics.FromImage(part))
                {
                    // The pixels as they are, no smoothing at the edges
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    graphics.DrawImage(image, new Rectangle(0, 0, area.Width, area.Height), new Rectangle(area.X, area.Y, area.Width, area.Height), GraphicsUnit.Pixel);
                }
                return Create(part);
            }

            private static OcrImage Create(Image image)
            {
                // The engine doesn't take images larger than MaxImageDimension (e.g. several monitors side by side): scale those down
                double maxDimension = OcrEngine.MaxImageDimension;
                double scale = Math.Min(1d, Math.Min(maxDimension / image.Width, maxDimension / image.Height));
                Bitmap ownBitmap = null;
                try
                {
                    Bitmap source;
                    if (scale < 1d)
                    {
                        Log.InfoFormat("Image of {0}x{1} is larger than the OCR supports, scaling it to {2:P0}", image.Width, image.Height, scale);
                        ownBitmap = new Bitmap(Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale)), PixelFormat.Format32bppPArgb);
                        using var graphics = Graphics.FromImage(ownBitmap);
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.DrawImage(image, new Rectangle(0, 0, ownBitmap.Width, ownBitmap.Height));
                        source = ownBitmap;
                    }
                    else if (image is Bitmap bitmap)
                    {
                        source = bitmap;
                    }
                    else
                    {
                        // A metafile, LockBits needs a bitmap
                        source = ownBitmap = new Bitmap(image);
                    }

                    int paddingX = Math.Max(0, (MinWidth - source.Width) / 2);
                    int paddingY = Math.Max(0, (MinHeight - source.Height) / 2);
                    var softwareBitmap = CopyToSoftwareBitmap(source, paddingX, paddingY);
                    return new OcrImage(softwareBitmap, scale, paddingX, paddingY);
                }
                finally
                {
                    ownBitmap?.Dispose();
                }
            }

            /// <summary>
            /// Copy the pixels row by row into a new SoftwareBitmap, GDI+ converts them to premultiplied BGRA when needed
            /// </summary>
            private static unsafe SoftwareBitmap CopyToSoftwareBitmap(Bitmap source, int paddingX, int paddingY)
            {
                int width = source.Width;
                int height = source.Height;
                var softwareBitmap = new SoftwareBitmap(BitmapPixelFormat.Bgra8, width + 2 * paddingX, height + 2 * paddingY, BitmapAlphaMode.Premultiplied);
                try
                {
                    BitmapData sourceData = source.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                    try
                    {
                        using var buffer = softwareBitmap.LockBuffer(BitmapBufferAccessMode.Write);
                        var plane = buffer.GetPlaneDescription(0);
                        using var reference = buffer.CreateReference();
                        ((IMemoryBufferByteAccess)reference).GetBuffer(out byte* target, out _);
                        target += plane.StartIndex;
                        var sourcePixels = (byte*)sourceData.Scan0;

                        if (paddingX > 0 || paddingY > 0)
                        {
                            // Pad with the color of the top left pixel, a border in another color could be read as a character
                            uint padColor = *(uint*)sourcePixels;
                            for (int y = 0; y < plane.Height; y++)
                            {
                                var row = (uint*)(target + y * plane.Stride);
                                for (int x = 0; x < plane.Width; x++)
                                {
                                    row[x] = padColor;
                                }
                            }
                        }

                        long rowBytes = width * 4L;
                        for (int y = 0; y < height; y++)
                        {
                            Buffer.MemoryCopy(sourcePixels + (long)y * sourceData.Stride, target + (long)(y + paddingY) * plane.Stride + paddingX * 4L, rowBytes, rowBytes);
                        }
                    }
                    finally
                    {
                        source.UnlockBits(sourceData);
                    }
                }
                catch
                {
                    softwareBitmap.Dispose();
                    throw;
                }

                return softwareBitmap;
            }
        }

        /// <summary>
        /// Direct access to the memory of a SoftwareBitmap buffer, see https://learn.microsoft.com/windows/uwp/audio-video-camera/imaging#create-or-edit-a-softwarebitmap-programmatically
        /// </summary>
        [ComImport]
        [Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private unsafe interface IMemoryBufferByteAccess
        {
            void GetBuffer(out byte* buffer, out uint capacity);
        }
    }
}
