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
using Dapplo.Windows.Shell32.Enums;
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Collage.Rendering;

namespace Greenshot.Plugin.Collage.Destinations;

/// <summary>
/// "Add to collage": the capture goes into the collage window, which opens when it isn't shown
/// </summary>
internal sealed class CollageDestination : DestinationBase
{
    public const string DesignationName = "Collage";

    private readonly CollagePlugin _plugin;

    public CollageDestination(CollagePlugin plugin)
    {
        _plugin = plugin ?? throw new ArgumentNullException(nameof(plugin));
    }

    public override string Designation => DesignationName;

    public override DestinationDescriptor Descriptor => new DestinationDescriptor(Texts.Get<ICollageLanguage>().Destination, 20, CollageIconProvider.IconKey);

    /// <summary>
    /// Only for beta testers, checked each time: the destination picker and the export menu of the editor follow the setting without a restart
    /// </summary>
    public override bool IsAvailableFor(ICaptureDetails metadata) => base.IsAvailableFor(metadata) && CollagePlugin.IsEnabled;

    public override async Task<ExportResult> ExportAsync(ExportRequest request, CancellationToken cancellationToken)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        // The collage gets its own copy, as PNG would have it: with the elements, without reducing the colors
        using var lease = await request.Source.RenderAsync(new SurfaceOutputSettings(WellKnownFileFormats.Png, 100, false) { DisableReduceColors = true }, cancellationToken).ConfigureAwait(false);
        var image = CollageImages.FromImage(lease.Image, request.Metadata?.Title ?? Texts.Get<ICollageLanguage>().Title);
        if (image == null)
        {
            return ExportResult.Failed("The capture has no image");
        }

        await _plugin.AddImagesAsync(new[] { image }, cancellationToken).ConfigureAwait(false);
        // The collage only uses the capture, it isn't saved
        return ExportResult.Succeeded(clearsModified: false);
    }
}
