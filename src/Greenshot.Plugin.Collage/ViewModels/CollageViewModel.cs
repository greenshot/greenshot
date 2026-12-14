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
using System.Globalization;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Collage.Layouts;
using Greenshot.Plugin.Collage.Rendering;
using DrawingColor = System.Drawing.Color;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// The collage window: the collected images, the placeholders of the layout with the images placed into them, and the size and look
/// of the collage. Size and look are the settings of the [Collage] section, so the next collage looks the same. On the UI thread.
/// </summary>
public sealed class CollageViewModel : ObservableObject
{
    /// <summary>
    /// The smallest side of a collage in pixels
    /// </summary>
    public const int MinSide = 16;

    /// <summary>
    /// The number of changes which can be undone
    /// </summary>
    public const int MaxUndoSteps = 100;

    private readonly ICollageConfiguration _configuration;
    // The image of every placeholder by its number, also of placeholders the current layout doesn't have: switching back brings them back
    private readonly List<CollagePlacement> _placements = new();
    // The shape of every placeholder by its number, like the placements
    private readonly List<CollageShape> _shapes = new();
    // Free layout: where every image is, by the number of its placeholder; null for one which wasn't moved yet
    private readonly List<CollageFrame?> _frames = new();
    private CollageLayoutViewModel _selectedLayout;
    private CollageImageViewModel _selectedImage;
    private CollageCellViewModel _selectedCell;
    private double _previewAreaWidth = 600;
    private double _previewAreaHeight = 400;
    private double _previewScale = 1;
    private string _statusText;
    private readonly List<CollageMemento> _undo = new();
    private readonly List<IMemento> _redo = new();
    private bool _restoring;
    private int _stepDepth;
    // The size of the collage in which every image is shown in its own size, null when that isn't used or no image is placed
    private Size? _originalExtent;
    private readonly System.Windows.Threading.Dispatcher _dispatcher;

