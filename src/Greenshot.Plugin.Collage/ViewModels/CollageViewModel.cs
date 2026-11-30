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
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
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

    private readonly ICollageConfiguration _configuration;
    // The image of every placeholder by its number, also of placeholders the current layout doesn't have: switching back brings them back
    private readonly List<CollagePlacement> _placements = new();
    private CollageLayoutViewModel _selectedLayout;
    private CollageImageViewModel _selectedImage;
    private CollageCellViewModel _selectedCell;
    private double _previewAreaWidth = 600;
    private double _previewAreaHeight = 400;
    private double _previewScale = 1;
    private string _statusText;

    internal CollageViewModel(ICollageConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        Layouts = CollageLayouts.Ids.Select(id => new CollageLayoutViewModel(id)).ToList();
        _selectedLayout = Layouts.FirstOrDefault(layout => string.Equals(layout.Id, _configuration.Layout, StringComparison.OrdinalIgnoreCase)) ?? Layouts[0];
        Images.CollectionChanged += (s, e) =>
        {
            OnPropertyChanged(nameof(HasImages));
            OnPropertyChanged(nameof(HasNoImages));
        };
        Texts.Get<ICollageLanguage>().PropertyChanged += OnLanguageChanged;
        UpdateLayoutTiles();
        RebuildCells();
    }

    public ObservableCollection<CollageImageViewModel> Images { get; } = new();

    public ObservableCollection<CollageCellViewModel> Cells { get; } = new();

    public IReadOnlyList<CollageLayoutViewModel> Layouts { get; }

    public IReadOnlyList<SizePreset> SizePresets { get; } = new[]
    {
        new SizePreset(1920, 1080), new SizePreset(2560, 1440), new SizePreset(3840, 2160), new SizePreset(1080, 1080),
        new SizePreset(1080, 1350), new SizePreset(1080, 1920), new SizePreset(1200, 628), new SizePreset(2480, 3508),
    };

    public IReadOnlyList<EffectOption> Effects { get; } = new[]
    {
        new EffectOption(CollageEffect.None, texts => texts.EffectNone),
        new EffectOption(CollageEffect.Grayscale, texts => texts.EffectGrayscale),
        new EffectOption(CollageEffect.Sepia, texts => texts.EffectSepia),
    };

    public bool HasImages => Images.Count > 0;

    public bool HasNoImages => Images.Count == 0;

    public bool HasPlacedImages => Cells.Any(cell => !cell.IsEmpty);

    public CollageLayoutViewModel SelectedLayout
    {
        get => _selectedLayout;
        set
        {
            if (value == null || !SetField(ref _selectedLayout, value))
            {
                return;
            }

            _configuration.Layout = value.Id;
            RebuildCells();
            // A layout with more placeholders: the images which aren't used yet go into them
            FillEmpty();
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

        foreach (var cell in Cells.Where(cell => cell.Placement != null && cell.Placement != source))
        {
            cell.Placement.CopyLookFrom(source);
            cell.NotifyLook();
        }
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
        get => ClampSide(_configuration.Width);
        set => SetSize(value, _configuration.Height);
    }

    public int CollageHeight
    {
        get => ClampSide(_configuration.Height);
        set => SetSize(_configuration.Width, value);
    }

    public int Spacing
    {
        get => Math.Max(0, _configuration.Spacing);
        set => SetLook(() => _configuration.Spacing = Math.Max(0, value));
    }

    public int Margin
    {
        get => Math.Max(0, _configuration.Margin);
        set => SetLook(() => _configuration.Margin = Math.Max(0, value));
    }

    public int CornerRadius
    {
        get => Math.Max(0, _configuration.CornerRadius);
        set => SetLook(() => _configuration.CornerRadius = Math.Max(0, value));
    }

    public DrawingColor BackgroundColor
    {
        get => _configuration.BackgroundColor;
        set
        {
            _configuration.BackgroundColor = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(BackgroundBrush));
        }
    }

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

    /// <summary>
    /// The preset of the current size, null when it is none of them; choosing one sets the size
    /// </summary>
    public SizePreset SelectedPreset
    {
        get => SizePresets.FirstOrDefault(preset => preset.Width == CollageWidth && preset.Height == CollageHeight);
        set => ApplyPreset(value);
    }

    private static int ClampSide(int value) => Math.Max(MinSide, Math.Min(CollageRenderer.MaxSide, value));

    public void ApplyPreset(SizePreset preset)
    {
        if (preset != null)
        {
            SetSize(preset.Width, preset.Height);
        }
    }

    private void SetSize(int width, int height)
    {
        _configuration.Width = ClampSide(width);
        _configuration.Height = ClampSide(height);
        OnPropertyChanged(nameof(CollageWidth));
        OnPropertyChanged(nameof(CollageHeight));
        OnPropertyChanged(nameof(SelectedPreset));
        UpdateLayoutTiles();
        ArrangeCells();
    }

    private void SetLook(Action change)
    {
        change();
        OnPropertyChanged(nameof(Spacing));
        OnPropertyChanged(nameof(Margin));
        OnPropertyChanged(nameof(CornerRadius));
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

        foreach (var image in added)
        {
            Images.Add(image);
        }

        if (_selectedLayout.IsAuto)
        {
            UpdateLayoutTiles();
            RebuildCells();
        }

        foreach (var image in added)
        {
            var empty = Cells.FirstOrDefault(cell => cell.IsEmpty);
            if (empty == null)
            {
                break;
            }

            Place(image, empty);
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
        if (cell == null)
        {
            return;
        }

        SetPlacement(cell.Index, null);
        UpdateUse();
    }

    /// <summary>
    /// The images which aren't in a placeholder go into the empty ones
    /// </summary>
    public void FillEmpty()
    {
        var unused = new Queue<CollageImageViewModel>(Images.Where(image => !image.IsUsed));
        foreach (var cell in Cells.Where(cell => cell.IsEmpty).ToList())
        {
            if (unused.Count == 0)
            {
                break;
            }

            SetPlacement(cell.Index, new CollagePlacement(unused.Dequeue()));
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

        int index = Images.IndexOf(image);
        Images.Remove(image);
        if (_selectedLayout.IsAuto)
        {
            // Every image has a placeholder: the others move up
            _placements.RemoveAll(placement => placement?.Image == image);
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

        UpdateLayoutTiles();
        RebuildCells();
        SelectedImage = Images.Count == 0 ? null : Images[Math.Min(Math.Max(0, index), Images.Count - 1)];
    }

    public void RemoveAll()
    {
        Images.Clear();
        _placements.Clear();
        SelectedImage = null;
        UpdateLayoutTiles();
        RebuildCells();
    }

    /// <summary>
    /// What is drawn: the size and look, and the images of the placeholders
    /// </summary>
    internal CollageDefinition CreateDefinition()
    {
        var color = _configuration.BackgroundColor;
        var placed = Cells.Where(cell => !cell.IsEmpty && cell.Rect.Width > 0 && cell.Rect.Height > 0)
            .Select(cell => new PlacedImage(cell.Rect, cell.Placement.Image.Data.WithEffect(cell.Placement.Effect, preview: false), cell.Placement.Zoom,
                cell.Placement.Offset, cell.Placement.BorderWidth, cell.Placement.BorderColor))
            .ToList();
        return new CollageDefinition(CollageWidth, CollageHeight, Color.FromArgb(color.A, color.R, color.G, color.B), CornerRadius, placed);
    }

    private CollagePlacement PlacementAt(int index) => index < _placements.Count ? _placements[index] : null;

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
        var layout = CollageLayouts.Get(_selectedLayout.Id, Images.Count);
        int count = layout.Cells.Count;
        if (Cells.Count != count)
        {
            var selected = _selectedCell?.Index ?? 0;
            Cells.Clear();
            for (int i = 0; i < count; i++)
            {
                Cells.Add(new CollageCellViewModel(i));
            }

            SelectedCell = Cells.Count == 0 ? null : Cells[Math.Min(selected, Cells.Count - 1)];
        }

        ArrangeCells(layout);
        foreach (var cell in Cells)
        {
            cell.Placement = PlacementAt(cell.Index);
        }

        UpdateUse();
    }

    private void ArrangeCells() => ArrangeCells(CollageLayouts.Get(_selectedLayout.Id, Images.Count));

    private void ArrangeCells(CollageLayout layout)
    {
        _previewScale = Math.Min(_previewAreaWidth / CollageWidth, _previewAreaHeight / CollageHeight);
        var rects = CollageGeometry.Calculate(layout, CollageWidth, CollageHeight, Margin, Spacing);
        for (int i = 0; i < Cells.Count && i < rects.Count; i++)
        {
            Cells[i].Arrange(rects[i], _previewScale, CornerRadius);
        }

        OnPropertyChanged(nameof(PreviewScale));
        OnPropertyChanged(nameof(PreviewWidth));
        OnPropertyChanged(nameof(PreviewHeight));
    }

    /// <summary>
    /// Which images are in a placeholder, shown in the list of images
    /// </summary>
    private void UpdateUse()
    {
        OnPropertyChanged(nameof(HasSelectedImage));
        OnPropertyChanged(nameof(HasNoSelectedImage));
        foreach (var image in Images)
        {
            image.UseCount = Cells.Count(cell => cell.Image == image);
        }

        OnPropertyChanged(nameof(HasPlacedImages));
    }

    private void UpdateLayoutTiles()
    {
        foreach (var layout in Layouts)
        {
            layout.UpdateTiles(Images.Count, CollageWidth / (double)CollageHeight);
        }
    }

    private void OnLanguageChanged(object sender, PropertyChangedEventArgs e)
    {
        foreach (var layout in Layouts)
        {
            layout.UpdateName();
        }

        foreach (var cell in Cells)
        {
            cell.UpdateName();
        }

        foreach (var effect in Effects)
        {
            effect.UpdateName();
        }
    }

    /// <summary>
    /// The window is closed: no more language changes
    /// </summary>
    internal void Detach() => Texts.Get<ICollageLanguage>().PropertyChanged -= OnLanguageChanged;
}

/// <summary>
/// A common size of a collage
/// </summary>
public sealed class SizePreset
{
    public SizePreset(int width, int height)
    {
        Width = width;
        Height = height;
    }

    public int Width { get; }

    public int Height { get; }

    public override string ToString() => $"{Width} × {Height}";
}

/// <summary>
/// An effect to choose, with its name in the language of the user
/// </summary>
public sealed class EffectOption : ObservableObject
{
    private readonly Func<ICollageLanguage, string> _name;

    internal EffectOption(CollageEffect value, Func<ICollageLanguage, string> name)
    {
        Value = value;
        _name = name;
    }

    public CollageEffect Value { get; }

    public string Name => _name(Texts.Get<ICollageLanguage>());

    internal void UpdateName() => OnPropertyChanged(nameof(Name));

    public override string ToString() => Name;
}
