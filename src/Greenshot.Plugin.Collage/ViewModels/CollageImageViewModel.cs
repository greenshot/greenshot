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

using System.Windows.Media.Imaging;
using Greenshot.Plugin.Collage.Rendering;

namespace Greenshot.Plugin.Collage.ViewModels;

/// <summary>
/// An image in the list at the top of the collage window
/// </summary>
public sealed class CollageImageViewModel : ObservableObject
{
    private int _useCount;
    private bool _isBackground;

    internal CollageImageViewModel(CollageImageData data)
    {
        Data = data;
    }

    internal CollageImageData Data { get; }

    public string Name => Data.Name;

    public BitmapSource Preview => Data.Preview;

    public string SizeText => $"{Data.Image.PixelWidth} × {Data.Image.PixelHeight}";

    /// <summary>
    /// In how many placeholders the image is
    /// </summary>
    public int UseCount
    {
        get => _useCount;
        internal set
        {
            if (SetField(ref _useCount, value))
            {
                OnPropertyChanged(nameof(IsUsed));
            }
        }
    }

    public bool IsUsed => _useCount > 0;

    /// <summary>
    /// The image covers the collage behind the placeholders
    /// </summary>
    public bool IsBackground
    {
        get => _isBackground;
        internal set
        {
            if (SetField(ref _isBackground, value))
            {
                OnPropertyChanged(nameof(AccessibleName));
            }
        }
    }

    /// <summary>
    /// The image is in a file (it was read from one, saved, or is in a saved collage): closing the window doesn't lose it
    /// </summary>
    public bool IsKept => Data.IsKept;

    public bool IsNotKept => !Data.IsKept;

    /// <summary>
    /// After the image was saved
    /// </summary>
    internal void NotifyKept()
    {
        OnPropertyChanged(nameof(IsKept));
        OnPropertyChanged(nameof(IsNotKept));
        OnPropertyChanged(nameof(ToolTipText));
        OnPropertyChanged(nameof(AccessibleName));
    }

    private static ICollageLanguage CollageTexts => Greenshot.Base.Languages.Texts.Get<ICollageLanguage>();

    /// <summary>
    /// The size, and where the image is kept
    /// </summary>
    public string ToolTipText => Data.FilePath != null ? $"{SizeText}{System.Environment.NewLine}{Data.FilePath}"
        : Data.CollageFilePath != null ? $"{SizeText}{System.Environment.NewLine}{Data.CollageFilePath}"
        : $"{SizeText}{System.Environment.NewLine}{CollageTexts.NotSaved}";

    /// <summary>
    /// What a screen reader reads for the image
    /// </summary>
    public string AccessibleName
    {
        get
        {
            string text = $"{Name}, {SizeText}";
            if (_isBackground)
            {
                text += ", " + CollageTexts.BackgroundBadge;
            }

            return IsKept ? text : text + ", " + CollageTexts.NotSaved;
        }
    }

    public override string ToString() => AccessibleName;
}
