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
using Greenshot.Base.Interfaces.Plugin;

namespace Greenshot.Base.Interfaces.Ocr
{
    /// <summary>
    /// What an OCR engine read so far, reported while it reads: the lines can be shown (and taken) before all of the image is read
    /// </summary>
    public sealed class OcrProgress
    {
        /// <param name="lines">the lines read since the last report</param>
        /// <param name="partsRead">how many parts are read completely</param>
        /// <param name="linesRead">of the part read now: how many of the found lines are read (or not needed anymore)</param>
        /// <param name="linesToRead">of the part read now: how many lines were found, 0 when the engine doesn't know</param>
        public OcrProgress(IReadOnlyList<IOcrLineFeature> lines, int partsRead, int linesRead, int linesToRead)
        {
            Lines = lines;
            PartsRead = partsRead;
            LinesRead = linesRead;
            LinesToRead = linesToRead;
        }

        /// <summary>
        /// The lines read since the last report, in pixels of the whole image
        /// </summary>
        public IReadOnlyList<IOcrLineFeature> Lines { get; }

        /// <summary>
        /// How many parts are read completely
        /// </summary>
        public int PartsRead { get; }

        /// <summary>
        /// Of the part read now: how many of the found lines are read, including those which weren't needed anymore
        /// </summary>
        public int LinesRead { get; }

        /// <summary>
        /// Of the part read now: how many lines were found; 0 when the engine doesn't know (it reads a whole part in one call)
        /// </summary>
        public int LinesToRead { get; }
    }
}
