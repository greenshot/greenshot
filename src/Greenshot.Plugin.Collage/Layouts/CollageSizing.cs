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

namespace Greenshot.Plugin.Collage.Layouts;

/// <summary>
/// What the collage is made for: this decides its size, so nobody needs to know how many pixels a screen or a print needs
/// </summary>
public enum CollageSizePurpose
{
    /// <summary>The longer side 1920: sharp on a Full HD screen, fine for chat, mail and the web</summary>
    Screen,
    /// <summary>The sizes social networks show without scaling: square and portrait posts, stories, link previews</summary>
    SocialMedia,
    /// <summary>The longer side 3840: a 4K screen</summary>
    LargeScreen,
    /// <summary>A paper at 300 dpi</summary>
    Print,
    /// <summary>The images keep all their pixels (1:1), the collage gets as large as they need</summary>
    Original,
    /// <summary>Width and height in pixels</summary>
    Exact
}

/// <summary>
/// The shape of the collage for a purpose: landscape and portrait follow the screen (16:9) or the paper, square fits in both
/// </summary>
public enum CollageSizeShape
{
    Landscape,
    Portrait,
    Square,
    /// <summary>9:16 for social media stories and reels, portrait elsewhere</summary>
    Story,
    /// <summary>The proportions the collage has now (e.g. from Optimize), only the longer side follows the purpose</summary>
    Free
}

/// <summary>
/// A paper for printing, its sides in millimeters
/// </summary>
public sealed class CollagePaper
{
    public CollagePaper(string id, string name, double longMillimeters, double shortMillimeters)
    {
        Id = id;
        Name = name;
        LongMillimeters = longMillimeters;
        ShortMillimeters = shortMillimeters;
    }

    public string Id { get; }

    public string Name { get; }

    public double LongMillimeters { get; }

    public double ShortMillimeters { get; }

    public override string ToString() => Name;
}

/// <summary>
/// The size of a collage from its purpose, and what such a collage costs as a file
/// </summary>
public static class CollageSizing
{
    /// <summary>
    /// Print resolution
    /// </summary>
    public const int PrintDpi = 300;

    /// <summary>
    /// From here on copying and saving take a while
    /// </summary>
    public const long LargePixels = 40_000_000;

    public static IReadOnlyList<CollagePaper> Papers { get; } = new[]
    {
        new CollagePaper("10x15", "10 × 15 cm", 150, 100),
        new CollagePaper("13x18", "13 × 18 cm", 180, 130),
        new CollagePaper("A4", "A4", 297, 210),
        new CollagePaper("A3", "A3", 420, 297),
        new CollagePaper("Letter", "US Letter", 279.4, 215.9),
    };

    /// <summary>
    /// The paper with the id, A4 when there is none
    /// </summary>
    public static CollagePaper PaperFor(string id) =>
        Papers.FirstOrDefault(paper => string.Equals(paper.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Papers[2];

    /// <summary>
    /// The size for the purpose
    /// </summary>
    /// <param name="purpose">what the collage is for</param>
    /// <param name="paper">the paper for <see cref="CollageSizePurpose.Print"/></param>
    /// <param name="shape">landscape, portrait, square or the proportions of the current size</param>
    /// <param name="currentWidth">the width now, for <see cref="CollageSizeShape.Free"/></param>
    /// <param name="currentHeight">the height now, for <see cref="CollageSizeShape.Free"/></param>
    /// <returns>null when the purpose doesn't decide the size (the images or the user do)</returns>
    public static (int Width, int Height)? SizeFor(CollageSizePurpose purpose, CollagePaper paper, CollageSizeShape shape, int currentWidth, int currentHeight)
    {
        if (purpose == CollageSizePurpose.SocialMedia)
        {
            return SocialMediaSize(shape, currentWidth, currentHeight);
        }

        int longSide, shortSide;
        switch (purpose)
        {
            case CollageSizePurpose.Screen:
                (longSide, shortSide) = (1920, 1080);
                break;
            case CollageSizePurpose.LargeScreen:
                (longSide, shortSide) = (3840, 2160);
                break;
            case CollageSizePurpose.Print:
                paper ??= PaperFor(null);
                (longSide, shortSide) = (Pixels(paper.LongMillimeters), Pixels(paper.ShortMillimeters));
                break;
            default:
                return null;
        }

        switch (shape)
        {
            case CollageSizeShape.Portrait:
            case CollageSizeShape.Story:
                return (shortSide, longSide);
            case CollageSizeShape.Square:
                // Fits on the screen or the paper
                return (shortSide, shortSide);
            case CollageSizeShape.Free when currentWidth > 0 && currentHeight > 0:
                return currentWidth >= currentHeight
                    ? (longSide, Math.Max(1, (int)Math.Round(longSide * (double)currentHeight / currentWidth)))
                    : (Math.Max(1, (int)Math.Round(longSide * (double)currentWidth / currentHeight)), longSide);
            default:
                return (longSide, shortSide);
        }
    }

    /// <summary>
    /// Square post 1080 × 1080, portrait post 1080 × 1350 (4:5), story 1080 × 1920 (9:16), link preview 1200 × 630 (1.91:1)
    /// </summary>
    private static (int Width, int Height) SocialMediaSize(CollageSizeShape shape, int currentWidth, int currentHeight) => shape switch
    {
        CollageSizeShape.Square => (1080, 1080),
        CollageSizeShape.Portrait => (1080, 1350),
        CollageSizeShape.Story => (1080, 1920),
        CollageSizeShape.Free when currentWidth > 0 && currentHeight > 0 => currentWidth >= currentHeight
            ? (1080, Math.Max(1, (int)Math.Round(1080.0 * currentHeight / currentWidth)))
            : (Math.Max(1, (int)Math.Round(1080.0 * currentWidth / currentHeight)), 1080),
        _ => (1200, 630)
    };

    private static int Pixels(double millimeters) => (int)Math.Round(millimeters / 25.4 * PrintDpi);

    /// <summary>
    /// About how large a collage of mostly photos is as a file of the format: a guess to show what the size costs, not a promise
    /// </summary>
    /// <param name="width">pixels</param>
    /// <param name="height">pixels</param>
    /// <param name="formatId">the format of Save as, e.g. jpg</param>
    /// <returns>bytes</returns>
    public static long EstimateFileSize(int width, int height, string formatId)
    {
        double bytesPerPixel = (formatId ?? string.Empty).Trim().TrimStart('.').ToLowerInvariant() switch
        {
            "jpg" or "jpeg" => 0.3,
            "webp" => 0.2,
            "png" => 1.5,
            "bmp" or "tif" or "tiff" => 3,
            _ => 1.5
        };
        return (long)(Math.Max(0, width) * (long)Math.Max(0, height) * bytesPerPixel);
    }
}
