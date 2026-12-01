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

using System.Collections.Generic;
using Greenshot.Base.Core.FileFormat;

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// The file formats of a plugin which aren't images, e.g. a collage: Greenshot gives such a file to the plugin when it is opened
    /// ("Open with", double click, the command line, the "Open image from file" dialog), before the recipes see it.
    /// The formats use the <see cref="FileFormatDefinition"/> of the image formats, but aren't registered in the
    /// <see cref="IFileFormatRegistry"/>: they are no output format of a capture. An extension an image format can load stays an image.
    /// </summary>
    public interface IFileOpener
    {
        /// <summary>
        /// The formats the plugin opens (their loadable extensions), read each time they are needed: the display names follow the language
        /// </summary>
        IReadOnlyCollection<FileFormatDefinition> FileFormats { get; }

        /// <summary>
        /// Open the file; called on the UI thread
        /// </summary>
        /// <param name="path">the full path of an existing file with one of the loadable extensions</param>
        void Open(string path);
    }
}
