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

using Greenshot.Plugin.Collage.Layouts;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The size of a collage from what it is for. Pure arithmetic, no WPF window.
    /// </summary>
    public sealed class CollageSizingTests
    {
        [Theory]
        [InlineData(CollageSizePurpose.Screen, CollageSizeShape.Landscape, 1920, 1080)]
        [InlineData(CollageSizePurpose.Screen, CollageSizeShape.Portrait, 1080, 1920)]
        [InlineData(CollageSizePurpose.Screen, CollageSizeShape.Square, 1080, 1080)]
        [InlineData(CollageSizePurpose.LargeScreen, CollageSizeShape.Landscape, 3840, 2160)]
        [InlineData(CollageSizePurpose.Print, CollageSizeShape.Landscape, 3508, 2480)]
        [InlineData(CollageSizePurpose.Print, CollageSizeShape.Portrait, 2480, 3508)]
        public void SizeFor_ThePurposeAndShape(CollageSizePurpose purpose, CollageSizeShape shape, int width, int height)
        {
            Assert.Equal((width, height), CollageSizing.SizeFor(purpose, CollageSizing.PaperFor("A4"), shape, 100, 100));
        }

        [Fact]
        public void SizeFor_Free_KeepsTheProportions_TheLongerSideFollowsThePurpose()
        {
            Assert.Equal((1920, 1280), CollageSizing.SizeFor(CollageSizePurpose.Screen, null, CollageSizeShape.Free, 600, 400));
            Assert.Equal((2339, 3508), CollageSizing.SizeFor(CollageSizePurpose.Print, CollageSizing.PaperFor("A4"), CollageSizeShape.Free, 400, 600));
        }

        [Theory]
        [InlineData(CollageSizeShape.Square, 1080, 1080)]
        [InlineData(CollageSizeShape.Portrait, 1080, 1350)]
        [InlineData(CollageSizeShape.Story, 1080, 1920)]
        [InlineData(CollageSizeShape.Landscape, 1200, 630)]
        public void SizeFor_SocialMedia(CollageSizeShape shape, int width, int height)
        {
            Assert.Equal((width, height), CollageSizing.SizeFor(CollageSizePurpose.SocialMedia, null, shape, 100, 100));
        }

        [Fact]
        public void SizeFor_Story_IsPortraitElsewhere()
        {
            Assert.Equal((1080, 1920), CollageSizing.SizeFor(CollageSizePurpose.Screen, null, CollageSizeShape.Story, 100, 100));
        }

        [Fact]
        public void SizeFor_OriginalAndExact_DontDecideTheSize()
        {
            Assert.Null(CollageSizing.SizeFor(CollageSizePurpose.Original, null, CollageSizeShape.Landscape, 100, 100));
            Assert.Null(CollageSizing.SizeFor(CollageSizePurpose.Exact, null, CollageSizeShape.Landscape, 100, 100));
        }

        [Fact]
        public void Papers_At300Dpi_UnknownIsA4()
        {
            Assert.Equal((1772, 1181), CollageSizing.SizeFor(CollageSizePurpose.Print, CollageSizing.PaperFor("10x15"), CollageSizeShape.Landscape, 1, 1));
            Assert.Equal("A4", CollageSizing.PaperFor("unknown").Id);
        }

        [Fact]
        public void EstimateFileSize_PngIsLargerThanJpg()
        {
            Assert.True(CollageSizing.EstimateFileSize(1920, 1080, "png") > CollageSizing.EstimateFileSize(1920, 1080, "jpg"));
            Assert.Equal(0, CollageSizing.EstimateFileSize(0, 1080, "jpg"));
        }
    }
}
