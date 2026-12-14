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
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Interfaces.Plugin;

namespace Greenshot.Base.Interfaces.Ocr
{
    /// <summary>
    /// This interface describes something that can do OCR of a bitmap
    /// </summary>
    public interface IOcrProvider
    {
        /// <summary>
        /// Start the actual OCR. The pixels are read before this returns, the caller may change or dispose the image while the OCR runs.
        /// </summary>
        /// <param name="image">Image</param>
        /// <param name="languageTag">Optional OCR language tag (e.g. en-US, de-DE)</param>
        /// <returns>List of detected OCR line features</returns>
        Task<List<IOcrLineFeature>> DoOcrAsync(Image image, string languageTag = null);

        /// <summary>
        /// The OCR of the parts of the image one after the other, in the given order (e.g. the screen under the cursor first), so the
        /// text of the first part can be shown before the others are read. The pixels are read before this returns.
        /// </summary>
        /// <param name="image">Image</param>
        /// <param name="parts">the parts in pixels of the image, see <see cref="OcrParts.Within"/>; null or empty for the whole image</param>
        /// <param name="progress">gets the lines while they are read (an engine which reads line by line reports them in small groups,
        /// else per part), in pixels of the whole image; may be null</param>
        /// <param name="knownText">asked before the lines of a part are read: the areas (in pixels of the whole image) whose text is already
        /// known, e.g. read from the application; an engine may leave out the lines there, they would be dropped anyway. May be null.</param>
        /// <param name="neededArea">asked before a part and while its lines are read: only the text touching this area (in pixels of the
        /// whole image) is still needed, e.g. the selection the user took while the OCR runs; null: all of it, empty: nothing more. The
        /// engine may leave out the other lines. May be null.</param>
        /// <param name="languageTag">Optional OCR language tag (e.g. en-US, de-DE)</param>
        /// <param name="cancellationToken">stops before the next part</param>
        /// <returns>The lines of all parts, in pixels of the whole image</returns>
        Task<List<IOcrLineFeature>> DoOcrAsync(Image image, IReadOnlyList<NativeRect> parts, IProgress<OcrProgress> progress,
            Func<IReadOnlyList<NativeRect>> knownText, Func<NativeRect?> neededArea, string languageTag = null, CancellationToken cancellationToken = default);

        /// <summary>
        /// Start the actual OCR of the surface image (the background, not the elements drawn on it), read before this returns
        /// </summary>
        /// <param name="surface">ISurface</param>
        /// <param name="languageTag">Optional OCR language tag (e.g. en-US, de-DE)</param>
        /// <returns>List of detected OCR line features</returns>
        Task<List<IOcrLineFeature>> DoOcrAsync(ISurface surface, string languageTag = null);

        /// <summary>
        /// The languages which can be recognized, for the OCR language setting
        /// </summary>
        /// <returns>The installed OCR languages, empty when none are installed</returns>
        IList<OcrLanguage> GetAvailableLanguages();
    }
}