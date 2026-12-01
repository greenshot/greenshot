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
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Base.Interfaces.Plugin;

namespace Greenshot.Base.Core.FileFormatHandlers
{
    /// <summary>
    /// This is the registry where all IFileFormatHandler are registered and can be used
    /// </summary>
    public static class FileFormatHandlerExtensions
    {
        /// <summary>
        /// Make sure we handle the input extension always the same, by "normalizing" it
        /// </summary>
        /// <param name="extension">string</param>
        /// <returns>string</returns>
        public static string NormalizeExtension(string extension)
        {
            if (string.IsNullOrEmpty(extension))
            {
                return null;
            }

            extension = extension.ToLowerInvariant();
            return !extension.StartsWith(".") ? $".{extension}" : extension;
        }

        /// <summary>
        /// Return the extensions that the provided IFileFormatHandlers can accept for the specified action
        /// </summary>
        /// <param name="fileFormatHandlers">IEnumerable{IFileFormatHandler}</param>
        /// <param name="fileFormatHandlerAction"></param>
        /// <returns></returns>
        public static IEnumerable<string> ExtensionsFor(this IEnumerable<IFileFormatHandler> fileFormatHandlers, FileFormatHandlerActions fileFormatHandlerAction)
        {
            return fileFormatHandlers.Where(ffh => ffh.SupportedExtensions.ContainsKey(fileFormatHandlerAction)).SelectMany(ffh => ffh.SupportedExtensions[fileFormatHandlerAction]).Distinct().OrderBy(e => e);
        }

