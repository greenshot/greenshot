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

    // Pixels of the collage per pixel of the look as entered (the border), see CollageViewModel.LookReferenceSide
    private double _lookScale = 1;
    private bool _isDropTarget;
    private CollageShape _shape;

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

    /// <summary>
    /// Called after the shape changed, the collage keeps it by the number of the placeholder
    /// </summary>
    internal Action<CollageCellViewModel> ShapeChanged { get; set; }

    /// <summary>
    /// Called after the image was turned: width and height of the image changed places
    /// </summary>
    internal Action<CollageCellViewModel> Rotated { get; set; }

    /// <summary>
    /// The outline of the image moved or changed its size: the sides it shares with other images can change
    /// </summary>
    internal Action<CollageCellViewModel> OutlineChanged { get; set; }

    private CollageSides _sharedSides;

    /// <summary>
    /// The outline of the image in pixels of the collage (what the border goes around), empty without an image
    /// </summary>
    internal System.Windows.Rect Outline { get; private set; } = System.Windows.Rect.Empty;

    /// <summary>
    /// The sides where the image touches another one and draws half of its border (adjacent borders don't add up)
    /// </summary>
    internal CollageSides SharedSides
    {
        get => _sharedSides;
        set
        {
            if (_sharedSides == value)
            {
                return;
            }

            _sharedSides = value;
            UpdateImageGeometry();
        }
    }

    /// <summary>
    /// The shape of the placeholder, it stays when images are swapped
    /// </summary>
    public CollageShape Shape
    {
        get => _shape;
        set
        {
            if (_shape == value)
            {
                return;
            }

            OnChanging(nameof(Shape));
            SetShape(value);
            ShapeChanged?.Invoke(this);
        }
    }

    /// <summary>
    /// The shape without an undo step, e.g. when the placeholder is made
    /// </summary>
    internal void SetShape(CollageShape shape)
    {
        if (_shape == shape)
        {
            return;
        }

        _shape = shape;
        OnPropertyChanged(nameof(Shape));
        UpdateImageGeometry();
    }

    /// <summary>
    /// Turned clockwise by 0, 90, 180 or 270 degrees
    /// </summary>
    public int Rotation => _placement?.Rotation ?? 0;

    /// <summary>
    /// Turn the image by quarter turns, positive is clockwise; it fits into the placeholder again with the same zoom
    /// </summary>
    internal void Rotate(int degrees)
    {
        if (_placement == null || degrees % 360 == 0)
        {
            return;
        }

        OnChanging(nameof(Rotation));
        _placement.Rotation = CollageImages.NormalizeRotation(_placement.Rotation + degrees);
        _placement.Offset = new Vector();
        OnPropertyChanged(nameof(Rotation));
        OnPropertyChanged(nameof(Preview));
        UpdateImageGeometry();
        Rotated?.Invoke(this);
    }

    public int Number => Index + 1;

    private CollageFrame? _frame;
    private int _captionSize = 100;

    /// <summary>
    /// The font of the caption and the step number in the preview
    /// </summary>
    public FontFamily FontFamily { get; private set; } = new(CollageText.DefaultFontName);

    /// <summary>
    /// Called with the new frame when the image of the free layout is moved, resized or tilted: the collage keeps it by the number of the
    /// placeholder and arranges the placeholder again
    /// </summary>
    internal Action<CollageCellViewModel, CollageFrame> FrameChanged { get; set; }

    /// <summary>
    /// In the free layout: where the image is, how large and how far tilted; null in the other layouts
    /// </summary>
    internal CollageFrame? Frame => _frame;

    /// <summary>
    /// The image can be moved, resized and tilted freely
    /// </summary>
    public bool IsFreeform => _frame != null;

    /// <summary>
    /// Tilted clockwise in degrees, 0 outside the free layout
    /// </summary>
    public double Angle => _frame?.Angle ?? 0;

    /// <summary>
    /// The tilt in whole degrees, for the slider
    /// </summary>
    public int Tilt
    {
        get => (int)Math.Round(Angle);
        set
        {
            if (_frame is { } frame && value != Tilt)
            {
                FrameChanged?.Invoke(this, frame.WithAngle(value));
            }
        }
    }

    /// <summary>
    /// The size in percent of the image itself, for the slider: 100 is 1:1 in full resolution
    /// </summary>
    public int FrameSize
    {
        get => (int)Math.Round((_frame?.Length ?? 0) / ImageLength * 100);
        set
        {
            if (_frame is { } frame && value != FrameSize)
            {
                FrameChanged?.Invoke(this, frame.WithLength(value / 100d * ImageLength));
            }
        }
    }

    // The longer side of the image (turned) in its own pixels; an empty placeholder counts as an image of 512 pixels
    private double ImageLength => _placement == null ? 512 : Math.Max(1, Math.Max(_placement.PixelWidth, _placement.PixelHeight));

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
            OnPropertyChanged(nameof(HasImage));
            OnPropertyChanged(nameof(Caption));
            OnPropertyChanged(nameof(DisplayCaption));
            OnPropertyChanged(nameof(HasStep));
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(AccessibleName));
            OnPropertyChanged(nameof(Rotation));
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

    /// <summary>
    /// The text on the bottom of the image, moves with the image; empty for none
    /// </summary>
    public string Caption
    {
        get => _placement?.Caption ?? string.Empty;
        set
        {
            string caption = string.IsNullOrWhiteSpace(value) ? null : value;
            if (_placement == null || string.Equals(_placement.Caption, caption, StringComparison.Ordinal))
            {
                return;
            }

            OnChanging(nameof(Caption));
            _placement.Caption = caption;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DisplayCaption));
            UpdateImageGeometry();
        }
    }

    private int _step;
    private int _shadow;
    private bool _blurredFill;

    /// <summary>
    /// The blurred copy of the image around it, null without
    /// </summary>
    public bool HasFill => _blurredFill && _placement != null;

    /// <summary>
    /// The shadow of the image itself: with the blurred fill the fill casts it, like in the result
    /// </summary>
    public System.Windows.Media.Effects.Effect ImageShadowEffect => HasFill ? null : ShadowEffect;

    public BitmapSource FillPreview => _blurredFill && _placement != null ? _placement.Image.Data.BlurredFill(_placement.Effect, _placement.Rotation) : null;

    /// <summary>
    /// The shadow behind the image in the preview, null for none
    /// </summary>
    public System.Windows.Media.Effects.Effect ShadowEffect { get; private set; }

    /// <summary>
    /// The step number shown on the image, 0 for none
    /// </summary>
    public int Step
    {
        get => _step;
        internal set
        {
            if (SetField(ref _step, value))
            {
                OnPropertyChanged(nameof(HasStep));
                OnPropertyChanged(nameof(StepText));
            }
        }
    }

    public bool HasStep => _step > 0 && _placement != null;

    public string StepText => _step.ToString(System.Globalization.CultureInfo.CurrentCulture);

    public bool HasCaption => _placement != null && CollageText.HasText(DisplayCaption);

    private string _label;

    /// <summary>
    /// The caption the layout gives the placeholder ("Before"), shown when the image has none; null for none
    /// </summary>
    internal string Label
    {
        get => _label;
        set
        {
            if (string.Equals(_label, value, StringComparison.Ordinal))
            {
                return;
            }

            _label = value;
            OnPropertyChanged(nameof(DisplayCaption));
            OnPropertyChanged(nameof(HasCaption));
        }
    }

    /// <summary>
    /// What is shown: the caption of the image, else the one of the layout
    /// </summary>
    public string DisplayCaption => CollageText.HasText(_placement?.Caption) ? _placement.Caption : _label;

    /// <summary>
    /// The band of the caption relative to the placeholder in pixels of the preview
    /// </summary>
    public Rect CaptionBand { get; private set; }

    public double CaptionFontSize { get; private set; } = 1;

    /// <summary>
    /// The circle of the step number relative to the placeholder in pixels of the preview
    /// </summary>
    public Rect StepBadge { get; private set; }

    public double StepFontSize { get; private set; } = 1;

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
    /// The pen of the border in pixels of the preview: twice the border, the outer half is cut by the shape like in the result
    /// </summary>
    public double PreviewBorderStroke { get; private set; }

    /// <summary>
    /// The border in pixels of the preview when its sides have different widths (adjacent borders don't add up), to fill; empty otherwise
    /// </summary>
    public Geometry PreviewBorderRing { get; private set; } = Geometry.Empty;

    /// <summary>
    /// Effect or border changed, e.g. by "apply to all"
    /// </summary>
    internal void NotifyLook()
    {
        OnPropertyChanged(nameof(Effect));
        OnPropertyChanged(nameof(BorderWidth));
        OnPropertyChanged(nameof(BorderColor));
        OnPropertyChanged(nameof(BorderBrush));
        OnPropertyChanged(nameof(Preview));
        UpdateImageGeometry();
    }

    public CollageImageViewModel Image => _placement?.Image;

    public bool IsEmpty => _placement == null;

    public bool HasImage => _placement != null;

    public BitmapSource Preview => _placement?.Source(preview: true);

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


    /// <summary>
    /// Does the image differ from the placeholder in width or height: larger, it can be moved to show another part; smaller, it can be
    /// moved in the space around it. Then it is moved with the mouse.
    /// </summary>
    public bool CanMoveImage
    {
        get
        {
            if (_placement == null)
            {
                return false;
            }

            var size = CollageGeometry.ImageSize(_rect, _placement.PixelWidth, _placement.PixelHeight, _placement.Zoom);
            return Math.Abs(size.Width - _rect.Width) > 0.5 || Math.Abs(size.Height - _rect.Height) > 0.5;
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
    /// <param name="frame">in the free layout where the image is, tilted around its center; null in the other layouts</param>
    /// <param name="font">the font of the caption and the step number, null for the default one</param>
    /// <param name="captionSize">the caption size in percent</param>
    /// <param name="lookScale">pixels of the collage per pixel of the look as entered, for the border</param>
    internal void Arrange(Int32Rect rect, double scale, int cornerRadius, int shadow = 0, bool blurredFill = false, CollageFrame? frame = null,
        string font = null, int captionSize = 100, double lookScale = 1)
    {
        _captionSize = captionSize;
        _lookScale = lookScale;
        font ??= CollageText.DefaultFontName;
        if (!string.Equals(font, FontFamily.Source, StringComparison.Ordinal))
        {
            FontFamily = new FontFamily(font);
            OnPropertyChanged(nameof(FontFamily));
        }

        if (!Nullable.Equals(_frame, frame))
        {
            bool wasFreeform = IsFreeform;
            _frame = frame;
            OnPropertyChanged(nameof(Angle));
            OnPropertyChanged(nameof(Tilt));
            OnPropertyChanged(nameof(FrameSize));
            if (wasFreeform != IsFreeform)
            {
                OnPropertyChanged(nameof(IsFreeform));
            }
        }

        _shadow = Math.Max(0, shadow);
        _blurredFill = blurredFill;
        _rect = rect;
        _scale = scale;
        _cornerRadius = cornerRadius;
        ClampOffset();
        OnPropertyChanged(nameof(Left));
        OnPropertyChanged(nameof(Top));
        OnPropertyChanged(nameof(Width));
        OnPropertyChanged(nameof(Height));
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
        int width = _placement.PixelWidth;
        int height = _placement.PixelHeight;
        double fill = Math.Max(_rect.Width / (double)width, _rect.Height / (double)height);
        _placement.Zoom = CollageGeometry.ClampZoom(fill / CollageGeometry.FitScale(_rect, width, height));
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

        _placement.Offset = CollageGeometry.ClampOffset(_rect, _placement.PixelWidth, _placement.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y);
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
            placed = CollageGeometry.PlaceImage(origin, _placement.PixelWidth, _placement.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y);
            visible = CollageGeometry.VisibleImage(origin, _placement.PixelWidth, _placement.PixelHeight, _placement.Zoom, _placement.Offset.X, _placement.Offset.Y);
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
        // The same outline and border as in the result, scaled to the preview; with the blurred fill the whole placeholder
        var outline = _blurredFill && _placement != null && _rect.Width > 0 && _rect.Height > 0 ? new Rect(0, 0, _rect.Width, _rect.Height) : visible;
        var outlineRect = new Rect(outline.X * _scale, outline.Y * _scale, outline.Width * _scale, outline.Height * _scale);
        ShapeGeometry = CollageShapes.Create(_shape, outlineRect, CollageGeometry.ClampRadius(_cornerRadius, outline) * _scale);
        // The same border widths as PlacedImage.BorderWidths: half on a shared side, only on a rectangle which isn't tilted
        var borders = CollageBorders.Widths(CollageGeometry.ScaleLook(BorderWidth, _lookScale), outline, !IsFreeform && _shape == CollageShape.Rectangle ? _sharedSides : CollageSides.None);
        if (CollageBorders.IsUniform(borders))
        {
            PreviewBorderStroke = 2 * borders.Left * _scale;
            PreviewBorderRing = Geometry.Empty;
        }
        else
        {
            PreviewBorderStroke = 0;
            var scaled = new Thickness(borders.Left * _scale, borders.Top * _scale, borders.Right * _scale, borders.Bottom * _scale);
            PreviewBorderRing = CollageBorders.Ring(ShapeGeometry, outlineRect, scaled, CollageGeometry.ClampRadius(_cornerRadius, outline) * _scale);
        }

        var band = CollageText.CaptionBand(outline, _captionSize, borders);
        CaptionBand = new Rect(band.X * _scale, band.Y * _scale, band.Width * _scale, band.Height * _scale);
        CaptionFontSize = Math.Max(1, CollageText.CaptionFontSize(outline, _captionSize) * _scale);
        var badge = outline.Width > 0 && outline.Height > 0 ? CollageText.StepBadge(outline) : new Rect(0, 0, 0, 0);
        StepBadge = new Rect(badge.X * _scale, badge.Y * _scale, badge.Width * _scale, badge.Height * _scale);
        StepFontSize = Math.Max(1, CollageText.StepFontSize(badge) * _scale);
        UpdateShadow();
        OnPropertyChanged(nameof(FillPreview));
        OnPropertyChanged(nameof(HasFill));
        OnPropertyChanged(nameof(ImageShadowEffect));
        OnPropertyChanged(nameof(CaptionBand));
        OnPropertyChanged(nameof(CaptionFontSize));
        OnPropertyChanged(nameof(HasCaption));
        OnPropertyChanged(nameof(StepBadge));
        OnPropertyChanged(nameof(StepFontSize));
        OnPropertyChanged(nameof(ImageLeft));
        OnPropertyChanged(nameof(ImageTop));
        OnPropertyChanged(nameof(ImageWidth));
        OnPropertyChanged(nameof(ImageHeight));
        OnPropertyChanged(nameof(VisibleRect));
        OnPropertyChanged(nameof(ImageBounds));
        OnPropertyChanged(nameof(ShapeGeometry));
        OnPropertyChanged(nameof(PreviewBorderStroke));
        OnPropertyChanged(nameof(PreviewBorderRing));
        var collageOutline = _placement == null || outline.IsEmpty ? System.Windows.Rect.Empty : new System.Windows.Rect(_rect.X + outline.X, _rect.Y + outline.Y, outline.Width, outline.Height);
        if (collageOutline != Outline)
        {
            Outline = collageOutline;
            OutlineChanged?.Invoke(this);
        }
        OnPropertyChanged(nameof(CanMoveImage));
    }

    private (double Size, double Angle) _shadowKey;

    /// <summary>
    /// A new effect only when it looks different: a new one is drawn again from scratch, while an image is dragged that is slow
    /// </summary>
    private void UpdateShadow()
    {
        var key = _shadow > 0 && _placement != null ? (_shadow * _scale, Angle) : (0, 0);
        if (key == _shadowKey && (key.Item1 > 0) == (ShadowEffect != null))
        {
            return;
        }

        _shadowKey = key;
        // The shadow falls to the bottom right of the collage also when the image is tilted: its direction is turned back
        ShadowEffect = key.Item1 > 0 ? CollageRenderer.CreateShadow(key.Item1, 315 + key.Item2) : null;
        OnPropertyChanged(nameof(ShadowEffect));
        OnPropertyChanged(nameof(ImageShadowEffect));
    }

    /// <summary>
    /// The outline of the visible part of the image in the shape of the placeholder, relative to the placeholder in pixels of the preview
    /// </summary>
    public Geometry ShapeGeometry { get; private set; } = Geometry.Empty;

    /// <summary>
    /// The whole image relative to the placeholder, in pixels of the preview: the viewport of the image brush which fills the shape
    /// </summary>
    public Rect ImageBounds => new Rect(ImageLeft, ImageTop, Math.Max(0, ImageWidth), Math.Max(0, ImageHeight));
}
