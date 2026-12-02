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
using System.Drawing;
using System.Windows;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.Layouts;
using MediaColor = System.Windows.Media.Color;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// Everything the user can change in the collage window: the images, which image is in which placeholder with its zoom, offset, effect
/// and border, the layout, the size and the look. Doesn't change after it was made.
/// </summary>
internal sealed class CollageState
{
    public CollageState(IReadOnlyList<CollageImageViewModel> images, IReadOnlyList<PlacementState> placements, string layout, int width, int height,
        int spacing, int margin, int cornerRadius, Color backgroundColor, bool originalSize, IReadOnlyList<CollageShape> shapes,
        CollageImageViewModel backgroundImage, string title = null, bool stepNumbers = false, IReadOnlyList<double> columnWeights = null,
        IReadOnlyList<double> rowWeights = null, int shadow = 0, bool blurredFill = false, IReadOnlyList<CollageFrame?> frames = null,
        string font = null, int captionSize = 100, bool growToFit = false)
    {
        Font = font;
        CaptionSize = captionSize;
        GrowToFit = growToFit;
        Frames = frames ?? Array.Empty<CollageFrame?>();
        BlurredFill = blurredFill;
        Shadow = shadow;
        ColumnWeights = columnWeights;
        RowWeights = rowWeights;
        Title = title;
        StepNumbers = stepNumbers;
        BackgroundImage = backgroundImage;
        Shapes = shapes;
        Images = images;
        Placements = placements;
        Layout = layout;
        Width = width;
        Height = height;
        Spacing = spacing;
        Margin = margin;
        CornerRadius = cornerRadius;
        BackgroundColor = backgroundColor;
        OriginalSize = originalSize;
    }

    public IReadOnlyList<CollageImageViewModel> Images { get; }

    /// <summary>
    /// By the number of the placeholder, null for an empty one
    /// </summary>
    public IReadOnlyList<PlacementState> Placements { get; }

    public string Layout { get; }

    public int Width { get; }

    public int Height { get; }

    public int Spacing { get; }

    public int Margin { get; }

    public int CornerRadius { get; }

    public Color BackgroundColor { get; }

    public bool OriginalSize { get; }

    /// <summary>
    /// What the collage is for, exact pixels when it isn't known (e.g. from a file)
    /// </summary>
    public Greenshot.Plugin.Collage.Layouts.CollageSizePurpose SizePurpose { get; set; } = Greenshot.Plugin.Collage.Layouts.CollageSizePurpose.Exact;

    public string Paper { get; set; }

    /// <summary>
    /// Where two images touch, each draws half of its border (adjacent borders don't add up)
    /// </summary>
    public bool SharedBorders { get; set; }

    public Greenshot.Plugin.Collage.Layouts.CollageSizeShape SizeShape { get; set; }

    /// <summary>
    /// The shape of every placeholder by its number
    /// </summary>
    public IReadOnlyList<CollageShape> Shapes { get; }

    public CollageImageViewModel BackgroundImage { get; }

    /// <summary>
    /// The title above the placeholders, null for none; only for this collage
    /// </summary>
    public string Title { get; }

    public bool StepNumbers { get; }

    /// <summary>
    /// The shares of the columns and rows after dividers were moved, null for equal ones
    /// </summary>
    public IReadOnlyList<double> ColumnWeights { get; }

    public IReadOnlyList<double> RowWeights { get; }

    public int Shadow { get; }

    public bool BlurredFill { get; }

    /// <summary>
    /// Free layout: where every image is, by the number of its placeholder; null for one which wasn't moved
    /// </summary>
    public IReadOnlyList<CollageFrame?> Frames { get; }

    /// <summary>
    /// The font of the texts, null for the default one
    /// </summary>
    public string Font { get; }

    /// <summary>
    /// The caption size in percent
    /// </summary>
    public int CaptionSize { get; }

    /// <summary>
    /// Free layout: the collage grows until all images fit
    /// </summary>
    public bool GrowToFit { get; }
}

/// <summary>
/// A copy of a <see cref="CollagePlacement"/>, which itself changes with zoom and move
/// </summary>
internal sealed class PlacementState
{
    public PlacementState(CollagePlacement placement)
    {
        Image = placement.Image;
        Zoom = placement.Zoom;
        Offset = placement.Offset;
        Effect = placement.Effect;
        BorderWidth = placement.BorderWidth;
        BorderColor = placement.BorderColor;
        Rotation = placement.Rotation;
        Caption = placement.Caption;
    }

    public CollageImageViewModel Image { get; }

    public double Zoom { get; }

    public Vector Offset { get; }

    public CollageEffect Effect { get; }

    public int BorderWidth { get; }

    public MediaColor BorderColor { get; }

    public int Rotation { get; }

    public string Caption { get; }

    public CollagePlacement ToPlacement() => new(Image)
    {
        Zoom = Zoom,
        Offset = Offset,
        Effect = Effect,
        BorderWidth = BorderWidth,
        BorderColor = BorderColor,
        Rotation = Rotation,
        Caption = Caption,
    };
}

/// <summary>
/// The collage as it was before a change: restoring it undoes the change, and gives the memento which redoes it
/// </summary>
internal sealed class CollageMemento : IMemento
{
    private readonly CollageViewModel _viewModel;
    private readonly CollageState _state;
    private readonly string _mergeKey;

    /// <param name="viewModel">the collage window</param>
    /// <param name="state">the state before the change</param>
    /// <param name="mergeKey">changes with the same key directly after each other (e.g. moving a slider, zooming with the wheel) are one step; null never merges</param>
    public CollageMemento(CollageViewModel viewModel, CollageState state, string mergeKey)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _mergeKey = mergeKey;
    }

    /// <summary>
    /// No more merging, e.g. the next drag of the same slider is a step of its own
    /// </summary>
    public bool IsSealed { get; set; }

    public IMemento Restore()
    {
        var before = new CollageMemento(_viewModel, _viewModel.CaptureState(), null);
        _viewModel.RestoreState(_state);
        return before;
    }

    /// <summary>
    /// The other change continues this one: this memento already has the state before both
    /// </summary>
    public bool Merge(IMemento other) => other is CollageMemento memento && Continues(memento._mergeKey);

    /// <summary>
    /// A change with the key continues this one, no new memento is needed
    /// </summary>
    public bool Continues(string mergeKey) => !IsSealed && _mergeKey != null && string.Equals(_mergeKey, mergeKey, StringComparison.Ordinal);

    public void Dispose()
    {
        // Only references to images which the window keeps or which are garbage collected
    }
}
