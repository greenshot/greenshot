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
using System.Drawing.Imaging;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Core;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Recipes.Triggers;
using Greenshot.Base.Threading;
using Greenshot.Recipes.Pipeline;
using Xunit;

namespace Greenshot.Tests.Recipes
{
    /// <summary>
    /// Running a recipe and taking its final image, e.g. for a plugin which captures for its own window
    /// </summary>
    public class CaptureFlowImagesTests
    {
        /// <summary>
        /// A pipeline which "captures" an image of the given size and ends like the real one: the caller's callback, then the payload is disposed
        /// </summary>
        private sealed class ImagePipeline : ICapturePipeline
        {
            private readonly Func<CaptureFlowContext, Task> _flow;

            public ImagePipeline(Func<CaptureFlowContext, Task> flow = null)
            {
                _flow = flow;
            }

            public Bitmap Captured { get; private set; }

            public async Task<CaptureFlowContext> ExecuteAsync(CaptureRecipe recipe, ITrigger trigger = null, Action<CaptureFlowContext> configureContext = null, CancellationToken cancellationToken = default)
            {
                var context = new CaptureFlowContext(recipe, trigger, cancellationToken);
                configureContext?.Invoke(context);
                Captured = new Bitmap(40, 30, PixelFormat.Format32bppArgb);
                context.Payload = new CapturePayload { RawCapture = new Capture(Captured) { CaptureDetails = new CaptureDetails { Title = "Captured" } } };
                try
                {
                    if (_flow != null)
                    {
                        await _flow(context);
                    }
                    if (!context.IsAborted)
                    {
                        context.State = CaptureFlowState.Completed;
                    }
                }
                finally
                {
                    if (context.FlowFinishedAsync != null)
                    {
                        await context.FlowFinishedAsync(context);
                    }
                    context.Dispose();
                }
                return context;
            }
        }

        private static CaptureRecipe Recipe() => new CaptureRecipe("plugin_capture", "Plugin capture");

        [Fact]
        public async Task RunForImageAsync_HandsTheImageToTheCallerBeforeTheFlowEnds()
        {
            var pipeline = new ImagePipeline();
            var runner = new CaptureFlowRunner(pipeline, InlineUiDispatcher.Instance);

            var result = await runner.RunForImageAsync(Recipe(), (image, details) => (image.Width, image.Height, details.Title), FlowTriggerContext.Empty());

            Assert.Equal((40, 30, "Captured"), result);
        }

        [Fact]
        public async Task RunForImageAsync_ACancelledFlow_GivesNothing()
        {
            bool taken = false;
            var runner = new CaptureFlowRunner(new ImagePipeline(context =>
            {
                // Like Escape in the selection: the screen was captured, but the user didn't want it
                context.Abort("Escape");
                return Task.CompletedTask;
            }), InlineUiDispatcher.Instance);

            var result = await runner.RunForImageAsync(Recipe(), (image, details) =>
            {
                taken = true;
                return image.Width;
            }, FlowTriggerContext.Empty());

            Assert.Equal(0, result);
            Assert.False(taken);
        }

        [Fact]
        public async Task RunForImageAsync_AFailingTake_ReachesTheCaller()
        {
            var runner = new CaptureFlowRunner(new ImagePipeline(), InlineUiDispatcher.Instance);

            await Assert.ThrowsAsync<InvalidTimeZoneException>(() => runner.RunForImageAsync<int>(Recipe(), (image, details) => throw new InvalidTimeZoneException("boom"), FlowTriggerContext.Empty()));
        }

        [Fact]
        public async Task UseFinalImageAsync_WithoutAnImage_IsDefault()
        {
            using var context = new CaptureFlowContext(Recipe());
            Assert.Null(await context.UseFinalImageAsync((image, details) => "used"));
        }
    }
}
