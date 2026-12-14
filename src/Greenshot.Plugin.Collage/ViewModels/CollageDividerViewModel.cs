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

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// The line between two columns (or rows) of a layout: dragged with the mouse it makes one larger and the other smaller
/// </summary>
public sealed class CollageDividerViewModel : ObservableObject
{
    private double _left;
    private double _top;
    private double _width;
    private double _height;

    internal CollageDividerViewModel(bool isVertical, int index)
    {
        IsVertical = isVertical;
        Index = index;
    }

    /// <summary>
    /// The new place, the divider stays the same object so a drag goes on
    /// </summary>
    internal void Arrange(double left, double top, double width, double height)
    {
        SetField(ref _left, left, nameof(Left));
        SetField(ref _top, top, nameof(Top));
        SetField(ref _width, width, nameof(Width));
        SetField(ref _height, height, nameof(Height));
    }

    /// <summary>
    /// True: between two columns, moved left and right
    /// </summary>
    public bool IsVertical { get; }

    /// <summary>
    /// The column (or row) before the divider
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Where it is in the preview, in pixels of the preview
    /// </summary>
    public double Left => _left;

    public double Top => _top;

    public double Width => _width;

    public double Height => _height;
}
