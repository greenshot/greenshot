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
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage;
using Greenshot.Plugin.Collage.Files;
using Greenshot.Plugin.Collage.Layouts;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// The layout (JSON) and the collage (zip with the images) files: opening one brings back what was saved
    /// </summary>
    public sealed class CollageFileTests
    {
        public CollageFileTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        private static CollageViewModel CreateViewModel(string layout)
        {
            var configuration = new CollageConfigurationImpl();
            configuration.ResetToDefaults();
            configuration.Layout = layout;
            return new CollageViewModel(configuration);
        }

        private static CollageImageData Image(string name, int width, int height, byte value)
        {
            var pixels = Enumerable.Repeat(value, width * height * 4).ToArray();
            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
            bitmap.Freeze();
            return new CollageImageData(name, bitmap, bitmap);
        }

        [Fact]
        public void Collage_SavedAsZip_OpensAsItWas()
        {
            var original = CreateViewModel("grid_2x2");
            original.AddImages(new[] { Image("a", 40, 30, 10), Image("b", 30, 40, 200) });
            original.AddBackgroundImage(Image("background", 20, 20, 90));
            original.Spacing = 7;
            original.Cells[0].ZoomBy(2);
            original.Cells[0].Rotate(90);
            original.Cells[1].Effect = CollageEffect.Sepia;
            original.Cells[1].BorderWidth = 5;
            original.Cells[1].BorderColor = Colors.Red;
            original.Cells[1].Shape = CollageShape.Heart;
            original.Cells[1].Caption = "Step two";
            original.Title = "How to";
            original.StepNumbers = true;

            using var stream = new MemoryStream();
            CollageFile.WriteCollage(stream, original.CaptureState());
            stream.Position = 0;
            var content = CollageFile.ReadCollage(stream, "test.zip");
            Assert.Equal(0, content.MissingImages);

            var opened = CreateViewModel("two_rows");
            opened.ApplyFile(content);
            Assert.Equal("grid_2x2", opened.SelectedLayout.Id);
            Assert.Equal(7, opened.Spacing);
            Assert.Equal(new[] { "a", "b", "background" }, opened.Images.Select(image => image.Name));
            Assert.Equal("background", opened.BackgroundImage?.Name);
            Assert.Equal("a", opened.Cells[0].Image.Name);
            Assert.Equal(original.Cells[0].Placement.Zoom, opened.Cells[0].Placement.Zoom, 3);
            Assert.Equal(90, opened.Cells[0].Rotation);
            Assert.Equal(CollageEffect.Sepia, opened.Cells[1].Effect);
            Assert.Equal(5, opened.Cells[1].BorderWidth);
            Assert.Equal(Colors.Red, opened.Cells[1].BorderColor);
            Assert.Equal(CollageShape.Heart, opened.Cells[1].Shape);
            Assert.Equal("Step two", opened.Cells[1].Caption);
            Assert.Equal("How to", opened.Title);
            Assert.True(opened.StepNumbers);
            Assert.Equal(2, opened.Cells[1].Step);
            Assert.Equal(30, opened.Images[1].Data.Image.PixelWidth);
            // The images are kept in the zip now
            Assert.False(opened.HasImagesNotKept);

            opened.Undo();
            Assert.Empty(opened.Images);
        }

        [Fact]
        public void Layout_KeepsTheImages_AndTakesLayoutLookAndShapes()
        {
            var designed = CreateViewModel("grid_2x2");
            designed.AddImages(new[] { Image("x", 40, 30, 10) });
            designed.Margin = 21;
            designed.Cells[2].Shape = CollageShape.Star;
            string json = CollageFile.LayoutJson(designed.CaptureState());
            Assert.DoesNotContain("\"images\"", json);

            var viewModel = CreateViewModel("two_rows");
            viewModel.AddImages(new[] { Image("a", 40, 30, 10), Image("b", 40, 30, 50) });
            viewModel.ApplyFile(new CollageFileContent(CollageFile.Parse(json), new CollageImageData[0]));
            Assert.Equal("grid_2x2", viewModel.SelectedLayout.Id);
            Assert.Equal(21, viewModel.Margin);
            Assert.Equal(CollageShape.Star, viewModel.Cells[2].Shape);
            Assert.Equal(new[] { "a", "b" }, viewModel.Images.Select(image => image.Name));
            Assert.Equal("a", viewModel.Cells[0].Image.Name);
        }

        [Theory]
        [InlineData("{}")]
        [InlineData("{\"format\":\"something else\",\"version\":1}")]
        [InlineData("{\"format\":\"greenshot-collage\",\"version\":99}")]
        [InlineData("not json")]
        public void Parse_RejectsOtherFiles(string json)
        {
            Assert.Throws<InvalidDataException>(() => CollageFile.Parse(json));
        }

        [Theory]
        [InlineData("capture 12:30:15", "capture 12_30_15")]
        [InlineData("..\\..\\evil", "_.._evil")]
        [InlineData("", "image")]
        public void SafeName_IsAFileName(string name, string expected)
        {
            Assert.Equal(expected, CollageFile.SafeName(name));
        }
            [Fact]
        public void Open_KnowsACollageAndATemplateByWhatIsInTheFile()
        {
            var original = CreateViewModel("grid_2x2");
            original.AddImages(new[] { Image("a", 40, 30, 10) });
            string folder = Path.Combine(Path.GetTempPath(), "greenshot-collage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string collage = Path.Combine(folder, "collage" + CollageFile.CollageExtension);
                string template = Path.Combine(folder, "template" + CollageFile.TemplateExtension);
                CollageFile.SaveCollage(collage, original.CaptureState());
                CollageFile.SaveTemplate(template, original.CaptureState());

                Assert.True(CollageFile.IsCollageFile(collage));
                Assert.True(CollageFile.IsCollageFile(template));
                Assert.Single(CollageFile.Open(collage).Images);
                Assert.Empty(CollageFile.Open(template).Images);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

            [Fact]
        public void Freeform_FramesAreSaved_AndOpenedAgain()
        {
            var original = CreateViewModel("freeform");
            original.AddImages(new[] { Image("a", 40, 30, 10), Image("b", 30, 40, 200) });
            original.MoveFrame(original.Cells[1], new Vector(25, -10));
            original.Cells[1].Tilt = -20;

            using var stream = new MemoryStream();
            CollageFile.WriteCollage(stream, original.CaptureState());
            stream.Position = 0;
            var opened = CreateViewModel("grid_2x2");
            opened.ApplyFile(CollageFile.ReadCollage(stream, "test.zip"));

            Assert.True(opened.IsFreeform);
            Assert.Equal(original.Cells[1].Rect, opened.Cells[1].Rect);
            Assert.Equal(-20, opened.Cells[1].Angle, 3);
            // Not moved: where the free layout puts it
            Assert.Equal(original.Cells[0].Rect, opened.Cells[0].Rect);
        }

        [Fact]
        public void Freeform_Version1Frames_AreTurnedIntoPixels()
        {
            var designed = CreateViewModel("freeform");
            designed.AddImages(new[] { Image("a", 40, 30, 10), Image("b", 30, 40, 200) });
            var document = System.Text.Json.Nodes.JsonNode.Parse(CollageFile.LayoutJson(designed.CaptureState()));
            // A version 1 file: the frame relative to the area of the images of a 1000 x 600 collage with a margin of 50
            document["version"] = 1;
            document["width"] = 1000;
            document["height"] = 600;
            document["margin"] = 50;
            document["placeholders"][1]["frame"] = System.Text.Json.Nodes.JsonNode.Parse("{\"x\":0.25,\"y\":0.5,\"size\":0.5,\"angle\":10}");

            var viewModel = CreateViewModel("grid_2x2");
            viewModel.AddImages(new[] { Image("a", 40, 30, 10), Image("b", 30, 40, 200) });
            viewModel.ApplyFile(new CollageFileContent(CollageFile.Parse(document.ToJsonString()), new CollageImageData[0]));

            Assert.True(viewModel.IsFreeform);
            // The area was 900 x 500 from (50, 50): center 50 + 0.25 * 900, 50 + 0.5 * 500, length half the shorter side
            Assert.Equal(new CollageFrame(275, 300, 250, 10), viewModel.CaptureState().Frames[1]);
        }
    }
}
