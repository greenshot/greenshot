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

using System.ComponentModel;
using Dapplo.Ini.Attributes;
using Dapplo.Ini.Interfaces;

namespace Greenshot.Plugin.RapidOcr;

[IniSection("RapidOcr")]
[Description("Greenshot RapidOCR Plugin configuration")]
public interface IRapidOcrConfiguration : IIniSection
{
    [Description("Keep the models loaded between recognitions: faster OCR, but about 80 MB stay in memory. Off: the models are loaded for each OCR (about 0.1-0.2 s) and unloaded after it")]
    [DefaultValue(false)]
    bool KeepModelsLoaded { get; set; }

    [Description("Which recognition model reads the text: Accurate (PP-OCRv6 small, 21 MB) or Fast (PP-OCRv6 tiny, 4.5 MB, about 3 times faster, sometimes loses a space between words)")]
    [DefaultValue(RapidOcrModels.Accurate)]
    RapidOcrModels Models { get; set; }
}

/// <summary>
/// The recognition models RapidOCR can use; the text areas are always found with the same detection model
/// </summary>
public enum RapidOcrModels
{
    /// <summary>PP-OCRv6 small: the best for links, e-mail addresses and numbers</summary>
    Accurate,

    /// <summary>PP-OCRv6 tiny: about 3 times faster, sometimes loses a space between words or reads an icon as a character</summary>
    Fast
}
