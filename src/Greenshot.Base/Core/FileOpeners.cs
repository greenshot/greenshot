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
using Greenshot.Base.Interfaces;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// The file types the plugins open (<see cref="IFileOpener"/>)
    /// </summary>
    public static class FileOpeners
    {
        /// <summary>
        /// The plugin which opens files with this extension (e.g. a collage), null for none
        /// </summary>
        /// <param name="extension">the extension with or without its dot</param>
        public static IFileOpener For(string extension)
        {
            if (string.IsNullOrWhiteSpace(extension))
            {
                return null;
            }

            string withDot = "." + extension.Trim().TrimStart('.');
            return SimpleServiceProvider.Current?.GetAllInstances<IFileOpener>()?.FirstOrDefault(opener =>
                opener.FileTypes?.Any(type => string.Equals(type.Extension, withDot, StringComparison.OrdinalIgnoreCase)) == true);
        }

        /// <summary>
        /// The file types of all plugins, e.g. for the open dialog
        /// </summary>
        public static IReadOnlyList<PluginFileType> AllFileTypes() =>
            (SimpleServiceProvider.Current?.GetAllInstances<IFileOpener>() ?? Array.Empty<IFileOpener>())
            .SelectMany(opener => opener.FileTypes ?? Array.Empty<PluginFileType>())
            .ToList();
    }
}
