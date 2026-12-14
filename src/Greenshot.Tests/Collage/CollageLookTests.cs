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

using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Rendering;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The look of the result: shadow and the fill of the space around an image
    /// </summary>
    public sealed class CollageLookTests
    {
        private static BitmapSource Solid(int width, int height, Color color)
        {
            var pixels = new byte[width * height * 4];
            for (int i = 0; i < pixels.Length; i += 4)
            {
                pixels[i] = color.B;
                pixels[i + 1] = color.G;
                pixels[i + 2] = color.R;
                pixels[i + 3] = 255;
            }

            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            bitmap.Freeze();
            return bitmap;
        }

        private static System.Drawing.Color PixelAt(CollageDefinition collage, int x, int y)
        {
            using var bitmap = CollageRenderer.Render(collage);
            return bitmap.GetPixel(x, y);
        }

        [Fact]
        public void Shadow_DarkensTheBackgroundBottomRightOfTheImage_NotWithoutIt()
        {
            var cell = new Int32Rect(20, 20, 60, 60);
            var image = new PlacedImage(cell, Solid(60, 60, Colors.Red), 1, new Vector());
            var withShadow = new CollageDefinition(120, 120, Colors.White, 0, new[] { image }, shadow: 10);
            var without = new CollageDefinition(120, 120, Colors.White, 0, new[] { image });

            // The image ends at 80, the shadow (depth 5 at 315 degrees) about 3.5 pixels further: inside it, not on its soft edge
            var shadowed = PixelAt(withShadow, 82, 82);
            Assert.True(shadowed.R < 240, $"the shadow is {shadowed}");
            Assert.Equal(255, PixelAt(without, 82, 82).R);
            // The image itself stays as it is
            Assert.Equal(System.Drawing.Color.FromArgb(255, 255, 0, 0).ToArgb(), PixelAt(withShadow, 50, 50).ToArgb());
        }

        [Fact]
        public void BlurredFill_FillsTheSpaceAroundTheImage_WithItsColors()
        {
            // A wide red image in a square placeholder: bars above and below
            var cell = new Int32Rect(0, 0, 100, 100);
            var red = Solid(100, 40, Colors.Red);
            var plain = new CollageDefinition(100, 100, Colors.White, 0, new[] { new PlacedImage(cell, red, 1, new Vector()) });
            var filled = new CollageDefinition(100, 100, Colors.White, 0,
                new[] { new PlacedImage(cell, red, 1, new Vector(), blurredFill: CollageImages.Blur(red)) });

            Assert.Equal(System.Drawing.Color.White.ToArgb(), PixelAt(plain, 50, 5).ToArgb());
            var bar = PixelAt(filled, 50, 5);
            // Darker red: the blurred copy, not the white background
            Assert.True(bar.R > 150 && bar.G < 60 && bar.B < 60, $"the bar is {bar}");
        }
    }
}
