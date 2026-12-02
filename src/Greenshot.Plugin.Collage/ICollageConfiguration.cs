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
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using Dapplo.Ini.Attributes;
using Dapplo.Ini.Interfaces;
using Greenshot.Base.Core.Enums;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// How the collage looks, changed in the collage window and kept for the next collage, and how a collage is saved and copied (on the
/// Plugins page of the settings): a collage is much larger than a screenshot, the settings of Greenshot would make it slow
/// </summary>
[IniSection("Collage")]
[Description("Greenshot collage plugin configuration (beta)")]
public interface ICollageConfiguration : IIniSection
{
    [Description("The layout of the collage: auto (a placeholder for every image) or the id of a fixed layout, e.g. grid_2x2")]
    [DefaultValue("auto")]
    string Layout { get; set; }

    [Description("What the collage is for, this decides its size: Screen (1920), LargeScreen (3840), Print (Paper at 300 dpi), Original (the images 1:1, as OriginalSize) or Exact (Width and Height)")]
    [DefaultValue("Screen")]
    Layouts.CollageSizePurpose SizePurpose { get; set; }

    [Description("The paper for SizePurpose Print: 10x15, 13x18, A4, A3 or Letter")]
    [DefaultValue("A4")]
    string Paper { get; set; }

    [Description("The shape for SizePurpose Screen, LargeScreen and Print: Landscape, Portrait, Square or Free (the proportions the collage has, e.g. from Optimize)")]
    [DefaultValue("Landscape")]
    Layouts.CollageSizeShape SizeShape { get; set; }

    [Description("The width of the collage in pixels")]
    [DefaultValue(1920)]
    int Width { get; set; }

    [Description("The height of the collage in pixels")]
    [DefaultValue(1080)]
    int Height { get; set; }

    [Description("The pixels between the images")]
    [DefaultValue(16)]
    int Spacing { get; set; }

    [Description("The pixels around the images")]
    [DefaultValue(16)]
    int Margin { get; set; }

    [Description("The radius of the rounded corners of the images in pixels, 0 for square corners")]
    [DefaultValue(0)]
    int CornerRadius { get; set; }

    [Description("The color behind the images, with transparency (alpha) the collage is saved with transparency")]
    [DefaultValue("White")]
    Color BackgroundColor { get; set; }

    [Description("True: the images are shown in their own size (1:1) and the size of the collage follows from them, Width and Height are not used then")]
    [DefaultValue(false)]
    bool OriginalSize { get; set; }

    [Description("True: every image shows its number (1, 2, 3, ... in the order of the placeholders) in its top left corner")]
    [DefaultValue(false)]
    bool StepNumbers { get; set; }

    [Description("The size of the shadow behind every image in pixels, 0 for none")]
    [DefaultValue(0)]
    int Shadow { get; set; }

    [Description("True: the space around an image which doesn't fill its placeholder shows a blurred copy of the image instead of the background")]
    [DefaultValue(false)]
    bool BlurredFill { get; set; }

    [Description("True: where two images touch, each draws half of its border, so the line between them is as wide as the border around them (adjacent borders don't add up); only for rectangles, not in the free layout")]
    [DefaultValue(false)]
    bool SharedBorders { get; set; }

    [Description("The font of the title, the captions and the step numbers, e.g. Segoe UI; the default font when it isn't installed")]
    [DefaultValue("Segoe UI")]
    string Font { get; set; }

    [Description("The size of the captions in percent (50 to 300) of the size which fits the image")]
    [DefaultValue(100)]
    int CaptionSize { get; set; }

    [Description("Free layout: True makes the collage as large as needed for all images, images over the edge are cut otherwise; a background image keeps the size of the collage")]
    [DefaultValue(false)]
    bool GrowToFit { get; set; }

    [Description("The file name Save as suggests for a collage, a template like the file name pattern of Greenshot, e.g. ${payload.time:yyyy-MM-dd HH_mm_ss}-${payload.title} (the title is Collage); empty for the file name pattern of Greenshot")]
    [DefaultValue("")]
    string FileNameTemplate { get; set; }

    [Description("The image format Save as suggests for a collage, e.g. jpg, png or webp; a collage is mostly photos, which are small and fast as jpg")]
    [DefaultValue("jpg")]
    string OutputFileFormat { get; set; }

    [Description("The quality (1-100) of a collage saved as jpg or webp")]
    [DefaultValue(90)]
    [Range(1, 100)]
    int OutputFileJpgQuality { get; set; }

    [Description("zlib compression level (1-9) of a collage saved as png, a large collage takes long at a high level")]
    [DefaultValue(3)]
    [Range(1, 9)]
    int OutputFilePngCompressionLevel { get; set; }

    [Description("The formats Copy places on the clipboard: DIB (fast, every application can paste it, DIBV5 is added for a transparent collage) and PNG (slow for a large collage); HTML isn't used")]
    [DefaultValue("DIB")]
    List<ClipboardFormat> ClipboardFormats { get; set; }

    [Description("zlib compression level (1-9) of the PNG Copy places on the clipboard, when ClipboardFormats has PNG")]
    [DefaultValue(1)]
    [Range(1, 9)]
    int ClipboardPngCompressionLevel { get; set; }
}
