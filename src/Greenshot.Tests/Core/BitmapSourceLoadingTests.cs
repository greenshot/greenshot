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


using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormatHandlers;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Editor.FileFormatHandlers;
using Xunit;
using Color = System.Drawing.Color;
using PixelFormat = System.Drawing.Imaging.PixelFormat;

namespace Greenshot.Tests.Core
{
    /// <summary>
    /// Loading images as WPF BitmapSource, for plugins with a WPF window
    /// </summary>
    public class BitmapSourceLoadingTests
    {
        public BitmapSourceLoadingTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        /// <summary>
        /// A handler which only loads a Bitmap of the given size, or nothing
        /// </summary>
        private sealed class BitmapHandler : AbstractFileFormatHandler
        {
            private readonly int _priority;
            private readonly int _width;

            public BitmapHandler(int priority, int width)
            {
                _priority = priority;
                _width = width;
                SupportedExtensions[FileFormatHandlerActions.LoadFromStream] = new[] { ".test" };
            }

            public int Calls { get; private set; }

            public override int PriorityFor(FileFormatHandlerActions fileFormatHandlerAction, string extension) => _priority;

            public override bool TrySaveToStream(Bitmap bitmap, Stream destination, string extension, ISurface surface = null, SurfaceOutputSettings surfaceOutputSettings = null) => false;

            public override bool TryLoadFromStream(Stream stream, string extension, out Bitmap bitmap)
            {
                Calls++;
                bitmap = _width > 0 ? new Bitmap(_width, 3, PixelFormat.Format32bppArgb) : null;
                return bitmap != null;
            }
        }

        /// <summary>
        /// A handler which decodes to a BitmapSource itself, or nothing
        /// </summary>
        private sealed class BitmapSourceHandler : AbstractFileFormatHandler, IBitmapSourceFileFormatHandler
        {
            private readonly int _priority;
            private readonly int _width;

            public BitmapSourceHandler(int priority, int width)
            {
                _priority = priority;
                _width = width;
                SupportedExtensions[FileFormatHandlerActions.LoadFromStream] = new[] { ".test" };
            }

            public int BitmapCalls { get; private set; }

            public override int PriorityFor(FileFormatHandlerActions fileFormatHandlerAction, string extension) => _priority;

            public override bool TrySaveToStream(Bitmap bitmap, Stream destination, string extension, ISurface surface = null, SurfaceOutputSettings surfaceOutputSettings = null) => false;

            public override bool TryLoadFromStream(Stream stream, string extension, out Bitmap bitmap)
            {
                BitmapCalls++;
                bitmap = null;
                return false;
            }

            public bool TryLoadBitmapSource(Stream stream, string extension, out BitmapSource bitmapSource)
            {
                bitmapSource = _width > 0 ? BitmapSource.Create(_width, 2, 96, 96, PixelFormats.Bgra32, null, new byte[_width * 2 * 4], _width * 4) : null;
                return bitmapSource != null;
            }
        }

        [Fact]
        public void TryLoadBitmapSource_UsesTheHandlersInTheirOrder()
        {
            var bitmapSourceHandler = new BitmapSourceHandler(0, 7);
            var bitmapHandler = new BitmapHandler(10, 5);

            using var stream = new MemoryStream(new byte[1]);
            Assert.True(new IFileFormatHandler[] { bitmapHandler, bitmapSourceHandler }.TryLoadBitmapSource(stream, ".test", out var image));

            // Straight to a BitmapSource, its Bitmap loading isn't used
            Assert.Equal(7, image.PixelWidth);
            Assert.Equal(0, bitmapSourceHandler.BitmapCalls);
            Assert.Equal(0, bitmapHandler.Calls);
        }

        [Fact]
        public void TryLoadBitmapSource_CopiesTheBitmapOfAHandlerWithoutBitmapSource()
        {
            var bitmapSourceHandler = new BitmapSourceHandler(0, 0);
            var bitmapHandler = new BitmapHandler(10, 5);

            using var stream = new MemoryStream(new byte[1]);
            Assert.True(new IFileFormatHandler[] { bitmapSourceHandler, bitmapHandler }.TryLoadBitmapSource(stream, ".test", out var image));

            Assert.Equal(5, image.PixelWidth);
            Assert.Equal(3, image.PixelHeight);
            Assert.True(image.IsFrozen);
            Assert.Equal(1, bitmapHandler.Calls);
        }

        [Fact]
        public void TryLoadBitmapSource_WithoutAHandler_IsFalse()
        {
            using var stream = new MemoryStream(new byte[1]);
            Assert.False(new IFileFormatHandler[] { new BitmapHandler(0, 0) }.TryLoadBitmapSource(stream, ".test", out var image));
            Assert.Null(image);
        }

        [Fact]
        public void BitmapSourceFromStream_ReadsAPng()
        {
            using var bitmap = new Bitmap(30, 20, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.SteelBlue);
            }
            var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            stream.Position = 0;

            var image = ImageIO.BitmapSourceFromStream(stream, ".png");

            Assert.NotNull(image);
            Assert.Equal(30, image.PixelWidth);
            Assert.Equal(20, image.PixelHeight);
            Assert.True(image.IsFrozen);
        }

        [Theory]
        [InlineData(1000, 500, 640, 320)]
        [InlineData(500, 1000, 320, 640)]
        [InlineData(5000, 3, 640, 1)]
        public void ScaleToFit_KeepsTheAspectRatio(int width, int height, int expectedWidth, int expectedHeight)
        {
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, new byte[width * height * 4], width * 4);

            var scaled = image.ScaleToFit(640);

            Assert.Equal(expectedWidth, scaled.PixelWidth);
            Assert.Equal(expectedHeight, scaled.PixelHeight);
            Assert.True(scaled.IsFrozen);
        }

        [Fact]
        public void ScaleToFit_ASmallImage_IsTheImageItself()
        {
            var image = BitmapSource.Create(64, 32, 96, 96, PixelFormats.Bgra32, null, new byte[64 * 32 * 4], 64 * 4);
            Assert.Same(image, image.ScaleToFit(640));
        }

        [Fact]
        public void ScaleToFit_KeepsTheColorsOfTransparentEdges()
        {
            // Opaque red next to transparent black: premultiplied scaling gives red at the edge, not a dark red
            const int width = 100, height = 100;
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width / 2; x++)
                {
                    int i = (y * width + x) * 4;
                    pixels[i + 2] = 255;
                    pixels[i + 3] = 255;
                }
            }
            var image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);

            var scaled = new FormatConvertedBitmap(image.ScaleToFit(10), PixelFormats.Bgra32, null, 0);
            var row = new byte[10 * 4];
            scaled.CopyPixels(new System.Windows.Int32Rect(0, 5, 10, 1), row, 10 * 4, 0);
            for (int x = 0; x < 10; x++)
            {
                if (row[x * 4 + 3] > 16)
                {
                    Assert.True(row[x * 4 + 2] > 240, $"Pixel {x} has alpha {row[x * 4 + 3]} and red {row[x * 4 + 2]}");
                }
            }
        }
    }
}
