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
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Ini;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Languages;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Recipes.Sources;
using Greenshot.Base.Threading;
using Greenshot.Capturing.Views;
using Greenshot.Recipes.Pipeline;
using log4net;

namespace Greenshot.Capturing
{
    /// <summary>
    /// The capture source of a camera, an HDMI capture card or a document camera (SourceType CaptureDevice).
    /// With Preview, started by the user (tray menu, hotkey), a window shows the live picture and the user captures at the right moment.
    /// Otherwise, also when a recipe runs unattended, it takes the first picture which isn't black, so it never waits for a click.
    /// </summary>
    public sealed class CaptureDeviceCaptureSource : ICaptureSource
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceCaptureSource));
        private static readonly ICoreConfiguration CoreConfig = IniConfigRegistry.GetSection<ICoreConfiguration>();

        /// <summary>
        /// The parameter with the id or the name of the device, empty: the one used last, else the first
        /// </summary>
        public const string DeviceParameter = "Device";

        /// <summary>
        /// The parameter with the format, e.g. 1920x1080@60, empty: the one used last with this device, else the best
        /// </summary>
        public const string FormatParameter = "DeviceFormat";

        /// <summary>
        /// The parameter which shows the live picture before the capture (only when the user started the recipe)
        /// </summary>
        public const string PreviewParameter = "Preview";

        /// <summary>
        /// The parameter with the milliseconds after the start in which pictures are skipped (without the preview)
        /// </summary>
        public const string WarmUpParameter = "WarmUpMs";

        /// <summary>
        /// Pictures arriving earlier after the start are skipped: a camera needs a moment for its exposure.
        /// A capture card can show its own logo for longer while it locks onto the signal: WarmUpMs.
        /// </summary>
        internal const int DefaultWarmUpMs = 500;

        /// <summary>
        /// How long to wait for a picture without the preview
        /// </summary>
        internal static readonly TimeSpan PictureTimeout = TimeSpan.FromSeconds(10);

        private readonly RecipeNodeConfig _config;

        public CaptureDeviceCaptureSource(RecipeNodeConfig config)
        {
            _config = config;
        }

        public string Name => "CaptureDeviceCaptureSource";

        public async Task<ICapturePayload> AcquireAsync(CaptureFlowContext context, CancellationToken cancellationToken = default)
        {
            // The parameters are evaluated by the engine already
            string device = _config?.GetParameter<string>(DeviceParameter);
            string format = _config?.GetParameter<string>(FormatParameter);
            if (string.IsNullOrWhiteSpace(device))
            {
                device = CoreConfig?.CaptureDevice;
                if (string.IsNullOrWhiteSpace(format))
                {
                    format = CoreConfig?.CaptureDeviceFormat;
                }
            }
            bool preview = _config?.GetParameter(PreviewParameter, false) == true && context.UserInteraction?.IsInteractive == true;

            Bitmap picture;
            string deviceName;
            if (preview)
            {
                // With "Close after capture" off the window stays open: every further capture runs the recipe again
                var recipe = context.Recipe;
                var result = await context.Ui.InvokeAsync(() => CaptureDevicePreviewWindow.ShowAsync(device, format, next => StartFurtherCaptureAsync(context, recipe, next), cancellationToken),
                    cancellationToken).ConfigureAwait(false);
                if (result == null)
                {
                    context.Abort("The capture from the camera or capture card was cancelled.");
                    return null;
                }
                picture = result.Picture;
                deviceName = result.Device?.Name ?? string.Empty;
                if (result.Device != null)
                {
                    Remember(context, result.Device.Id, result.Format);
                }
            }
            else
            {
                int warmUpMs = Math.Max(0, Math.Min(_config?.GetParameter(WarmUpParameter, DefaultWarmUpMs) ?? DefaultWarmUpMs, 60000));
                var taken = await TakePictureAsync(context, device, format, TimeSpan.FromMilliseconds(warmUpMs), cancellationToken).ConfigureAwait(false);
                if (taken.Picture == null)
                {
                    return null;
                }
                picture = taken.Picture;
                deviceName = taken.Source.Device.Name;
                taken.Source.Dispose();
            }

            return new CapturePayload(CreateCapture(picture, deviceName));
        }

        private static ICapture CreateCapture(Bitmap picture, string deviceName)
        {
            ICapture capture = new Capture(picture);
            capture.CaptureDetails.Title = deviceName;
            capture.CaptureDetails.AddMetaData("source", "CaptureDevice");
            capture.CaptureDetails.AddMetaData("device", deviceName);
            return capture;
        }

        /// <summary>
        /// A further capture from the preview which stays open: the recipe runs again with this picture, like a capture it made itself
        /// </summary>
        /// <returns>false when the recipe couldn't start (Greenshot is shutting down), the caller keeps the picture</returns>
        private static async Task<bool> StartFurtherCaptureAsync(CaptureFlowContext context, CaptureRecipe recipe, CaptureDevicePreviewResult result)
        {
            if (result.Device != null)
            {
                Remember(context, result.Device.Id, result.Format);
            }
            var payload = new CapturePayload(CreateCapture(result.Picture, result.Device?.Name ?? string.Empty));
            var handle = CaptureFlowRunner.Current.Start(recipe, configure: next =>
            {
                next.Payload = payload;
                // The picture is taken: the recipe must not capture again
                next.IsPayloadPreSupplied = true;
            });
            // A rejected start is finished at once and has no flow
            if (handle.Completion is { IsCompleted: true } && (await handle.Completion.ConfigureAwait(true)).Context == null)
            {
                Log.Info("The recipe didn't start for a further capture from the capture device.");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Start the device, wait for a picture which isn't black, the source is disposed by the caller
        /// </summary>
        private static async Task<(Bitmap Picture, CaptureDeviceSource Source)> TakePictureAsync(CaptureFlowContext context, string device, string format, TimeSpan warmUp, CancellationToken cancellationToken)
        {
            CaptureDeviceSource source;
            try
            {
                source = await CaptureDeviceSource.StartAsync(device, format, cancellationToken).ConfigureAwait(false);
            }
            catch (CaptureDeviceException ex)
            {
                Log.Info($"The capture device can't be used: {ex.Message}");
                context.Fail(DescribeProblem(ex));
                return (null, null);
            }
            Bitmap picture = null;
            try
            {
                picture = await source.WaitForPictureAsync(warmUp, warmUp + PictureTimeout, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (picture == null)
                {
                    source.Dispose();
                }
            }
            if (picture == null)
            {
                context.Fail(string.Format(Texts.Core.CaptureDeviceNoPicture, source.Device.Name));
                return (null, null);
            }
            return (picture, source);
        }

        /// <summary>
        /// The device and format chosen in the preview, for the next capture without a device in the recipe.
        /// Configuration is written on the UI thread (single writer, its change events have UI subscribers).
        /// </summary>
        private static void Remember(CaptureFlowContext context, string deviceId, CaptureDeviceFormat format)
        {
            if (CoreConfig == null)
            {
                return;
            }
            context.Ui.InvokeAsync(() =>
            {
                CoreConfig.CaptureDevice = deviceId;
                CoreConfig.CaptureDeviceFormat = format?.ToString() ?? string.Empty;
            }, CancellationToken.None).FireAndLog("Remember the capture device", Log);
        }

        /// <summary>
        /// The message for the user why the device can't be used
        /// </summary>
        internal static string DescribeProblem(CaptureDeviceException ex)
        {
            string name = ex.DeviceName ?? string.Empty;
            return ex.Problem switch
            {
                CaptureDeviceProblem.NotFound => Texts.Core.CaptureDeviceNotFound,
                CaptureDeviceProblem.AccessDenied => Texts.Core.CaptureDeviceAccessDenied,
                CaptureDeviceProblem.InUse => string.Format(Texts.Core.CaptureDeviceInUse, name),
                _ => string.Format(Texts.Core.CaptureDeviceFailed, name)
            };
        }
    }
}
