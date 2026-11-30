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
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Collage.Layouts;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// A placeholder of the layout, positioned in the preview of the collage window. The image fits into it, can be zoomed and moved.
/// </summary>
public sealed class CollageCellViewModel : ObservableObject
{
    /// <summary>
    /// The factor of one zoom step (wheel notch, + or -)
    /// </summary>
    public const double ZoomStep = 1.15;

    private CollagePlacement _placement;
    private Int32Rect _rect;
    private double _scale = 1;
    private int _cornerRadius;
    private bool _originalSize;
    private bool _isDropTarget;

    internal CollageCellViewModel(int index)
    {
        Index = index;
    }

    public int Index { get; }

    /// <summary>
    /// Called before the image of the placeholder is changed (zoom, move, effect, border) with what is changed: the change can be undone
    /// </summary>
    internal Action<CollageCellViewModel, string> Changing { get; set; }

    private void OnChanging(string what) => Changing?.Invoke(this, what);

    public int Number => Index + 1;

    /// <summary>
    /// The image in the placeholder with its zoom and offset, null when it is empty
    /// </summary>
    internal CollagePlacement Placement
    {
        get => _placement;
        set
        {
            if (ReferenceEquals(_placement, value))
            {
                return;
            }

            _placement = value;
            // The placeholder can be smaller than the one the image was in
            ClampOffset();
            OnPropertyChanged(nameof(Image));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(AccessibleName));
            NotifyLook();
            UpdateImageGeometry();
        }
    }

    /// <summary>
    /// The effect on the image, None for an empty placeholder
    /// </summary>
    public CollageEffect Effect
    {
        get => _placement?.Effect ?? CollageEffect.None;
        set
        {
            if (_placement == null || _placement.Effect == value)
            {
                return;
            }

            OnChanging(nameof(Effect));

            _placement.Effect = value;
            NotifyLook();
        }
    }

    /// <summary>
    /// The border on the edge of the image, in pixels of the collage
    /// </summary>
    public int BorderWidth
    {
        get => _placement?.BorderWidth ?? 0;
        set
        {
            if (_placement == null || _placement.BorderWidth == value)
            {
                return;
            }

            OnChanging(nameof(BorderWidth));

            _placement.BorderWidth = Math.Max(0, value);
            NotifyLook();
        }
    }

    public Color BorderColor
    {
        get => _placement?.BorderColor ?? Colors.White;
        set
        {
            if (_placement == null || _placement.BorderColor == value)
            {
                return;
            }

            OnChanging(nameof(BorderColor));

            _placement.BorderColor = value;
            NotifyLook();
        }
    }

    public Brush BorderBrush
    {
        get
        {
            var brush = new SolidColorBrush(BorderColor);
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// The border in pixels of the preview
    /// </summary>
    public Thickness PreviewBorderThickness => new Thickness(BorderWidth * _scale);

    /// <summary>
    /// Effect or border changed, e.g. by "apply to all"
    /// </summary>
    internal void NotifyLook()
    {
        OnPropertyChanged(nameof(Effect));
        OnPropertyChanged(nameof(BorderWidth));
        OnPropertyChanged(nameof(BorderColor));
        OnPropertyChanged(nameof(BorderBrush));
        OnPropertyChanged(nameof(PreviewBorderThickness));
        OnPropertyChanged(nameof(Preview));
    }

    public CollageImageViewModel Image => _placement?.Image;

    public bool IsEmpty => _placement == null;

    public BitmapSource Preview => _placement?.Image.Data.WithEffect(_placement.Effect, preview: true);

    /// <summary>
    /// Where the placeholder is in the collage, in pixels of the collage
    /// </summary>
    internal Int32Rect Rect => _rect;

    /// <summary>
    /// Pixels of the preview per pixel of the collage
    /// </summary>
    internal double Scale => _scale;

    /// <summary>
    /// A drag is over the placeholder
    /// </summary>
    public bool IsDropTarget
    {
        get => _isDropTarget;
        set => SetField(ref _isDropTarget, value);
    }

    public double Left => _rect.X * _scale;

    public double Top => _rect.Y * _scale;

    public double Width => _rect.Width * _scale;

    public double Height => _rect.Height * _scale;

    /// <summary>
    /// The whole image, relative to the placeholder, in pixels of the preview (the placeholder cuts it)
    /// </summary>
    public double ImageLeft { get; private set; }

    public double ImageTop { get; private set; }

    public double ImageWidth { get; private set; }

    public double ImageHeight { get; private set; }

    /// <summary>
    /// The visible part of the image, relative to the placeholder, in pixels of the preview: the rounded corners are on it
    /// </summary>
    public Rect VisibleRect { get; private set; }

    public CornerRadius ImageCornerRadius { get; private set; }

    /// <summary>
    /// Is the image larger than the placeholder: then it can be moved with the mouse
    /// </summary>
    public bool CanMoveImage
    {
        get
        {
            if (_placement == null)
            {
                return false;
            }

            var size = CollageGeometry.ImageSize(_rect, _placement.Image.Data.Image.PixelWidth, _placement.Image.Data.Image.PixelHeight, _placement.Zoom, _originalSize);
            return size.Width > _rect.Width + 0.5 || size.Height > _rect.Height + 0.5;
        }
    }

    /// <summary>
    /// The text a screen reader reads for the placeholder
    /// </summary>
    public string AccessibleName
    {
        get
        {
            var texts = Texts.Get<ICollageLanguage>();
            return _placement == null ? string.Format(texts.PlaceholderUnfilled, Number) : string.Format(texts.PlaceholderFilled, Number, _placement.Image.Name);
        }
    }

    public override string ToString() => AccessibleName;

    /// <summary>
    /// The language changed
    /// </summary>
    internal void UpdateName() => OnPropertyChanged(nameof(AccessibleName));

    /// <summary>
    /// Place the placeholder in the preview
    /// </summary>
    /// <param name="rect">pixels of the collage</param>
    /// <param name="scale">pixels of the preview per pixel of the collage</param>
    /// <param name="cornerRadius">in pixels of the collage</param>
    /// <param name="originalSize">true: zoom 1 is the image in its own size</param>
    internal void Arrange(Int32Rect rect, double scale, int cornerRadius, bool originalSize)
    {
        _rect = rect;
        _scale = scale;
        _cornerRadius = cornerRadius;
        _originalSize = originalSize;
        ClampOffset();
        OnPropertyChanged(nameof(Left));
        OnPropertyChanged(nameof(Top));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
        OnPropertyChanged(nameof(PreviewBorderThickness));
        UpdateImageGeometry();
    }

    /// <summary>
    /// Zoom the image, the point under the mouse stays where it is
    /// </summary>
    /// <param name="factor">larger than 1 zooms in</param>
    /// <param name="center">the point which stays, relative to the center of the placeholder in pixels of the collage; null for the center of the image</param>
    internal void ZoomBy(double factor, Vector? center = null)
    {
        if (_placement == null)
        {
            return;
        }

        double zoom = CollageGeometry.ClampZoom(_placement.Zoom * factor);
        if (zoom == _placement.Zoom)
        {
            return;
        }

        OnChanging("Zoom");
        double applied = zoom / _placement.Zoom;
        var point = center ?? _placement.Offset;
        // The point keeps its place: the image around it grows with the zoom
        _placement.Offset = point + (_placement.Offset - point) * applied;
        _placement.Zoom = zoom;
        ClampOffset();
        UpdateImageGeometry();
    }

    /// <summary>
    /// The image fits into the placeholder again
    /// </summary>
    internal void ZoomToFit()
    {
        if (_placement == null)
        {
            return;
        }

        OnChanging("Zoom");
        _placement.Zoom = 1;
        _placement.Offset = new Vector();
        UpdateImageGeometry();
    }

    /// <summary>
    /// The image covers the placeholder, cut at two sides
    /// </summary>
    internal void ZoomToFill()
    {
        if (_placement == null || _rect.Width == 0 || _rect.Height == 0)
        {
            return;
        }

        OnChanging("Zoom");
        var image = _placement.Image.Data.Image;
        double fill = Math.Max(_rect.Width / (double)image.PixelWidth, _rect.Height / (double)image.PixelHeight);
        _placement.Zoom = CollageGeometry.ClampZoom(fill / CollageGeometry.BaseScale(_rect, image.PixelWidth, image.PixelHeight, _originalSize));
        _placement.Offset = new Vector();
        UpdateImageGeometry();
    }

    /// <summary>
    /// Move the image in the placeholder, as far as it can go
    /// </summary>
    /// <param name="delta">in pixels of the collage</param>
    internal void MoveImage(Vector delta)
    {
        if (_placement == null || delta.LengthSquared == 0)
        {
            return;
        }

        OnChanging("Move");
        _placement.Offset += delta;
        ClampOffset();
        UpdateImageGeometry();
    }

    private void ClampOffset()
    {
        if (_placement == null)
        {
            return;
        }

        var image = _placement.Image.Data.Image;
        _placement.Offset = CollageGeometry.ClampOffset(_rect, image.PixelWidth, image.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y, _originalSize);
    }

    private void UpdateImageGeometry()
    {
        var origin = new Int32Rect(0, 0, _rect.Width, _rect.Height);
        Rect placed;
        Rect visible;
        if (_placement == null)
        {
            placed = visible = new Rect(0, 0, _rect.Width, _rect.Height);
        }
        else
        {
            var image = _placement.Image.Data.Image;
            placed = CollageGeometry.PlaceImage(origin, image.PixelWidth, image.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y, _originalSize);
            visible = CollageGeometry.VisibleImage(origin, image.PixelWidth, image.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y, _originalSize);
            if (visible.IsEmpty)
            {
                visible = new Rect(0, 0, 0, 0);
            }
        }

        ImageLeft = placed.X * _scale;
        ImageTop = placed.Y * _scale;
        ImageWidth = placed.Width * _scale;
        ImageHeight = placed.Height * _scale;
        VisibleRect = new Rect(visible.X * _scale, visible.Y * _scale, visible.Width * _scale, visible.Height * _scale);
        ImageCornerRadius = new CornerRadius(CollageGeometry.ClampRadius(_cornerRadius, visible) * _scale);
        OnPropertyChanged(nameof(ImageLeft));
        OnPropertyChanged(nameof(ImageTop));
        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
        OnPropertyChanged(nameof(VisibleRect));
        OnPropertyChanged(nameof(VisibleLeft));
        OnPropertyChanged(nameof(VisibleTop));
        OnPropertyChanged(nameof(VisibleWidth));
        OnPropertyChanged(nameof(VisibleHeight));
        OnPropertyChanged(nameof(ImageViewport));
        OnPropertyChanged(nameof(ImageCornerRadius));
        OnPropertyChanged(nameof(CanMoveImage));
    }

    public double VisibleLeft => VisibleRect.X;

    public double VisibleTop => VisibleRect.Y;

    public double VisibleWidth => VisibleRect.Width;

    public double VisibleHeight => VisibleRect.Height;

    /// <summary>
    /// The whole image relative to the visible part, in pixels of the preview: the viewport of the image brush which paints the visible part
    /// with its rounded corners
    /// </summary>
    public Rect ImageViewport => new Rect(ImageLeft - VisibleRect.X, ImageTop - VisibleRect.Y, Math.Max(0, ImageWidth), Math.Max(0, ImageHeight));
}
