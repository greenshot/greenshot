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
using Greenshot.Plugin.Collage;
using Greenshot.Plugin.Collage.Layouts;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using Xunit;

namespace Greenshot.Tests.Collage
{
    /// <summary>
    /// Undo and redo of the collage window, and the size of the collage with the images in their own size
    /// </summary>
    public sealed class CollageUndoTests
    {
        public CollageUndoTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        private static CollageViewModel CreateViewModel(out CollageConfigurationImpl configuration)
        {
            configuration = new CollageConfigurationImpl();
            configuration.ResetToDefaults();
            configuration.Layout = "grid_2x2";
            return new CollageViewModel(configuration);
        }

        private static CollageImageData Image(string name, int width, int height)
        {
            var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, new byte[width * height * 4], width * 4);
            bitmap.Freeze();
            return new CollageImageData(name, bitmap, bitmap);
        }

        [Fact]
        public void Undo_BringsBackARemovedImage_WithItsPlaceholder_AndRedoRemovesItAgain()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            var first = viewModel.Images[0];
            viewModel.Cells[0].ZoomBy(2);

            viewModel.Remove(first);
            Assert.Single(viewModel.Images);
            Assert.True(viewModel.Cells[0].IsEmpty);

            viewModel.Undo();
            Assert.Equal(2, viewModel.Images.Count);
            Assert.Same(first, viewModel.Cells[0].Image);
            Assert.Equal(2, viewModel.Cells[0].Placement.Zoom, 3);
            Assert.True(viewModel.CanRedo);

