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
using System.Windows.Controls;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;

namespace Greenshot.Plugin.Collage.Views;

/// <summary>
/// The settings of the collage on the Plugins page: the file name, format and quality Save as uses, and if Copy adds a PNG
/// </summary>
public partial class CollageSettingsView : UserControl
{
    private readonly ICollageConfiguration _configuration;

    public CollageSettingsView(ICollageConfiguration configuration)
    {
        _configuration = configuration;
        DataContext = configuration;
        InitializeComponent();
        FormatBox.ItemsSource = ImageFormats(configuration.OutputFileFormat);
        CopyPngBox.IsChecked = configuration.ClipboardFormats?.Contains(ClipboardFormat.PNG) == true;
    }

    /// <summary>
    /// The formats Greenshot can save, and the configured one when it isn't one of them
    /// </summary>
    private static List<ImageFormatItem> ImageFormats(string configured)
    {
        var registry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
        var formats = registry?.GetSaveableFileFormats().Select(format => new ImageFormatItem(format.Id, format.GetDisplayNameWithPreferredExtension())).ToList()
                      ?? new List<ImageFormatItem>();
        if (!string.IsNullOrEmpty(configured) && !formats.Any(format => string.Equals(format.Id, configured, StringComparison.OrdinalIgnoreCase)))
        {
            formats.Add(new ImageFormatItem(configured, configured));
        }

        return formats;
    }

    private void CopyPng_Changed(object sender, RoutedEventArgs e)
    {
        var formats = (_configuration.ClipboardFormats ?? new List<ClipboardFormat>()).Where(format => format != ClipboardFormat.PNG).ToList();
        if (formats.Count == 0)
        {
            formats.Add(ClipboardFormat.DIB);
        }

        if (CopyPngBox.IsChecked == true)
        {
            formats.Insert(0, ClipboardFormat.PNG);
        }

        _configuration.ClipboardFormats = formats;
    }

    /// <summary>
    /// An image format in the list: the id is saved, the name shown
    /// </summary>
    public sealed class ImageFormatItem
    {
        public ImageFormatItem(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }
    }
}
