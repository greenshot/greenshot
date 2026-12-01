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
using System.Drawing;
using Dapplo.Ini.Attributes;
using Dapplo.Ini.Interfaces;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// How the collage looks, changed in the collage window and kept for the next collage, and the file name of Save as (on the Plugins
/// page of the settings)
/// </summary>
[IniSection("Collage")]
[Description("Greenshot collage plugin configuration (beta)")]
public interface ICollageConfiguration : IIniSection
{
    [Description("The layout of the collage: auto (a placeholder for every image) or the id of a fixed layout, e.g. grid_2x2")]
    [DefaultValue("auto")]
    string Layout { get; set; }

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
}