            viewModel.Redo();
            Assert.Single(viewModel.Images);
            Assert.True(viewModel.Cells[0].IsEmpty);
        }

        [Fact]
        public void FillEmpty_UsesUnusedImagesFirst_ThenRepeatsTheImages_AndCanBeUndone()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            Assert.True(viewModel.HasEmptyPlaceholders);

            viewModel.FillEmpty();
            Assert.False(viewModel.HasEmptyPlaceholders);
            Assert.Equal(new[] { "a", "b", "a", "b" }, viewModel.Cells.Select(cell => cell.Image.Name));

            viewModel.Undo();
            Assert.True(viewModel.Cells[2].IsEmpty);
            Assert.True(viewModel.Cells[3].IsEmpty);
        }

        [Fact]
        public void TitleCaptionAndStepNumbers_AreDrawn_AndCanBeUndone()
        {
            var viewModel = CreateViewModel(out var configuration);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            int top = viewModel.Cells[0].Rect.Y;

            viewModel.Title = "Steps";
            Assert.True(viewModel.HasTitle);
            // The title takes a band above the placeholders
            Assert.True(viewModel.Cells[0].Rect.Y > top);
            Assert.Equal("Steps", viewModel.CreateDefinition().Title);

            viewModel.SealUndo();
            viewModel.Cells[1].Caption = "Click OK";
            Assert.Equal("Click OK", viewModel.CreateDefinition().Images[1].Caption);

            viewModel.SealUndo();
            viewModel.StepNumbers = true;
            Assert.Equal(new[] { 1, 2, 0, 0 }, viewModel.Cells.Select(cell => cell.Step));
            // The numbers follow the placeholders with an image
            viewModel.Swap(viewModel.Cells[1], viewModel.Cells[3]);
            Assert.Equal(new[] { 1, 0, 0, 2 }, viewModel.Cells.Select(cell => cell.Step));
            Assert.Equal("Click OK", viewModel.Cells[3].Caption);

            viewModel.Undo();
            viewModel.Undo();
            Assert.False(configuration.StepNumbers);
            Assert.Equal(0, viewModel.Cells[0].Step);
            viewModel.Undo();
            Assert.Equal(string.Empty, viewModel.Cells[1].Caption);
            viewModel.Undo();
            Assert.False(viewModel.HasTitle);
            Assert.Equal(top, viewModel.Cells[0].Rect.Y);
        }

        [Fact]
        public void Divider_MovesOneStep_UndoMakesItEqual_AnotherLayoutStartsEqual()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            Assert.Equal(2, viewModel.Dividers.Count);
            int width = viewModel.Cells[0].Rect.Width;

            viewModel.MoveDivider(true, 0, 40);
            viewModel.MoveDivider(true, 0, 40);
            Assert.True(viewModel.Cells[0].Rect.Width > width + 70);
            Assert.True(viewModel.Cells[1].Rect.Width < width - 70);

            viewModel.Undo();
            Assert.Equal(width, viewModel.Cells[0].Rect.Width);

            viewModel.MoveDividerOf(viewModel.Cells[1], true, -40);
            Assert.True(viewModel.Cells[0].Rect.Width < width);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.Id == "two_rows");
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.Id == "grid_2x2");
            Assert.Equal(width, viewModel.Cells[0].Rect.Width);
        }

        [Fact]
        public void BeforeAfter_LabelsTheImages_AnOwnCaptionWins()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.Id == "before_after");
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            var texts = Greenshot.Base.Languages.Texts.Get<ICollageLanguage>();

            var definition = viewModel.CreateDefinition();
            Assert.Equal(texts.LabelBefore, definition.Images[0].Caption);
            Assert.Equal(texts.LabelAfter, definition.Images[1].Caption);

            viewModel.Cells[1].Caption = "Fixed";
            Assert.Equal("Fixed", viewModel.CreateDefinition().Images[1].Caption);
        }

        [Fact]
        public void MovingASlider_IsOneUndoStep_UntilItIsSealed()
        {
            var viewModel = CreateViewModel(out var configuration);
            int spacing = viewModel.Spacing;

            viewModel.Spacing = spacing + 1;
            viewModel.Spacing = spacing + 2;
            viewModel.Spacing = spacing + 3;
            viewModel.SealUndo();
            viewModel.Spacing = spacing + 10;

            viewModel.Undo();
            Assert.Equal(spacing + 3, configuration.Spacing);
            viewModel.Undo();
            Assert.Equal(spacing, configuration.Spacing);
            Assert.False(viewModel.CanUndo);
        }

        [Fact]
        public void Zoom_Swap_AndLayout_CanBeUndone_AndANewChangeDropsTheRedo()
        {
            var viewModel = CreateViewModel(out var configuration);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            var a = viewModel.Cells[0].Image;
            var b = viewModel.Cells[1].Image;

            viewModel.Swap(viewModel.Cells[0], viewModel.Cells[1]);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.Id == "two_rows");
            viewModel.Undo();
            Assert.Equal("grid_2x2", configuration.Layout);
            Assert.Same(b, viewModel.Cells[0].Image);
            viewModel.Undo();
            Assert.Same(a, viewModel.Cells[0].Image);

            viewModel.Cells[1].ZoomBy(3);
            Assert.False(viewModel.CanRedo);
            viewModel.Undo();
            Assert.Equal(1, viewModel.Cells[1].Placement.Zoom, 3);
        }

        [Fact]
        public void OriginalSize_TheImagesDecideTheSizeOfTheCollage()
        {
            var viewModel = CreateViewModel(out var configuration);
            configuration.Margin = 10;
            configuration.Spacing = 10;
            viewModel.AddImages(new[] { Image("a", 400, 300), Image("b", 200, 500), Image("c", 100, 100) });

            viewModel.SizePurpose = CollageSizePurpose.Original;

            Assert.False(viewModel.IsSizeEditable);
            // Smaller than screen size: the look keeps the pixels as entered
            Assert.Equal(1, viewModel.LookScale, 6);
            Assert.Equal(2 * 10 + 10 + 2 * 400, viewModel.CollageWidth);
            Assert.Equal(2 * 10 + 10 + 2 * 500, viewModel.CollageHeight);
            var definition = viewModel.CreateDefinition();
            // The largest image of each direction is shown 1:1, the other one is fitted into its placeholder of 400 x 500
            Assert.Equal(new Size(400, 300), definition.Images[0].Placed.Size);
            Assert.Equal(new Size(200, 500), definition.Images[1].Placed.Size);
            // A smaller image fills its placeholder as always
            Assert.Equal(new Size(400, 400), definition.Images[2].Placed.Size);

            viewModel.Undo();
            Assert.Equal(1920, viewModel.CollageWidth);
        }
    
        [Fact]
        public void Look_GrowsWithTheSizeOfTheCollage()
        {
            var screen = CreateViewModel(out var configuration);
            configuration.Margin = 16;
            configuration.CornerRadius = 8;
            screen.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            var large = CreateViewModel(out var largeConfiguration);
            largeConfiguration.Margin = 16;
            largeConfiguration.CornerRadius = 8;
            largeConfiguration.Width = 3840;
            largeConfiguration.Height = 2160;
            large.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });

            var onScreen = screen.CreateDefinition();
            var twice = large.CreateDefinition();

            Assert.Equal(1920, onScreen.Width);
            Assert.Equal(16, onScreen.Images[0].Cell.X);
            Assert.Equal(8, onScreen.CornerRadius);
            Assert.Equal(3840, twice.Width);
            Assert.Equal(32, twice.Images[0].Cell.X);
            Assert.Equal(16, twice.CornerRadius);
        }

        [Fact]
        public void Look_InASmallCollage_KeepsThePixelsAsEntered()
        {
            var viewModel = CreateViewModel(out var configuration);
            configuration.Margin = 0;
            configuration.Spacing = 0;
            viewModel.AddImages(new[] { Image("a", 120, 240), Image("b", 120, 240) });
            viewModel.SizePurpose = CollageSizePurpose.Original;

            viewModel.Cells[0].BorderWidth = 2;
            Assert.Equal(2, viewModel.CreateDefinition().Images[0].BorderWidth);
            viewModel.Cells[0].BorderWidth = 10;
            Assert.Equal(10, viewModel.CreateDefinition().Images[0].BorderWidth);
        }

        [Fact]
        public void Rotate_SwapsWidthAndHeight_ShapeStaysWithThePlaceholder_BothCanBeUndone()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            var cell = viewModel.Cells[0];

            cell.Rotate(90);
            cell.Shape = CollageShape.Ellipse;
            viewModel.Swap(viewModel.Cells[0], viewModel.Cells[1]);

            Assert.Equal(CollageShape.Ellipse, viewModel.Cells[0].Shape);
            Assert.Equal(90, viewModel.Cells[1].Rotation);
            Assert.Equal(30, viewModel.Cells[1].Placement.PixelWidth);
            Assert.Equal(40, viewModel.Cells[1].Placement.PixelHeight);
            Assert.Equal(CollageShape.Ellipse, viewModel.CreateDefinition().Images[0].Shape);

            viewModel.Undo();
            viewModel.Undo();
            Assert.Equal(CollageShape.Rectangle, viewModel.Cells[0].Shape);
            viewModel.Undo();
            Assert.Equal(0, viewModel.Cells[0].Rotation);
        }
    
        [Fact]
        public void BackgroundImage_IsAnImageOfTheList_WithoutPlaceholder_AndCanBeUndone()
        {
            var viewModel = CreateViewModel(out var configuration);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsAuto);
            viewModel.AddImages(new[] { Image("a", 40, 30), Image("b", 40, 30) });
            Assert.Equal(2, viewModel.Cells.Count);

            var background = viewModel.AddBackgroundImage(Image("background", 40, 30));
            Assert.Equal(3, viewModel.Images.Count);
            Assert.True(background.IsBackground);
            Assert.Same(background.Data.Image, viewModel.CreateDefinition().BackgroundImage);
            // The automatic layout makes no placeholder for the background
            Assert.Equal(2, viewModel.Cells.Count);

            // Another image as background: the old one gets a placeholder
            var a = viewModel.Images[0];
            viewModel.BackgroundImage = a;
            Assert.True(a.IsBackground);
            Assert.False(background.IsBackground);
            Assert.Contains(viewModel.Cells, cell => cell.Image == background);
            Assert.DoesNotContain(viewModel.Cells, cell => cell.Image == a);

            // Removing the background image removes the background
            viewModel.Remove(a);
            Assert.Null(viewModel.BackgroundImage);
            Assert.Null(viewModel.CreateDefinition().BackgroundImage);

            viewModel.Undo();
            Assert.Same(a, viewModel.BackgroundImage);
            Assert.True(a.IsBackground);
            viewModel.Undo();
            Assert.Same(background, viewModel.BackgroundImage);
        }

        [Fact]
        public void ImagesNotKept_AreCapturesAndPastedImages_NotFiles()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("capture", 40, 30) });
            Assert.True(viewModel.HasImagesNotKept);
            Assert.True(viewModel.Images[0].IsNotKept);

            viewModel.Images[0].Data.FilePath = @"C:\images\capture.png";
            viewModel.NotifyKept();
            Assert.False(viewModel.HasImagesNotKept);
            Assert.True(viewModel.Images[0].IsKept);
        }

        [Fact]
        public void BestOrder_PressedAgain_GivesAnotherOrder()
        {
            var viewModel = CreateViewModel(out var configuration);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsSmart);
            viewModel.AddImages(new[] { Image("a", 90, 30), Image("b", 20, 50), Image("c", 40, 40), Image("d", 60, 30), Image("e", 30, 60) });

            viewModel.ArrangeBestOrder();
            var first = viewModel.Cells.Select(cell => cell.Image).ToList();
            viewModel.ArrangeBestOrder();
            var second = viewModel.Cells.Select(cell => cell.Image).ToList();

            Assert.NotEqual(first, second);
            Assert.Equal(first.OrderBy(image => image.Name), second.OrderBy(image => image.Name));
        }
            [Fact]
        public void Freeform_ImagesAreMovedResizedAndTilted_LayersKeepTheirPlace_AllCanBeUndone()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(new[] { Image("a", 80, 40), Image("b", 40, 40), Image("c", 40, 80) });
            Assert.Equal(3, viewModel.Cells.Count);
            var a = viewModel.Cells[0];
            Assert.True(a.IsFreeform);
            // In the shape of its image, slightly tilted
            Assert.Equal(2, a.Rect.Width / (double)a.Rect.Height, 1);
            Assert.NotEqual(0, a.Angle);
            var start = a.Rect;

            viewModel.MoveFrame(a, new Vector(30, 0));
            viewModel.MoveFrame(a, new Vector(20, 0));
            Assert.InRange(a.Rect.X, start.X + 49, start.X + 51);
            a.Tilt = 30;
            Assert.Equal(30, a.Angle, 3);
            viewModel.ResizeFrame(a, 2);
            Assert.InRange(a.Rect.Width, start.Width * 2 - 2, start.Width * 2 + 2);
            Assert.Equal(30, viewModel.CreateDefinition().Images[0].Angle, 3);

            // One step: the frame of the same image changed one after the other
            viewModel.Undo();
            Assert.Equal(start, a.Rect);

            viewModel.SealUndo();
            viewModel.MoveFrame(a, new Vector(10, 10));
            var moved = a.Rect;
            var top = viewModel.MoveToLayer(a, toFront: true);
            Assert.Equal(2, top.Index);
            Assert.Equal("a", top.Image.Name);
            Assert.Equal(moved, top.Rect);
            // The others stay where they were
            Assert.Equal("b", viewModel.Cells[0].Image.Name);

            viewModel.Remove(viewModel.Images.Single(image => image.Name == "b"));
            Assert.Equal(2, viewModel.Cells.Count);
            Assert.Equal(moved, viewModel.Cells[1].Rect);

            viewModel.Undo();
            viewModel.Undo();
            Assert.Equal("a", viewModel.Cells[0].Image.Name);
            Assert.Equal(moved, viewModel.Cells[0].Rect);
        }

        [Fact]
        public void SizePurpose_SetsTheSize_ExactPixelsCanBeEntered_UndoBringsThePurposeBack()
        {
            var viewModel = CreateViewModel(out var configuration);
            Assert.Equal(CollageSizePurpose.Screen, viewModel.SizePurpose);
            Assert.False(viewModel.IsSizeEditable);

            viewModel.SizePurpose = CollageSizePurpose.Print;
            Assert.Equal(3508, viewModel.CollageWidth);
            Assert.Equal(2480, viewModel.CollageHeight);
            viewModel.SizeShape = CollageSizeShape.Portrait;
            Assert.Equal(2480, viewModel.CollageWidth);
            Assert.Equal(3508, viewModel.CollageHeight);

            viewModel.Undo();
            Assert.Equal(CollageSizeShape.Landscape, viewModel.SizeShape);
            Assert.Equal(3508, viewModel.CollageWidth);
            viewModel.Undo();
            Assert.Equal(CollageSizePurpose.Screen, viewModel.SizePurpose);
            Assert.Equal(1920, viewModel.CollageWidth);

            viewModel.SizePurpose = CollageSizePurpose.Exact;
            Assert.True(viewModel.IsSizeEditable);
            viewModel.CollageWidth = 1234;
            Assert.Equal(1234, configuration.Width);
            Assert.Equal(CollageSizePurpose.Exact, viewModel.SizePurpose);
        }

        [Fact]
        public void SizePurpose_OptimizeKeepsTheLongerSide_TheShapeBecomesFree()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.Id == "two_columns");
            viewModel.AddImages(new[] { Image("a", 300, 400), Image("b", 300, 400) });

            viewModel.Optimize();

            Assert.Equal(CollageSizePurpose.Screen, viewModel.SizePurpose);
            Assert.Equal(CollageSizeShape.Free, viewModel.SizeShape);
            Assert.Equal(1920, System.Math.Max(viewModel.CollageWidth, viewModel.CollageHeight));
        }

        [Fact]
        public void Freeform_HasNoDividers_FullResolutionShowsTheImages1To1()
        {
            var viewModel = CreateViewModel(out var configuration);
            viewModel.AddImages(new[] { Image("a", 80, 40), Image("b", 40, 40) });
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.SizePurpose = CollageSizePurpose.Original;

            Assert.Empty(viewModel.Dividers);
            Assert.Equal(CollageSizePurpose.Original, viewModel.SizePurpose);
            Assert.False(viewModel.IsSizeEditable);
            // The starting grid shows the smallest image 1:1, the other one as large as it
            Assert.Equal(40, viewModel.Cells[1].Rect.Width);
            Assert.Equal(40, viewModel.Cells[1].Rect.Height);
            Assert.Equal(100, viewModel.Cells[1].FrameSize);
            Assert.NotEqual(configuration.Width, viewModel.CollageWidth);

            // 100 % makes the larger one 1:1 too, the collage grows with it
            int width = viewModel.CollageWidth;
            viewModel.Cells[0].FrameSize = 100;
            Assert.Equal(80, viewModel.Cells[0].Rect.Width);
            Assert.Equal(40, viewModel.Cells[0].Rect.Height);
            Assert.True(viewModel.CollageWidth > width, $"{viewModel.CollageWidth} is not larger than {width}");
        }

        [Fact]
        public void Freeform_AnotherShape_ScalesTheArrangementEvenly()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(new[] { Image("a", 300, 400), Image("b", 400, 300), Image("c", 400, 400) });
            viewModel.MoveFrame(viewModel.Cells[2], new Vector(200, 50));
            var landscape = viewModel.Cells.Select(cell => cell.Rect).ToList();

            viewModel.SizeShape = CollageSizeShape.Portrait;
            var portrait = viewModel.Cells.Select(cell => cell.Rect).ToList();

            // Smaller, but the same arrangement: sizes and distances shrink by the same factor
            double factor = portrait[0].Width / (double)landscape[0].Width;
            Assert.True(factor < 1, $"{factor}");
            // Within the rounding to whole pixels
            Assert.InRange(portrait[1].Width - landscape[1].Width * factor, -2, 2);
            Assert.InRange(portrait[2].X - portrait[0].X - (landscape[2].X - landscape[0].X) * factor, -2, 2);
            Assert.InRange(portrait[2].Y - portrait[0].Y - (landscape[2].Y - landscape[0].Y) * factor, -2, 2);
        }

            [Fact]
        public void Freeform_ArrangeInAShape_IsOneUndoStep()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(Enumerable.Range(0, 6).Select(i => Image($"image{i}", 40, 30)));
            var scattered = viewModel.Cells.Select(cell => cell.Rect).ToList();

            viewModel.ArrangeInShape(CollageShape.Heart);
            Assert.All(viewModel.Cells, cell => Assert.Equal(0, cell.Angle));
            Assert.NotEqual(scattered, viewModel.Cells.Select(cell => cell.Rect));

            viewModel.Undo();
            Assert.Equal(scattered, viewModel.Cells.Select(cell => cell.Rect));
        }
            [Fact]
        public void Freeform_ArrangeLikeALayout_PutsEveryImageIntoAPlaceholderOfIt_AsOneUndoStep()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(Enumerable.Range(0, 4).Select(i => Image($"image{i}", 40, 30)));
            var scattered = viewModel.Cells.Select(cell => cell.Rect).ToList();

            viewModel.ArrangeLikeLayout("grid_2x2");

            Assert.True(viewModel.IsFreeform);
            Assert.All(viewModel.Cells, cell => Assert.Equal(0, cell.Angle));
            var rects = viewModel.Cells.Select(cell => cell.Rect).ToList();
            // Four images side by side, none over another
            for (int i = 0; i < rects.Count; i++)
            {
                for (int j = i + 1; j < rects.Count; j++)
                {
                    var overlap = Rect.Intersect(new Rect(rects[i].X, rects[i].Y, rects[i].Width, rects[i].Height), new Rect(rects[j].X, rects[j].Y, rects[j].Width, rects[j].Height));
                    Assert.True(overlap.IsEmpty || overlap.Width * overlap.Height < 4, $"{rects[i]} and {rects[j]} overlap");
                }
            }

            viewModel.Undo();
            Assert.Equal(scattered, viewModel.Cells.Select(cell => cell.Rect));
        }

            [Fact]
        public void Freeform_AnImageMovedOverTheEdge_StaysInTheCollage()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(new[] { Image("a", 80, 40), Image("b", 40, 40) });
            // Far over the right edge
            viewModel.MoveFrame(viewModel.Cells[0], new Vector(viewModel.CollageWidth, 0));

            var definition = viewModel.CreateDefinition();

            Assert.Equal(viewModel.CollageWidth, definition.Width);
            Assert.True(definition.Images.All(image => image.Cell.X >= 0 && image.Cell.X + image.Cell.Width <= definition.Width),
                string.Join(", ", definition.Images.Select(image => image.Cell)));
        }

        [Fact]
        public void Freeform_WhileAnImageIsDragged_TheCollageKeepsItsScale()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.SelectedLayout = viewModel.Layouts.Single(layout => layout.IsFreeform);
            viewModel.AddImages(new[] { Image("a", 80, 40), Image("b", 40, 40) });
            int width = viewModel.Cells[1].Rect.Width;

            viewModel.BeginFrameDrag();
            viewModel.MoveFrame(viewModel.Cells[0], new Vector(viewModel.CollageWidth, 0));
            Assert.Equal(width, viewModel.Cells[1].Rect.Width);

            viewModel.EndFrameDrag();
            Assert.True(viewModel.Cells[1].Rect.Width < width, $"{viewModel.Cells[1].Rect.Width} is not smaller than {width}");
        }

        [Fact]
        public void FontAndCaptionSize_GoIntoTheResult_AndCanBeUndone()
        {
            var viewModel = CreateViewModel(out _);
            viewModel.AddImages(new[] { Image("a", 80, 40) });

            viewModel.CaptionSize = 150;
            viewModel.Font = "a font which surely isn't installed";
            Assert.Equal(150, viewModel.CreateDefinition().CaptionSize);
            Assert.Equal(viewModel.Font, viewModel.CreateDefinition().Font);

            viewModel.Undo();
            Assert.Equal(100, viewModel.CaptionSize);
        }
    }
}