        /// <summary>
        /// Extension method to check if a certain IFileFormatHandler supports a certain action with a specific extension
        /// </summary>
        /// <param name="fileFormatHandler">IFileFormatHandler</param>
        /// <param name="fileFormatHandlerAction">FileFormatHandlerActions</param>
        /// <param name="extension">string</param>
        /// <returns>bool</returns>
        public static bool Supports(this IFileFormatHandler fileFormatHandler, FileFormatHandlerActions fileFormatHandlerAction, string extension)
        {
            extension = NormalizeExtension(extension);
            return fileFormatHandler.SupportedExtensions.ContainsKey(fileFormatHandlerAction) &&
                   fileFormatHandler.SupportedExtensions[fileFormatHandlerAction].Any(supportedExtension =>
                       string.Equals(NormalizeExtension(supportedExtension), extension, System.StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// This wrapper method for TrySaveToStream will do:
        /// Find all the IFileFormatHandler which support the action for the supplied extension.
        /// Take the first, to call the TrySaveToStream on.
        /// </summary>
        /// <param name="fileFormatHandlers">IEnumerable{IFileFormatHandler}</param>
        /// <param name="bitmap">Bitmap</param>
        /// <param name="destination">Stream</param>
        /// <param name="extension">string</param>
        /// <param name="surface">ISurface</param>
        /// <returns>bool</returns>
        public static bool TrySaveToStream(this IEnumerable<IFileFormatHandler> fileFormatHandlers, Bitmap bitmap, Stream destination, string extension, ISurface surface = null, SurfaceOutputSettings surfaceOutputSettings = null)
        {
            extension = NormalizeExtension(extension);

            var saveFileFormatHandlers = fileFormatHandlers
                .Where(ffh => ffh.Supports(FileFormatHandlerActions.SaveToStream, extension))
                .OrderBy(ffh => ffh.PriorityFor(FileFormatHandlerActions.SaveToStream, extension)).ToList();

            if (!saveFileFormatHandlers.Any())
            {
                return false;
            }

            foreach (var fileFormatHandler in saveFileFormatHandlers)
            {
                if (fileFormatHandler.TrySaveToStream(bitmap, destination, extension, surface, surfaceOutputSettings))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Try to load a drawable container from the stream
        /// </summary>
        /// <param name="fileFormatHandlers">IEnumerable{IFileFormatHandler}</param>
        /// <param name="stream">Stream</param>
        /// <param name="extension">string</param>
        /// <param name="parentSurface">ISurface</param>
        /// <returns>IEnumerable{IDrawableContainer}</returns>
        public static IEnumerable<IDrawableContainer> LoadDrawablesFromStream(this IEnumerable<IFileFormatHandler> fileFormatHandlers, Stream stream, string extension, ISurface parentSurface = null)
        {
            extension = NormalizeExtension(extension);

            var loadFileFormatHandlers = fileFormatHandlers
                .Where(ffh => ffh.Supports(FileFormatHandlerActions.LoadDrawableFromStream, extension))
                .OrderBy(ffh => ffh.PriorityFor(FileFormatHandlerActions.LoadDrawableFromStream, extension))
                .ToList();

            // The next handler gets the stream from the start when one can't read it, a stream which can't seek has only one try
            long start = stream.CanSeek ? stream.Position : 0;
            for (int i = 0; i < loadFileFormatHandlers.Count; i++)
            {
                if (i > 0)
                {
                    if (!stream.CanSeek)
                    {
                        break;
                    }
                    stream.Position = start;
                }

                var drawables = loadFileFormatHandlers[i].LoadDrawablesFromStream(stream, extension, parentSurface).ToList();
                if (drawables.Count > 0)
                {
                    return drawables;
                }
            }

            return Enumerable.Empty<IDrawableContainer>();
        }

        /// <summary>
        /// Try to load a Bitmap from the stream
        /// </summary>
        /// <param name="fileFormatHandlers">IEnumerable{IFileFormatHandler}</param>
        /// <param name="stream">Stream</param>
        /// <param name="extension">string</param>
        /// <param name="bitmap">Bitmap out</param>
        /// <returns>bool true if it was successful</returns>
        public static bool TryLoadFromStream(this IEnumerable<IFileFormatHandler> fileFormatHandlers, Stream stream, string extension, out Bitmap bitmap)
        {
            extension = NormalizeExtension(extension);

            var loadFileFormatHandlers = fileFormatHandlers
                .Where(ffh => ffh.Supports(FileFormatHandlerActions.LoadFromStream, extension))
                .OrderBy(ffh => ffh.PriorityFor(FileFormatHandlerActions.LoadFromStream, extension))
                .ToList();

            // The next handler gets the stream from the start when one can't read it, a stream which can't seek has only one try
            long start = stream.CanSeek ? stream.Position : 0;
            for (int i = 0; i < loadFileFormatHandlers.Count; i++)
            {
                if (i > 0)
                {
                    if (!stream.CanSeek)
                    {
                        break;
                    }
                    stream.Position = start;
                }

                if (loadFileFormatHandlers[i].TryLoadFromStream(stream, extension, out bitmap))
                {
                    return true;
                }
            }

            bitmap = null;
            return false;
        }

        /// <summary>
        /// Try to load the image in the stream as a WPF image, with the same handlers in the same order as <see cref="TryLoadFromStream"/>:
        /// a handler which decodes straight to a BitmapSource (<see cref="IBitmapSourceFileFormatHandler"/>, e.g. WIC), the others
        /// load a Bitmap which is copied
        /// </summary>
        /// <param name="fileFormatHandlers">IEnumerable{IFileFormatHandler}</param>
        /// <param name="stream">Stream</param>
        /// <param name="extension">string</param>
        /// <param name="bitmapSource">the image, frozen</param>
        /// <returns>bool true if it was successful</returns>
        public static bool TryLoadBitmapSource(this IEnumerable<IFileFormatHandler> fileFormatHandlers, Stream stream, string extension, out BitmapSource bitmapSource)
        {
            extension = NormalizeExtension(extension);

            var loadFileFormatHandlers = fileFormatHandlers
                .Where(ffh => ffh.Supports(FileFormatHandlerActions.LoadFromStream, extension))
                .OrderBy(ffh => ffh.PriorityFor(FileFormatHandlerActions.LoadFromStream, extension))
                .ToList();

            long start = stream.CanSeek ? stream.Position : 0;
            for (int i = 0; i < loadFileFormatHandlers.Count; i++)
            {
                if (i > 0)
                {
                    if (!stream.CanSeek)
                    {
                        break;
                    }
                    stream.Position = start;
                }

                var handler = loadFileFormatHandlers[i];
                if (handler is IBitmapSourceFileFormatHandler bitmapSourceHandler)
                {
                    if (bitmapSourceHandler.TryLoadBitmapSource(stream, extension, out bitmapSource))
                    {
                        return true;
                    }
                    continue;
                }

                if (handler.TryLoadFromStream(stream, extension, out var bitmap))
                {
                    using (bitmap)
                    {
                        // As Image: a pixel format WPF doesn't have is drawn into 32 bit first
                        bitmapSource = ImageHelper.ToBitmapSource((Image)bitmap);
                    }
                    if (bitmapSource != null)
                    {
                        return true;
                    }
                }
            }

            bitmapSource = null;
            return false;
        }
    }
}
