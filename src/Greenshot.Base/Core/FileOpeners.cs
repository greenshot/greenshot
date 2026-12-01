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
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Core.FileFormatHandlers;
using Greenshot.Base.Interfaces;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// The file formats the plugins open (<see cref="IFileOpener"/>). Images come first: an extension an image format can load is
    /// never given to a plugin.
    /// </summary>
    public static class FileOpeners
    {
        /// <summary>
        /// The plugin which opens files with this extension (e.g. a collage), null for none or for an image extension
        /// </summary>
        /// <param name="extension">the extension with or without its dot</param>
        public static IFileOpener For(string extension)
        {
            string normalized = extension?.Trim().TrimStart('.');
            if (string.IsNullOrEmpty(normalized) || IsImageExtension(normalized))
            {
                return null;
            }

            return SimpleServiceProvider.Current?.GetAllInstances<IFileOpener>()?.FirstOrDefault(opener =>
                opener.FileFormats?.Any(format => format.LoadableExtensions.Contains(normalized, StringComparer.OrdinalIgnoreCase)) == true);
        }

        /// <summary>
        /// The formats of all plugins, e.g. for the open dialog, without extensions which are images
        /// </summary>
        public static IReadOnlyList<FileFormatDefinition> AllFileFormats() =>
            (SimpleServiceProvider.Current?.GetAllInstances<IFileOpener>() ?? Array.Empty<IFileOpener>())
            .SelectMany(opener => opener.FileFormats ?? Array.Empty<FileFormatDefinition>())
            .Where(format => format.LoadableExtensions.Any(extension => !IsImageExtension(extension)))
            .ToList();

        private static bool IsImageExtension(string extension)
        {
            var handlers = SimpleServiceProvider.Current?.GetAllInstances<IFileFormatHandler>();
            return handlers != null && handlers.ExtensionsFor(FileFormatHandlerActions.LoadFromStream)
                .Any(loadable => string.Equals(loadable.TrimStart('.'), extension, StringComparison.OrdinalIgnoreCase));
        }
    }
}
