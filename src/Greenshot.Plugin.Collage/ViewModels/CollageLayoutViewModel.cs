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
using System.Linq;
using System.Windows;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Collage.Layouts;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// A layout to choose, with a small drawing of its placeholders
/// </summary>
public sealed class CollageLayoutViewModel : ObservableObject
{
    /// <summary>
    /// The size of the drawing of the layout
    /// </summary>
    public const double TileWidth = 56;

    public const double TileHeight = 40;

    private static readonly Dictionary<string, Func<ICollageLanguage, string>> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        [CollageLayouts.AutoId] = texts => texts.LayoutAuto,
        [CollageLayouts.SmartId] = texts => texts.LayoutSmart,
        [CollageLayouts.RowId] = texts => texts.LayoutRow,
        [CollageLayouts.ColumnId] = texts => texts.LayoutColumn,
        [CollageLayouts.FreeformId] = texts => texts.LayoutFreeform,
        ["two_columns"] = texts => texts.LayoutTwoColumns,
        ["two_rows"] = texts => texts.LayoutTwoRows,
        ["three_columns"] = texts => texts.LayoutThreeColumns,
        ["one_left_two_right"] = texts => texts.LayoutOneLeftTwoRight,
        ["one_top_two_bottom"] = texts => texts.LayoutOneTopTwoBottom,
        ["grid_2x2"] = texts => texts.LayoutGrid2x2,
        ["one_left_three_right"] = texts => texts.LayoutOneLeftThreeRight,
        ["one_top_three_bottom"] = texts => texts.LayoutOneTopThreeBottom,
        ["grid_3x2"] = texts => texts.LayoutGrid3x2,
        ["one_center_six_around"] = texts => texts.LayoutOneCenterSixAround,
        ["grid_3x3"] = texts => texts.LayoutGrid3x3,
        [CollageLayouts.BeforeAfterId] = texts => texts.LayoutBeforeAfter,
    };

    private IReadOnlyList<LayoutTile> _tiles = Array.Empty<LayoutTile>();

    // Landscape and portrait photos and a square: shows what the smart layout does before there are images
    private static readonly double[] SampleRatios = { 1.5, 0.75, 1, 1.5, 0.67 };

    // Center x and y (0 to 1), size compared to the shorter side and tilt of three images
    private static readonly (double X, double Y, double Size, double Angle)[] FreeformSample =
    {
        (0.3, 0.38, 0.62, -8), (0.7, 0.4, 0.62, 6), (0.5, 0.68, 0.62, -2)
    };

    internal CollageLayoutViewModel(string id)
    {
        Id = id;
    }

    public string Id { get; }

    public bool IsAuto => string.Equals(Id, CollageLayouts.AutoId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The placeholders get the shape of their images
    /// </summary>
    public bool IsSmart => string.Equals(Id, CollageLayouts.SmartId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Every image can be moved, resized and tilted freely
    /// </summary>
    public bool IsFreeform => string.Equals(Id, CollageLayouts.FreeformId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// All images in one row or in one column
    /// </summary>
    public bool IsRowOrColumn => string.Equals(Id, CollageLayouts.RowId, StringComparison.OrdinalIgnoreCase) || string.Equals(Id, CollageLayouts.ColumnId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Every image has a placeholder: the automatic, the smart, the free layout and the row and the column
    /// </summary>
    public bool GrowsWithImages => IsAuto || IsSmart || IsFreeform || IsRowOrColumn;

    public string Name => Names.TryGetValue(Id, out var name) ? name(Texts.Get<ICollageLanguage>()) : Id;

    /// <summary>
    /// The placeholders in the drawing of the layout
    /// </summary>
    public IReadOnlyList<LayoutTile> Tiles
    {
        get => _tiles;
        private set => SetField(ref _tiles, value);
    }

    /// <summary>
    /// Draw the placeholders: the automatic layout changes with the number of images
    /// </summary>
    /// <param name="imageCount">the number of images</param>
    /// <param name="aspectRatio">width / height of the collage, the drawing has the same shape</param>
    /// <param name="imageRatios">width / height of the images, for the smart layout</param>
    internal void UpdateTiles(int imageCount, double aspectRatio, IReadOnlyList<double> imageRatios)
    {
        // A row or column of one image looks like any other layout: drawn with at least three
        var layout = CollageLayouts.Get(Id, IsRowOrColumn ? Math.Max(3, imageCount) : imageCount);
        double width = TileWidth;
        double height = TileHeight;
        if (aspectRatio > TileWidth / TileHeight)
        {
            height = TileWidth / aspectRatio;
        }
        else
        {
            width = TileHeight * aspectRatio;
        }

        int tilesWidth = Math.Max(8, (int)Math.Round(width));
        int tilesHeight = Math.Max(8, (int)Math.Round(height));
        // Centered in the drawing
        double left = Math.Round((TileWidth - tilesWidth) / 2);
        double top = Math.Round((TileHeight - tilesHeight) / 2);
        if (IsFreeform)
        {
            // Three tilted images over each other, whatever the images are
            var area = new Int32Rect(0, 0, tilesWidth, tilesHeight);
            Tiles = FreeformSample
                .Select(sample => CollageFrame.InArea(sample.X, sample.Y, sample.Size, sample.Angle, area))
                .Select(frame => (Frame: frame, Rect: frame.ToRect(1.4)))
                .Select(tile => new LayoutTile(left + tile.Rect.X, top + tile.Rect.Y, tile.Rect.Width, tile.Rect.Height, tile.Frame.Angle))
                .ToList();
            return;
        }

        var rects = IsSmart
            ? CollageSmartLayout.Calculate(imageRatios.Count > 0 ? imageRatios : SampleRatios, tilesWidth, tilesHeight, 0, 2)
            : CollageGeometry.Calculate(layout, tilesWidth, tilesHeight, 0, 2);
        bool beforeAfter = string.Equals(Id, CollageLayouts.BeforeAfterId, StringComparison.OrdinalIgnoreCase);
        Tiles = rects
            // Before and after: the "before" is faded, so it doesn't look like two columns
            .Select((rect, index) => new LayoutTile(left + rect.X, top + rect.Y, rect.Width, rect.Height, opacity: beforeAfter && index == 0 ? 0.45 : 1))
            .ToList();
    }

    /// <summary>
    /// The name of the layout changes with the language
    /// </summary>
    internal void UpdateName() => OnPropertyChanged(nameof(Name));

    public override string ToString() => Name;
}

/// <summary>
/// A placeholder in the drawing of a layout, tilted around its center
/// </summary>
public sealed class LayoutTile
{
    internal LayoutTile(double x, double y, double width, double height, double angle = 0, double opacity = 1)
    {
        Opacity = opacity;
        X = x;
        Y = y;
        Width = width;
        Height = height;
        Angle = angle;
    }

    public double X { get; }

    public double Y { get; }

    public double Width { get; }

    public double Height { get; }

    public double Angle { get; }

    public double Opacity { get; }
}
