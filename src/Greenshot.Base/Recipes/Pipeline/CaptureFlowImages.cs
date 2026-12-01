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
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;

namespace Greenshot.Base.Recipes.Pipeline
{
    /// <summary>
    /// The image a flow made, for code which runs a recipe and takes the result itself instead of a destination,
    /// e.g. a plugin which captures a region for its own window, or the AI tools
    /// </summary>
    public static class CaptureFlowImages
    {
        /// <summary>
        /// Hand the final image of the flow to <paramref name="use"/>: the capture, or the rendering of its surface when the flow
        /// drew on it (elements, OCR), as PNG would have it without reducing the colors. The image belongs to the flow and is only
        /// valid during the call: copy what you keep.
        /// </summary>
        /// <param name="context">the flow, before it is disposed (e.g. in <see cref="CaptureFlowContext.FlowFinishedAsync"/>)</param>
        /// <param name="use">gets the image and the details of the capture (title, metadata), on the thread of the flow</param>
        /// <param name="cancellationToken">CancellationToken</param>
        /// <returns>what <paramref name="use"/> returned, default when the flow has no image</returns>
        public static async Task<T> UseFinalImageAsync<T>(this CaptureFlowContext context, Func<Image, ICaptureDetails, T> use, CancellationToken cancellationToken = default)
        {
            if (use == null) throw new ArgumentNullException(nameof(use));
            var payload = context?.Payload;
            // A surface takes the image from the capture (OCR creates one): then only the surface has it
            if (payload?.RawCapture == null || payload.RawCapture.Image == null && payload.Surface == null)
            {
                return default;
            }

            var details = payload.RawCapture.CaptureDetails;
            if (payload.Surface == null)
            {
                return use(payload.RawCapture.Image, details);
            }

            var exportSource = await payload.GetExportSourceAsync(context.Ui, cancellationToken).ConfigureAwait(false);
            using var lease = await exportSource.RenderAsync(new SurfaceOutputSettings(WellKnownFileFormats.Png, 100, false) { DisableReduceColors = true }, cancellationToken).ConfigureAwait(false);
            return use(lease.Image, details);
        }

        /// <summary>
        /// Run a recipe and take its final image, e.g. a recipe a plugin made which captures a region: it needs no destination, the
        /// caller gets the image. The flow is started like any other (one interactive selection at a time, on the thread pool).
        /// </summary>
        /// <param name="runner">the runner of Greenshot, see <see cref="ICaptureFlowRunner"/></param>
        /// <param name="recipe">the recipe to run</param>
        /// <param name="take">gets the image and the details of the capture when the flow completed; the image is only valid during
        /// the call, copy what you keep. On the thread of the flow.</param>
        /// <param name="trigger">snapshot of the trigger situation, null takes one now</param>
        /// <param name="cancellationToken">cancels the flow</param>
        /// <returns>what <paramref name="take"/> returned, default when the flow was cancelled (e.g. Escape in the selection), failed or has no image</returns>
        public static async Task<T> RunForImageAsync<T>(this ICaptureFlowRunner runner, CaptureRecipe recipe, Func<Image, ICaptureDetails, T> take, FlowTriggerContext trigger = null, CancellationToken cancellationToken = default)
        {
            if (runner == null) throw new ArgumentNullException(nameof(runner));
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            if (take == null) throw new ArgumentNullException(nameof(take));

            T result = default;
            ExceptionDispatchInfo takeFailed = null;
            var handle = runner.Start(recipe, trigger, configure: context => context.FlowFinishedAsync = async finished =>
            {
                if (finished.State != CaptureFlowState.Completed)
                {
                    return;
                }

                try
                {
                    result = await finished.UseFinalImageAsync(take, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // The flow only logs a failing callback: the caller gets the exception
                    takeFailed = ExceptionDispatchInfo.Capture(ex);
                }
            });

            using (cancellationToken.Register(handle.Cancel))
            {
                await handle.Completion.ConfigureAwait(false);
            }

            takeFailed?.Throw();
            return result;
        }
    }
}
