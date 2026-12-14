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

using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Rendering;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The effects of the collage on single pixels and on a small bitmap
    /// </summary>
    public sealed class CollageEffectsTests
    {
        [Fact]
        public void Grayscale_MakesTheChannelsEqual()
        {
            byte blue = 200, green = 100, red = 50;

            CollageEffects.Transform(CollageEffect.Grayscale, ref blue, ref green, ref red);

            Assert.Equal(red, green);
            Assert.Equal(green, blue);
            Assert.Equal(97, red);
        }

        [Fact]
        public void Sepia_OfWhite_IsWarm_AndStaysInRange()
        {
            byte blue = 255, green = 255, red = 255;

            CollageEffects.Transform(CollageEffect.Sepia, ref blue, ref green, ref red);

            Assert.Equal(255, red);
            Assert.Equal(255, green);
            Assert.Equal(239, blue);
        }

        [Fact]
        public void Apply_KeepsTransparency_OnlyWhenTheImageHasIt()
        {
            var pixels = new byte[] { 10, 20, 30, 128, 40, 50, 60, 255 };
            var transparent = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 8);
            var opaque = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Bgr32, null, pixels, 8);

            Assert.Equal(PixelFormats.Bgra32, CollageEffects.Apply(transparent, CollageEffect.Grayscale).Format);
            Assert.Equal(PixelFormats.Bgr32, CollageEffects.Apply(opaque, CollageEffect.Grayscale).Format);
            Assert.Same(opaque, CollageEffects.Apply(opaque, CollageEffect.None));
        }
    }
}
