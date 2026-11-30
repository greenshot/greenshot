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
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Core;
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
            surface.Image = CollageRenderer.Render(collage).ToBitmap();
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
            surface.Image = CollageRenderer.RenderBackground(collage).ToBitmap();
            foreach (var placed in collage.Images)
            {
                var element = CollageRenderer.RenderElement(placed, collage, out var bounds);
                if (element != null)
                {
                    // The element owns the bitmap
                    surface.AddImageContainer(element.ToBitmap(), bounds.X, bounds.Y);
                }
            }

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
