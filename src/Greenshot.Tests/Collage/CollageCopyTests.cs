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

using Greenshot.Base.Core.Enums;
using Greenshot.Plugin.Collage;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// Copy uses the formats of the collage: a bitmap by default, no HTML, DIBV5 for a transparent collage
    /// </summary>
    public sealed class CollageCopyTests
    {
        [Fact]
        public void CopyFormats_NothingConfigured_IsDib()
        {
            Assert.Equal(new[] { ClipboardFormat.DIB }, CollageExport.CopyFormats(null, transparent: false));
        }

        [Fact]
        public void CopyFormats_DropsHtml()
        {
            var formats = CollageExport.CopyFormats(new[] { ClipboardFormat.PNG, ClipboardFormat.HTML, ClipboardFormat.HTMLDATAURL, ClipboardFormat.DIB }, transparent: false);
            Assert.Equal(new[] { ClipboardFormat.PNG, ClipboardFormat.DIB }, formats);
        }

        [Fact]
        public void CopyFormats_Transparent_AddsDibV5()
        {
            Assert.Equal(new[] { ClipboardFormat.DIB, ClipboardFormat.DIBV5 }, CollageExport.CopyFormats(new[] { ClipboardFormat.DIB }, transparent: true));
        }

        [Fact]
        public void CopyFormats_TransparentWithPng_KeepsThem()
        {
            Assert.Equal(new[] { ClipboardFormat.PNG, ClipboardFormat.DIB }, CollageExport.CopyFormats(new[] { ClipboardFormat.PNG, ClipboardFormat.DIB }, transparent: true));
        }
    }
}
