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
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Enums;
using Greenshot.Base.Core.Export;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Collage.Rendering;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// Hands the collage to the destinations of Greenshot as a surface, like a capture: saved, copied, or opened in the editor where every
/// image is an element of its own on the background. On the UI thread.
/// </summary>
internal static class CollageExport
{
    /// <summary>
    /// The designation of the editor destination
    /// </summary>
    public const string Editor = "Editor";

    /// <summary>
    /// The collage as one image
    /// </summary>
    public static ISurface CreateFlatSurface(CollageDefinition collage)
    {
        var surface = CreateSurface();
        try
        {
            surface.Image = CollageRenderer.Render(collage);
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The background with every image as an element, so it can still be moved and changed in the editor
    /// </summary>
    public static ISurface CreateEditableSurface(CollageDefinition collage)
    {
        var surface = CreateSurface();
        try
        {
            surface.Image = CollageRenderer.RenderBackground(collage);
            foreach (var placed in collage.Images)
            {
                var element = CollageRenderer.RenderElement(placed, collage, out var bounds);
                if (element != null)
                {
                    // The element owns the bitmap
                    surface.AddImageContainer(element, bounds.X, bounds.Y);
                }
            }

            AddTexts(surface, collage);

            // Not saved yet: closing the editor asks
            surface.Modified = true;
            return surface;
        }
        catch
        {
            surface.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Title, captions and step numbers as text elements, so they can still be changed in the editor
    /// </summary>
    private static void AddTexts(ISurface surface, CollageDefinition collage)
    {
        // Not disposed: the text elements keep using it
        var family = DrawingFont(collage.Font);
        var band = collage.TitleBand;
        if (!band.IsEmpty)
        {
            var color = collage.BackgroundImage != null ? System.Windows.Media.Colors.White : CollageText.TextColorOn(collage.Background);
            AddText(surface, collage.Title, band, family, CollageText.TitleFontSize((int)collage.Canvas.Width, (int)collage.Canvas.Height), true, color, System.Windows.Media.Colors.Transparent);
        }

        foreach (var placed in collage.Images)
        {
            var outline = placed.Outline;
            // A tilted image has its texts in its element, tilted with it
            if (outline.IsEmpty || placed.Rotation != null)
            {
                continue;
            }

            if (CollageText.HasText(placed.Caption))
            {
                AddText(surface, placed.Caption, CollageText.CaptionBand(outline, collage.CaptionSize, placed.BorderWidths), family, CollageText.CaptionFontSize(outline, collage.CaptionSize), false,
                    System.Windows.Media.Colors.White, CollageText.CaptionBandColor);
            }

            if (placed.Step > 0)
            {
                var badge = CollageText.StepBadge(outline);
                AddText(surface, placed.Step.ToString(System.Globalization.CultureInfo.InvariantCulture), badge, family, CollageText.StepFontSize(badge), true,
                    System.Windows.Media.Colors.White, CollageText.StepFillColor);
            }
        }
    }

    /// <summary>
    /// The font for the text elements of the editor (GDI+), Segoe UI when GDI+ can't use the chosen one
    /// </summary>
    private static System.Drawing.FontFamily DrawingFont(string font)
    {
        try
        {
            return new System.Drawing.FontFamily(font);
        }
        catch (ArgumentException)
        {
            return new System.Drawing.FontFamily(CollageText.DefaultFontName);
        }
    }

    private static void AddText(ISurface surface, string text, System.Windows.Rect rect, System.Drawing.FontFamily family, double size, bool bold,
        System.Windows.Media.Color color, System.Windows.Media.Color fill)
    {
        var container = surface.AddTextContainer(text, (int)Math.Round(rect.X), (int)Math.Round(rect.Y), family, (float)size, false, bold, false, 0,
            System.Drawing.Color.FromArgb(color.A, color.R, color.G, color.B), System.Drawing.Color.FromArgb(fill.A, fill.R, fill.G, fill.B));
        // Where the collage has it: the text is centered in it
        container.Width = (int)Math.Round(rect.Width);
        container.Height = Math.Max(container.Height, (int)Math.Round(rect.Height));
    }

    /// <summary>
    /// Export the surface to the destination; the surface is disposed afterwards unless the destination (the editor) keeps it
    /// </summary>
    /// <returns>the result, null when the destination isn't there</returns>
    public static async Task<ExportResult> ExportAsync(string designation, ISurface surface, CancellationToken cancellationToken = default)
    {
        bool keep = false;
        try
        {
            var destination = DestinationHelper.GetDestination(designation);
            if (destination == null || !destination.IsAvailableFor(surface.CaptureDetails))
            {
                return null;
            }

            var result = await DestinationExporter.ExportAsync(destination, surface, surface.CaptureDetails, manuallyInitiated: true, cancellationToken: cancellationToken);
            keep = result?.KeepsCapture == true;
            return result;
        }
        finally
        {
            if (!keep)
            {
                surface.Dispose();
            }
        }
    }

    /// <summary>
    /// The clipboard formats for Copy: HTML would need the slow PNG too and isn't used, DIBV5 keeps the transparency of a collage
    /// </summary>
    public static IReadOnlyList<ClipboardFormat> CopyFormats(IEnumerable<ClipboardFormat> configured, bool transparent)
    {
        var formats = (configured ?? Enumerable.Empty<ClipboardFormat>())
            .Where(format => format is ClipboardFormat.PNG or ClipboardFormat.DIB or ClipboardFormat.DIBV5 or ClipboardFormat.BITMAP)
            .Distinct()
            .ToList();
        if (formats.Count == 0)
        {
            formats.Add(ClipboardFormat.DIB);
        }

        if (transparent && !formats.Contains(ClipboardFormat.DIBV5) && !formats.Contains(ClipboardFormat.PNG))
        {
            formats.Add(ClipboardFormat.DIBV5);
        }

        return formats;
    }

    private static ISurface CreateSurface()
    {
        var factory = SimpleServiceProvider.Current.GetInstance<Func<ISurface>>() ?? throw new InvalidOperationException("Greenshot has no surface factory");
        var surface = factory();
        surface.CaptureDetails = new CaptureDetails
        {
            Title = Texts.Get<ICollageLanguage>().Title,
            DateTime = DateTime.Now
        };
        return surface;
    }
}