    internal CollageViewModel(ICollageConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        Layouts = CollageLayouts.Ids.Select(id => new CollageLayoutViewModel(id)).ToList();
        StartLayouts = Layouts.Where(layout => !layout.IsFreeform).ToList();
        _selectedLayout = Layouts.FirstOrDefault(layout => string.Equals(layout.Id, _configuration.Layout, StringComparison.OrdinalIgnoreCase)) ?? Layouts[0];
        Images.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(HasImages));
            OnPropertyChanged(nameof(HasImagesNotKept));
            OnPropertyChanged(nameof(HasNoImages));
            OnPropertyChanged(nameof(ShowNoImagesHint));
            // Once after many images were added or restored
            if (!_tilesPending)
            {
                _tilesPending = true;
                _ = _dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
                {
                    _tilesPending = false;
                    UpdateLayoutTiles();
                }));
            }
        };
        PendingImages.CollectionChanged += OnPendingImagesChanged;
        Texts.Get<ICollageLanguage>().PropertyChanged += OnLanguageChanged;
        // An older greenshot.ini or a size the purpose doesn't make: kept
        SyncSizePurpose();
        UpdateLayoutTiles();
        RebuildCells();
    }

    public ObservableCollection<CollageImageViewModel> Images { get; } = new();

    public ObservableCollection<CollageCellViewModel> Cells { get; } = new();

    public IReadOnlyList<CollageLayoutViewModel> Layouts { get; }

    /// <summary>
    /// The layouts the free layout can start from: all others
    /// </summary>
    public IReadOnlyList<CollageLayoutViewModel> StartLayouts { get; }

    /// <summary>
    /// What the collage is for, which decides its size; full resolution (1:1) not in the free layout
    /// </summary>
    public IReadOnlyList<Choice<CollageSizePurpose>> SizePurposes => _sizePurposes;

    private readonly IReadOnlyList<Choice<CollageSizePurpose>> _sizePurposes = new[]
    {
        new Choice<CollageSizePurpose>(CollageSizePurpose.Screen, texts => texts.SizeForScreen),
        new Choice<CollageSizePurpose>(CollageSizePurpose.SocialMedia, texts => texts.SizeForSocialMedia),
        new Choice<CollageSizePurpose>(CollageSizePurpose.LargeScreen, texts => texts.SizeForLargeScreen),
        new Choice<CollageSizePurpose>(CollageSizePurpose.Print, texts => texts.SizeForPrint),
        new Choice<CollageSizePurpose>(CollageSizePurpose.Original, texts => texts.SizeForOriginal),
        new Choice<CollageSizePurpose>(CollageSizePurpose.Exact, texts => texts.SizeForExact),
    };

    /// <summary>
    /// The shapes of the purpose: social media has its own formats
    /// </summary>
    public IReadOnlyList<Choice<CollageSizeShape>> SizeShapes => SizePurpose == CollageSizePurpose.SocialMedia ? _socialMediaShapes : _sizeShapes;

    private readonly IReadOnlyList<Choice<CollageSizeShape>> _socialMediaShapes = new[]
    {
        new Choice<CollageSizeShape>(CollageSizeShape.Square, texts => texts.SizeShapeSquarePost),
        new Choice<CollageSizeShape>(CollageSizeShape.Portrait, texts => texts.SizeShapePortraitPost),
        new Choice<CollageSizeShape>(CollageSizeShape.Story, texts => texts.SizeShapeStory),
        new Choice<CollageSizeShape>(CollageSizeShape.Landscape, texts => texts.SizeShapeLinkPreview),
        new Choice<CollageSizeShape>(CollageSizeShape.Free, texts => texts.SizeShapeFree),
    };

    private readonly IReadOnlyList<Choice<CollageSizeShape>> _sizeShapes = new[]
    {
        new Choice<CollageSizeShape>(CollageSizeShape.Landscape, texts => texts.SizeShapeLandscape),
        new Choice<CollageSizeShape>(CollageSizeShape.Portrait, texts => texts.SizeShapePortrait),
        new Choice<CollageSizeShape>(CollageSizeShape.Square, texts => texts.SizeShapeSquare),
        new Choice<CollageSizeShape>(CollageSizeShape.Free, texts => texts.SizeShapeFree),
    };

    public IReadOnlyList<CollagePaper> Papers => CollageSizing.Papers;

    public IReadOnlyList<Choice<CollageEffect>> Effects { get; } = new[]
    {
        new Choice<CollageEffect>(CollageEffect.None, texts => texts.EffectNone),
        new Choice<CollageEffect>(CollageEffect.Grayscale, texts => texts.EffectGrayscale),
        new Choice<CollageEffect>(CollageEffect.Sepia, texts => texts.EffectSepia),
    };

    public IReadOnlyList<Choice<CollageShape>> Shapes { get; } = new[]
    {
        new Choice<CollageShape>(CollageShape.Rectangle, texts => texts.ShapeRectangle),
        new Choice<CollageShape>(CollageShape.Ellipse, texts => texts.ShapeEllipse),
        new Choice<CollageShape>(CollageShape.Diamond, texts => texts.ShapeDiamond),
        new Choice<CollageShape>(CollageShape.Hexagon, texts => texts.ShapeHexagon),
        new Choice<CollageShape>(CollageShape.Star, texts => texts.ShapeStar),
        new Choice<CollageShape>(CollageShape.Heart, texts => texts.ShapeHeart),
    };

    public bool HasImages => Images.Count > 0;

    public bool HasNoImages => Images.Count == 0;

    public bool HasPlacedImages => Cells.Any(cell => !cell.IsEmpty);

    private int _loadingCount;
    private int _loadedCount;
    private bool _isExporting;

    /// <summary>
    /// The collage is being made for a destination: the progress bar runs without an end
    /// </summary>
    public bool IsExporting
    {
        get => _isExporting;
        set
        {
            if (SetField(ref _isExporting, value))
            {
                OnPropertyChanged(nameof(IsBusy));
            }
        }
    }

    /// <summary>
    /// Files are read or the collage is made: the progress bar shows
    /// </summary>
    public bool IsBusy => IsLoading || _isExporting;

    /// <summary>
    /// Files are being read: the images appear one after another, a progress bar shows how far it is
    /// </summary>
    public bool IsLoading => PendingImages.Count > 0;

    /// <summary>
    /// The files which are being read, shown as placeholders with a spinner after the images
    /// </summary>
    public ObservableCollection<PendingImage> PendingImages { get; } = new();

    /// <summary>
    /// The hint how to add images: no images and none being read
    /// </summary>
    public bool ShowNoImagesHint => Images.Count == 0 && !IsLoading;

    /// <summary>
    /// The files read of the files to read, 0 to 100
    /// </summary>
    public double LoadingProgress => _loadingCount == 0 ? 0 : 100d * _loadedCount / _loadingCount;

    private void OnPendingImagesChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(ShowNoImagesHint));
        OnPropertyChanged(nameof(IsBusy));
    }

    /// <summary>
    /// Reading files starts (count > 0), goes on or ends (count 0)
    /// </summary>
    internal void SetLoading(int loaded, int count)
    {
        _loadedCount = loaded;
        _loadingCount = count;
        OnPropertyChanged(nameof(LoadingProgress));
    }

    public CollageLayoutViewModel SelectedLayout
    {
        get => _selectedLayout;
        set
        {
            if (value == null || value == _selectedLayout)
            {
                return;
            }

            RecordUndo();
            _selectedLayout = value;
            // Moved dividers belong to the layout they were moved in
            _columnWeights = null;
            _rowWeights = null;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsFreeform));
            OnPropertyChanged(nameof(ClipsImages));
            OnPropertyChanged(nameof(IsSizeEditable));
            OnPropertyChanged(nameof(CanOptimize));
            OnPropertyChanged(nameof(CanShareBorders));
            NotifySizePurpose();
            _configuration.Layout = value.Id;
            RebuildCells();
            // A layout with more placeholders: the images which aren't used yet go into them
            FillUnused();
        }
    }

    public CollageImageViewModel SelectedImage
    {
        get => _selectedImage;
        set => SetField(ref _selectedImage, value);
    }

    public CollageCellViewModel SelectedCell
    {
        get => _selectedCell;
        set
        {
            if (SetField(ref _selectedCell, value))
            {
                OnPropertyChanged(nameof(HasSelectedImage));
                OnPropertyChanged(nameof(HasNoSelectedImage));
            }
        }
    }

    /// <summary>
    /// The selected placeholder has an image: its border and effect can be changed
    /// </summary>
    public bool HasSelectedImage => _selectedCell is { IsEmpty: false };

    public bool HasNoSelectedImage => !HasSelectedImage;

    /// <summary>
    /// The effect and border of the selected placeholder for all other placeholders with an image
    /// </summary>
    public void ApplyLookToAll()
    {
        var source = _selectedCell?.Placement;
        if (source == null)
        {
            return;
        }

        RecordUndo();

        foreach (var cell in Cells.Where(cell => cell.Placement != null && cell.Placement != source))
        {
            cell.Placement.CopyLookFrom(source);
            cell.NotifyLook();
        }

        foreach (var cell in Cells)
        {
            cell.SetShape(_selectedCell.Shape);
            SetShapeAt(cell.Index, _selectedCell.Shape);
        }

        UpdateSharedBorders();
    }

    /// <summary>
    /// A message for the user, read by a screen reader
    /// </summary>
    public string StatusText
    {
        get => _statusText;
        set => SetField(ref _statusText, value);
    }

    // greenshot.ini can have any value: the collage always has a size the renderer can make
    public int CollageWidth
    {
        get => _originalExtent is { } extent ? (int)extent.Width : ClampSide(_configuration.Width);
        set => SetSize(value, ClampSide(_configuration.Height));
    }

    public int CollageHeight
    {
        get => _originalExtent is { } extent ? (int)extent.Height : ClampSide(_configuration.Height);
        set => SetSize(ClampSide(_configuration.Width), value);
    }

    /// <summary>
    /// What the collage is for: screen, large screen and print set the size, full resolution shows the images in their own size (1:1)
    /// and the size follows from them, exact pixels lets the user enter it
    /// </summary>
    public CollageSizePurpose SizePurpose
    {
        get => UsesOriginalSize ? CollageSizePurpose.Original
            : _configuration.SizePurpose == CollageSizePurpose.Original ? CollageSizePurpose.Exact
            : _configuration.SizePurpose;
        set
        {
            if (value == SizePurpose)
            {
                return;
            }

            using (UndoStep())
            {
                // Social media: most collages are posts, a story is portrait elsewhere
                if (value == CollageSizePurpose.SocialMedia && _configuration.SizeShape != CollageSizeShape.Free)
                {
                    _configuration.SizeShape = CollageSizeShape.Square;
                }
                else if (value != CollageSizePurpose.SocialMedia && _configuration.SizeShape == CollageSizeShape.Story)
                {
                    _configuration.SizeShape = CollageSizeShape.Portrait;
                }

                _configuration.SizePurpose = value;
                _configuration.OriginalSize = value == CollageSizePurpose.Original;
                ApplySizePurpose();
            }
        }
    }

    /// <summary>
    /// The paper for print
    /// </summary>
    public CollagePaper Paper
    {
        get => CollageSizing.PaperFor(_configuration.Paper);
        set
        {
            if (value == null || value == Paper)
            {
                return;
            }

            using (UndoStep())
            {
                _configuration.Paper = value.Id;
                ApplySizePurpose();
            }
        }
    }

    /// <summary>
    /// Landscape, portrait, square, or the proportions the collage has now
    /// </summary>
    public CollageSizeShape SizeShape
    {
        get => _configuration.SizeShape;
        set
        {
            if (value == _configuration.SizeShape)
            {
                return;
            }

            using (UndoStep())
            {
                _configuration.SizeShape = value;
                ApplySizePurpose();
            }
        }
    }

    /// <summary>
    /// Width and height are entered
    /// </summary>
    public bool IsExactSize => SizePurpose == CollageSizePurpose.Exact;

    public bool IsPrintSize => SizePurpose == CollageSizePurpose.Print;

    /// <summary>
    /// The purpose sets the size, the shape can be chosen
    /// </summary>
    public bool HasSizeShape => SizePurpose is CollageSizePurpose.Screen or CollageSizePurpose.SocialMedia or CollageSizePurpose.LargeScreen or CollageSizePurpose.Print;

    /// <summary>
    /// The pixels of the collage and about how large it is as a file in the format of Save as
    /// </summary>
    public string SizeResult
    {
        get
        {
            var texts = Texts.Get<ICollageLanguage>();
            string format = _configuration.OutputFileFormat;
            string extension = string.IsNullOrWhiteSpace(format) ? "jpg" : format.Trim().TrimStart('.').ToUpperInvariant();
            string fileSize = FormatFileSize(CollageSizing.EstimateFileSize(CollageWidth, CollageHeight, format));
            return string.Format(IsLargeSize ? texts.SizeResultLarge : texts.SizeResult, CollageWidth, CollageHeight, fileSize, extension);
        }
    }

    /// <summary>
    /// So many pixels that copying and saving take a while
    /// </summary>
    public bool IsLargeSize => (long)CollageWidth * CollageHeight >= CollageSizing.LargePixels;

    private static string FormatFileSize(long bytes) =>
        bytes >= 1024 * 1024
            ? string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0} MB", Math.Max(1, bytes / (1024.0 * 1024)))
            : string.Format(System.Globalization.CultureInfo.CurrentCulture, "{0:0} KB", Math.Max(1, bytes / 1024.0));

    /// <summary>
    /// The size of the purpose, paper and shape
    /// </summary>
    private void ApplySizePurpose()
    {
        int width = ClampSide(_configuration.Width), height = ClampSide(_configuration.Height);
        if (IsFreeform && SizeShape == CollageSizeShape.Free && CollageFreeformView.Extent(FreeformFrames(), ImageRatios()) is { IsEmpty: false } extent)
        {
            // The free layout in its own proportions: no background beside the images
            width = ClampSide((int)Math.Round(extent.Width) + 2 * FreeformInset);
            height = ClampSide((int)Math.Round(extent.Height) + 2 * FreeformInset);
        }

        if (CollageSizing.SizeFor(SizePurpose, Paper, SizeShape, width, height) is { } size)
        {
            SetSize(size.Width, size.Height);
        }

        NotifySizePurpose();
        NotifySize();
        ArrangeCells();
    }

    /// <summary>
    /// A size which isn't the one of the purpose (e.g. after Optimize, an old greenshot.ini or a file): the proportions are kept when the
    /// longer side still fits the purpose, the size becomes exact pixels otherwise
    /// </summary>
    private void SyncSizePurpose()
    {
        if (UsesOriginalSize || !HasSizeShape)
        {
            return;
        }

        int width = ClampSide(_configuration.Width), height = ClampSide(_configuration.Height);
        if (CollageSizing.SizeFor(SizePurpose, Paper, SizeShape, width, height) == (width, height))
        {
            return;
        }

        if (CollageSizing.SizeFor(SizePurpose, Paper, CollageSizeShape.Free, width, height) == (width, height))
        {
            _configuration.SizeShape = CollageSizeShape.Free;
        }
        else
        {
            _configuration.SizePurpose = CollageSizePurpose.Exact;
        }

        NotifySizePurpose();
    }

    private void NotifySizePurpose()
    {
        OnPropertyChanged(nameof(SizePurpose));
        OnPropertyChanged(nameof(SizePurposes));
        OnPropertyChanged(nameof(SizeShapes));
        OnPropertyChanged(nameof(SizeShape));
        OnPropertyChanged(nameof(Paper));
        OnPropertyChanged(nameof(IsExactSize));
        OnPropertyChanged(nameof(IsPrintSize));
        OnPropertyChanged(nameof(HasSizeShape));
        OnPropertyChanged(nameof(IsSizeEditable));
        OnPropertyChanged(nameof(CanOptimize));
    }

    private string _title;

    /// <summary>
    /// The title above the placeholders, empty for none; only for this collage, it isn't kept in greenshot.ini
    /// </summary>
    public string Title
    {
        get => _title ?? string.Empty;
        set
        {
            string title = string.IsNullOrWhiteSpace(value) ? null : value;
            if (string.Equals(_title, title, StringComparison.Ordinal))
            {
                return;
            }

            RecordUndo(nameof(Title));
            _title = title;
            NotifyTitle();
            ArrangeCells();
        }
    }

    private void NotifyTitle()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(HasTitle));
        OnPropertyChanged(nameof(PreviewTitleHeight));
        OnPropertyChanged(nameof(PreviewTitleFontSize));
        OnPropertyChanged(nameof(TitleBrush));
        UpdateLayoutTiles();
    }

    public bool HasTitle => CollageText.HasText(_title);

    /// <summary>
    /// The height of the title band above the placeholders, in pixels of the collage
    /// </summary>
    private int TitleHeight => CollageText.TitleHeight(_title, CollageWidth, CollageHeight);

    public double PreviewTitleHeight => TitleHeight * _previewScale;

    public double PreviewTitleFontSize => Math.Max(1, CollageText.TitleFontSize(CollageWidth, CollageHeight) * _previewScale);

    public Brush TitleBrush
    {
        get
        {
            var color = _configuration.BackgroundColor;
            var brush = new SolidColorBrush(_backgroundImage != null ? Colors.White : CollageText.TextColorOn(Color.FromArgb(color.A, color.R, color.G, color.B)));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// Every image shows its number in the order of the placeholders, e.g. for the steps of a task
    /// </summary>
    public bool StepNumbers
    {
        get => _configuration.StepNumbers;
        set
        {
            if (_configuration.StepNumbers == value)
            {
                return;
            }

            RecordUndo();
            _configuration.StepNumbers = value;
            OnPropertyChanged();
            UpdateSteps();
        }
    }

    /// <summary>
    /// The numbers of the images: 1, 2, 3, ... over the placeholders with an image
    /// </summary>
    private void UpdateSteps()
    {
        int step = 0;
        foreach (var cell in Cells)
        {
            cell.Step = _configuration.StepNumbers && !cell.IsEmpty ? ++step : 0;
        }
    }

    /// <summary>
    /// Width and height can be entered: only for exact pixels
    /// </summary>
    public bool IsSizeEditable => IsExactSize;

    /// <summary>
    /// The images can be moved, resized and tilted freely
    /// </summary>
    public bool IsFreeform => _selectedLayout.IsFreeform;

    /// <summary>
    /// "1:1": the placeholders get the size of their images, in the free layout the arrangement is shown in its own pixels
    /// </summary>
    private bool UsesOriginalSize => _configuration.OriginalSize;

    public int Spacing
    {
        get => Math.Max(0, _configuration.Spacing);
        set => SetLook(nameof(Spacing), Spacing, value, () => _configuration.Spacing = Math.Max(0, value));
    }

    public int Margin
    {
        get => Math.Max(0, _configuration.Margin);
        set => SetLook(nameof(Margin), Margin, value, () => _configuration.Margin = Math.Max(0, value));
    }

    /// <summary>
    /// The size of the shadow behind every image, 0 for none
    /// </summary>
    public int Shadow
    {
        get => Math.Max(0, _configuration.Shadow);
        set => SetLook(nameof(Shadow), Shadow, value, () => _configuration.Shadow = Math.Max(0, value));
    }

    /// <summary>
    /// The space around an image shows a blurred copy of it instead of the background
    /// </summary>
    public bool BlurredFill
    {
        get => _configuration.BlurredFill;
        set
        {
            if (_configuration.BlurredFill == value)
            {
                return;
            }

            RecordUndo();
            _configuration.BlurredFill = value;
            OnPropertyChanged();
            ArrangeCells();
        }
    }

    /// <summary>
    /// Where two images touch, each draws half of its border: the line between them is as wide as the border around them
    /// </summary>
    public bool SharedBorders
    {
        get => _configuration.SharedBorders;
        set
        {
            if (_configuration.SharedBorders == value)
            {
                return;
            }

            RecordUndo();
            _configuration.SharedBorders = value;
            OnPropertyChanged();
            UpdateSharedBorders();
        }
    }

    /// <summary>
    /// The free layout has no touching placeholders, its images are tilted and lie over each other
    /// </summary>
    public bool CanShareBorders => !IsFreeform;

    /// <summary>
    /// Tell every image which of its sides touch another image, see <see cref="CollageBorders"/>
    /// </summary>
    private void UpdateSharedBorders()
    {
        var sides = _configuration.SharedBorders && !IsFreeform
            ? CollageBorders.SharedSides(Cells.Select(cell => cell.IsEmpty || cell.Shape != CollageShape.Rectangle ? Rect.Empty : cell.Outline).ToList())
            : null;
        for (int i = 0; i < Cells.Count; i++)
        {
            Cells[i].SharedSides = sides?[i] ?? CollageSides.None;
        }
    }

    private void OnOutlineChanged(CollageCellViewModel cell)
    {
        // While all placeholders are arranged, once at the end
        if (!_arrangingCells)
        {
            UpdateSharedBorders();
        }
    }

    private bool _arrangingCells;

    /// <summary>
    /// The installed fonts, by name
    /// </summary>
    public IReadOnlyList<string> FontNames => _fontNames ??= Fonts.SystemFontFamilies.Select(family => family.Source).Distinct().OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();

    private IReadOnlyList<string> _fontNames;

    /// <summary>
    /// The font of the title, the captions and the step numbers; the default one when the configured one isn't installed
    /// </summary>
    public string Font
    {
        get => _validFont ??= CollageText.ValidFontName(_configuration.Font);
        set
        {
            string font = CollageText.ValidFontName(value);
            if (string.Equals(Font, font, StringComparison.Ordinal))
            {
                return;
            }

            RecordUndo();
            _configuration.Font = font;
            _validFont = font;
            NotifyFont();
            ArrangeCells();
        }
    }

    private string _validFont;

    private void NotifyFont()
    {
        OnPropertyChanged(nameof(Font));
        OnPropertyChanged(nameof(PreviewFontFamily));
    }

    public FontFamily PreviewFontFamily => new(Font);

    /// <summary>
    /// The size of the captions in percent of the size which fits the image
    /// </summary>
    public int CaptionSize
    {
        get => Math.Max(CollageText.MinCaptionSize, Math.Min(CollageText.MaxCaptionSize, _configuration.CaptionSize));
        set
        {
            int size = Math.Max(CollageText.MinCaptionSize, Math.Min(CollageText.MaxCaptionSize, value));
            if (size == CaptionSize)
            {
                return;
            }

            RecordUndo(nameof(CaptionSize));
            _configuration.CaptionSize = size;
            OnPropertyChanged();
            ArrangeCells();
        }
    }

    /// <summary>
    /// The preview cuts the images at the edge of the collage: not in the free layout, which is as large as its images, only while an
    /// image is dragged it can be over the edge
    /// </summary>
    /// <summary>
    /// The file name Save as suggests, empty for the file name pattern of Greenshot
    /// </summary>
    internal string FileNameTemplate => _configuration.FileNameTemplate;

    /// <summary>
    /// How a collage is saved and copied
    /// </summary>
    internal ICollageConfiguration Configuration => _configuration;

    public bool ClipsImages => !IsFreeform;

    public int CornerRadius
    {
        get => Math.Max(0, _configuration.CornerRadius);
        set => SetLook(nameof(CornerRadius), CornerRadius, value, () => _configuration.CornerRadius = Math.Max(0, value));
    }

    public DrawingColor BackgroundColor
    {
        get => _configuration.BackgroundColor;
        set
        {
            if (_configuration.BackgroundColor.ToArgb() == value.ToArgb())
            {
                return;
            }

            RecordUndo();
            _configuration.BackgroundColor = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BackgroundBrush));
            OnPropertyChanged(nameof(TitleBrush));
        }
    }

    private CollageImageViewModel _backgroundImage;

    /// <summary>
    /// The image of the list which covers the collage behind the placeholders, null for none; only for this collage, it isn't kept in
    /// greenshot.ini. With the automatic and the smart layout it gets no placeholder of its own.
    /// </summary>
    public CollageImageViewModel BackgroundImage
    {
        get => _backgroundImage;
        set
        {
            if (ReferenceEquals(_backgroundImage, value) || (value != null && !Images.Contains(value)))
            {
                return;
            }

            RecordUndo();
            ApplyBackground(value);
        }
    }

    /// <summary>
    /// Add an image to the list as the background
    /// </summary>
    internal CollageImageViewModel AddBackgroundImage(CollageImageData data)
    {
        if (data == null)
        {
            return null;
        }

        var image = new CollageImageViewModel(data);
        RecordUndo();
        Images.Add(image);
        ApplyBackground(image);
        SelectedImage = image;
        return image;
    }

    private void ApplyBackground(CollageImageViewModel image)
    {
        var previous = _backgroundImage;
        _backgroundImage = image;
        if (_selectedLayout.GrowsWithImages)
        {
            // The background has no placeholder, the image which was the background gets one again
            if (image != null)
            {
                RemovePlaceholdersOf(image);
            }

            UpdateLayoutTiles();
            RebuildCells();
            if (previous != null && Images.Contains(previous) && Cells.All(cell => cell.Image != previous) && Cells.FirstOrDefault(cell => cell.IsEmpty) is { } empty)
            {
                PlaceCore(previous, empty);
            }
        }

        NotifyBackgroundImage();
    }

    private void NotifyBackgroundImage()
    {
        foreach (var image in Images)
        {
            image.IsBackground = ReferenceEquals(image, _backgroundImage);
        }

        OnPropertyChanged(nameof(BackgroundImage));
        OnPropertyChanged(nameof(BackgroundPreview));
        OnPropertyChanged(nameof(HasBackgroundImage));
        OnPropertyChanged(nameof(TitleBrush));
    }

    public BitmapSource BackgroundPreview => _backgroundImage?.Preview;

    /// <summary>
    /// The number of images the automatic and the smart layout make placeholders for: all but the background
    /// </summary>
    private int LayoutImageCount => Images.Count(image => !ReferenceEquals(image, _backgroundImage));

    /// <summary>
    /// There are images which are only in this window (captures, pasted images): closing it loses them
    /// </summary>
    public bool HasImagesNotKept => Images.Any(image => image.IsNotKept);

    /// <summary>
    /// After images were saved to files
    /// </summary>
    internal void NotifyKept()
    {
        foreach (var image in Images)
        {
            image.NotifyKept();
        }

        OnPropertyChanged(nameof(HasImagesNotKept));
    }

    public bool HasBackgroundImage => _backgroundImage != null;

    public Brush BackgroundBrush
    {
        get
        {
            var color = _configuration.BackgroundColor;
            var brush = new SolidColorBrush(Color.FromArgb(color.A, color.R, color.G, color.B));
            brush.Freeze();
            return brush;
        }
    }

    /// <summary>
    /// The size of the collage in the window
    /// </summary>
    public double PreviewWidth => CollageWidth * _previewScale;

    public double PreviewHeight => CollageHeight * _previewScale;

    /// <summary>
    /// Pixels of the preview per pixel of the collage
    /// </summary>
    public double PreviewScale => _previewScale;

    /// <summary>
    /// The space the window has for the preview of the collage
    /// </summary>
    public void SetPreviewArea(double width, double height)
    {
        _previewAreaWidth = Math.Max(1, width);
        _previewAreaHeight = Math.Max(1, height);
        ArrangeCells();
    }

    /// <summary>
    /// Width and height change places
    /// </summary>
    public void SwapSize() => SetSize(CollageHeight, CollageWidth);

    private static int ClampSide(int value) => Math.Max(MinSide, Math.Min(CollageRenderer.MaxSide, value));

    private void SetSize(int width, int height)
    {
        width = ClampSide(width);
        height = ClampSide(height);
        if (width != ClampSide(_configuration.Width) || height != ClampSide(_configuration.Height))
        {
            RecordUndo();
        }

        _configuration.Width = width;
        _configuration.Height = height;
        NotifySize();
        ArrangeCells();
    }

    private void NotifySize()
    {
        OnPropertyChanged(nameof(CollageWidth));
        OnPropertyChanged(nameof(CollageHeight));
        SyncSizePurpose();
        OnPropertyChanged(nameof(SizeResult));
        OnPropertyChanged(nameof(IsLargeSize));
        UpdateLayoutTiles();
    }

    /// <param name="name">what is changed: changing it again directly after is the same undo step</param>
    /// <param name="current">the value now</param>
    /// <param name="value">the new value</param>
    /// <param name="change">sets the new value</param>
    private void SetLook(string name, int current, int value, Action change)
    {
        if (current == Math.Max(0, value))
        {
            return;
        }

        RecordUndo(name);
        change();
        OnPropertyChanged(nameof(Spacing));
        OnPropertyChanged(nameof(Margin));
        OnPropertyChanged(nameof(CornerRadius));
        OnPropertyChanged(nameof(Shadow));
        ArrangeCells();
    }

    /// <summary>
    /// Add images to the list; they go into the empty placeholders, with the automatic layout every image gets one
    /// </summary>
    /// <returns>the new images</returns>
    internal IReadOnlyList<CollageImageViewModel> AddImages(IEnumerable<CollageImageData> images)
    {
        var added = images.Where(image => image != null).Select(image => new CollageImageViewModel(image)).ToList();
        if (added.Count == 0)
        {
            return added;
        }

        RecordUndo();
        foreach (var image in added)
        {
            Images.Add(image);
        }

        // The layout tiles follow with the change of Images
        if (_selectedLayout.GrowsWithImages)
        {
            RebuildCells();
        }

        foreach (var image in added)
        {
            var empty = Cells.FirstOrDefault(cell => cell.IsEmpty);
            if (empty == null)
            {
                break;
            }

            PlaceCore(image, empty);
        }

        SelectedImage = added[added.Count - 1];
        StatusText = string.Format(Texts.Get<ICollageLanguage>().Added, added.Count);
        return added;
    }

    /// <summary>
    /// Put the image into the placeholder, it fits into it. The image which was there stays in the list,
    /// its border and effect stay with the placeholder.
    /// </summary>
    public void Place(CollageImageViewModel image, CollageCellViewModel cell)
    {
        if (image == null || cell == null)
        {
            return;
        }

        RecordUndo();
        PlaceCore(image, cell);
    }

    private void PlaceCore(CollageImageViewModel image, CollageCellViewModel cell)
    {
        var placement = new CollagePlacement(image);
        if (PlacementAt(cell.Index) is { } replaced)
        {
            placement.CopyLookFrom(replaced);
        }

        SetPlacement(cell.Index, placement);
        UpdateUse();
    }

    /// <summary>
    /// The images of two placeholders change places, with their zoom
    /// </summary>
    public void Swap(CollageCellViewModel first, CollageCellViewModel second)
    {
        if (first == null || second == null || first == second)
        {
            return;
        }

        RecordUndo();

        var placement = PlacementAt(first.Index);
        SetPlacement(first.Index, PlacementAt(second.Index));
        SetPlacement(second.Index, placement);
        UpdateUse();
    }

    /// <summary>
    /// The placeholder before (-1) or after (+1) the cell, null at the ends
    /// </summary>
    public CollageCellViewModel Neighbour(CollageCellViewModel cell, int direction)
    {
        int index = (cell?.Index ?? -1) + direction;
        return cell == null || index < 0 || index >= Cells.Count ? null : Cells[index];
    }

    public void Clear(CollageCellViewModel cell)
    {
        if (cell?.IsEmpty != false)
        {
            return;
        }

        RecordUndo();

        SetPlacement(cell.Index, null);
        UpdateUse();
    }

    /// <summary>
    /// The empty placeholders get an image: first the images which aren't in a placeholder yet, then the images used least, again
    /// </summary>
    public void FillEmpty()
    {
        if (Images.Any(image => !ReferenceEquals(image, _backgroundImage)) && HasEmptyPlaceholders)
        {
            RecordUndo();
            FillUnused();
        }
    }

    /// <summary>
    /// There is an empty placeholder which "Fill empty placeholders" can fill
    /// </summary>
    public bool HasEmptyPlaceholders => Cells.Any(cell => cell.IsEmpty);

    private void FillUnused()
    {
        // Not the background, it is behind all placeholders already
        var useCount = Images.Where(image => !ReferenceEquals(image, _backgroundImage)).ToDictionary(image => image, image => Cells.Count(cell => cell.Image == image));
        if (useCount.Count == 0)
        {
            return;
        }

        foreach (var cell in Cells.Where(cell => cell.IsEmpty).ToList())
        {
            // The least used image, in the order of the list
            var image = useCount.Keys.OrderBy(candidate => useCount[candidate]).First();
            useCount[image]++;
            SetPlacement(cell.Index, new CollagePlacement(image));
        }

        UpdateUse();
    }

    /// <summary>
    /// Remove the image from the list and from its placeholders
    /// </summary>
    public void Remove(CollageImageViewModel image)
    {
        if (image == null)
        {
            return;
        }

        RecordUndo();
        int index = Images.IndexOf(image);
        Images.Remove(image);
        if (ReferenceEquals(image, _backgroundImage))
        {
            _backgroundImage = null;
            NotifyBackgroundImage();
        }

        if (_selectedLayout.GrowsWithImages)
        {
            // Every image has a placeholder: the others move up
            RemovePlaceholdersOf(image);
        }
        else
        {
            for (int i = 0; i < _placements.Count; i++)
            {
                if (_placements[i]?.Image == image)
                {
                    _placements[i] = null;
                }
            }
        }

        RebuildCells();
        SelectedImage = Images.Count == 0 ? null : Images[Math.Min(Math.Max(0, index), Images.Count - 1)];
    }

    /// <summary>
    /// The layouts in which every image has a placeholder: the placeholders of the image go, the ones after it move up with their shape
    /// and frame
    /// </summary>
    private void RemovePlaceholdersOf(CollageImageViewModel image)
    {
        for (int i = _placements.Count - 1; i >= 0; i--)
        {
            if (_placements[i]?.Image != image)
            {
                continue;
            }

            _placements.RemoveAt(i);
            if (i < _shapes.Count)
            {
                _shapes.RemoveAt(i);
            }

            if (i < _frames.Count)
            {
                _frames.RemoveAt(i);
            }
        }
    }

    // The good orders of the smart layout, as the placements of every placeholder; pressing "Best order" again takes the next one
    private List<List<CollagePlacement>> _bestOrders;
    private string _bestOrdersKey;
    private int _bestOrderIndex;

    /// <summary>
    /// Smart layout: put the images into the order which fills the collage best; pressed again, the next good order (one undo step each)
    /// </summary>
    public void ArrangeBestOrder()
    {
        if (!_selectedLayout.IsSmart || Cells.Count < 2)
        {
            return;
        }

        var current = Enumerable.Range(0, Cells.Count).Select(PlacementAt).ToList();
        // The same images (turned the same) at the same size: the orders found before are still good
        string key = string.Join(",", current.Select(placement => placement == null ? "-" : $"{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(placement)}:{placement.Rotation}").OrderBy(part => part, StringComparer.Ordinal))
            + $"|{CollageWidth}x{CollageHeight}|{LookMargin}|{LookSpacing}";
        if (_bestOrders == null || key != _bestOrdersKey)
        {
            var orders = CollageSmartLayout.BestOrders(ImageRatios(), CollageWidth, CollageHeight, LookMargin, LookSpacing);
            _bestOrders = orders.Select(order => order.Select(index => current[index]).ToList()).ToList();
            _bestOrdersKey = key;
            _bestOrderIndex = 0;
        }
        else
        {
            _bestOrderIndex = (_bestOrderIndex + 1) % _bestOrders.Count;
        }

        var next = _bestOrders[_bestOrderIndex];
        if (next.SequenceEqual(current) && _bestOrders.Count > 1)
        {
            // Already in this order (e.g. the first press on an arrangement which is the best): take the next one
            _bestOrderIndex = (_bestOrderIndex + 1) % _bestOrders.Count;
            next = _bestOrders[_bestOrderIndex];
        }

        if (next.SequenceEqual(current))
        {
            return;
        }

        RecordUndo();
        for (int i = 0; i < next.Count; i++)
        {
            SetPlacement(i, next[i]);
        }

        UpdateUse();
        StatusText = string.Format(Texts.Get<ICollageLanguage>().BestOrderNumber, _bestOrderIndex + 1, _bestOrders.Count);
    }

    /// <summary>
    /// The arrangement can be optimized: not in the free layout (the user places the images) and not with 1:1 (the images decide the size)
    /// </summary>
    public bool CanOptimize => !IsFreeform && !UsesOriginalSize;

    /// <summary>
    /// Make the collage fit its images, nothing is cut: with columns and rows every image goes into the placeholder of the closest shape,
    /// the columns and rows get the sizes in which the images fill them best and the shorter side of the collage gets the length the
    /// images need. The smart layout takes its best order (again: the next one) and loses the background its images can't fill.
    /// One undo step.
    /// </summary>
    public void Optimize()
    {
        if (!CanOptimize || !HasPlacedImages)
        {
            return;
        }

        if (_selectedLayout.IsSmart)
        {
            using (UndoStep())
            {
                ArrangeBestOrder();
                CompactSmart();
            }
            return;
        }

        var layout = CollageLayouts.Get(_selectedLayout.Id, LayoutImageCount);
        int title = Math.Max(0, Math.Min(TitleHeight, CollageHeight - MinSide));
        var current = Enumerable.Range(0, layout.Cells.Count).Select(PlacementAt).ToList();
        var ratios = Enumerable.Range(0, layout.Cells.Count).Select(index => ImageSizeAt(index) is { } size ? size.Width / size.Height : (double?)null).ToList();
        var result = CollageOptimizer.Optimize(layout, ratios, CollageWidth, CollageHeight - title, LookMargin, LookSpacing, MinSide, CollageRenderer.MaxSide - title);

        RecordUndo();
        for (int i = 0; i < current.Count; i++)
        {
            var placement = current[result.Order[i]];
            if (placement != null && result.Order[i] != i || placement != null && (placement.Zoom != 1 || placement.Offset != default))
            {
                // Fitted again: nothing is cut
                var moved = new PlacementState(placement).ToPlacement();
                moved.Zoom = 1;
                moved.Offset = default;
                placement = moved;
            }

            SetPlacement(i, placement);
        }

        _columnWeights = result.ColumnWeights.ToArray();
        _rowWeights = result.RowWeights.ToArray();
        _configuration.Width = ClampSide(result.Width);
        _configuration.Height = ClampSide(result.Height + title);
        NotifySize();
        ArrangeCells();
        UpdateUse();
        StatusText = string.Format(Texts.Get<ICollageLanguage>().Optimized, (int)Math.Round(result.Coverage * 100));
    }

    /// <summary>
    /// The smart layout leaves the space its images can't fill as background on two sides: the collage gets smaller by that space
    /// </summary>
    private void CompactSmart()
    {
        int title = Math.Max(0, Math.Min(TitleHeight, CollageHeight - MinSide));
        int width = CollageWidth;
        int height = CollageHeight - title;
        // The arrangement changes with the size: a few times
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var rects = SmartRects(width, height).Where(rect => rect.Width > 0 && rect.Height > 0).ToList();
            if (rects.Count == 0)
            {
                return;
            }

            int newWidth = Math.Min(width, rects.Max(rect => rect.X + rect.Width) - rects.Min(rect => rect.X) + 2 * LookMargin);
            int newHeight = Math.Min(height, rects.Max(rect => rect.Y + rect.Height) - rects.Min(rect => rect.Y) + 2 * LookMargin);
            if (newWidth == width && newHeight == height)
            {
                break;
            }

            width = newWidth;
            height = newHeight;
        }

        if (width == CollageWidth && height == CollageHeight - title)
        {
            return;
        }

        _configuration.Width = ClampSide(width);
        _configuration.Height = ClampSide(height + title);
        NotifySize();
        ArrangeCells();
    }

    /// <summary>
    /// Take all images out of the placeholders, they stay in the list of images
    /// </summary>
    public void EmptyAll()
    {
        if (!_placements.Any(placement => placement != null))
        {
            return;
        }

        RecordUndo();
        _placements.Clear();
        RebuildCells();
    }

    /// <summary>
    /// What is drawn: the size and look, and the images of the placeholders
    /// </summary>
    internal CollageDefinition CreateDefinition()
    {
        var color = _configuration.BackgroundColor;
        var cells = Cells.Where(cell => !cell.IsEmpty && cell.Rect.Width > 0 && cell.Rect.Height > 0).ToList();
        var result = new Int32Rect(0, 0, CollageWidth, CollageHeight);
        var placed = cells
            .Select(cell => new PlacedImage(cell.Rect,
                cell.Placement.Source(preview: false), cell.Placement.Zoom,
                cell.Placement.Offset, Scaled(cell.Placement.BorderWidth), cell.Placement.BorderColor, cell.Shape, cell.DisplayCaption, cell.Step,
                _configuration.BlurredFill ? cell.Placement.Image.Data.BlurredFill(cell.Placement.Effect, cell.Placement.Rotation) : null, cell.Angle)
            {
                SharedSides = cell.SharedSides
            })
            .ToList();
        return new CollageDefinition(result.Width, result.Height, Color.FromArgb(color.A, color.R, color.G, color.B), LookCornerRadius, placed, _backgroundImage?.Data.Image,
            _title, LookShadow, Font, CaptionSize, new Rect(0, 0, result.Width, result.Height));
    }

    private CollagePlacement PlacementAt(int index) => index < _placements.Count ? _placements[index] : null;

    private Size? ImageSizeAt(int index) => PlacementAt(index) is { } placement ? new Size(placement.PixelWidth, placement.PixelHeight) : null;

    private CollageShape ShapeAt(int index) => index < _shapes.Count ? _shapes[index] : CollageShape.Rectangle;

    private void SetShapeAt(int index, CollageShape shape)
    {
        while (_shapes.Count <= index)
        {
            _shapes.Add(CollageShape.Rectangle);
        }

        _shapes[index] = shape;
    }

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>
    /// Remember the collage as it is now, before it is changed: the change can be undone
    /// </summary>
    /// <param name="mergeKey">changes with the same key directly after each other are one step, e.g. moving a slider; null for a step of its own</param>
    internal void RecordUndo(string mergeKey = null)
    {
        if (_restoring || _stepDepth > 0)
        {
            return;
        }

        // E.g. every step of a drag: the last memento already has the state before it
        if (_undo.Count > 0 && _undo[_undo.Count - 1].Continues(mergeKey))
        {
            return;
        }

        _undo.Add(new CollageMemento(this, CaptureState(), mergeKey));
        if (_undo.Count > MaxUndoSteps)
        {
            _undo[0].Dispose();
            _undo.RemoveAt(0);
        }

        foreach (var redo in _redo)
        {
            redo.Dispose();
        }

        _redo.Clear();
        NotifyUndo();
    }

    /// <summary>
    /// The changes until the result is disposed are one undo step, e.g. adding an image and placing it where it was dropped
    /// </summary>
    /// <param name="mergeKey">steps with the same key directly after each other are one step, e.g. the files of one drop added one by one</param>
    internal IDisposable UndoStep(string mergeKey = null)
    {
        RecordUndo(mergeKey);
        _stepDepth++;
        return new StepEnd(this);
    }

    private sealed class StepEnd : IDisposable
    {
        private CollageViewModel _viewModel;

        public StepEnd(CollageViewModel viewModel) => _viewModel = viewModel;

        public void Dispose()
        {
            if (_viewModel != null)
            {
                _viewModel._stepDepth--;
                _viewModel = null;
            }
        }
    }

    /// <summary>
    /// The next change is an undo step of its own, also when it changes the same as the last one (e.g. a new drag of the same slider)
    /// </summary>
    internal void SealUndo()
    {
        if (_undo.Count > 0)
        {
            _undo[_undo.Count - 1].IsSealed = true;
        }
    }

    public void Undo()
    {
        if (_undo.Count == 0)
        {
            return;
        }

        var memento = _undo[_undo.Count - 1];
        _undo.RemoveAt(_undo.Count - 1);
        _redo.Add(memento.Restore());
        memento.Dispose();
        // The step before is complete: the next change doesn't merge into it
        SealUndo();
        NotifyUndo();
    }

    public void Redo()
    {
        if (_redo.Count == 0)
        {
            return;
        }

        var memento = _redo[_redo.Count - 1];
        _redo.RemoveAt(_redo.Count - 1);
        if (memento.Restore() is CollageMemento undo)
        {
            _undo.Add(undo);
        }

        memento.Dispose();
        NotifyUndo();
    }

    private void NotifyUndo()
    {
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
    }

    private void OnCellChanging(CollageCellViewModel cell, string what) => RecordUndo($"{what}:{cell.Index}");

    /// <summary>
    /// A copy of everything the user can change
    /// </summary>
    internal CollageState CaptureState() => new(
        Images.ToList(),
        _placements.Select(placement => placement == null ? null : new PlacementState(placement)).ToList(),
        _selectedLayout.Id, _configuration.Width, _configuration.Height, _configuration.Spacing, _configuration.Margin, _configuration.CornerRadius,
        _configuration.BackgroundColor, _configuration.OriginalSize, _shapes.ToList(), _backgroundImage, _title, _configuration.StepNumbers,
        _columnWeights?.ToArray(), _rowWeights?.ToArray(), _configuration.Shadow, _configuration.BlurredFill, _frames.ToList(),
        _configuration.Font, _configuration.CaptionSize)
    {
        SizePurpose = _configuration.SizePurpose,
        SharedBorders = _configuration.SharedBorders,
        Paper = _configuration.Paper,
        SizeShape = _configuration.SizeShape
    };

    /// <summary>
    /// What was read from a collage (everything) or layout (the images stay) file, can be undone
    /// </summary>
    internal void ApplyFile(Files.CollageFileContent content)
    {
        if (content == null)
        {
            return;
        }

        var state = Files.CollageFile.ToState(content, CaptureState(), id => Layouts.Any(layout => layout.Id == id));
        RecordUndo();
        RestoreState(state);
        StatusText = null;
    }

    /// <summary>
    /// Bring back the collage as it was, see <see cref="CollageMemento"/>
    /// </summary>
    internal void RestoreState(CollageState state)
    {
        _restoring = true;
        try
        {
            var selectedImage = _selectedImage;
            Images.Clear();
            foreach (var image in state.Images)
            {
                Images.Add(image);
            }

            _placements.Clear();
            _placements.AddRange(state.Placements.Select(placement => placement?.ToPlacement()));
            _shapes.Clear();
            _shapes.AddRange(state.Shapes);
            _frames.Clear();
            _frames.AddRange(state.Frames);
            _backgroundImage = state.BackgroundImage;
            NotifyBackgroundImage();
            _selectedLayout = Layouts.FirstOrDefault(layout => layout.Id == state.Layout) ?? _selectedLayout;
            _configuration.Layout = _selectedLayout.Id;
            _configuration.Width = state.Width;
            _configuration.Height = state.Height;
            _configuration.Spacing = state.Spacing;
            _configuration.Margin = state.Margin;
            _configuration.CornerRadius = state.CornerRadius;
            _configuration.Shadow = state.Shadow;
            _configuration.BlurredFill = state.BlurredFill;
            _configuration.SharedBorders = state.SharedBorders;
            _configuration.BackgroundColor = state.BackgroundColor;
            _configuration.OriginalSize = state.OriginalSize;
            _configuration.SizePurpose = state.SizePurpose;
            _configuration.Paper = state.Paper ?? _configuration.Paper;
            _configuration.SizeShape = state.SizeShape;
            _configuration.StepNumbers = state.StepNumbers;
            _configuration.Font = state.Font;
            _validFont = null;
            _configuration.CaptionSize = state.CaptionSize;
            _title = state.Title;
            _columnWeights = state.ColumnWeights?.ToArray();
            _rowWeights = state.RowWeights?.ToArray();
            RebuildCells();
            NotifySize();
            SelectedImage = selectedImage != null && Images.Contains(selectedImage) ? selectedImage : Images.LastOrDefault();
            // Nearly everything changed: all bindings read the collage again
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _restoring = false;
        }
    }

    private void SetPlacement(int index, CollagePlacement placement)
    {
        while (_placements.Count <= index)
        {
            _placements.Add(null);
        }

        _placements[index] = placement;
        if (index < Cells.Count)
        {
            Cells[index].Placement = placement;
        }
    }

    /// <summary>
    /// Make the placeholders of the layout and put the images into them
    /// </summary>
    private void RebuildCells()
    {
        var layout = CollageLayouts.Get(_selectedLayout.Id, LayoutImageCount);
        int count = layout.Cells.Count;
        if (Cells.Count != count)
        {
            var selected = _selectedCell?.Index ?? 0;
            Cells.Clear();
            for (int i = 0; i < count; i++)
            {
                Cells.Add(new CollageCellViewModel(i)
                {
                    Changing = OnCellChanging,
                    ShapeChanged = cell =>
                    {
                        SetShapeAt(cell.Index, cell.Shape);
                        // Only rectangles share their border
                        UpdateSharedBorders();
                    },
                    // A turned image has another shape
                    Rotated = cell => UpdateUse(),
                    FrameChanged = OnFrameChanged,
                    OutlineChanged = OnOutlineChanged
                });
            }

            SelectedCell = Cells.Count == 0 ? null : Cells[Math.Min(selected, Cells.Count - 1)];
        }

        ArrangeCells(layout);
        foreach (var cell in Cells)
        {
            cell.SetShape(ShapeAt(cell.Index));
            cell.Placement = PlacementAt(cell.Index);
        }

        UpdateSharedBorders();
        UpdateUse();
    }

    private void ArrangeCells() => ArrangeCells(CollageLayouts.Get(_selectedLayout.Id, LayoutImageCount));

    private void ArrangeCells(CollageLayout layout)
    {
        bool smart = _selectedLayout.IsSmart;
        Size? OriginalExtent() => !UsesOriginalSize ? null
            : IsFreeform ? FreeformSizeForOriginal()
            : smart ? SmartSizeForOriginal()
            : CollageGeometry.SizeForOriginal(layout, ImageSizeAt, LookMargin, LookSpacing, CollageRenderer.MaxSide);

        Size? extent;
        if (UsesOriginalSize)
        {
            // The images decide the size, and the look grows with it: first the size with the look as entered, then with the look of that size
            _lookScale = 1;
            extent = OriginalExtent();
            _lookScale = LookScaleFor(extent?.Width ?? CollageWidth, extent?.Height ?? CollageHeight);
            if (_lookScale != 1)
            {
                extent = OriginalExtent();
            }
        }
        else
        {
            _lookScale = LookScaleFor(ClampSide(_configuration.Width), ClampSide(_configuration.Height));
            extent = null;
        }
        if (extent is { } images && CollageText.HasText(_title))
        {
            // The title band comes on top of what the images need
            int band = CollageText.TitleHeight(_title, (int)images.Width, (int)images.Height);
            extent = new Size(images.Width, Math.Min(CollageRenderer.MaxSide, images.Height + band));
        }

        if (extent != _originalExtent)
        {
            _originalExtent = extent;
            NotifySize();
        }

        _previewScale = Math.Min(_previewAreaWidth / CollageWidth, _previewAreaHeight / CollageHeight);
        // The title takes a band above the placeholders
        int title = Math.Min(TitleHeight, CollageHeight - MinSide);
        int height = CollageHeight - Math.Max(0, title);
        var columnWeights = UsesDividers ? _columnWeights : null;
        var rowWeights = UsesDividers ? _rowWeights : null;
        var texts = Texts.Get<ICollageLanguage>();
        _arrangingCells = true;
        try
        {
            if (IsFreeform)
            {
                ArrangeFrames(height, Math.Max(0, title));
            }
            else
            {
                var rects = smart
                    ? SmartRects(CollageWidth, height)
                    : CollageGeometry.Calculate(layout, CollageWidth, height, LookMargin, LookSpacing, columnWeights, rowWeights);
                for (int i = 0; i < Cells.Count && i < rects.Count; i++)
                {
                    var rect = rects[i];
                    Cells[i].Arrange(new Int32Rect(rect.X, rect.Y + Math.Max(0, title), rect.Width, rect.Height), _previewScale, LookCornerRadius, LookShadow, _configuration.BlurredFill, null, Font, CaptionSize, _lookScale);
                }
            }
        }
        finally
        {
            _arrangingCells = false;
        }

        UpdateSharedBorders();

        foreach (var cell in Cells)
        {
            cell.Label = CollageLayouts.LabelFor(_selectedLayout.Id, cell.Index, texts);
        }

        UpdateDividers(layout, height, Math.Max(0, title), columnWeights, rowWeights);

        OnPropertyChanged(nameof(PreviewTitleHeight));
        OnPropertyChanged(nameof(PreviewTitleFontSize));
        OnPropertyChanged(nameof(PreviewScale));
        OnPropertyChanged(nameof(PreviewWidth));
        OnPropertyChanged(nameof(PreviewHeight));
    }

    /// <summary>
    /// The look (margin, spacing, corners, borders, shadow) is entered in pixels of a collage of screen size, the longer side this long;
    /// a larger collage gets it larger, so it looks the same in every size. A smaller one keeps the pixels as entered: shrunk, a border
    /// of a few pixels on a small 1:1 collage would round to the same pixel whatever is entered.
    /// </summary>
    internal const double LookReferenceSide = 1920;

    // Pixels of this collage per pixel of the look as entered
    private double _lookScale = 1;

    /// <summary>
    /// Pixels of this collage per pixel of the look as entered, see <see cref="LookReferenceSide"/>
    /// </summary>
    internal double LookScale => _lookScale;

    private static double LookScaleFor(double width, double height)
    {
        double longer = Math.Max(width, height);
        return longer > 0 && !double.IsNaN(longer) && !double.IsInfinity(longer) ? Math.Max(1, longer / LookReferenceSide) : 1;
    }

    /// <summary>
    /// A value of the look in pixels of this collage; at least 1 pixel when it is set at all
    /// </summary>
    private int Scaled(int value) => CollageGeometry.ScaleLook(value, _lookScale);

    private int LookMargin => Scaled(Margin);

    private int LookSpacing => Scaled(Spacing);

    private int LookShadow => Scaled(Shadow);

    private int LookCornerRadius => Scaled(CornerRadius);

    private (string Key, IReadOnlyList<Int32Rect> Rects) _smartRects;

    /// <summary>
    /// The placeholders of the smart layout. Kept while the images and the size stay: resizing the window only scales the preview, and
    /// the arrangement takes a while with many images.
    /// </summary>
    private IReadOnlyList<Int32Rect> SmartRects(int width, int height)
    {
        var ratios = ImageRatios();
        string key = FormattableString.Invariant($"{width}x{height} {LookMargin} {LookSpacing}: {string.Join(",", ratios.Select(ratio => ratio.ToString("R", CultureInfo.InvariantCulture)))}");
        if (_smartRects.Key != key)
        {
            _smartRects = (key, CollageSmartLayout.Calculate(ratios, width, height, LookMargin, LookSpacing));
        }

        return _smartRects.Rects;
    }

    /// <summary>
    /// The area of the images in the free layout: the collage without the margin and the title band
    /// </summary>
    private Int32Rect FreeformArea(int height, int top)
    {
        int inset = Math.Max(0, Math.Min(FreeformInset, Math.Min(CollageWidth, height) / 4));
        return new Int32Rect(inset, top + inset, Math.Max(1, CollageWidth - 2 * inset), Math.Max(1, height - 2 * inset));
    }

    /// <summary>
    /// Around the images of the free layout: the margin and the shadow, so the shadow isn't cut
    /// </summary>
    private int FreeformInset => Math.Max(0, LookMargin) + CollageRenderer.ShadowExtent(LookShadow);

    /// <summary>
    /// The area of the starting grid of the free layout, in pixels of the arrangement: in the proportions of the chosen size, so large that
    /// the smallest image is shown 1:1 on the grid and the larger ones as large as it
    /// </summary>
    private Int32Rect FreeformStartArea()
    {
        double aspect = ClampSide(_configuration.Width) / (double)ClampSide(_configuration.Height);
        double size = CollageFrame.DefaultSize(Cells.Count, aspect);
        var longest = Enumerable.Range(0, Cells.Count).Select(ImageSizeAt).Where(imageSize => imageSize != null).Select(imageSize => Math.Max(imageSize.Value.Width, imageSize.Value.Height)).ToList();
        double shorter = longest.Count == 0 ? 1000 : Math.Max(MinSide, Math.Min(CollageRenderer.MaxSide, longest.Min() / size));
        return aspect >= 1
            ? new Int32Rect(0, 0, (int)Math.Round(shorter * aspect), (int)Math.Round(shorter))
            : new Int32Rect(0, 0, (int)Math.Round(shorter), (int)Math.Round(shorter / aspect));
    }

    /// <summary>
    /// The frames of all images of the free layout, the ones which weren't moved on the starting grid
    /// </summary>
    private IReadOnlyList<CollageFrame> FreeformFrames() => CollageFrame.All(_frames, Cells.Count, FreeformStartArea(), ImageRatios());

    /// <summary>
    /// The free layout in full resolution: the area the images cover with the margin (and shadow) around it
    /// </summary>
    private Size? FreeformSizeForOriginal()
    {
        if (_frozenView != null && _originalExtent != null)
        {
            // While an image is dragged the collage keeps its size
            return _originalExtent;
        }

        var extent = CollageFreeformView.Extent(FreeformFrames(), ImageRatios());
        if (extent.IsEmpty)
        {
            return null;
        }

        int inset = 2 * FreeformInset;
        return new Size(Math.Max(MinSide, Math.Min(CollageRenderer.MaxSide, (int)Math.Ceiling(extent.Width) + inset)),
            Math.Max(MinSide, Math.Min(CollageRenderer.MaxSide, (int)Math.Ceiling(extent.Height) + inset)));
    }

    // How the arrangement of the free layout is shown, and the one kept while an image is dragged
    private CollageFreeformView _freeformView = new(1, 0, 0);
    private CollageFreeformView? _frozenView;

    /// <summary>
    /// An image of the free layout is dragged: the collage keeps its size and scale until the drag ends, else everything would move under
    /// the mouse as the area of the images changes
    /// </summary>
    internal void BeginFrameDrag()
    {
        _frozenView = _freeformView;
        _draggedFrame = null;
    }

    /// <summary>
    /// The drag ended: the collage follows the images again
    /// </summary>
    internal void EndFrameDrag()
    {
        if (_frozenView == null)
        {
            return;
        }

        _frozenView = null;
        _draggedFrame = null;
        SnapGuides = Array.Empty<CollageSnapGuide>();
        if (IsFreeform)
        {
            ArrangeCells();
        }
    }

    /// <summary>
    /// Free layout: every placeholder where its frame is, in the shape of its image
    /// </summary>
    private void ArrangeFrames(int height, int top)
    {
        var ratios = ImageRatios();
        var frames = FreeformFrames();
        // The arrangement as large as fits, in full resolution 1:1 (the collage has the size of the arrangement then)
        _freeformArea = FreeformArea(height, top);
        _freeformView = _frozenView ?? CollageFreeformView.Fit(CollageFreeformView.Extent(frames, ratios), _freeformArea, UsesOriginalSize ? 1 : double.MaxValue);
        foreach (var cell in Cells)
        {
            var frame = frames[cell.Index];
            cell.Arrange(_freeformView.ToCollage(frame.ToRect(ratios[cell.Index])), _previewScale, LookCornerRadius, LookShadow, _configuration.BlurredFill, frame, Font, CaptionSize, _lookScale);
        }
    }

    private CollageFrame? FrameAt(int index) => index < _frames.Count ? _frames[index] : null;

    /// <summary>
    /// The image of the free layout was moved, resized or tilted (merged into one undo step while the same is changed)
    /// </summary>
    private void OnFrameChanged(CollageCellViewModel cell, CollageFrame frame)
    {
        if (!IsFreeform || Nullable.Equals(FrameAt(cell.Index), frame))
        {
            return;
        }

        RecordUndo($"Frame:{cell.Index}");
        while (_frames.Count <= cell.Index)
        {
            _frames.Add(null);
        }

        _frames[cell.Index] = frame;
        ArrangeCells();
    }

    /// <summary>
    /// Move the image of the free layout, in pixels of the collage
    /// </summary>
    /// <param name="cell">the placeholder of the image</param>
    /// <param name="pixels">how far</param>
    /// <param name="snap">dragged with the mouse: snap to the other images and the collage, see <see cref="CollageSnapping"/></param>
    internal void MoveFrame(CollageCellViewModel cell, Vector pixels, bool snap = false)
    {
        if (cell?.Frame is not { } frame)
        {
            return;
        }

        if (!snap)
        {
            _draggedFrame = null;
            SnapGuides = Array.Empty<CollageSnapGuide>();
            OnFrameChanged(cell, frame.MovedBy(_freeformView.ToArrangement(pixels)));
            return;
        }

        // Snapping goes from where the mouse put the image, else it could never leave a line it snapped to
        var dragged = DraggedFrame(cell, frame).MovedBy(_freeformView.ToArrangement(pixels));
        _draggedFrame = (cell.Index, dragged);
        var offset = CollageSnapping.Move(dragged.Bounds(ImageRatioAt(cell.Index)), SnapTargets(cell), SnapArea(), SnapTolerance(), out var lines, SnapGap());
        ShowSnapLines(lines);
        OnFrameChanged(cell, dragged.MovedBy(offset));
    }

    /// <summary>
    /// Make the image of the free layout larger (factor above 1) or smaller, around its center
    /// </summary>
    /// <param name="cell">the placeholder of the image</param>
    /// <param name="factor">how much larger</param>
    /// <param name="snap">dragged with the mouse: snap to the other images and the collage, see <see cref="CollageSnapping"/></param>
    internal void ResizeFrame(CollageCellViewModel cell, double factor, bool snap = false)
    {
        if (cell?.Frame is not { } frame || !(factor > 0))
        {
            return;
        }

        if (!snap)
        {
            _draggedFrame = null;
            SnapGuides = Array.Empty<CollageSnapGuide>();
            OnFrameChanged(cell, frame.WithLength(frame.Length * factor));
            return;
        }

        var dragged = DraggedFrame(cell, frame);
        dragged = dragged.WithLength(dragged.Length * factor);
        _draggedFrame = (cell.Index, dragged);
        double snapped = CollageSnapping.Resize(dragged.Bounds(ImageRatioAt(cell.Index)), SnapTargets(cell), SnapArea(), SnapTolerance(), out var lines, SnapGap());
        ShowSnapLines(lines);
        OnFrameChanged(cell, dragged.WithLength(dragged.Length * snapped));
    }

    // The image which is dragged where the mouse put it, without snapping
    private (int Index, CollageFrame Frame)? _draggedFrame;

    // The area of the images of the free layout, in pixels of the collage
    private Int32Rect _freeformArea;

    /// <summary>
    /// How near an edge snaps, in pixels of the preview
    /// </summary>
    private const double SnapDistance = 6;

    private CollageFrame DraggedFrame(CollageCellViewModel cell, CollageFrame frame) =>
        _draggedFrame is { } dragged && dragged.Index == cell.Index ? dragged.Frame : frame;

    private double ImageRatioAt(int index) => ImageSizeAt(index) is { } size ? size.Width / size.Height : 1;

    /// <summary>
    /// The other images of the free layout, with their borders, in pixels of the arrangement
    /// </summary>
    private List<CollageSnapTarget> SnapTargets(CollageCellViewModel moving)
    {
        var ratios = ImageRatios();
        var frames = FreeformFrames();
        return Cells.Where(cell => cell != moving && cell.Index < frames.Count)
            .Select(cell => new CollageSnapTarget(frames[cell.Index].Bounds(ratios[cell.Index]), Scaled(cell.BorderWidth) / _freeformView.Scale))
            .ToList();
    }

    private Rect SnapArea() => _freeformArea.Width > 0 && _freeformArea.Height > 0 ? _freeformView.ToArrangement(_freeformArea) : Rect.Empty;

    /// <summary>
    /// Images side by side snap with the spacing of the collage between them, in pixels of the arrangement
    /// </summary>
    private double SnapGap() => LookSpacing / _freeformView.Scale;

    private double SnapTolerance() => _previewScale > 0 ? SnapDistance / (_previewScale * _freeformView.Scale) : 0;

    private void ShowSnapLines(IReadOnlyList<CollageSnapLine> lines)
    {
        var guides = new List<CollageSnapGuide>(lines.Count);
        foreach (var line in lines)
        {
            var from = _freeformView.ToCollage(line.IsVertical ? new Point(line.Position, line.From) : new Point(line.From, line.Position));
            var to = _freeformView.ToCollage(line.IsVertical ? new Point(line.Position, line.To) : new Point(line.To, line.Position));
            guides.Add(new CollageSnapGuide(from.X * _previewScale, from.Y * _previewScale, to.X * _previewScale, to.Y * _previewScale));
        }

        SnapGuides = guides;
    }

    private IReadOnlyList<CollageSnapGuide> _snapGuides = Array.Empty<CollageSnapGuide>();

    /// <summary>
    /// The lines an image of the free layout snapped to while it is dragged, in pixels of the preview
    /// </summary>
    public IReadOnlyList<CollageSnapGuide> SnapGuides
    {
        get => _snapGuides;
        private set
        {
            if (_snapGuides.Count == 0 && value.Count == 0)
            {
                return;
            }

            _snapGuides = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Tilt the image of the free layout further, positive is clockwise
    /// </summary>
    internal void TiltFrame(CollageCellViewModel cell, double degrees)
    {
        if (cell?.Frame is { } frame)
        {
            OnFrameChanged(cell, frame.WithAngle(frame.Angle + degrees));
        }
    }

    /// <summary>
    /// Free layout: the image goes over (to the end of the placeholders) or under (to the start) all others, with its frame, shape and
    /// look. The placeholders are drawn in their order.
    /// </summary>
    /// <returns>the placeholder which has the image now</returns>
    internal CollageCellViewModel MoveToLayer(CollageCellViewModel cell, bool toFront)
    {
        if (cell == null || !IsFreeform || Cells.Count < 2)
        {
            return cell;
        }

        int target = toFront ? Cells.Count - 1 : 0;
        if (cell.Index == target)
        {
            return cell;
        }

        RecordUndo();
        // The frames which weren't moved yet are kept where they are shown
        var frames = FreeformFrames();
        _frames.Clear();
        _frames.AddRange(frames.Select(frame => (CollageFrame?)frame));

        MoveItem(_placements, cell.Index, target);
        MoveItem(_shapes, cell.Index, target);
        MoveItem(_frames, cell.Index, target);
        RebuildCells();
        var moved = Cells[target];
        SelectedCell = moved;
        return moved;
    }

    /// <summary>
    /// Free layout: arrange all images into the shape (one undo step); null puts them back on the starting grid
    /// </summary>
    internal void ArrangeInShape(CollageShape? shape)
    {
        if (!IsFreeform || Cells.Count == 0)
        {
            return;
        }

        RecordUndo();
        _frames.Clear();
        if (shape is { } arrangement)
        {
            var area = FreeformStartArea();
            _frames.AddRange(CollageShapeArrangement.Arrange(arrangement, Cells.Count, area.Width, area.Height).Select(frame => (CollageFrame?)frame));
        }

        ArrangeCells();
    }

    /// <summary>
    /// Free layout: put the images where the placeholders of another layout are, as a start to move them from. Every image fills its
    /// placeholder in its own shape, untilted; images the layout has no placeholder for stay where they are.
    /// </summary>
    /// <param name="layoutId">the layout, not the free one</param>
    internal void ArrangeLikeLayout(string layoutId)
    {
        if (!IsFreeform || Cells.Count == 0 || string.Equals(layoutId, CollageLayouts.FreeformId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var area = FreeformStartArea();
        var ratios = ImageRatios();
        var rects = string.Equals(layoutId, CollageLayouts.SmartId, StringComparison.OrdinalIgnoreCase)
            ? CollageSmartLayout.Calculate(ratios, area.Width, area.Height, 0, LookSpacing)
            : CollageGeometry.Calculate(CollageLayouts.Get(layoutId, Cells.Count), area.Width, area.Height, 0, LookSpacing);
        RecordUndo();
        var frames = FreeformFrames();
        _frames.Clear();
        for (int i = 0; i < Cells.Count; i++)
        {
            _frames.Add(i < rects.Count ? CollageFrame.Fitting(rects[i], ratios[i], area) : frames[i]);
        }

        ArrangeCells();
    }

    private static void MoveItem<T>(List<T> list, int from, int to)
    {
        int count = Math.Max(from, to) + 1;
        while (list.Count < count)
        {
            list.Add(default);
        }

        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
    }

    private double[] _columnWeights;
    private double[] _rowWeights;

    /// <summary>
    /// The dividers between the columns and rows, which can be dragged
    /// </summary>
    public ObservableCollection<CollageDividerViewModel> Dividers { get; } = new();

    /// <summary>
    /// The columns and rows can be resized: not with the smart layout (it follows the images) and not with 1:1 (the images decide)
    /// </summary>
    private bool UsesDividers => !_selectedLayout.IsSmart && !IsFreeform && !UsesOriginalSize;

    private void UpdateDividers(CollageLayout layout, int height, int top, IReadOnlyList<double> columnWeights, IReadOnlyList<double> rowWeights)
    {
        if (!UsesDividers || layout == null)
        {
            Dividers.Clear();
            return;
        }

        var columns = CollageGeometry.EdgesOf(layout.Columns, CollageWidth, LookMargin, LookSpacing, columnWeights, out int columnSpacing);
        var rows = CollageGeometry.EdgesOf(layout.Rows, height, LookMargin, LookSpacing, rowWeights, out int rowSpacing);
        // The same dividers as before stay the same objects (a drag goes on), only their places change
        int expected = layout.Columns - 1 + layout.Rows - 1;
        if (Dividers.Count != expected || Dividers.Count(divider => divider.IsVertical) != layout.Columns - 1)
        {
            Dividers.Clear();
            for (int i = 0; i < layout.Columns - 1; i++)
            {
                Dividers.Add(new CollageDividerViewModel(true, i));
            }

            for (int i = 0; i < layout.Rows - 1; i++)
            {
                Dividers.Add(new CollageDividerViewModel(false, i));
            }
        }

        // At least a few pixels to grab, centered on the spacing
        const double grip = 8;
        double scale = _previewScale;
        double rowsTop = (rows[0] + top) * scale;
        double rowsHeight = Math.Max(0, (rows[layout.Rows] - rowSpacing - rows[0]) * scale);
        double columnsLeft = columns[0] * scale;
        double columnsWidth = Math.Max(0, (columns[layout.Columns] - columnSpacing - columns[0]) * scale);
        foreach (var divider in Dividers)
        {
            if (divider.IsVertical)
            {
                double center = (columns[divider.Index + 1] - columnSpacing / 2d) * scale;
                double width = Math.Max(grip, columnSpacing * scale);
                divider.Arrange(center - width / 2, rowsTop, width, rowsHeight);
            }
            else
            {
                double center = (rows[divider.Index + 1] - rowSpacing / 2d + top) * scale;
                double size = Math.Max(grip, rowSpacing * scale);
                divider.Arrange(columnsLeft, center - size / 2, columnsWidth, size);
            }
        }
    }

    /// <summary>
    /// Move a divider: the column (or row) before it gets larger, the one after it smaller
    /// </summary>
    /// <param name="isVertical">between columns</param>
    /// <param name="index">the column (or row) before the divider</param>
    /// <param name="pixels">in pixels of the collage, positive to the right or down</param>
    internal void MoveDivider(bool isVertical, int index, double pixels)
    {
        if (!UsesDividers || pixels == 0)
        {
            return;
        }

        var layout = CollageLayouts.Get(_selectedLayout.Id, LayoutImageCount);
        int count = isVertical ? layout.Columns : layout.Rows;
        if (index < 0 || index >= count - 1)
        {
            return;
        }

        int length = isVertical ? CollageWidth : CollageHeight - Math.Max(0, Math.Min(TitleHeight, CollageHeight - MinSide));
        int available = CollageGeometry.Available(count, length, LookMargin, LookSpacing);
        RecordUndo($"divider:{isVertical}:{index}");
        var weights = CollageGeometry.MoveDivider(isVertical ? _columnWeights : _rowWeights, count, index, pixels, available);
        if (isVertical)
        {
            _columnWeights = weights;
        }
        else
        {
            _rowWeights = weights;
        }

        ArrangeCells(layout);
    }

    /// <summary>
    /// Move the divider at the right (or bottom) edge of the placeholder, at the left (or top) one when it is at the end
    /// </summary>
    /// <param name="cell">the placeholder</param>
    /// <param name="isVertical">a divider between columns</param>
    /// <param name="pixels">in pixels of the collage, positive to the right or down</param>
    internal void MoveDividerOf(CollageCellViewModel cell, bool isVertical, double pixels)
    {
        var layout = CollageLayouts.Get(_selectedLayout.Id, LayoutImageCount);
        if (cell == null || cell.Index >= layout.Cells.Count)
        {
            return;
        }

        var position = layout.Cells[cell.Index];
        int count = isVertical ? layout.Columns : layout.Rows;
        int after = isVertical ? position.Column + position.ColumnSpan - 1 : position.Row + position.RowSpan - 1;
        int before = (isVertical ? position.Column : position.Row) - 1;
        int index = after < count - 1 ? after : before;
        MoveDivider(isVertical, index, pixels);
    }

    /// <summary>
    /// Equal columns (or rows) again
    /// </summary>
    internal void ResetDividers(bool isVertical)
    {
        if ((isVertical ? _columnWeights : _rowWeights) == null)
        {
            return;
        }

        RecordUndo();
        if (isVertical)
        {
            _columnWeights = null;
        }
        else
        {
            _rowWeights = null;
        }

        ArrangeCells();
    }

    /// <summary>
    /// Which images are in a placeholder, shown in the list of images
    /// </summary>
    private void UpdateUse()
    {
        if (UsesOriginalSize || _selectedLayout.IsSmart || IsFreeform)
        {
            // Another image can need larger placeholders, or placeholders of another shape
            ArrangeCells();
        }

        OnPropertyChanged(nameof(HasSelectedImage));
        OnPropertyChanged(nameof(HasNoSelectedImage));
        foreach (var image in Images)
        {
            image.UseCount = Cells.Count(cell => cell.Image == image);
        }

        OnPropertyChanged(nameof(HasPlacedImages));
        OnPropertyChanged(nameof(HasEmptyPlaceholders));
        UpdateSteps();
    }

    private string _tilesKey;
    private bool _tilesPending;

    /// <summary>
    /// Draw the layouts to choose from. They have the shape of the size which is set and use the images (not the placeholders of the
    /// layout which is chosen), so they don't change when another layout is chosen.
    /// </summary>
    private void UpdateLayoutTiles()
    {
        var ratios = Images
            .Where(image => !ReferenceEquals(image, _backgroundImage))
            .Select(image => image.Data.Image.PixelWidth / (double)Math.Max(1, image.Data.Image.PixelHeight))
            .ToList();
        double aspectRatio = ClampSide(_configuration.Width) / (double)ClampSide(_configuration.Height);
        string key = FormattableString.Invariant($"{aspectRatio:R} {string.Join(",", ratios.Select(ratio => ratio.ToString("R", CultureInfo.InvariantCulture)))}");
        if (key == _tilesKey)
        {
            return;
        }

        _tilesKey = key;
        foreach (var layout in Layouts)
        {
            layout.UpdateTiles(ratios.Count, aspectRatio, ratios);
        }
    }

    /// <summary>
    /// Width / height of the image of every placeholder (turned), a square for an empty one: the smart layout makes placeholders of that shape
    /// </summary>
    private IReadOnlyList<double> ImageRatios() =>
        Enumerable.Range(0, Cells.Count).Select(index => ImageSizeAt(index) is { } size ? size.Width / size.Height : 1).ToList();

    /// <summary>
    /// The size of the smart layout in which the image which is made smallest is shown 1:1: the size is grown by that factor, a few
    /// times because the arrangement can change with the size
    /// </summary>
    private Size? SmartSizeForOriginal()
    {
        var ratios = ImageRatios();
        if (!Enumerable.Range(0, Cells.Count).Any(index => ImageSizeAt(index) != null))
        {
            return null;
        }

        double width = ClampSide(_configuration.Width);
        double height = ClampSide(_configuration.Height);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            var rects = CollageSmartLayout.Calculate(ratios, (int)width, (int)height, LookMargin, LookSpacing);
            double factor = 0;
            for (int i = 0; i < rects.Count; i++)
            {
                if (ImageSizeAt(i) is { } size && rects[i].Width > 0)
                {
                    factor = Math.Max(factor, size.Width / rects[i].Width);
                }
            }

            if (factor <= 0 || Math.Abs(factor - 1) < 0.002)
            {
                break;
            }

            // Margin and spacing stay, the images grow
            double margin = 2 * LookMargin;
            double largest = Math.Max((width - margin) * factor, (height - margin) * factor);
            double limit = largest + margin > CollageRenderer.MaxSide ? (CollageRenderer.MaxSide - margin) / largest : 1;
            width = Math.Max(MinSide, Math.Ceiling((width - margin) * factor * limit + margin));
            height = Math.Max(MinSide, Math.Ceiling((height - margin) * factor * limit + margin));
        }

        return new Size(Math.Min(CollageRenderer.MaxSide, width), Math.Min(CollageRenderer.MaxSide, height));
    }

    private bool _languageUpdatePending;

    /// <summary>
    /// Another language: every text of the language raises a change, the names are updated once after them
    /// </summary>
    private void OnLanguageChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_languageUpdatePending)
        {
            return;
        }

        _languageUpdatePending = true;
        _ = _dispatcher.BeginInvoke(new Action(UpdateTexts), System.Windows.Threading.DispatcherPriority.Background);
    }

    private void UpdateTexts()
    {
        _languageUpdatePending = false;
        var texts = Texts.Get<ICollageLanguage>();
        foreach (var layout in Layouts)
        {
            layout.UpdateName();
        }

        foreach (var cell in Cells)
        {
            cell.UpdateName();
            // "Before" and "After" in the new language
            cell.Label = CollageLayouts.LabelFor(_selectedLayout.Id, cell.Index, texts);
        }

        foreach (var effect in Effects)
        {
            effect.UpdateName();
        }

        foreach (var purpose in _sizePurposes)
        {
            purpose.UpdateName();
        }

        foreach (var shape in _sizeShapes.Concat(_socialMediaShapes))
        {
            shape.UpdateName();
        }

        OnPropertyChanged(nameof(SizeResult));

        foreach (var shape in Shapes)
        {
            shape.UpdateName();
        }
    }

    /// <summary>
    /// The window is closed: no more language changes
    /// </summary>
    internal void Detach() => Texts.Get<ICollageLanguage>().PropertyChanged -= OnLanguageChanged;
}

/// <summary>
/// A file which is being read
/// </summary>
public sealed class PendingImage
{
    internal PendingImage(string name)
    {
        Name = name;
    }

    public string Name { get; }

    public string AccessibleName => string.Format(Texts.Get<ICollageLanguage>().LoadingImage, Name);
}

/// <summary>
/// A value to choose (an effect, a shape), with its name in the language of the user
/// </summary>
public sealed class Choice<T> : ObservableObject
{
    private readonly Func<ICollageLanguage, string> _name;

    internal Choice(T value, Func<ICollageLanguage, string> name)
    {
        Value = value;
        _name = name;
    }

    public T Value { get; }

    public string Name => _name(Texts.Get<ICollageLanguage>());

    internal void UpdateName() => OnPropertyChanged(nameof(Name));

    public override string ToString() => Name;
}
