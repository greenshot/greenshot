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
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Greenshot.Plugin.Collage.Rendering;

/// <summary>
/// The texts of a collage: the title above the placeholders, the caption on the bottom of an image and the step number on its top left
/// corner. Sizes in pixels of the collage, so the preview (scaled) and the result are the same.
/// </summary>
internal static class CollageText
{
    /// <summary>
    /// The font when none is chosen, or the chosen one isn't installed
    /// </summary>
    public const string DefaultFontName = "Segoe UI";

    /// <summary>
    /// The caption size in percent of the size which fits the image
    /// </summary>
    public const int MinCaptionSize = 50;

    public const int MaxCaptionSize = 300;

    private static readonly Dictionary<(string Font, bool Bold), Typeface> Typefaces = new();

    /// <summary>
    /// The font if it is installed, else the default one
    /// </summary>
    public static string ValidFontName(string font) =>
        !string.IsNullOrWhiteSpace(font) && Fonts.SystemFontFamilies.Any(family => string.Equals(family.Source, font, StringComparison.OrdinalIgnoreCase))
            ? font
            : DefaultFontName;

    private static Typeface TypefaceOf(string font, bool bold)
    {
        font = string.IsNullOrWhiteSpace(font) ? DefaultFontName : font;
        lock (Typefaces)
        {
            if (!Typefaces.TryGetValue((font, bold), out var typeface))
            {
                typeface = new Typeface(new FontFamily(font), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal);
                Typefaces[(font, bold)] = typeface;
            }

            return typeface;
        }
    }

    /// <summary>
    /// The band of the caption: dark and half transparent, so white text can be read on every image
    /// </summary>
    public static readonly Color CaptionBandColor = Color.FromArgb(0xA0, 0, 0, 0);

    public static readonly Color StepFillColor = Color.FromArgb(0xE6, 0x20, 0x20, 0x20);

    public static bool HasText(string text) => !string.IsNullOrWhiteSpace(text);

    public static double TitleFontSize(int width, int height) => Math.Max(14, Math.Min(width, height) * 0.05);

    /// <summary>
    /// The height of the band above the placeholders, 0 without a title
    /// </summary>
    public static int TitleHeight(string title, int width, int height) => HasText(title) ? (int)Math.Round(TitleFontSize(width, height) * 1.7) : 0;

    /// <param name="visible">the visible image</param>
    /// <param name="sizePercent">the chosen caption size, 100 for the size which fits the image</param>
    public static double CaptionFontSize(Rect visible, int sizePercent = 100) =>
        Math.Max(9, Math.Min(visible.Width, visible.Height) * 0.065) * Math.Max(MinCaptionSize, Math.Min(MaxCaptionSize, sizePercent)) / 100d;

    /// <summary>
    /// The band of the caption on the bottom of the visible image, inside its border
    /// </summary>
    /// <param name="visible">the visible image</param>
    /// <param name="sizePercent">the chosen caption size, 100 for the size which fits the image</param>
    /// <param name="border">the border of the image on every side, see <see cref="CollageBorders.Widths"/></param>
    public static Rect CaptionBand(Rect visible, int sizePercent = 100, Thickness border = default)
    {
        var inside = CollageBorders.Inside(visible, border);
        if (inside.IsEmpty || inside.Width <= 0 || inside.Height <= 0)
        {
            return new Rect(visible.X, visible.Y, 0, 0);
        }

        double height = Math.Min(inside.Height, CaptionFontSize(visible, sizePercent) * 1.6);
        return new Rect(inside.X, inside.Bottom - height, inside.Width, height);
    }

    /// <summary>
    /// The circle of the step number in the top left corner of the visible image
    /// </summary>
    public static Rect StepBadge(Rect visible)
    {
        double shorter = Math.Min(visible.Width, visible.Height);
        double diameter = Math.Min(shorter, Math.Max(16, shorter * 0.12));
        double inset = Math.Min(diameter * 0.25, Math.Max(0, (shorter - diameter) / 2));
        return new Rect(visible.X + inset, visible.Y + inset, diameter, diameter);
    }

    public static double StepFontSize(Rect badge) => badge.Height * 0.55;

    /// <summary>
    /// Dark text on a light background, white text on a dark one
    /// </summary>
    public static Color TextColorOn(Color background)
    {
        double luminance = (0.2126 * background.R + 0.7152 * background.G + 0.0722 * background.B) / 255;
        return background.A < 128 || luminance < 0.55 ? Colors.White : Color.FromRgb(0x20, 0x20, 0x20);
    }

    /// <summary>
    /// One line of text, centered in the width, cut with "..." when it is too long
    /// </summary>
    public static FormattedText Format(string text, double size, Color color, double maxWidth, bool bold, string font = DefaultFontName)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        var formatted = new FormattedText(text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, TypefaceOf(font, bold), Math.Max(1, size), brush, 1.0)
        {
            TextAlignment = TextAlignment.Center,
            Trimming = TextTrimming.CharacterEllipsis,
            MaxLineCount = 1,
        };
        if (maxWidth > 1)
        {
            formatted.MaxTextWidth = maxWidth;
        }

        return formatted;
    }

    /// <summary>
    /// Draw a line of text centered in the rectangle
    /// </summary>
    public static void DrawCentered(DrawingContext context, string text, Rect rect, double size, Color color, bool bold, Color? shadow = null,
        string font = DefaultFontName)
    {
        double padding = size * 0.3;
        var formatted = Format(text, size, color, Math.Max(1, rect.Width - 2 * padding), bold, font);
        var origin = new Point(rect.X + padding, rect.Y + (rect.Height - formatted.Height) / 2);
        if (shadow is { } shadowColor)
        {
            var behind = Format(text, size, shadowColor, Math.Max(1, rect.Width - 2 * padding), bold, font);
            double offset = Math.Max(1, size / 16);
            context.DrawText(behind, new Point(origin.X + offset, origin.Y + offset));
        }

        context.DrawText(formatted, origin);
    }
}
