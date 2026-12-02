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


using Greenshot.Plugin.Zxing;
using Greenshot.Plugin.Zxing.Drawing;
using Xunit;

namespace Greenshot.Tests.Plugins
{
    /// <summary>
    /// QR codes and barcodes for GreenBoard and other parts without the editor (IInsertProvider of the Zxing plugin)
    /// </summary>
    public class ZxingInsertProviderTests
    {
        [Fact]
        public void QrCode_IsSquare_AndDrawnAtTheAskedWidth()
        {
            var content = ZxingInsertProvider.CreateContent(new ZxingModel { RawText = "https://getgreenshot.org/", Margin = 2 });

            Assert.NotNull(content);
            Assert.Equal("https://getgreenshot.org/", content.Name);
            Assert.Equal(1.0, content.AspectRatio, 3);
            var small = content.Render(120);
            var large = content.Render(480);
            Assert.Equal(120, small.PixelWidth);
            Assert.Equal(120, small.PixelHeight);
            Assert.Equal(480, large.PixelWidth);
            Assert.True(large.IsFrozen);
        }

        [Fact]
        public void Barcode_KeepsItsAspectRatio()
        {
            // CODE_128
            var content = ZxingInsertProvider.CreateContent(new ZxingModel { FormatIndex = 4, RawText = "Greenshot", Margin = 2 });

            Assert.NotNull(content);
            Assert.True(content.AspectRatio > 1);
            var picture = content.Render(400);
            Assert.Equal(400, picture.PixelWidth);
        }

        [Fact]
        public void NothingToEncode_GivesNoContent()
        {
            Assert.Null(ZxingInsertProvider.CreateContent(new ZxingModel { RawText = string.Empty }));
        }

        [Fact]
        public void TextABarcodeCantEncode_GivesNoContent()
        {
            // EAN_13 only takes digits
            Assert.Null(ZxingInsertProvider.CreateContent(new ZxingModel { FormatIndex = 7, RawText = "not digits" }));
        }
    }
}
