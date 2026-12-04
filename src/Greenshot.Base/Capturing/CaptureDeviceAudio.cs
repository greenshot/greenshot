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
using System.Linq;
using System.Threading.Tasks;
using log4net;
using Windows.Devices.Enumeration;
using Windows.Media.Capture.Frames;
using Windows.Media.Devices;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// Finds the audio of a camera or capture card: the audio input which belongs to the same physical device (the same container).
    /// A capture card brings the sound of its HDMI signal as such an input, e.g. "HDMI (UGREEN 25173)".
    /// </summary>
    public static class CaptureDeviceAudio
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceAudio));
        private const string ContainerIdProperty = "System.Devices.ContainerId";

        /// <summary>
        /// The container of devices which aren't a physical device of their own (software devices): never a match
        /// </summary>
        private static readonly Guid NoContainer = new Guid("00000000-0000-0000-ffff-ffffffffffff");

        /// <summary>
        /// The video device (its device interface id) of a capture device, which MediaCapture opens with its audio
        /// </summary>
        /// <param name="device">The capture device</param>
        /// <returns>The id, null when the device isn't connected anymore</returns>
        public static async Task<string> FindVideoDeviceIdAsync(CaptureDeviceInfo device)
        {
            if (device == null)
            {
                return null;
            }
            var group = await MediaFrameSourceGroup.FromIdAsync(device.Id).AsTask().ConfigureAwait(false);
            return group == null ? null : CaptureDeviceInfo.FindColorSource(group)?.DeviceInformation?.Id;
        }

        /// <summary>
        /// The audio input of the same physical device as the video device
        /// </summary>
        /// <param name="videoDeviceId">The id of the video device (a device interface id)</param>
        /// <returns>The id of the audio input (a device interface id, as MediaCapture takes it), null when the device has none</returns>
        public static async Task<string> FindAudioInputIdAsync(string videoDeviceId)
        {
            if (string.IsNullOrEmpty(videoDeviceId))
            {
                return null;
            }
            try
            {
                var video = await DeviceInformation.CreateFromIdAsync(videoDeviceId, new[] { ContainerIdProperty }).AsTask().ConfigureAwait(false);
                if (!(video?.Properties.TryGetValue(ContainerIdProperty, out var value) == true && value is Guid container) || container == Guid.Empty || container == NoContainer)
                {
                    return null;
                }
                var inputs = await DeviceInformation.FindAllAsync(MediaDevice.GetAudioCaptureSelector(), new[] { ContainerIdProperty }).AsTask().ConfigureAwait(false);
                var input = inputs.FirstOrDefault(i => i.Properties.TryGetValue(ContainerIdProperty, out var c) && c is Guid g && g == container);
                Log.Debug(input == null ? "The capture device has no audio input." : $"The audio of the capture device is '{input.Name}'.");
                return input?.Id;
            }
            catch (Exception ex)
            {
                Log.Warn($"Finding the audio of the capture device failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// The WASAPI endpoint id of an audio input, e.g. {0.0.1.00000000}.{guid}, from its device interface id
        /// (\\?\SWD#MMDEVAPI#{0.0.1.00000000}.{guid}#{2eef81be-33fa-4800-9670-1cd474972c3f})
        /// </summary>
        /// <returns>The endpoint id, null when the id isn't one of an audio endpoint</returns>
        public static string ToEndpointId(string audioInputId)
        {
            const string marker = "MMDEVAPI#";
            int start = audioInputId?.IndexOf(marker, StringComparison.OrdinalIgnoreCase) ?? -1;
            if (start < 0)
            {
                return null;
            }
            start += marker.Length;
            int end = audioInputId.IndexOf('#', start);
            return end > start ? audioInputId.Substring(start, end - start) : null;
        }

        /// <summary>
        /// The WASAPI endpoint of the audio of a capture device, e.g. to record it with the screen
        /// </summary>
        /// <param name="idOrName">Id or name of the capture device, null or empty for the first one</param>
        /// <returns>The endpoint id, null when the device isn't connected or has no audio</returns>
        public static async Task<string> FindEndpointIdAsync(string idOrName)
        {
            var devices = await CaptureDeviceInfo.FindAllAsync().ConfigureAwait(false);
            var device = string.IsNullOrWhiteSpace(idOrName) ? devices.FirstOrDefault() : CaptureDeviceInfo.Find(devices, idOrName);
            string videoId = await FindVideoDeviceIdAsync(device).ConfigureAwait(false);
            return ToEndpointId(await FindAudioInputIdAsync(videoId).ConfigureAwait(false));
        }
    }
}
