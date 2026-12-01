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
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Capturing;
using Greenshot.Base.Interfaces.Video;
using Greenshot.Base.Threading;
using log4net;
using Windows.Media.Capture;
using Windows.Media.Devices;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace Greenshot.Base.Video
{
    /// <summary>
    /// Records a camera or capture card with its audio: Media Foundation encodes it (with the encoder of the graphics card when there is one) into an MP4 file.
    /// The picture comes straight from the device, no screen is involved.
    /// </summary>
    public sealed class CaptureDeviceRecordingSession : IVideoRecordingSession
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceRecordingSession));
        private readonly object _sync = new object();
        private readonly Stopwatch _recorded = new Stopwatch();
        private MediaCapture _mediaCapture;
        private Timer _durationTimer;
        private RecordingState _state = RecordingState.Unstarted;
        private string _deviceName;
        private int _width;
        private int _height;
        private int _frameRate;
        private bool _hasAudio;

        private CaptureDeviceRecordingSession(VideoCaptureOptions options)
        {
            Options = options;
        }

        public RecordingState State => _state;

        public TimeSpan Duration => _recorded.Elapsed;

        public string OutputFilePath => Options.OutputFilePath;

        public VideoCaptureOptions Options { get; }

        public event EventHandler<RecordingStateChangedEventArgs> StateChanged;

        public event EventHandler<RecordingDurationChangedEventArgs> DurationChanged;

        public event EventHandler<RecordingErrorEventArgs> ErrorOccurred;

        /// <summary>
        /// Start recording the device of the target (<see cref="VideoCaptureTarget.FromCaptureDevice"/>)
        /// </summary>
        /// <exception cref="CaptureDeviceException">The device isn't there, is in use or Windows doesn't allow it</exception>
        public static async Task<CaptureDeviceRecordingSession> StartAsync(VideoCaptureOptions options, CancellationToken cancellationToken = default)
        {
            if (options?.Target == null || options.Target.TargetType != VideoCaptureTargetType.CaptureDevice)
            {
                throw new ArgumentException("The target must be a capture device.", nameof(options));
            }
            // MediaCapture lives in the MTA, never on the UI thread
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            var session = new CaptureDeviceRecordingSession(options);
            try
            {
                await session.StartAsync(cancellationToken).ConfigureAwait(false);
                return session;
            }
            catch
            {
                session.Dispose();
                throw;
            }
        }

        private async Task StartAsync(CancellationToken cancellationToken)
        {
            string idOrName = Options.Target.DeviceIdOrName;
            var devices = await CaptureDeviceInfo.FindAllAsync().ConfigureAwait(false);
            var device = string.IsNullOrWhiteSpace(idOrName) ? devices.FirstOrDefault() : CaptureDeviceInfo.Find(devices, idOrName);
            string videoId = await CaptureDeviceAudio.FindVideoDeviceIdAsync(device).ConfigureAwait(false);
            if (videoId == null)
            {
                throw new CaptureDeviceException(CaptureDeviceProblem.NotFound, idOrName,
                    string.IsNullOrWhiteSpace(idOrName) ? "No camera or capture card is connected." : $"The capture device '{idOrName}' isn't connected.");
            }
            _deviceName = device.Name;
            string audioId = await FindAudioAsync(videoId).ConfigureAwait(false);
            _hasAudio = audioId != null;
            EnsureOutputFilePath();
            cancellationToken.ThrowIfCancellationRequested();

            // First with control over the device, so the format can be chosen; when another program has it, read only
            foreach (var sharingMode in new[] { MediaCaptureSharingMode.ExclusiveControl, MediaCaptureSharingMode.SharedReadOnly })
            {
                bool exclusive = sharingMode == MediaCaptureSharingMode.ExclusiveControl;
                var mediaCapture = new MediaCapture();
                try
                {
                    var settings = new MediaCaptureInitializationSettings
                    {
                        VideoDeviceId = videoId,
                        AudioDeviceId = audioId ?? string.Empty,
                        StreamingCaptureMode = _hasAudio ? StreamingCaptureMode.AudioAndVideo : StreamingCaptureMode.Video,
                        SharingMode = sharingMode
                    };
                    try
                    {
                        await mediaCapture.InitializeAsync(settings).AsTask(cancellationToken).ConfigureAwait(false);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        throw new CaptureDeviceException(CaptureDeviceProblem.AccessDenied, _deviceName,
                            "Windows doesn't allow Greenshot to use the camera: Settings > Privacy & security > Camera > Let desktop apps access your camera.", ex);
                    }
                    catch (Exception ex) when (exclusive && ex is not OperationCanceledException)
                    {
                        Log.Info($"The capture device '{_deviceName}' can't be controlled ({ex.Message}), recording it shared.");
                        continue;
                    }
                    if (exclusive)
                    {
                        await SetFormatAsync(mediaCapture, cancellationToken).ConfigureAwait(false);
                    }
                    var current = mediaCapture.VideoDeviceController.GetMediaStreamProperties(MediaStreamType.VideoRecord) as VideoEncodingProperties;
                    if (current != null)
                    {
                        _width = (int)current.Width;
                        _height = (int)current.Height;
                        _frameRate = current.FrameRate.Denominator == 0 ? 0 : (int)Math.Round((double)current.FrameRate.Numerator / current.FrameRate.Denominator);
                    }

                    // The size and frame rate of the device; the audio as AAC.
                    // Quality Auto takes the device's settings and ignores the bitrate (about 143 Mbit/s for 4K60): a fixed profile with the device's values
                    var quality = current == null ? VideoEncodingQuality.Auto : VideoEncodingQuality.HD1080p;
                    var profile = Options.Format == VideoFormat.Mp4_HEVC
                        ? MediaEncodingProfile.CreateHevc(quality)
                        : MediaEncodingProfile.CreateMp4(quality);
                    if (current != null)
                    {
                        profile.Video.Width = current.Width;
                        profile.Video.Height = current.Height;
                        profile.Video.FrameRate.Numerator = current.FrameRate.Numerator;
                        profile.Video.FrameRate.Denominator = current.FrameRate.Denominator;
                        // As a screen recording: about 25 Mbit/s for 4K60
                        profile.Video.Bitrate = Options.Bitrate is > 0
                            ? (uint)Options.Bitrate.Value
                            : (uint)Math.Max(1_500_000, (long)_width * _height * Math.Max(_frameRate, 1) / 20);
                    }
                    else if (Options.Bitrate is > 0)
                    {
                        profile.Video.Bitrate = (uint)Options.Bitrate.Value;
                    }
                    if (!_hasAudio)
                    {
                        profile.Audio = null;
                    }
                    // MediaCapture writes into a StorageFile, which has to exist
                    File.Create(Options.OutputFilePath).Dispose();
                    var file = await StorageFile.GetFileFromPathAsync(Options.OutputFilePath).AsTask(cancellationToken).ConfigureAwait(false);
                    try
                    {
                        await mediaCapture.StartRecordToStorageFileAsync(profile, file).AsTask(cancellationToken).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        DeleteOutputFile();
                        if (exclusive)
                        {
                            throw;
                        }
                        throw new CaptureDeviceException(CaptureDeviceProblem.InUse, _deviceName,
                            $"The capture device '{_deviceName}' is used by another program and can't be recorded: {ex.Message}", ex);
                    }
                    mediaCapture.Failed += OnFailed;
                    lock (_sync)
                    {
                        _mediaCapture = mediaCapture;
                    }
                    _recorded.Start();
                    _durationTimer = new Timer(_ => DurationChanged?.Invoke(this, new RecordingDurationChangedEventArgs(Duration)), null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
                    Log.Info($"Recording the capture device '{_deviceName}' ({_width}x{_height}@{_frameRate}, {(_hasAudio ? "with" : "without")} audio, {(exclusive ? "controlled by Greenshot" : "shared with another program")}).");
                    SetState(RecordingState.Recording);
                    return;
                }
                finally
                {
                    if (!ReferenceEquals(_mediaCapture, mediaCapture))
                    {
                        mediaCapture.Dispose();
                    }
                }
            }
            throw new CaptureDeviceException(CaptureDeviceProblem.InUse, _deviceName, $"The capture device '{_deviceName}' is used by another program.");
        }

        /// <summary>
        /// The audio input to record with the picture, null for none
        /// </summary>
        private async Task<string> FindAudioAsync(string videoId)
        {
            switch (Options.AudioSource)
            {
                case AudioCaptureSource.None:
                    return null;
                case AudioCaptureSource.CaptureDevice:
                    string id = await CaptureDeviceAudio.FindAudioInputIdAsync(videoId).ConfigureAwait(false);
                    if (id == null)
                    {
                        Log.Info("The capture device has no audio, it is recorded without.");
                    }
                    return id;
                case AudioCaptureSource.Microphone:
                case AudioCaptureSource.SystemAudioAndMicrophone:
                    // What the speakers play can't be recorded with a device, only the microphone
                    string microphone = MediaDevice.GetDefaultAudioCaptureId(AudioDeviceRole.Default);
                    return string.IsNullOrEmpty(microphone) ? null : microphone;
                default:
                    Log.Info($"The audio {Options.AudioSource} can't be recorded with a capture device, it is recorded without.");
                    return null;
            }
        }

        /// <summary>
        /// Choose the format of the device, when it doesn't work the device keeps its own
        /// </summary>
        private async Task SetFormatAsync(MediaCapture mediaCapture, CancellationToken cancellationToken)
        {
            var controller = mediaCapture.VideoDeviceController;
            var formats = controller.GetAvailableMediaStreamProperties(MediaStreamType.VideoRecord)
                .OfType<VideoEncodingProperties>()
                .Select(p => (Native: p, Format: new CaptureDeviceFormat((int)p.Width, (int)p.Height,
                    p.FrameRate.Denominator == 0 ? 0 : (double)p.FrameRate.Numerator / p.FrameRate.Denominator, p.Subtype)))
                .ToList();
            var chosen = CaptureDeviceFormat.Choose(formats.Select(f => f.Format), Options.Target.DeviceFormat);
            if (chosen == null)
            {
                Log.Info($"The capture device '{_deviceName}' offers no 8-bit format, it keeps its own.");
                return;
            }
            try
            {
                await controller.SetMediaStreamPropertiesAsync(MediaStreamType.VideoRecord, formats.First(f => ReferenceEquals(f.Format, chosen)).Native).AsTask(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Warn($"Setting the format {chosen} {chosen.Subtype} of the capture device '{_deviceName}' failed: {ex.Message}");
            }
        }

        private void EnsureOutputFilePath()
        {
            if (string.IsNullOrWhiteSpace(Options.OutputFilePath))
            {
                Options.OutputFilePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Greenshot", $"Greenshot_Recording_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");
            }
            string directory = Path.GetDirectoryName(Options.OutputFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private void OnFailed(MediaCapture sender, MediaCaptureFailedEventArgs args)
        {
            Log.Warn($"Recording the capture device '{_deviceName}' failed: {args.Message} (0x{args.Code:X8})");
            SetState(RecordingState.Failed);
            ErrorOccurred?.Invoke(this, new RecordingErrorEventArgs(new InvalidOperationException(args.Message), true));
        }

        public async Task PauseAsync()
        {
            var mediaCapture = _mediaCapture;
            if (mediaCapture == null || _state != RecordingState.Recording)
            {
                return;
            }
            await mediaCapture.PauseRecordAsync(MediaCapturePauseBehavior.RetainHardwareResources).AsTask().ConfigureAwait(false);
            _recorded.Stop();
            SetState(RecordingState.Paused);
        }

        public async Task ResumeAsync()
        {
            var mediaCapture = _mediaCapture;
            if (mediaCapture == null || _state != RecordingState.Paused)
            {
                return;
            }
            await mediaCapture.ResumeRecordAsync().AsTask().ConfigureAwait(false);
            _recorded.Start();
            SetState(RecordingState.Recording);
        }

        public async Task<VideoRecordingResult> StopAsync()
        {
            await StopRecordingAsync().ConfigureAwait(false);
            long size = File.Exists(Options.OutputFilePath) ? new FileInfo(Options.OutputFilePath).Length : 0;
            return new VideoRecordingResult(Options.OutputFilePath, Duration, size, _width, _height, _frameRate, Options.Format, _hasAudio);
        }

        public async Task CancelAsync()
        {
            await StopRecordingAsync().ConfigureAwait(false);
            DeleteOutputFile();
            SetState(RecordingState.Cancelled);
        }

        private async Task StopRecordingAsync()
        {
            MediaCapture mediaCapture;
            lock (_sync)
            {
                mediaCapture = _mediaCapture;
                _mediaCapture = null;
            }
            _durationTimer?.Dispose();
            _durationTimer = null;
            _recorded.Stop();
            if (mediaCapture == null)
            {
                return;
            }
            SetState(RecordingState.Finalizing);
            try
            {
                mediaCapture.Failed -= OnFailed;
                await mediaCapture.StopRecordAsync().AsTask().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warn($"Stopping the recording of the capture device '{_deviceName}' failed: {ex.Message}");
            }
            finally
            {
                mediaCapture.Dispose();
            }
            SetState(RecordingState.Stopped);
        }

        private void DeleteOutputFile()
        {
            try
            {
                if (File.Exists(Options.OutputFilePath))
                {
                    File.Delete(Options.OutputFilePath);
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Deleting the unfinished recording failed: {ex.Message}");
            }
        }

        private void SetState(RecordingState state)
        {
            var old = _state;
            if (old == state)
            {
                return;
            }
            _state = state;
            StateChanged?.Invoke(this, new RecordingStateChangedEventArgs(old, state));
        }

        public void Dispose()
        {
            MediaCapture mediaCapture;
            lock (_sync)
            {
                mediaCapture = _mediaCapture;
                _mediaCapture = null;
            }
            _durationTimer?.Dispose();
            _durationTimer = null;
            if (mediaCapture != null)
            {
                mediaCapture.Failed -= OnFailed;
                mediaCapture.Dispose();
            }
        }
    }

    /// <summary>
    /// Records cameras and capture cards (<see cref="VideoCaptureTargetType.CaptureDevice"/>)
    /// </summary>
    public sealed class CaptureDeviceVideoService : IVideoCaptureService
    {
        public bool IsSupported => true;

        public async Task<IVideoRecordingSession> StartRecordingAsync(VideoCaptureOptions options, CancellationToken cancellationToken = default) =>
            await CaptureDeviceRecordingSession.StartAsync(options, cancellationToken).ConfigureAwait(false);
    }
}
