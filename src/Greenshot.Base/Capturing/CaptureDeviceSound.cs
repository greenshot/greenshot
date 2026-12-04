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
using System.Threading.Tasks;
using log4net;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;
using Windows.Media.Capture;
using Windows.Media.Render;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// Plays the sound of a camera or capture card (its audio input, see <see cref="CaptureDeviceAudio"/>) on the default speakers,
    /// e.g. while its picture is shown. Windows' AudioGraph with the lowest latency it offers, the volume can change while it plays.
    /// </summary>
    public sealed class CaptureDeviceSound : IDisposable
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceSound));
        private readonly AudioGraph _graph;
        private readonly AudioDeviceOutputNode _output;
        private bool _disposed;

        private CaptureDeviceSound(AudioGraph graph, AudioDeviceOutputNode output)
        {
            _graph = graph;
            _output = output;
        }

        /// <summary>
        /// The volume, 0 (silent) to 1 (as the device sends it)
        /// </summary>
        public double Volume
        {
            get => _output.OutgoingGain;
            set => _output.OutgoingGain = Math.Max(0, Math.Min(1, value));
        }

        /// <summary>
        /// Start playing the sound of a capture device
        /// </summary>
        /// <param name="device">The capture device</param>
        /// <param name="volume">0 to 1</param>
        /// <returns>The playing sound, null when the device has no sound (no audio input)</returns>
        /// <exception cref="CaptureDeviceException">The sound can't be played: Windows doesn't allow reading it (microphone privacy setting) or there are no speakers</exception>
        public static async Task<CaptureDeviceSound> StartAsync(CaptureDeviceInfo device, double volume)
        {
            string videoId = await CaptureDeviceAudio.FindVideoDeviceIdAsync(device).ConfigureAwait(false);
            string audioId = await CaptureDeviceAudio.FindAudioInputIdAsync(videoId).ConfigureAwait(false);
            if (audioId == null)
            {
                return null;
            }
            var settings = new AudioGraphSettings(AudioRenderCategory.Media) { QuantumSizeSelectionMode = QuantumSizeSelectionMode.LowestLatency };
            var created = await AudioGraph.CreateAsync(settings).AsTask().ConfigureAwait(false);
            if (created.Status != AudioGraphCreationStatus.Success)
            {
                throw new CaptureDeviceException(CaptureDeviceProblem.Failed, device?.Name, $"The sound of '{device?.Name}' can't be played: {created.Status}");
            }
            var graph = created.Graph;
            try
            {
                var output = await graph.CreateDeviceOutputNodeAsync().AsTask().ConfigureAwait(false);
                if (output.Status != AudioDeviceNodeCreationStatus.Success)
                {
                    throw new CaptureDeviceException(CaptureDeviceProblem.Failed, device?.Name, $"The sound of '{device?.Name}' can't be played, no speakers: {output.Status}");
                }
                var audioDevice = await DeviceInformation.CreateFromIdAsync(audioId).AsTask().ConfigureAwait(false);
                var input = await graph.CreateDeviceInputNodeAsync(MediaCategory.Other, graph.EncodingProperties, audioDevice).AsTask().ConfigureAwait(false);
                if (input.Status != AudioDeviceNodeCreationStatus.Success)
                {
                    // AccessDenied: Settings > Privacy & security > Microphone > Let desktop apps access your microphone
                    throw new CaptureDeviceException(input.Status == AudioDeviceNodeCreationStatus.AccessDenied ? CaptureDeviceProblem.AccessDenied : CaptureDeviceProblem.Failed,
                        device?.Name, $"The sound of '{device?.Name}' ({audioDevice.Name}) can't be read: {input.Status}");
                }
                input.DeviceInputNode.AddOutgoingConnection(output.DeviceOutputNode);
                var sound = new CaptureDeviceSound(graph, output.DeviceOutputNode) { Volume = volume };
                graph.Start();
                Log.Info($"Playing the sound of '{device?.Name}' ({audioDevice.Name}), {graph.LatencyInSamples} samples latency.");
                return sound;
            }
            catch
            {
                graph.Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            try
            {
                _graph.Stop();
            }
            finally
            {
                _graph.Dispose();
            }
        }
    }
}
