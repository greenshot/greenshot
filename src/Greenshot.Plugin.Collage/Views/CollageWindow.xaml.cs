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
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Dapplo.Windows.Clipboard;
using Greenshot.Base;
using Greenshot.Base.Controls;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Core.Export;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Threading;
using Greenshot.Base.Wpf;
using Greenshot.Editor.Views;
using Greenshot.Plugin.Collage.Destinations;
using Greenshot.Plugin.Collage.Files;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using log4net;
using ComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace Greenshot.Plugin.Collage.Views;

/// <summary>
/// The collage window: the collected images on top, the placeholders of the layout below, layout, size and look on the right.
/// Images are dragged into placeholders, placeholders onto each other (swap, with the number in the corner) or back to the images (empty).
/// In a placeholder the image fits, the mouse wheel or + and - zoom it, R turns it; an image with space around it or larger than its
/// placeholder is moved with the mouse or Shift and the arrows.
/// </summary>
public partial class CollageWindow : Window
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CollageWindow));

    /// <summary>
    /// The marker of a drag inside the window, the dragged item is kept in a field: a drag is synchronous
    /// </summary>
    private const string InternalDragFormat = "Greenshot.Collage.Item";

    /// <summary>
    /// Pixels of the preview a key press moves the image
    /// </summary>
    private const double MoveStep = 10;

    private readonly CollageViewModel _viewModel;
    private Point _dragStart;
    private CollageImageViewModel _pressedImage;
    private CollageCellViewModel _pressedCell;
    private CollageImageViewModel _draggedImage;
    private CollageCellViewModel _draggedCell;
    private CollageCellViewModel _movingCell;
    private Point _moveLast;
    // The user answered the question about the images which are only in the window, or saved them
    private bool _closeConfirmed;
    // Closed: files which are still being read are left
    private bool _closed;

    internal CollageWindow(CollageViewModel viewModel)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;
        InitializeComponent();
        try
        {
            Icon = GreenshotResources.GetGreenshotIcon().ToBitmapSource();
        }
        catch (Exception ex)
        {
            Log.Debug("Could not set the window icon", ex);
        }

        PreviewKeyDown += OnPreviewKeyDown;
        // A new click or key press starts a new undo step, holding a key or turning the wheel continues it
        PreviewMouseDown += (s, e) => _viewModel.SealUndo();
        DragOver += OnDragOver;
        Drop += OnDrop;
        Loaded += (s, e) =>
        {
            AddFilesButton.Focus();
            // After the window is shown, so the notice lies over it
            _ = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(ShowExperimentalNotice));
        };
        Closing += OnClosing;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        Closed += (s, e) =>
        {
            _closed = true;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
            _viewModel.Detach();
        };
    }

    private static ICollageLanguage CollageTexts => Texts.Get<ICollageLanguage>();

    /// <summary>
    /// Add images (e.g. a capture), the last one gets the keyboard
    /// </summary>
    internal void AddImages(IReadOnlyList<CollageImageData> images)
    {
        if (_viewModel.AddImages(images).Count > 0)
        {
            FocusSelectedImage();
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        // In a text field the keys belong to the text: Ctrl+Z, Ctrl+Y and Ctrl+V change the text, and typing a title or caption is one
        // undo step until another click or key outside the text field
        if (Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        if (!e.IsRepeat)
        {
            _viewModel.SealUndo();
        }

        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.Control && e.Key is Key.OemPlus or Key.Add or Key.OemMinus or Key.Subtract or Key.D0 or Key.NumPad0)
        {
            if (e.Key is Key.D0 or Key.NumPad0)
            {
                FitView();
            }
            else
            {
                ZoomView(e.Key is Key.OemPlus or Key.Add ? ViewZoomStep : 1 / ViewZoomStep, null);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.Z && modifiers == ModifierKeys.Control)
        {
            _viewModel.Undo();
            e.Handled = true;
        }
        else if ((e.Key == Key.Y && modifiers == ModifierKeys.Control) || (e.Key == Key.Z && modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
        {
            _viewModel.Redo();
            e.Handled = true;
        }
        else if (e.Key == Key.V && modifiers == ModifierKeys.Control)
        {
            AsyncCommand.Run(PasteAsync, "Paste an image into the collage");
            e.Handled = true;
        }
    }

    #region the images

    private void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        string patterns = string.Join(";", CollageImages.SupportedExtensions().OrderBy(extension => extension).Select(extension => "*" + extension));
        var files = FileDialogs.PickFilesToOpen(this, $"{CollageTexts.ImageFiles} ({patterns})|{patterns}", CollageTexts.AddFilesTitle);
        if (files.Count > 0)
        {
            AsyncCommand.Run(() => AddFilesAsync(files, null), "Add files to the collage");
        }
    }

    private void Paste_Click(object sender, RoutedEventArgs e) => AsyncCommand.Run(PasteAsync, "Paste an image into the collage");

    private async Task PasteAsync()
    {
        using var image = await ClipboardService.Current.GetImageAsync();
        if (image == null)
        {
            _viewModel.StatusText = CollageTexts.NoClipboardImage;
            return;
        }

        AddImages(new[] { CollageImages.FromImage(image, DateTime.Now.ToString("T", CultureInfo.CurrentCulture)) });
    }

    /// <summary>
    /// A region capture which goes into the collage, the window is hidden meanwhile so it isn't captured
    /// </summary>
    private void Capture_Click(object sender, RoutedEventArgs e) => AsyncCommand.Run(CaptureAsync, "Capture a region for the collage");

    private async Task CaptureAsync()
    {
        var runner = SimpleServiceProvider.Current.GetInstance<ICaptureFlowRunner>(isOptional: true);
        if (runner == null)
        {
            return;
        }

        // No destination: the image comes back here
        var recipe = new CaptureRecipe("collage_capture_region", CollageTexts.Capture)
            .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.Region))
            .AddNode(RecipeStepConfig.CreateSelection("select", Greenshot.Base.Interfaces.CaptureMode.Region));
        recipe.Flow = new RecipeFlowConfig("acquire")
            .AddTransition("acquire", "select");
        Hide();
        CollageImageData image;
        try
        {
            // The window is gone from the screen before the capture is taken
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            image = await runner.RunForImageAsync(recipe, (captured, details) => CollageImages.FromImage(captured, details?.Title ?? CollageTexts.Title));
        }
        finally
        {
            Show();
            Activate();
        }

        if (image != null)
        {
            AddImages(new[] { image });
        }
    }

    /// <summary>
    /// The live picture of a camera or capture card: every capture from its window goes into the collage. With "Close after capture" off
    /// the window stays open and each further capture runs this recipe again, so many pictures can be taken one after the other.
    /// </summary>
    private void CaptureDevice_Click(object sender, RoutedEventArgs e)
    {
        var runner = SimpleServiceProvider.Current.GetInstance<ICaptureFlowRunner>(isOptional: true);
        if (runner == null)
        {
            return;
        }

        var recipe = new CaptureRecipe("collage_capture_device", CollageTexts.CaptureDevice)
            .AddNode(RecipeStepConfig.CreateSource("acquire", CaptureSourceType.CaptureDevice, captureMouse: false).Set("Preview", true))
            .AddNode(RecipeStepConfig.CreateDestinations("collage", new[] { CollageDestination.DesignationName }));
        recipe.Flow = new RecipeFlowConfig("acquire")
            .AddTransition("acquire", "collage");
        runner.Start(recipe);
    }

    private void RemoveImage_Click(object sender, RoutedEventArgs e) => RemoveSelectedImage();

    private void EmptyAll_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.EmptyAll();
        // The button is disabled now: the keyboard goes to the first placeholder
        if (_viewModel.Cells.Count > 0)
        {
            FocusCell(_viewModel.Cells[0]);
        }
    }

    private void FillEmpty_Click(object sender, RoutedEventArgs e) => _viewModel.FillEmpty();

    private void Optimize_Click(object sender, RoutedEventArgs e) => _viewModel.Optimize();

    private void RemoveSelectedImage()
    {
        _viewModel.Remove(_viewModel.SelectedImage);
        if (_viewModel.HasImages)
        {
            FocusSelectedImage();
        }
        else
        {
            AddFilesButton.Focus();
        }
    }

    private void ImageList_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Delete:
                RemoveSelectedImage();
                e.Handled = true;
                break;
            case Key.B when _viewModel.SelectedImage != null && Keyboard.Modifiers == ModifierKeys.None:
                ToggleBackground(_viewModel.SelectedImage);
                e.Handled = true;
                break;
            case Key.Enter when _viewModel.SelectedImage != null:
                // Into the selected placeholder, else the first empty one
                var cell = _viewModel.SelectedCell ?? _viewModel.Cells.FirstOrDefault(c => c.IsEmpty);
                _viewModel.Place(_viewModel.SelectedImage, cell);
                FocusCell(cell);
                e.Handled = true;
                break;
        }
    }

    private void ImageList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        _pressedImage = ItemAt<CollageImageViewModel>(ImageList, e.OriginalSource);
    }

    private void ImageList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _pressedImage == null || !IsDragDistance(e.GetPosition(null)))
        {
            return;
        }

        _draggedImage = _pressedImage;
        _pressedImage = null;
        try
        {
            DragDrop.DoDragDrop(ImageList, new DataObject(InternalDragFormat, InternalDragFormat), DragDropEffects.Copy);
        }
        finally
        {
            _draggedImage = null;
            ClearDropTargets();
        }
    }

    /// <summary>
    /// A placeholder dragged here is emptied, files and images from other programs are added
    /// </summary>
    private void ImageList_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = _draggedCell != null ? DragDropEffects.Move : ExternalEffects(e);
        e.Handled = true;
    }

    private void ImageList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (_draggedCell != null)
        {
            _viewModel.Clear(_draggedCell);
            return;
        }

        AddExternal(e.Data, null);
    }

    /// <summary>
    /// The x on the image of a placeholder: the placeholder is emptied
    /// </summary>
    private void EmptyCell_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as FrameworkElement)?.DataContext is CollageCellViewModel cell)
        {
            _viewModel.Clear(cell);
            FocusCell(cell);
        }
    }

    /// <summary>
    /// The x on an image
    /// </summary>
    private void RemoveTile_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if ((sender as FrameworkElement)?.DataContext is not CollageImageViewModel image)
        {
            return;
        }

        _viewModel.SelectedImage = image;
        RemoveSelectedImage();
    }

    private void ToggleBackground(CollageImageViewModel image) => _viewModel.BackgroundImage = image.IsBackground ? null : image;

    /// <summary>
    /// The menu of an image (right click, Shift+F10 or the menu key), in the theme of Greenshot
    /// </summary>
    private void ImageList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var image = ItemAt<CollageImageViewModel>(ImageList, e.OriginalSource) ?? _viewModel.SelectedImage;
        if (image == null)
        {
            return;
        }

        _viewModel.SelectedImage = image;
        FocusSelectedImage();
        var texts = CollageTexts;
        var menu = ThemedMenu.CreateContextMenu();
        AddMenuItem(menu, image.IsBackground ? texts.NoBackgroundImage : texts.UseAsBackground, true, () => ToggleBackground(image));
        AddMenuItem(menu, texts.SaveImageAs, true, () => AsyncCommand.Run(() => SaveImageAsAsync(image), "Save an image of the collage"));
        menu.Items.Add(ThemedMenu.CreateSeparator());
        AddMenuItem(menu, texts.RemoveThisImage, true, () =>
        {
            _viewModel.SelectedImage = image;
            RemoveSelectedImage();
        });
        menu.PlacementTarget = ImageList.ItemContainerGenerator.ContainerFromItem(image) as UIElement ?? ImageList;
        menu.IsOpen = true;
    }

    private void FocusSelectedImage()
    {
        var image = _viewModel.SelectedImage;
        if (image == null)
        {
            return;
        }

        ImageList.ScrollIntoView(image);
        ImageList.UpdateLayout();
        (ImageList.ItemContainerGenerator.ContainerFromItem(image) as ListBoxItem)?.Focus();
    }

    #endregion

    #region the view

    private const double ViewZoomStep = 1.25;
    private const double MinViewZoom = 0.1;
    private const double MaxViewZoom = 10;
    // The view shows the whole collage (and in the free layout every image), it follows when that changes
    private bool _viewFitted = true;
    private bool _fitPending;
    private Point? _panLast;

    private void OnViewModelPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CollageViewModel.PreviewScale) or nameof(CollageViewModel.ClipsImages))
        {
            ScheduleFit();
        }
    }

    /// <summary>
    /// Fit the view again once the collage is arranged, not while an image is dragged: the view would move under the mouse
    /// </summary>
    private void ScheduleFit()
    {
        if (!_viewFitted)
        {
            UpdateViewZoomText();
            return;
        }

        if (_fitPending || Mouse.LeftButton == MouseButtonState.Pressed)
        {
            return;
        }

        _fitPending = true;
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _fitPending = false;
            if (_viewFitted)
            {
                FitView();
            }
        }));
    }

    /// <summary>
    /// Show the whole collage; in the free layout also an image dragged over its edge
    /// </summary>
    private void FitView()
    {
        double width = _viewModel.PreviewWidth;
        double height = _viewModel.PreviewHeight;
        var bounds = new Rect(0, 0, width, height);
        if (!_viewModel.ClipsImages)
        {
            foreach (var cell in _viewModel.Cells)
            {
                var rect = new Rect(cell.Left, cell.Top, cell.Width, cell.Height);
                var turn = new RotateTransform(cell.Angle, rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
                bounds.Union(turn.TransformBounds(rect));
            }
        }

        var matrix = Matrix.Identity;
        var padding = PreviewArea.Padding;
        var border = PreviewArea.BorderThickness;
        double availableWidth = PreviewArea.ActualWidth - padding.Left - padding.Right - border.Left - border.Right;
        double availableHeight = PreviewArea.ActualHeight - padding.Top - padding.Bottom - border.Top - border.Bottom;
        if (bounds != new Rect(0, 0, width, height) && bounds.Width > 0 && bounds.Height > 0 && availableWidth > 0 && availableHeight > 0)
        {
            double scale = Math.Min(1, Math.Min(availableWidth / bounds.Width, availableHeight / bounds.Height));
            matrix.Translate(-(bounds.X + bounds.Width / 2), -(bounds.Y + bounds.Height / 2));
            matrix.Scale(scale, scale);
            matrix.Translate(width / 2, height / 2);
        }

        SetView(matrix, true);
    }

    /// <param name="factor">larger than 1 zooms in</param>
    /// <param name="around">the point which stays where it is, in the collage; null for the middle of what is shown</param>
    private void ZoomView(double factor, Point? around)
    {
        var matrix = ViewTransform.Matrix;
        double zoom = matrix.M11 > 0 ? matrix.M11 : 1;
        factor = Math.Max(MinViewZoom / zoom, Math.Min(MaxViewZoom / zoom, factor));
        var center = around ?? PreviewArea.TranslatePoint(new Point(PreviewArea.ActualWidth / 2, PreviewArea.ActualHeight / 2), CollageView);
        var scale = Matrix.Identity;
        scale.ScaleAt(factor, factor, center.X, center.Y);
        SetView(scale * matrix, false);
    }

    private void SetView(Matrix matrix, bool fitted)
    {
        _viewFitted = fitted;
        ViewTransform.Matrix = matrix;
        UpdateViewZoomText();
    }

    /// <summary>
    /// The zoom compared to the pixels of the collage, 100 % shows it in its own size
    /// </summary>
    private void UpdateViewZoomText() =>
        ViewZoomText.Text = string.Format(CultureInfo.CurrentCulture, CollageTexts.Percent, Math.Round(ViewTransform.Matrix.M11 * _viewModel.PreviewScale * 100));

    private void ViewZoomIn_Click(object sender, RoutedEventArgs e) => ZoomView(ViewZoomStep, null);

    private void ViewZoomOut_Click(object sender, RoutedEventArgs e) => ZoomView(1 / ViewZoomStep, null);

    private void ViewFit_Click(object sender, RoutedEventArgs e) => FitView();

    /// <summary>
    /// Ctrl+wheel zooms the view, the point under the mouse stays there
    /// </summary>
    private void PreviewArea_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        ZoomView(e.Delta > 0 ? ViewZoomStep : 1 / ViewZoomStep, e.GetPosition(CollageView));
        e.Handled = true;
    }

    /// <summary>
    /// The middle mouse button, or the left one beside the collage, moves the view
    /// </summary>
    private void PreviewArea_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && ReferenceEquals(e.OriginalSource, PreviewArea)))
        {
            _panLast = e.GetPosition(PreviewArea);
            PreviewArea.CaptureMouse();
            PreviewArea.Cursor = Cursors.SizeAll;
            e.Handled = true;
        }
    }

    private void PreviewArea_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_panLast is not { } last)
        {
            return;
        }

        var position = e.GetPosition(PreviewArea);
        var matrix = ViewTransform.Matrix;
        matrix.Translate(position.X - last.X, position.Y - last.Y);
        _panLast = position;
        SetView(matrix, false);
        e.Handled = true;
    }

    private void PreviewArea_PreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_panLast != null)
        {
            PreviewArea.ReleaseMouseCapture();
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left)
        {
            // A dragged image can have grown the collage
            ScheduleFit();
        }
    }

    private void PreviewArea_LostMouseCapture(object sender, MouseEventArgs e)
    {
        _panLast = null;
        PreviewArea.Cursor = null;
    }

    #endregion

    #region the placeholders

    private void PreviewArea_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var padding = PreviewArea.Padding;
        var border = PreviewArea.BorderThickness;
        _viewModel.SetPreviewArea(e.NewSize.Width - padding.Left - padding.Right - border.Left - border.Right,
            e.NewSize.Height - padding.Top - padding.Bottom - border.Top - border.Bottom);
    }

    private void CellList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(null);
        var cell = ItemAt<CollageCellViewModel>(CellList, e.OriginalSource);
        _pressedCell = null;
        // The x empties the placeholder: no move or drag
        if (cell == null || IsOnTagged(e.OriginalSource, "RemoveButton"))
        {
            return;
        }

        // Free layout: dragging moves the whole image, with Ctrl it moves the image inside its frame (zoomed in, like in the other layouts)
        bool insideFrame = Keyboard.Modifiers == ModifierKeys.Control && cell.CanMoveImage && !IsOnTagged(e.OriginalSource, "ResizeGrip") && !IsOnTagged(e.OriginalSource, "TiltGrip");
        if (cell.IsFreeform && !insideFrame && !IsOnSwapGrip(e.OriginalSource))
        {
            StartFrameDrag(cell, e);
            return;
        }

        if (!IsOnSwapGrip(e.OriginalSource) && cell.CanMoveImage)
        {
            // An image with space around it, or larger than its placeholder, is moved with the mouse
            _movingCell = cell;
            _moveLast = e.GetPosition(CellList);
            FocusCell(cell);
            CellList.CaptureMouse();
            e.Handled = true;
            return;
        }

        if (!cell.IsEmpty)
        {
            _pressedCell = cell;
        }
    }

    private void CellList_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        if (_frameCell != null)
        {
            DragFrame(e.GetPosition(CellList));
            e.Handled = true;
            return;
        }

        if (_movingCell != null)
        {
            var position = e.GetPosition(CellList);
            var delta = position - _moveLast;
            _moveLast = position;
            if (_movingCell.Scale > 0)
            {
                _movingCell.MoveImage(delta / _movingCell.Scale);
            }

            e.Handled = true;
            return;
        }

        if (_pressedCell == null || !IsDragDistance(e.GetPosition(null)))
        {
            return;
        }

        _draggedCell = _pressedCell;
        _pressedCell = null;
        try
        {
            DragDrop.DoDragDrop(CellList, new DataObject(InternalDragFormat, InternalDragFormat), DragDropEffects.Move);
        }
        finally
        {
            _draggedCell = null;
            ClearDropTargets();
        }
    }

    private void CellList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        _pressedCell = null;
        if (_movingCell != null || _frameCell != null)
        {
            _movingCell = null;
            _frameCell = null;
            CellList.ReleaseMouseCapture();
            _viewModel.EndFrameDrag();
            e.Handled = true;
        }
    }

    /// <summary>
    /// E.g. Alt+Tab while moving an image: the move ends
    /// </summary>
    #region dividers

    private CollageDividerViewModel _draggedDivider;
    private Point _dividerLast;

    private void Divider_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not CollageDividerViewModel divider)
        {
            return;
        }

        e.Handled = true;
        if (e.ClickCount == 2)
        {
            _viewModel.ResetDividers(divider.IsVertical);
            return;
        }

        _draggedDivider = divider;
        _dividerLast = e.GetPosition(CellList);
        ((UIElement)sender).CaptureMouse();
    }

    private void Divider_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggedDivider == null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var position = e.GetPosition(CellList);
        double scale = _viewModel.PreviewScale;
        double moved = _draggedDivider.IsVertical ? position.X - _dividerLast.X : position.Y - _dividerLast.Y;
        if (scale <= 0 || Math.Abs(moved) < 1)
        {
            return;
        }

        _dividerLast = position;
        _viewModel.MoveDivider(_draggedDivider.IsVertical, _draggedDivider.Index, moved / scale);
    }

    private void Divider_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggedDivider != null)
        {
            _draggedDivider = null;
            ((UIElement)sender).ReleaseMouseCapture();
            e.Handled = true;
        }
    }

    private void Divider_LostMouseCapture(object sender, MouseEventArgs e) => _draggedDivider = null;

    #endregion

    private void CellList_LostMouseCapture(object sender, MouseEventArgs e)
    {
        _movingCell = null;
        _frameCell = null;
        _viewModel.EndFrameDrag();
    }

    // The notice is shown once while Greenshot runs, not every time a collage is started
    private static bool _experimentalNoticeShown;

    /// <summary>
    /// The collage is a beta feature: whoever uses it is told once that it may not stay, in a message which is clicked away instead of
    /// text which takes room in the window
    /// </summary>
    private void ShowExperimentalNotice()
    {
        if (_experimentalNoticeShown || !IsLoaded)
        {
            return;
        }

        _experimentalNoticeShown = true;
        var texts = Texts.Get<ICollageLanguage>();
        ThemedMessageBox.Show(this, texts.ExperimentalTitle + " " + texts.ExperimentalNotice, Title, MessageBoxButton.OK, MessageBoxImage.Information);
    }

        #region free layout

    private enum FrameDrag
    {
        Move,
        Resize,
        Tilt
    }

    // The image of the free layout which is dragged, and how
    private CollageCellViewModel _frameCell;
    private FrameDrag _frameDrag;
    private Point _frameLast;
    private double _tiltStart;
    private double _tiltMouseStart;

    /// <summary>
    /// The angle of the point around the center of the placeholder, in degrees, clockwise from the right
    /// </summary>
    private static double AngleAround(CollageCellViewModel cell, Point position) =>
        Math.Atan2(position.Y - (cell.Top + cell.Height / 2), position.X - (cell.Left + cell.Width / 2)) * 180 / Math.PI;

    private static double DistanceToCenter(CollageCellViewModel cell, Point position) =>
        (position - new Point(cell.Left + cell.Width / 2, cell.Top + cell.Height / 2)).Length;

    /// <summary>
    /// The image of the free layout is dragged: the corner resizes it, the round handle tilts it, anywhere else moves it
    /// </summary>
    private void StartFrameDrag(CollageCellViewModel cell, MouseButtonEventArgs e)
    {
        _frameCell = cell;
        _frameLast = e.GetPosition(CellList);
        _frameDrag = IsOnTagged(e.OriginalSource, "ResizeGrip") ? FrameDrag.Resize
            : IsOnTagged(e.OriginalSource, "TiltGrip") ? FrameDrag.Tilt
            : FrameDrag.Move;
        _tiltStart = cell.Angle;
        _tiltMouseStart = AngleAround(cell, _frameLast);
        // A new drag is an undo step of its own
        _viewModel.SealUndo();
        // The collage keeps its size and scale while the image is dragged
        _viewModel.BeginFrameDrag();
        FocusCell(cell);
        CellList.CaptureMouse();
        e.Handled = true;
    }

    /// <summary>
    /// Dragged images snap to the others and to the collage, Alt held down drags without (as in GreenBoard)
    /// </summary>
    private static bool Snaps => !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);

    private void DragFrame(Point position)
    {
        var cell = _frameCell;
        double scale = _viewModel.PreviewScale;
        if (scale <= 0)
        {
            return;
        }

        switch (_frameDrag)
        {
            case FrameDrag.Move:
                _viewModel.MoveFrame(cell, (position - _frameLast) / scale, Snaps);
                break;
            case FrameDrag.Resize:
                double before = DistanceToCenter(cell, _frameLast);
                double after = DistanceToCenter(cell, position);
                if (before < 2 || after < 2)
                {
                    // Too near the center to tell the size
                    return;
                }

                _viewModel.ResizeFrame(cell, after / before, Snaps);
                break;
            case FrameDrag.Tilt:
                double angle = _tiltStart + AngleAround(cell, position) - _tiltMouseStart;
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
                {
                    // Shift: in steps of 15 degrees
                    angle = Math.Round(angle / 15) * 15;
                }

                _viewModel.TiltFrame(cell, angle - cell.Angle);
                break;
        }

        _frameLast = position;
    }

    /// <summary>
    /// The keys of the free layout on a placeholder: Alt+arrow moves the image, Alt+plus and Alt+minus resize it, Alt+comma and Alt+period
    /// tilt it, Page Up and Page Down put it over or under the others
    /// </summary>
    /// <returns>the key was used</returns>
    private bool FreeformKey(CollageCellViewModel cell, KeyEventArgs e, double step)
    {
        var modifiers = Keyboard.Modifiers;
        if (e.Key == Key.System && modifiers == ModifierKeys.Alt)
        {
            switch (e.SystemKey)
            {
                case Key.Left or Key.Right or Key.Up or Key.Down:
                    _viewModel.MoveFrame(cell, Arrow(e.SystemKey, step));
                    return true;
                case Key.OemPlus or Key.Add:
                    _viewModel.ResizeFrame(cell, 1.05);
                    return true;
                case Key.OemMinus or Key.Subtract:
                    _viewModel.ResizeFrame(cell, 1 / 1.05);
                    return true;
                case Key.OemComma:
                    _viewModel.TiltFrame(cell, -1);
                    return true;
                case Key.OemPeriod:
                    _viewModel.TiltFrame(cell, 1);
                    return true;
            }

            return false;
        }

        if (modifiers == ModifierKeys.None && e.Key is Key.PageUp or Key.PageDown)
        {
            FocusCell(_viewModel.MoveToLayer(cell, e.Key == Key.PageUp));
            return true;
        }

        return false;
    }

    /// <summary>
    /// The shapes the images can be arranged into, in a menu under the button
    /// </summary>
    /// <summary>
    /// Free layout: every image into a placeholder of the clicked layout, as a start to move them from
    /// </summary>
    private void StartFromLayout_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is CollageLayoutViewModel layout)
        {
            _viewModel.ArrangeLikeLayout(layout.Id);
        }
    }

    /// <summary>
    /// Free layout: put the images into a shape, or scatter them as at the start
    /// </summary>
    private void Arrange_Click(object sender, RoutedEventArgs e)
    {
        var texts = CollageTexts;
        var menu = ThemedMenu.CreateContextMenu();
        AddMenuItem(menu, texts.ArrangeGrid, true, () => _viewModel.ArrangeInShape(null));
        menu.Items.Add(ThemedMenu.CreateSeparator());
        foreach (var shape in _viewModel.Shapes)
        {
            var value = shape.Value;
            AddMenuItem(menu, shape.Name, true, () => _viewModel.ArrangeInShape(value));
        }

        menu.PlacementTarget = (UIElement)sender;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void BringToFront_Click(object sender, RoutedEventArgs e) => FocusCell(_viewModel.MoveToLayer(_viewModel.SelectedCell, toFront: true));

    private void SendToBack_Click(object sender, RoutedEventArgs e) => FocusCell(_viewModel.MoveToLayer(_viewModel.SelectedCell, toFront: false));

    #endregion

    /// <summary>
    /// The wheel zooms the image of the placeholder under the mouse, the point under the mouse stays there
    /// </summary>
    private void CellList_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var cell = ItemAt<CollageCellViewModel>(CellList, e.OriginalSource);
        if (cell == null || cell.IsEmpty || cell.Scale <= 0)
        {
            return;
        }

        var position = e.GetPosition(CellList);
        var center = new Vector((position.X - cell.Left - cell.Width / 2) / cell.Scale, (position.Y - cell.Top - cell.Height / 2) / cell.Scale);
        cell.ZoomBy(e.Delta > 0 ? CollageCellViewModel.ZoomStep : 1 / CollageCellViewModel.ZoomStep, center);
        FocusCell(cell);
        e.Handled = true;
    }

    private void CellList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var cell = _viewModel.SelectedCell;
        if (cell == null || e.OriginalSource is not ListBoxItem)
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        double step = cell.Scale > 0 ? MoveStep / cell.Scale : MoveStep;
        e.Handled = true;
        if (cell.IsFreeform && FreeformKey(cell, e, step))
        {
            return;
        }

        // Alt+arrow moves the divider at the edge of the placeholder (Alt keys come as system keys)
        if (e.Key == Key.System && modifiers == ModifierKeys.Alt && e.SystemKey is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            var arrow = Arrow(e.SystemKey, step);
            bool vertical = arrow.Y == 0;
            _viewModel.MoveDividerOf(cell, vertical, vertical ? arrow.X : arrow.Y);
            return;
        }

        switch (e.Key)
        {
            case Key.Enter when modifiers == ModifierKeys.None:
                PlaceSelectedImage(cell);
                break;
            case Key.Delete or Key.Back when modifiers == ModifierKeys.None:
                _viewModel.Clear(cell);
                break;
            case Key.Left or Key.Up when modifiers == ModifierKeys.Control:
                SwapWith(cell, -1);
                break;
            case Key.Right or Key.Down when modifiers == ModifierKeys.Control:
                SwapWith(cell, 1);
                break;
            case Key.Left or Key.Right or Key.Up or Key.Down when modifiers == ModifierKeys.Shift:
                cell.MoveImage(Arrow(e.Key, step));
                break;
            case Key.Left or Key.Up when modifiers == ModifierKeys.None:
                FocusCell(_viewModel.Neighbour(cell, -1) ?? cell);
                break;
            case Key.Right or Key.Down when modifiers == ModifierKeys.None:
                FocusCell(_viewModel.Neighbour(cell, 1) ?? cell);
                break;
            case Key.OemPlus or Key.Add:
                cell.ZoomBy(CollageCellViewModel.ZoomStep);
                break;
            case Key.OemMinus or Key.Subtract:
                cell.ZoomBy(1 / CollageCellViewModel.ZoomStep);
                break;
            case Key.D0 or Key.NumPad0 when modifiers == ModifierKeys.None:
                cell.ZoomToFit();
                break;
            case Key.F when modifiers == ModifierKeys.None:
                cell.ZoomToFill();
                break;
            case Key.R when modifiers == ModifierKeys.None:
                cell.Rotate(90);
                break;
            case Key.R when modifiers == ModifierKeys.Shift:
                cell.Rotate(-90);
                break;
            default:
                e.Handled = false;
                break;
        }
    }

    /// <summary>
    /// The direction of an arrow key, step long
    /// </summary>
    private static Vector Arrow(Key key, double step) => key switch
    {
        Key.Left => new Vector(-step, 0),
        Key.Right => new Vector(step, 0),
        Key.Up => new Vector(0, -step),
        Key.Down => new Vector(0, step),
        _ => new Vector(),
    };

    private void PlaceSelectedImage(CollageCellViewModel cell)
    {
        if (_viewModel.SelectedImage != null)
        {
            _viewModel.Place(_viewModel.SelectedImage, cell);
        }
    }

    /// <summary>
    /// The image goes to the placeholder before or after, the keyboard follows it
    /// </summary>
    private void SwapWith(CollageCellViewModel cell, int direction)
    {
        var other = _viewModel.Neighbour(cell, direction);
        if (other == null)
        {
            return;
        }

        _viewModel.Swap(cell, other);
        FocusCell(other);
    }

    /// <summary>
    /// The menu of a placeholder (right click, Shift+F10 or the menu key), in the theme of Greenshot
    /// </summary>
    private void CellList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var cell = ItemAt<CollageCellViewModel>(CellList, e.OriginalSource) ?? _viewModel.SelectedCell;
        if (cell == null)
        {
            return;
        }

        FocusCell(cell);
        var texts = CollageTexts;
        var menu = ThemedMenu.CreateContextMenu();
        AddMenuItem(menu, texts.Place, _viewModel.SelectedImage != null, () => PlaceSelectedImage(cell));
        AddMenuItem(menu, texts.EmptyPlaceholder, !cell.IsEmpty, () => _viewModel.Clear(cell));
        menu.Items.Add(ThemedMenu.CreateSeparator());
        AddMenuItem(menu, texts.ZoomIn, !cell.IsEmpty, () => cell.ZoomBy(CollageCellViewModel.ZoomStep));
        AddMenuItem(menu, texts.ZoomOut, !cell.IsEmpty, () => cell.ZoomBy(1 / CollageCellViewModel.ZoomStep));
        AddMenuItem(menu, texts.ZoomFit, !cell.IsEmpty, cell.ZoomToFit);
        AddMenuItem(menu, texts.ZoomFill, !cell.IsEmpty, cell.ZoomToFill);
        menu.Items.Add(ThemedMenu.CreateSeparator());
        AddMenuItem(menu, texts.RotateLeft, !cell.IsEmpty, () => cell.Rotate(-90));
        AddMenuItem(menu, texts.RotateRight, !cell.IsEmpty, () => cell.Rotate(90));
        menu.Items.Add(ThemedMenu.CreateSeparator());
        AddMenuItem(menu, texts.SwapPrevious, _viewModel.Neighbour(cell, -1) != null, () => SwapWith(cell, -1));
        AddMenuItem(menu, texts.SwapNext, _viewModel.Neighbour(cell, 1) != null, () => SwapWith(cell, 1));
        if (cell.IsFreeform)
        {
            menu.Items.Add(ThemedMenu.CreateSeparator());
            AddMenuItem(menu, texts.BringToFront, cell.Index < _viewModel.Cells.Count - 1, () => FocusCell(_viewModel.MoveToLayer(cell, toFront: true)));
            AddMenuItem(menu, texts.SendToBack, cell.Index > 0, () => FocusCell(_viewModel.MoveToLayer(cell, toFront: false)));
        }
        menu.PlacementTarget = CellList.ItemContainerGenerator.ContainerFromItem(cell) as UIElement ?? CellList;
        menu.IsOpen = true;
    }

    private static void AddMenuItem(ContextMenu menu, string text, bool enabled, Action action)
    {
        var item = ThemedMenu.CreateItem(text, null, action);
        item.IsEnabled = enabled;
        menu.Items.Add(item);
    }

    private void CellList_DragOver(object sender, DragEventArgs e)
    {
        var target = ItemAt<CollageCellViewModel>(CellList, e.OriginalSource);
        SetDropTarget(target);
        if (_draggedImage != null)
        {
            e.Effects = target != null ? DragDropEffects.Copy : DragDropEffects.None;
        }
        else if (_draggedCell != null)
        {
            e.Effects = target != null && target != _draggedCell ? DragDropEffects.Move : DragDropEffects.None;
        }
        else
        {
            e.Effects = ExternalEffects(e);
        }

        e.Handled = true;
    }

    private void CellList_DragLeave(object sender, DragEventArgs e) => ClearDropTargets();

    private void CellList_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        ClearDropTargets();
        var target = ItemAt<CollageCellViewModel>(CellList, e.OriginalSource);
        if (_draggedImage != null)
        {
            _viewModel.Place(_draggedImage, target);
        }
        else if (_draggedCell != null)
        {
            _viewModel.Swap(_draggedCell, target);
        }
        else
        {
            AddExternal(e.Data, target);
            return;
        }

        if (target != null)
        {
            FocusCell(target);
        }
    }

    private void SetDropTarget(CollageCellViewModel target)
    {
        foreach (var cell in _viewModel.Cells)
        {
            cell.IsDropTarget = cell == target;
        }
    }

    private void ClearDropTargets() => SetDropTarget(null);

    private void FocusCell(CollageCellViewModel cell)
    {
        if (cell == null)
        {
            return;
        }

        _viewModel.SelectedCell = cell;
        CellList.UpdateLayout();
        (CellList.ItemContainerGenerator.ContainerFromItem(cell) as ListBoxItem)?.Focus();
    }

    private static bool IsOnSwapGrip(object source) => IsOnTagged(source, "SwapGrip");

    /// <summary>
    /// The source is (in) an element of the placeholder with the tag, e.g. the number to swap or the x
    /// </summary>
    private static bool IsOnTagged(object source, string tag)
    {
        for (var current = source as DependencyObject; current != null && current is not ListBoxItem; current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement element && Equals(element.Tag, tag))
            {
                return true;
            }
        }

        return false;
    }

    #endregion

    #region drops from other programs

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = _draggedImage != null || _draggedCell != null ? DragDropEffects.None : ExternalEffects(e);
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        if (_draggedImage == null && _draggedCell == null)
        {
            AddExternal(e.Data, null);
        }
    }

    private static DragDropEffects ExternalEffects(DragEventArgs e) =>
        CanReadExternal(e.Data) && (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy : DragDropEffects.None;

    /// <summary>
    /// Files from Explorer, or an image (e.g. from a browser)
    /// </summary>
    private static bool CanReadExternal(IDataObject data)
    {
        try
        {
            if (data == null || data.GetDataPresent(InternalDragFormat))
            {
                return false;
            }

            if (data.GetDataPresent(DataFormats.FileDrop))
            {
                return true;
            }

            if (data is not ComDataObject comDataObject)
            {
                return false;
            }

            using var reader = new DataObjectReader(comDataObject);
            return ClipboardHelper.ContainsImage(reader);
        }
        catch (Exception ex)
        {
            // A source which can't give its data
            Log.Debug("The dragged data can't be read", ex);
            return false;
        }
    }

    /// <summary>
    /// Add what another program dropped; the first image goes into the placeholder it was dropped on
    /// </summary>
    private void AddExternal(IDataObject data, CollageCellViewModel target)
    {
        try
        {
            // The data object is only valid during the drop: read it now
            var paths = (data?.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>()).Where(path => !string.IsNullOrEmpty(path)).ToList();
            if (paths.Count > 0)
            {
                AsyncCommand.Run(() => AddFilesAsync(paths, target), "Add dropped files to the collage");
                return;
            }

            if (data is not ComDataObject comDataObject)
            {
                return;
            }

            using var reader = new DataObjectReader(comDataObject);
            using var bitmap = ClipboardHelper.GetFirstImage(reader);
            if (bitmap != null)
            {
                AddAndPlace(new[] { CollageImages.FromImage(bitmap, DateTime.Now.ToString("T", CultureInfo.CurrentCulture)) }, target?.Index ?? -1);
            }
        }
        catch (Exception ex)
        {
            Log.Warn("The dropped data can't be read", ex);
        }
    }

    /// <summary>
    /// Read the files one by one on the thread pool and add every image as soon as it is read: with many or big files the images appear
    /// one after another. The first one goes into the placeholder it was dropped on. All of them are one undo step, unless the user
    /// changes something in between.
    /// </summary>
    private async Task AddFilesAsync(IReadOnlyList<string> paths, CollageCellViewModel target)
    {
        // The automatic layout makes new placeholders for the new images: keep the number of the target, not its view model
        int targetIndex = target?.Index ?? -1;
        // A saved collage or layout is opened, not added
        var collageFile = paths.FirstOrDefault(CollageFile.IsCollageFile);
        if (collageFile != null)
        {
            await OpenCollageAsync(collageFile);
            paths = paths.Where(path => !CollageFile.IsCollageFile(path)).ToList();
            if (paths.Count == 0)
            {
                return;
            }
        }

        string undoKey = "add:" + Guid.NewGuid().ToString("N");
        var problems = new List<string>();
        bool first = true;
        int addedCount = 0;
        // Every file shows a placeholder until it is read
        var pending = paths.Select(path => new PendingImage(System.IO.Path.GetFileName(path))).ToList();
        foreach (var placeholder in pending)
        {
            _viewModel.PendingImages.Add(placeholder);
        }

        try
        {
            for (int i = 0; i < paths.Count && !_closed; i++)
            {
                _viewModel.SetLoading(i, paths.Count);
                var (image, problem) = await LoadFileAsync(paths[i], i, paths.Count);
                if (_closed)
                {
                    break;
                }
                _viewModel.PendingImages.Remove(pending[i]);
                if (problem != null)
                {
                    problems.Add(problem);
                }

                if (image == null)
                {
                    continue;
                }

                var added = AddAndPlace(new[] { image }, first ? targetIndex : -1, undoKey, focus: false);
                first = false;
                if (added.Count > 0)
                {
                    addedCount += added.Count;
                    ImageList.ScrollIntoView(added[0]);
                }
            }
        }
        finally
        {
            foreach (var placeholder in pending)
            {
                _viewModel.PendingImages.Remove(placeholder);
            }

            _viewModel.SetLoading(0, 0);
        }

        _viewModel.StatusText = problems.Count > 0 ? string.Join(Environment.NewLine, problems) : string.Format(CollageTexts.Added, addedCount);
        if (targetIndex >= 0 && targetIndex < _viewModel.Cells.Count)
        {
            FocusCell(_viewModel.Cells[targetIndex]);
        }
        else if (addedCount > 0)
        {
            FocusSelectedImage();
        }
    }

    /// <summary>
    /// Add images, the first one into the placeholder with the number (-1 for the first empty one)
    /// </summary>
    /// <returns>the added images</returns>
    private IReadOnlyList<CollageImageViewModel> AddAndPlace(IReadOnlyList<CollageImageData> images, int targetIndex, string undoKey = null, bool focus = true)
    {
        if (images.Count == 0)
        {
            return Array.Empty<CollageImageViewModel>();
        }

        using var step = _viewModel.UndoStep(undoKey);
        var added = _viewModel.AddImages(images);
        if (added.Count == 0)
        {
            return added;
        }

        if (targetIndex < 0 || targetIndex >= _viewModel.Cells.Count)
        {
            if (focus)
            {
                FocusSelectedImage();
            }

            return added;
        }

        // The first new image goes where it was dropped; if it already went into an empty placeholder, the image of the target moves there
        var dropTarget = _viewModel.Cells[targetIndex];
        var placedIn = _viewModel.Cells.FirstOrDefault(cell => cell.Image == added[0]);
        if (placedIn == null)
        {
            _viewModel.Place(added[0], dropTarget);
        }
        else if (placedIn != dropTarget)
        {
            _viewModel.Swap(placedIn, dropTarget);
        }

        if (focus)
        {
            FocusCell(dropTarget);
        }

        return added;
    }

    /// <summary>
    /// Read a file on the thread pool, big images take a while
    /// </summary>
    /// <returns>the image, or the problem to tell the user</returns>
    private async Task<(CollageImageData Image, string Problem)> LoadFileAsync(string path, int index, int count)
    {
        string name = System.IO.Path.GetFileName(path);
        await ThreadPoolSwitch.SwitchToThreadPoolAsync();
        // The attributes are read on the thread pool too: a network drive can take a while
        bool inTheCloud = CollageImages.IsOnlyInTheCloud(path);
        string status = string.Format(inTheCloud ? CollageTexts.LoadingFromCloud : CollageTexts.Loading, index + 1, count, name);
        _ = Dispatcher.BeginInvoke(new Action(() => _viewModel.StatusText = status));
        try
        {
            return (CollageImages.FromFile(path), null);
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not add {path} to the collage", ex);
            return (null, string.Format(CollageTexts.AddFailed, System.IO.Path.GetFileName(path), ex.Message));
        }
    }

    #endregion

    #region size, look and the result

    private void NumberBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && sender is TextBox textBox)
        {
            BindingOperations.GetBindingExpression(textBox, TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
    }

    private void SwapSize_Click(object sender, RoutedEventArgs e) => _viewModel.SwapSize();

    private void Background_Click(object sender, RoutedEventArgs e)
    {
        var colorPicker = new ColorPickerWindow
        {
            SelectedColor = _viewModel.BackgroundColor,
            Owner = this
        };
        if (colorPicker.ShowDialog() == true)
        {
            _viewModel.BackgroundColor = colorPicker.SelectedColor;
        }
    }

    private void BackgroundImage_Click(object sender, RoutedEventArgs e)
    {
        string patterns = string.Join(";", CollageImages.SupportedExtensions().OrderBy(extension => extension).Select(extension => "*" + extension));
        var files = FileDialogs.PickFilesToOpen(this, $"{CollageTexts.ImageFiles} ({patterns})|{patterns}", CollageTexts.ChooseBackgroundImageTooltip);
        if (files is { Count: > 0 })
        {
            AsyncCommand.Run(() => SetBackgroundImageAsync(files[0]), "Set the background image of the collage");
        }
    }

    private async Task SetBackgroundImageAsync(string path)
    {
        var (image, problem) = await LoadFileAsync(path, 0, 1);
        if (image != null)
        {
            _viewModel.AddBackgroundImage(image);
            FocusSelectedImage();
        }
        else if (problem != null)
        {
            _viewModel.StatusText = problem;
        }
    }

    private void RemoveBackgroundImage_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.BackgroundImage = null;
        BackgroundImageButton.Focus();
    }

    private void BorderColor_Click(object sender, RoutedEventArgs e)
    {
        var cell = _viewModel.SelectedCell;
        if (cell == null || cell.IsEmpty)
        {
            return;
        }

        var color = cell.BorderColor;
        var colorPicker = new ColorPickerWindow
        {
            SelectedColor = System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B),
            Owner = this
        };
        if (colorPicker.ShowDialog() == true)
        {
            var chosen = colorPicker.SelectedColor;
            // Color and width are one undo step
            using var step = _viewModel.UndoStep();
            cell.BorderColor = Color.FromArgb(chosen.A, chosen.R, chosen.G, chosen.B);
            // A color without a border shows nothing: start with a visible one
            if (cell.BorderWidth == 0)
            {
                cell.BorderWidth = 4;
            }
        }
    }

    private void ApplyToAll_Click(object sender, RoutedEventArgs e) => _viewModel.ApplyLookToAll();

    private void RotateLeft_Click(object sender, RoutedEventArgs e) => _viewModel.SelectedCell?.Rotate(-90);

    private void RotateRight_Click(object sender, RoutedEventArgs e) => _viewModel.SelectedCell?.Rotate(90);

    private void OpenInEditor_Click(object sender, RoutedEventArgs e) =>
        AsyncCommand.Run(() => ExportAsync(CollageExport.Editor, editable: true), "Open the collage in the editor");

    private void Save_Click(object sender, RoutedEventArgs e) => AsyncCommand.Run(() => SaveAsAsync(collage: false), "Save the collage");

    private void Copy_Click(object sender, RoutedEventArgs e) => AsyncCommand.Run(CopyAsync, "Copy the collage");

    // The destination window shows all destinations with a preview and a search; the editor gets the images as elements
    private void Export_Click(object sender, RoutedEventArgs e) =>
        AsyncCommand.Run(() => ExportAsync(nameof(WellKnownDestinations.DestinationWindow), editable: true), "Export the collage to a chosen destination");

    private void Undo_Click(object sender, RoutedEventArgs e) => _viewModel.Undo();

    private void Redo_Click(object sender, RoutedEventArgs e) => _viewModel.Redo();

    private async Task ExportAsync(string designation, bool editable)
    {
        if (!_viewModel.HasPlacedImages)
        {
            _viewModel.StatusText = CollageTexts.NothingPlaced;
            return;
        }

        if (_viewModel.IsExporting)
        {
            return;
        }

        ISurface surface;
        _viewModel.IsExporting = true;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // A large collage takes a while: show it before the window is busy drawing
            _viewModel.StatusText = string.Format(CollageTexts.Making, _viewModel.CollageWidth, _viewModel.CollageHeight);
            Mouse.OverrideCursor = Cursors.Wait;
            await Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            var collage = _viewModel.CreateDefinition();
            surface = editable ? CollageExport.CreateEditableSurface(collage) : CollageExport.CreateFlatSurface(collage);
        }
        catch (Exception ex)
        {
            Log.Error("Could not make the collage", ex);
            _viewModel.StatusText = string.Format(CollageTexts.ExportFailed, ex.Message);
            return;
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _viewModel.IsExporting = false;
        }

        long made = watch.ElapsedMilliseconds;
        var result = await CollageExport.ExportAsync(designation, surface);
        // Tells making the collage and the destination (e.g. encoding for the clipboard) apart
        Log.InfoFormat("Collage: made {0}x{1} in {2} ms, {3} took {4} ms", _viewModel.CollageWidth, _viewModel.CollageHeight, made, designation, watch.ElapsedMilliseconds - made);
        if (result != null)
        {
            string target = DestinationHelper.GetDestination(designation)?.Descriptor?.DisplayName ?? designation;
            _viewModel.StatusText = ExportResultHandler.GetMessage(result, result.Target ?? target) ?? _viewModel.StatusText;
        }
    }

    /// <summary>
    /// Copy with the formats of the collage, not those of Greenshot: a collage is much larger than a screenshot, a PNG of it at the
    /// clipboard level of Greenshot took over a minute for 10000x6650
    /// </summary>
    private async Task CopyAsync()
    {
        if (!_viewModel.HasPlacedImages)
        {
            _viewModel.StatusText = CollageTexts.NothingPlaced;
            return;
        }

        if (_viewModel.IsExporting)
        {
            return;
        }

        var configuration = _viewModel.Configuration;
        int pngLevel = Math.Max(1, Math.Min(9, configuration.ClipboardPngCompressionLevel));
        _viewModel.IsExporting = true;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            _viewModel.StatusText = string.Format(CollageTexts.Making, _viewModel.CollageWidth, _viewModel.CollageHeight);
            Mouse.OverrideCursor = Cursors.Wait;
            await Dispatcher.Yield(DispatcherPriority.Background);
            using var bitmap = CollageRenderer.Render(_viewModel.CreateDefinition());
            long made = watch.ElapsedMilliseconds;
            var formats = CollageExport.CopyFormats(configuration.ClipboardFormats, System.Drawing.Image.IsAlphaPixelFormat(bitmap.PixelFormat));
            // PARALLEL: encoding a PNG of a large collage takes seconds, the window stays responsive meanwhile
#pragma warning disable RS0030 // R10: documented parallel branch
            await Task.Run(() => ClipboardService.Current.SetImageAsync(bitmap, formats, pngCompressionLevel: pngLevel));
#pragma warning restore RS0030
            Log.InfoFormat("Collage: made {0}x{1} in {2} ms, copying as {3} took {4} ms", bitmap.Width, bitmap.Height, made, string.Join(",", formats), watch.ElapsedMilliseconds - made);
            _viewModel.StatusText = string.Format(CollageTexts.Copied, bitmap.Width, bitmap.Height);
        }
        catch (Exception ex)
        {
            Log.Error("Could not copy the collage", ex);
            _viewModel.StatusText = string.Format(CollageTexts.ExportFailed, ex.Message);
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _viewModel.IsExporting = false;
        }
    }

    #endregion

    #region saving and opening collages, saving images

    /// <summary>
    /// Save as: the image formats of Greenshot, the template (.gsct) or the collage with its images (.gscz)
    /// </summary>
    /// <param name="collage">the collage with images is chosen in the dialog</param>
    /// <returns>true when it was saved</returns>
    private async Task<bool> SaveAsAsync(bool collage)
    {
        var texts = CollageTexts;
        var details = new CaptureDetails { Title = texts.Title, DateTime = DateTime.Now };
        var configuration = _viewModel.Configuration;
        var dialog = new SaveImageFileDialog(details, suggestedPath: SuggestedPath(_viewModel.FileNameTemplate, configuration.OutputFileFormat, details));
        dialog.AddFileType(CollageFile.TemplateFormat(texts.TemplateFile));
        dialog.AddFileType(CollageFile.CollageFormat(texts.CollageFile));
        // The format of the collage, not that of Greenshot
        dialog.Extension = collage ? CollageFile.CollageExtension : Greenshot.Base.Core.FileFormat.FileFormatRegistry.GetPreferredExtension(configuration.OutputFileFormat);

        if (!dialog.ShowDialog())
        {
            return false;
        }

        string path = dialog.FileNameWithExtension;
        string format = dialog.FormatId;
        string name = System.IO.Path.GetFileName(path);
        try
        {
            if (format == null && string.Equals(System.IO.Path.GetExtension(path), CollageFile.TemplateExtension, StringComparison.OrdinalIgnoreCase))
            {
                CollageFile.SaveTemplate(path, _viewModel.CaptureState());
            }
            else if (format == null)
            {
                await SaveCollageAsync(path);
            }
            else if (!SaveImage(path, format))
            {
                return false;
            }
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not save the collage to {path}", ex);
            _viewModel.StatusText = string.Format(texts.SaveFailed, name, ex.Message);
            return false;
        }

        _viewModel.StatusText = string.Format(texts.Saved, path);
        return true;
    }

    /// <summary>
    /// The file Save as suggests with the file name template of the collage: in the folder Greenshot last saved to (a template with a
    /// sub folder: in the storage location), with the extension of the default format
    /// </summary>
    /// <returns>null for the file name pattern of Greenshot</returns>
    private static string SuggestedPath(string template, string formatId, ICaptureDetails details)
    {
        if (string.IsNullOrWhiteSpace(template))
        {
            return null;
        }

        try
        {
            var core = Dapplo.Ini.IniConfigRegistry.GetSection<ICoreConfiguration>();
            var scope = Greenshot.Base.Expressions.VariableScope.ForCapture(details);
            string folder = Greenshot.Base.Expressions.OutputTemplates.RenderFolder(core?.OutputDirectory, scope, out _);
            scope.TargetFolder = folder;
            scope.Preview = true;
            string extension = Greenshot.Base.Core.FileFormat.FileFormatRegistry.GetPreferredExtensionWithDot(formatId);
            string name = Greenshot.Base.Expressions.OutputTemplates.RenderFileName(template, extension, scope).Name;
            if (System.IO.Path.IsPathRooted(name))
            {
                return name;
            }

            string lastFolder = string.IsNullOrEmpty(core?.OutputFileAsFullpath) ? null : System.IO.Path.GetDirectoryName(core.OutputFileAsFullpath);
            bool inSubFolder = !string.IsNullOrEmpty(System.IO.Path.GetDirectoryName(name));
            string baseFolder = !inSubFolder && System.IO.Directory.Exists(lastFolder) ? lastFolder : folder;
            return string.IsNullOrEmpty(baseFolder) ? name : System.IO.Path.Combine(baseFolder, name);
        }
        catch (Exception ex) when (ex is ArgumentException or System.IO.IOException or NotSupportedException)
        {
            Log.Warn($"The collage file name template '{template}' can't be used, the file name pattern of Greenshot is used", ex);
            return null;
        }
    }

    /// <summary>
    /// The collage as an image file; the Greenshot format keeps every image as an element
    /// </summary>
    private bool SaveImage(string path, string format)
    {
        if (!_viewModel.HasPlacedImages)
        {
            _viewModel.StatusText = CollageTexts.NothingPlaced;
            return false;
        }

        bool editable = Greenshot.Base.Core.FileFormat.WellKnownFileFormats.IsEqualFormat(Greenshot.Base.Core.FileFormat.WellKnownFileFormats.Greenshot, format);
        _viewModel.IsExporting = true;
        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var collage = _viewModel.CreateDefinition();
            using var surface = editable ? CollageExport.CreateEditableSurface(collage) : CollageExport.CreateFlatSurface(collage);
            ImageIO.Save(surface, path, true, OutputSettings(format, _viewModel.Configuration), false);
            return true;
        }
        finally
        {
            Mouse.OverrideCursor = null;
            _viewModel.IsExporting = false;
        }
    }

    /// <summary>
    /// The quality and PNG level of the collage: a collage is much larger than a screenshot, PNG at the level of Greenshot is slow
    /// </summary>
    internal static SurfaceOutputSettings OutputSettings(string format, ICollageConfiguration configuration) =>
        new(format, Math.Max(1, Math.Min(100, configuration.OutputFileJpgQuality)))
        {
            PngCompressionLevel = Math.Max(1, Math.Min(9, configuration.OutputFilePngCompressionLevel))
        };

    /// <summary>
    /// The zip with the images: written on the thread pool, the images in it are kept now
    /// </summary>
    private async Task SaveCollageAsync(string path)
    {
        var state = _viewModel.CaptureState();
        _viewModel.IsExporting = true;
        try
        {
            _viewModel.StatusText = string.Format(CollageTexts.Making, _viewModel.CollageWidth, _viewModel.CollageHeight);
            await WriteCollageAsync(path, state);
        }
        finally
        {
            _viewModel.IsExporting = false;
        }

        foreach (var image in state.Images)
        {
            image.Data.CollageFilePath = path;
        }

        _viewModel.NotifyKept();
    }

    private static async Task WriteCollageAsync(string path, CollageState state)
    {
        await ThreadPoolSwitch.SwitchToThreadPoolAsync();
        CollageFile.SaveCollage(path, state);
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        var texts = CollageTexts;
        string patterns = $"*{CollageFile.CollageExtension};*{CollageFile.TemplateExtension}";
        string filter = $"{texts.CollageFile} / {texts.TemplateFile} ({patterns})|{patterns}|{texts.CollageFile} (*{CollageFile.CollageExtension})|*{CollageFile.CollageExtension}|{texts.TemplateFile} (*{CollageFile.TemplateExtension})|*{CollageFile.TemplateExtension}";
        string path = FileDialogs.PickFileToOpen(this, filter, texts.OpenTitle);
        if (path != null)
        {
            AsyncCommand.Run(() => OpenCollageAsync(path), "Open a collage");
        }
    }

    /// <summary>
    /// A collage or template file which was opened outside the window, e.g. with a double click
    /// </summary>
    internal void OpenFile(string path) => AsyncCommand.Run(() => OpenCollageAsync(path), "Open a collage");

    /// <summary>
    /// A collage (.gscz) replaces what is in the window, a template (.gsct) keeps the images; both can be undone
    /// </summary>
    private async Task OpenCollageAsync(string path)
    {
        var texts = CollageTexts;
        string name = System.IO.Path.GetFileName(path);
        var pending = new PendingImage(name);
        _viewModel.PendingImages.Add(pending);
        CollageFileContent content;
        try
        {
            content = await ReadCollageAsync(path);
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not open the collage {path}", ex);
            _viewModel.StatusText = string.Format(texts.OpenFailed, name, ex.Message);
            return;
        }
        finally
        {
            _viewModel.PendingImages.Remove(pending);
        }

        _viewModel.ApplyFile(content);
        _viewModel.StatusText = content.MissingImages > 0 ? string.Format(texts.OpenMissingImages, content.MissingImages) : string.Format(texts.Opened, name);
        if (_viewModel.HasImages)
        {
            FocusSelectedImage();
        }
    }

    private static async Task<CollageFileContent> ReadCollageAsync(string path)
    {
        await ThreadPoolSwitch.SwitchToThreadPoolAsync();
        return CollageFile.Open(path);
    }

    /// <summary>
    /// One image as a file of its own, e.g. a capture
    /// </summary>
    private async Task SaveImageAsAsync(CollageImageViewModel image)
    {
        var details = new CaptureDetails { Title = image.Name, DateTime = DateTime.Now };
        var dialog = new SaveImageFileDialog(details) { Extension = "png" };
        if (!dialog.ShowDialog() || dialog.FormatId == null)
        {
            return;
        }

        string path = dialog.FileNameWithExtension;
        try
        {
            await WriteImageAsync(image.Data, path, dialog.FormatId);
        }
        catch (Exception ex)
        {
            Log.Warn($"Could not save the image {image.Name} to {path}", ex);
            _viewModel.StatusText = string.Format(CollageTexts.SaveFailed, System.IO.Path.GetFileName(path), ex.Message);
            return;
        }

        image.Data.FilePath = path;
        _viewModel.NotifyKept();
        _viewModel.StatusText = string.Format(CollageTexts.Saved, path);
    }

    private static async Task WriteImageAsync(CollageImageData data, string path, string format)
    {
        await ThreadPoolSwitch.SwitchToThreadPoolAsync();
        using var bitmap = data.Image.ToBitmap();
        ImageIO.SaveRenderedImage(bitmap, path, true, new SurfaceOutputSettings(format), false);
    }

    private void SaveImages_Click(object sender, RoutedEventArgs e) => AsyncCommand.Run(() => SaveImagesAsync(), "Save the images of the collage");

    /// <summary>
    /// The images which are only in the window as PNG files into a folder, existing files stay
    /// </summary>
    /// <returns>true when every such image is saved now</returns>
    private async Task<bool> SaveImagesAsync()
    {
        var images = _viewModel.Images.Where(image => image.IsNotKept).ToList();
        if (images.Count == 0)
        {
            return true;
        }

        string folder = FileDialogs.PickFolder(this, CollageTexts.SaveImagesTitle);
        if (folder == null)
        {
            return false;
        }

        int saved = 0;
        foreach (var image in images)
        {
            try
            {
                string path = await WritePngAsync(image.Data, folder);
                image.Data.FilePath = path;
                saved++;
            }
            catch (Exception ex)
            {
                Log.Warn($"Could not save the image {image.Name} into {folder}", ex);
                _viewModel.NotifyKept();
                _viewModel.StatusText = string.Format(CollageTexts.SaveFailed, image.Name, ex.Message);
                return false;
            }
        }

        _viewModel.NotifyKept();
        _viewModel.StatusText = string.Format(CollageTexts.SavedImages, saved, folder);
        return true;
    }

    private static async Task<string> WritePngAsync(CollageImageData data, string folder)
    {
        await ThreadPoolSwitch.SwitchToThreadPoolAsync();
        string name = CollageFile.SafeName(data.Name);
        string path = System.IO.Path.Combine(folder, name + ".png");
        for (int i = 2; System.IO.File.Exists(path); i++)
        {
            path = System.IO.Path.Combine(folder, $"{name} ({i}).png");
        }

        var bytes = CollageImages.EncodePng(data.Image);
        using (var stream = new System.IO.FileStream(path, System.IO.FileMode.CreateNew, System.IO.FileAccess.Write))
        {
            await stream.WriteAsync(bytes, 0, bytes.Length);
        }

        return path;
    }

    /// <summary>
    /// Captures and pasted images are only in the window: ask before they are lost
    /// </summary>
    private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_closeConfirmed || !_viewModel.HasImagesNotKept)
        {
            return;
        }

        var texts = CollageTexts;
        int count = _viewModel.Images.Count(image => image.IsNotKept);
        int choice = ThemedMessageBox.ShowChoice(this, texts.Title, string.Format(texts.CloseQuestion, count), MessageBoxImage.Question,
            new[] { texts.CloseSave, texts.CloseSaveCollage, texts.CloseDiscard, texts.CloseCancel }, defaultIndex: 0, cancelIndex: 3);
        if (choice == 2)
        {
            return;
        }

        e.Cancel = true;
        if (choice == 3)
        {
            return;
        }

        // After saving the window closes, unless the user cancelled the dialog or something couldn't be saved
        AsyncCommand.Run(async () =>
        {
            bool saved = choice == 0 ? await SaveImagesAsync() : await SaveAsAsync(collage: true);
            if (saved && !_viewModel.HasImagesNotKept)
            {
                _closeConfirmed = true;
                Close();
            }
        }, "Save the images before the collage window closes");
    }

    #endregion

    private bool IsDragDistance(Point position) =>
        Math.Abs(position.X - _dragStart.X) >= SystemParameters.MinimumHorizontalDragDistance ||
        Math.Abs(position.Y - _dragStart.Y) >= SystemParameters.MinimumVerticalDragDistance;

    private static T ItemAt<T>(ItemsControl list, object source) where T : class =>
        source is DependencyObject element ? (ItemsControl.ContainerFromElement(list, element) as ListBoxItem)?.DataContext as T : null;
}
