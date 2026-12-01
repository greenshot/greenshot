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


using System.IO;
using System.Windows.Media.Imaging;

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// A file format handler which also decodes straight to a WPF <see cref="BitmapSource"/>, without a System.Drawing Bitmap in between.
    /// The other handlers are used through <see cref="IFileFormatHandler.TryLoadFromStream"/> and a copy of their bitmap.
    /// </summary>
    public interface IBitmapSourceFileFormatHandler
    {
        /// <summary>
        /// Decode the image in the stream
        /// </summary>
        /// <param name="stream">the stream with the image, from its current position</param>
        /// <param name="extension">the extension of the file, e.g. ".png"</param>
        /// <param name="bitmapSource">the image, frozen, so any thread can use it</param>
        /// <returns>true when the image was read</returns>
        bool TryLoadBitmapSource(Stream stream, string extension, out BitmapSource bitmapSource);
    }
}
