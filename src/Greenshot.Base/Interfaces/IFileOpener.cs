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

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// A file type of a plugin which isn't an image, e.g. a collage: Greenshot gives such a file to the plugin when it is opened
    /// ("Open with", double click, the command line, the "Open image from file" dialog), before the recipes see it
    /// </summary>
    public interface IFileOpener
    {
        /// <summary>
        /// The file types, read each time they are needed: the descriptions follow the language
        /// </summary>
        IReadOnlyCollection<PluginFileType> FileTypes { get; }

        /// <summary>
        /// Open the file; called on the UI thread
        /// </summary>
        /// <param name="path">the full path of an existing file of one of the file types</param>
        void Open(string path);
    }

    /// <summary>
    /// A file type of a plugin: its extension and what it is, e.g. ".gscz" "Greenshot collage"
    /// </summary>
    public sealed class PluginFileType
    {
        /// <param name="extension">the extension, with or without its dot</param>
        /// <param name="description">the name of the file type in the language of Greenshot, shown in the open dialog</param>
        public PluginFileType(string extension, string description)
        {
            string normalized = extension?.Trim().TrimStart('.');
            if (string.IsNullOrEmpty(normalized))
            {
                throw new System.ArgumentException("A file type needs an extension", nameof(extension));
            }

            Extension = "." + normalized;
            Description = string.IsNullOrWhiteSpace(description) ? normalized : description;
        }

        /// <summary>
        /// The extension with its dot, e.g. ".gscz"
        /// </summary>
        public string Extension { get; }

        public string Description { get; }
    }
}
