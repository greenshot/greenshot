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
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Greenshot.Base.Interfaces.Video;
using log4net;

namespace Greenshot.Base.Native.Audio
{
    /// <summary>
    /// Captures audio (system loopback or microphone) using Windows Core Audio (WASAPI).
    /// Pure native implementation with zero third-party dependencies.
    /// </summary>
    internal sealed class WasapiAudioCaptureProvider : IAudioCaptureProvider
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(WasapiAudioCaptureProvider));

        private readonly AudioCaptureSource _source;

        private readonly string _deviceId;
        private IMMDevice _device;
        private IAudioClient _audioClient;
        private IAudioCaptureClient _captureClient;

        private IntPtr _pFormat = IntPtr.Zero;
        private int _sampleRate = 48000;
        private int _channels = 2;
        private int _bitsPerSample = 16;
        private int _bytesPerFrame = 4;

        private Thread _captureThread;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Stopwatch _stopwatch = new Stopwatch();
        private volatile bool _isPaused;
        private volatile bool _isDisposed;

        public int SampleRate => _sampleRate;
        public int Channels => _channels;
        public int BitsPerSample => _bitsPerSample;

        public event EventHandler<AudioSampleEventArgs> SampleAvailable;

        /// <param name="source">What to record</param>
        /// <param name="deviceId">The endpoint to record (WASAPI device id), for <see cref="AudioCaptureSource.CaptureDevice"/></param>
        public WasapiAudioCaptureProvider(AudioCaptureSource source, string deviceId = null)
        {
            _source = source;
            _deviceId = deviceId;
            InitializeWasapi();
        }

        private void InitializeWasapi()
        {
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            try
            {
                int hr;
                if (_source == AudioCaptureSource.CaptureDevice)
                {
                    // The input of a device, e.g. the audio of a capture card
                    hr = string.IsNullOrEmpty(_deviceId) ? -1 : enumerator.GetDevice(_deviceId, out _device);
                    if (hr != 0 || _device == null)
                    {
                        Log.Warn($"Could not open the audio device {_deviceId} (HRESULT: 0x{hr:X8})");
                        return;
                    }
                }
                else
                {
                    var dataFlow = _source == AudioCaptureSource.Microphone ? EDataFlow.eCapture : EDataFlow.eRender;
                    hr = enumerator.GetDefaultAudioEndpoint(dataFlow, ERole.eMultimedia, out _device);
                    if (hr != 0 || _device == null)
                    {
                        Log.Warn($"Could not get default audio endpoint for {dataFlow} (HRESULT: 0x{hr:X8})");
                        return;
                    }
                }

                var iidAudioClient = WasapiGuids.IID_IAudioClient;
                hr = _device.Activate(ref iidAudioClient, 1 /* CLSCTX_INPROC_SERVER */, IntPtr.Zero, out var clientObj);
                if (hr != 0 || clientObj == null)
                {
                    Log.Warn($"Could not activate IAudioClient (HRESULT: 0x{hr:X8})");
                    return;
                }

                _audioClient = (IAudioClient)clientObj;

                hr = _audioClient.GetMixFormat(out _pFormat);
                if (hr != 0 || _pFormat == IntPtr.Zero)
                {
                    Log.Warn($"GetMixFormat failed (HRESULT: 0x{hr:X8})");
                    return;
                }

                var waveFormat = Marshal.PtrToStructure<WAVEFORMATEX>(_pFormat);
                _sampleRate = (int)waveFormat.nSamplesPerSec;
                _channels = waveFormat.nChannels;
                _bitsPerSample = waveFormat.wBitsPerSample;
                _bytesPerFrame = waveFormat.nBlockAlign;

                uint streamFlags = (uint)AUDCLNT_STREAMFLAGS.AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM |
                                   (uint)AUDCLNT_STREAMFLAGS.AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;

                if (_source == AudioCaptureSource.SystemAudio || _source == AudioCaptureSource.SystemAudioAndMicrophone)
                {
                    streamFlags |= (uint)AUDCLNT_STREAMFLAGS.AUDCLNT_STREAMFLAGS_LOOPBACK;
                }

                // Request 100ms buffer (10,000,000 hns = 1 second)
                long hnsBufferDuration = 1_000_000;
                hr = _audioClient.Initialize(
                    AUDCLNT_SHAREMODE.AUDCLNT_SHAREMODE_SHARED,
                    streamFlags,
                    hnsBufferDuration,
                    0,
                    _pFormat,
                    IntPtr.Zero);

                if (hr != 0)
                {
                    Log.Warn($"IAudioClient.Initialize failed (HRESULT: 0x{hr:X8})");
                    return;
                }

                var iidCaptureClient = WasapiGuids.IID_IAudioCaptureClient;
                hr = _audioClient.GetService(ref iidCaptureClient, out var captureObj);
                if (hr != 0 || captureObj == null)
                {
                    Log.Warn($"IAudioClient.GetService(IAudioCaptureClient) failed (HRESULT: 0x{hr:X8})");
                    return;
                }

                _captureClient = (IAudioCaptureClient)captureObj;
                Log.Debug($"WASAPI capture initialized: {_sampleRate}Hz, {_channels} channels, {_bitsPerSample} bits");
            }
            finally
            {
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        public void Start()
        {
            if (_audioClient == null || _captureClient == null || _isDisposed) return;

            int hr = _audioClient.Start();
            if (hr != 0)
            {
                Log.Warn($"IAudioClient.Start failed (HRESULT: 0x{hr:X8})");
                return;
            }

            _stopwatch.Restart();
#pragma warning disable RS0030 // Real-time audio: a dedicated capture thread polls the WASAPI buffer every 10 ms, this is not pool work
            _captureThread = new Thread(CaptureLoop)
            {
                IsBackground = true,
                Name = "Greenshot-WasapiCapture"
            };
#pragma warning restore RS0030
            _captureThread.Start();
        }

        public void Pause()
        {
            _isPaused = true;
            _stopwatch.Stop();
        }

        public void Resume()
        {
            _isPaused = false;
            _stopwatch.Start();
        }

        public void Stop()
        {
            if (_isDisposed) return;
            _cts.Cancel();

            try
            {
                _audioClient?.Stop();
            }
            catch (Exception ex)
            {
                Log.Debug("Error stopping audio client: " + ex.Message);
            }

            _captureThread?.Join(500);
            _captureThread = null;
        }

#pragma warning disable RS0030 // R1: Thread.Sleep is the polling interval of the dedicated real-time capture thread
        private void CaptureLoop()
        {
            while (!_cts.IsCancellationRequested)
            {
                if (_isPaused)
                {
                    Thread.Sleep(20);
                    continue;
                }

                try
                {
                    int hr = _captureClient.GetNextPacketSize(out uint packetLength);
                    if (hr != 0)
                    {
                        Thread.Sleep(10);
                        continue;
                    }

                    while (packetLength > 0 && !_cts.IsCancellationRequested)
                    {
                        hr = _captureClient.GetBuffer(
                            out IntPtr pData,
                            out uint numFramesRead,
                            out uint flags,
                            out _,
                            out _);

                        if (hr != 0) break;

                        if (numFramesRead > 0 && pData != IntPtr.Zero)
                        {
                            int byteCount = (int)(numFramesRead * _bytesPerFrame);
                            byte[] buffer = new byte[byteCount];

                            if ((flags & 0x01 /* AUDCLNT_BUFFERFLAGS_SILENT */) != 0)
                            {
                                Array.Clear(buffer, 0, byteCount);
                            }
                            else
                            {
                                Marshal.Copy(pData, buffer, 0, byteCount);
                            }

                            TimeSpan timestamp = _stopwatch.Elapsed;
                            TimeSpan duration = TimeSpan.FromSeconds((double)numFramesRead / _sampleRate);

                            SampleAvailable?.Invoke(this, new AudioSampleEventArgs(buffer, timestamp, duration));
                        }

                        _captureClient.ReleaseBuffer(numFramesRead);
                        hr = _captureClient.GetNextPacketSize(out packetLength);
                        if (hr != 0) break;
                    }

                    Thread.Sleep(10);
                }
                catch (Exception ex)
                {
                    if (!_cts.IsCancellationRequested)
                    {
                        Log.Warn("Error in WASAPI capture loop: " + ex.Message, ex);
                    }
                    Thread.Sleep(20);
                }
            }
        }

#pragma warning restore RS0030

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            Stop();
            _cts.Dispose();

            if (_pFormat != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(_pFormat);
                _pFormat = IntPtr.Zero;
            }

            if (_captureClient != null)
            {
                Marshal.ReleaseComObject(_captureClient);
                _captureClient = null;
            }

            if (_audioClient != null)
            {
                Marshal.ReleaseComObject(_audioClient);
                _audioClient = null;
            }

            if (_device != null)
            {
                Marshal.ReleaseComObject(_device);
                _device = null;
            }
        }
    }
}
