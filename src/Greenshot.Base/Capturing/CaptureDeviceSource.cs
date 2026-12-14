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
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Common.Structs;
using Greenshot.Base.Native.DirectX;
using Greenshot.Base.Threading;
using log4net;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.MediaProperties;
using static Greenshot.Base.Native.WindowsGraphicsCaptureInterop;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// A live picture of a camera, an HDMI capture card or a document camera, read with Windows.Media.Capture (a frame reader).
    /// Windows converts (and decodes) the frames of the device (NV12, YUY2, MJPEG, ...) to BGRA, on the graphics card when there is one:
    /// then the frame is copied into the shared texture on the graphics card, nothing goes through the CPU. Without a graphics card
    /// the frames come in memory and are uploaded into the texture. <see cref="Wpf.LiveCaptureImage"/> shows the texture without another
    /// copy. When another program uses the device, Greenshot reads it too (shared, read only): it gets the format that program chose.
    /// Only 8-bit pictures: a 10-bit (HDR) format isn't chosen. What a capture card gives depends on the card: HDCP protected input
    /// is usually black, HDR input is converted by the card.
    /// </summary>
    public sealed class CaptureDeviceSource : ILiveFrameSource
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceSource));

        private readonly object _sync = new object();
        // Only for what SharedFrame and Size give: they are read on the UI thread, which must never wait for a frame being copied
        private readonly object _frameSync = new object();
        private LiveFrame _frame;
        private MediaCapture _mediaCapture;
        private MediaFrameReader _reader;
        // The device of the textures: the one of Windows.Media when the frames are on the graphics card, else an own one
        private ID3D11Device _device;
        private ID3D11DeviceContext _context;
        private IntPtr _devicePointer;
        private bool _ownDevice;
        private ID3D11Texture2D _uploadTexture;
        private ID3D11Texture2D _sharedTexture;
        private IntPtr _sharedHandle;
        private int _sharedVersion;
        private NativeSize _size;
        private bool _hasFrame;
        private int _frameCount;
        private bool _closed;
        private bool _disposed;
        private bool _copyFailureLogged;
        private bool _gpuFrameLogged;

        private CaptureDeviceSource(CaptureDeviceInfo device)
        {
            Device = device;
        }

        /// <summary>
        /// The device which is shown
        /// </summary>
        public CaptureDeviceInfo Device { get; }

        /// <summary>
        /// The format the device sends now
        /// </summary>
        public CaptureDeviceFormat Format { get; private set; }

        /// <summary>
        /// Another program controls the device: Greenshot reads it too, but can't choose the format
        /// </summary>
        public bool IsShared { get; private set; }

        /// <summary>
        /// The number of pictures which arrived since the start
        /// </summary>
        public int FrameCount => Volatile.Read(ref _frameCount);

        /// <summary>
        /// Start reading a capture device
        /// </summary>
        /// <param name="idOrName">The id of the device (see <see cref="CaptureDeviceInfo.Id"/>) or its name, null or empty for the first one</param>
        /// <param name="format">The wanted format, e.g. "1920x1080@60", null or empty for the best (see <see cref="CaptureDeviceFormat.Choose"/>)</param>
        /// <param name="cancellationToken">CancellationToken</param>
        /// <param name="largest">The largest picture which is useful, e.g. the monitor it is shown on; empty for any size</param>
        /// <returns>The running source</returns>
        /// <exception cref="CaptureDeviceException">The device isn't there, is in use or Windows doesn't allow it</exception>
        public static async Task<CaptureDeviceSource> StartAsync(string idOrName, string format = null, CancellationToken cancellationToken = default, NativeSize largest = default)
        {
            // The Direct3D objects are bound to the MTA, the frames arrive on it
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            var devices = await CaptureDeviceInfo.FindAllAsync().ConfigureAwait(false);
            var device = string.IsNullOrWhiteSpace(idOrName) ? devices.FirstOrDefault() : CaptureDeviceInfo.Find(devices, idOrName);
            if (device == null)
            {
                throw new CaptureDeviceException(CaptureDeviceProblem.NotFound, idOrName,
                    string.IsNullOrWhiteSpace(idOrName) ? "No camera or capture card is connected." : $"The capture device '{idOrName}' isn't connected.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            var source = new CaptureDeviceSource(device);
            try
            {
                await source.StartAsync(format, largest, cancellationToken).ConfigureAwait(false);
                return source;
            }
            catch
            {
                source.Dispose();
                throw;
            }
        }

        private async Task StartAsync(string wantedFormat, NativeSize largest, CancellationToken cancellationToken)
        {
            var group = await MediaFrameSourceGroup.FromIdAsync(Device.Id).AsTask(cancellationToken).ConfigureAwait(false);
            var sourceInfo = group == null ? null : CaptureDeviceInfo.FindColorSource(group);
            if (sourceInfo == null)
            {
                throw new CaptureDeviceException(CaptureDeviceProblem.NotFound, Device.Name, $"The capture device '{Device.Name}' isn't connected anymore.");
            }
            // First with control over the device, so the format can be chosen; when another program has it, read only
            foreach (var sharingMode in new[] { MediaCaptureSharingMode.ExclusiveControl, MediaCaptureSharingMode.SharedReadOnly })
            {
                bool exclusive = sharingMode == MediaCaptureSharingMode.ExclusiveControl;
                var mediaCapture = new MediaCapture();
                MediaFrameReader reader = null;
                try
                {
                    var settings = new MediaCaptureInitializationSettings
                    {
                        SourceGroup = group,
                        SharingMode = sharingMode,
                        StreamingCaptureMode = StreamingCaptureMode.Video,
                        // On the graphics card when there is one: Windows converts (and decodes) the frames there, see CopySurface
                        MemoryPreference = MediaCaptureMemoryPreference.Auto
                    };
                    try
                    {
                        await mediaCapture.InitializeAsync(settings).AsTask(cancellationToken).ConfigureAwait(false);
                    }
                    catch (UnauthorizedAccessException ex)
                    {
                        throw new CaptureDeviceException(CaptureDeviceProblem.AccessDenied, Device.Name,
                            "Windows doesn't allow Greenshot to use the camera: Settings > Privacy & security > Camera > Let desktop apps access your camera.", ex);
                    }
                    catch (Exception ex) when (exclusive && ex is not OperationCanceledException)
                    {
                        Log.Info($"The capture device '{Device.Name}' can't be controlled ({ex.Message}), reading it shared.");
                        continue;
                    }
                    if (!mediaCapture.FrameSources.TryGetValue(sourceInfo.Id, out var frameSource))
                    {
                        throw new CaptureDeviceException(CaptureDeviceProblem.Failed, Device.Name, $"The capture device '{Device.Name}' has no picture source.");
                    }
                    if (exclusive)
                    {
                        await SetFormatAsync(frameSource, wantedFormat, largest, cancellationToken).ConfigureAwait(false);
                    }
                    Format = ToFormat(frameSource.CurrentFormat);

                    reader = await mediaCapture.CreateFrameReaderAsync(frameSource, MediaEncodingSubtypes.Bgra8).AsTask(cancellationToken).ConfigureAwait(false);
                    reader.AcquisitionMode = MediaFrameReaderAcquisitionMode.Realtime;
                    reader.FrameArrived += OnFrameArrived;
                    var status = await reader.StartAsync().AsTask(cancellationToken).ConfigureAwait(false);
                    if (status == MediaFrameReaderStartStatus.Success)
                    {
                        mediaCapture.Failed += OnFailed;
                        lock (_sync)
                        {
                            _mediaCapture = mediaCapture;
                            _reader = reader;
                        }
                        IsShared = !exclusive;
                        Log.Info($"Started the capture device '{Device.Name}': {Format} {Format?.Subtype}, {(IsShared ? "shared with another program" : "controlled by Greenshot")}.");
                        return;
                    }
                    Log.Info($"Starting the capture device '{Device.Name}' ({sharingMode}) failed: {status}");
                    if (exclusive && status == MediaFrameReaderStartStatus.ExclusiveControlNotAvailable)
                    {
                        continue;
                    }
                    throw new CaptureDeviceException(status == MediaFrameReaderStartStatus.DeviceNotAvailable ? CaptureDeviceProblem.InUse : CaptureDeviceProblem.Failed, Device.Name,
                        $"The capture device '{Device.Name}' can't be started: {status}.");
                }
                finally
                {
                    if (!ReferenceEquals(_reader, reader) && reader != null)
                    {
                        reader.FrameArrived -= OnFrameArrived;
                        reader.Dispose();
                    }
                    if (!ReferenceEquals(_mediaCapture, mediaCapture))
                    {
                        mediaCapture.Dispose();
                    }
                }
            }
            throw new CaptureDeviceException(CaptureDeviceProblem.InUse, Device.Name, $"The capture device '{Device.Name}' is used by another program.");
        }

        /// <summary>
        /// Choose the format of the device, when it doesn't work the device keeps its own
        /// </summary>
        private async Task SetFormatAsync(MediaFrameSource frameSource, string wantedFormat, NativeSize largest, CancellationToken cancellationToken)
        {
            var formats = frameSource.SupportedFormats.Select(f => (Native: f, Format: ToFormat(f))).ToList();
            var chosen = CaptureDeviceFormat.Choose(formats.Select(f => f.Format), wantedFormat, largest.Width, largest.Height);
            if (chosen == null)
            {
                Log.Info($"The capture device '{Device.Name}' offers no 8-bit format, it keeps its own.");
                return;
            }
            try
            {
                await frameSource.SetFormatAsync(formats.First(f => ReferenceEquals(f.Format, chosen)).Native).AsTask(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Warn($"Setting the format {chosen} {chosen.Subtype} of the capture device '{Device.Name}' failed: {ex.Message}");
            }
        }

        private static CaptureDeviceFormat ToFormat(MediaFrameFormat format)
        {
            if (format == null)
            {
                return null;
            }
            var rate = format.FrameRate;
            double frameRate = rate == null || rate.Denominator == 0 ? 0 : (double)rate.Numerator / rate.Denominator;
            return new CaptureDeviceFormat((int)(format.VideoFormat?.Width ?? 0), (int)(format.VideoFormat?.Height ?? 0), frameRate, format.Subtype);
        }

        /// <inheritdoc />
        public NativeSize Size
        {
            get
            {
                lock (_frameSync)
                {
                    return _frame.Size;
                }
            }
        }

        /// <inheritdoc />
        public event EventHandler FrameArrived;

        /// <inheritdoc />
        public event EventHandler Closed;

        /// <inheritdoc />
        public LiveFrame SharedFrame
        {
            get
            {
                lock (_frameSync)
                {
                    return _frame;
                }
            }
        }

        /// <summary>
        /// Make the state of the shared texture visible to SharedFrame and Size, under _sync
        /// </summary>
        private void PublishFrame()
        {
            var frame = _hasFrame ? new LiveFrame(_sharedHandle, _size, _sharedVersion) : new LiveFrame(IntPtr.Zero, NativeSize.Empty, _sharedVersion);
            lock (_frameSync)
            {
                _frame = frame;
            }
        }

        /// <summary>
        /// The device went away (unplugged) or stopped with an error
        /// </summary>
        private void OnFailed(MediaCapture sender, MediaCaptureFailedEventArgs args)
        {
            Log.Info($"The capture device '{Device.Name}' stopped: {args.Message} (0x{args.Code:X8})");
            lock (_sync)
            {
                if (_closed || _disposed)
                {
                    return;
                }
                _closed = true;
            }
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
        {
            bool arrived;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
                using var frame = sender.TryAcquireLatestFrame();
                var videoFrame = frame?.VideoMediaFrame;
                if (videoFrame?.Direct3DSurface is { } surface)
                {
                    arrived = CopySurface(surface);
                }
                else if (videoFrame?.SoftwareBitmap is { } bitmap)
                {
                    arrived = CopyFrame(bitmap);
                }
                else
                {
                    return;
                }
                if (arrived)
                {
                    PublishFrame();
                }
            }
            if (arrived)
            {
                Interlocked.Increment(ref _frameCount);
                FrameArrived?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Copy a frame which is on the graphics card into the shared texture, under _sync: Windows converted it to BGRA there,
        /// the copy stays on the graphics card. The shared texture is made on the device of the frame, Windows.Media's own.
        /// </summary>
        private bool CopySurface(IDirect3DSurface surface)
        {
            ID3D11Texture2D texture = null;
            try
            {
                texture = SharedFrameInterop.GetSurfaceTexture((IDirect3DDxgiInterfaceAccess)surface, out uint subresource);
                texture.GetDesc(out var desc);
                var description = surface.Description;
                int width = Math.Min(description.Width, desc.Width);
                int height = Math.Min(description.Height, desc.Height);
                if (desc.Format != SharedFrameInterop.DXGI_FORMAT_B8G8R8A8_UNORM || width <= 0 || height <= 0)
                {
                    if (!_copyFailureLogged)
                    {
                        _copyFailureLogged = true;
                        Log.Warn($"A frame of the capture device '{Device.Name}' ({Format} {Format?.Subtype}) came as DXGI format {desc.Format}, {width}x{height}: it can't be shown.");
                    }
                    return false;
                }
                UseDeviceOf(texture);
                EnsureTextures(width, height);
                var box = new D3D11_BOX(0, 0, (uint)width, (uint)height);
                _context.CopySubresourceRegion(_sharedTexture, 0, 0, 0, 0, texture, subresource, ref box);
                SharedFrameInterop.Flush(_context);
                if (!_gpuFrameLogged)
                {
                    _gpuFrameLogged = true;
                    Log.Info($"The frames of the capture device '{Device.Name}' are converted on the graphics card.");
                }
                _hasFrame = true;
                _copyFailureLogged = false;
                return true;
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException or InvalidOperationException or ArgumentException)
            {
                if (!_copyFailureLogged)
                {
                    _copyFailureLogged = true;
                    Log.Warn($"Copying a frame of the capture device '{Device.Name}' ({Format} {Format?.Subtype}) on the graphics card failed: {ex.Message}");
                }
                return false;
            }
            finally
            {
                if (texture != null)
                {
                    Marshal.ReleaseComObject(texture);
                }
            }
        }

        /// <summary>
        /// The textures go on the device of the frames from the graphics card, under _sync: a copy works only on one device
        /// </summary>
        private void UseDeviceOf(ID3D11Texture2D frameTexture)
        {
            IntPtr devicePointer = SharedFrameInterop.GetDevicePointer(frameTexture);
            try
            {
                if (devicePointer == _devicePointer)
                {
                    return;
                }
                SharedFrameInterop.GetDevice(devicePointer, out var device, out var context);
                ReleaseDevice();
                _device = device;
                _context = context;
                _devicePointer = devicePointer;
                _ownDevice = false;
            }
            finally
            {
                // The device object (_device) keeps it, the pointer is only compared
                Marshal.Release(devicePointer);
            }
        }

        /// <summary>
        /// Copy the picture into the shared texture, under _sync. Alpha is set to opaque: the converter of Windows may leave it 0.
        /// This is for frames in memory, when there is no graphics card (or Windows didn't put them there).
        /// </summary>
        private unsafe bool CopyFrame(SoftwareBitmap bitmap)
        {
            SoftwareBitmap converted = null;
            try
            {
                if (!_ownDevice)
                {
                    ReleaseDevice();
                    CreateD3D11Device(out _device, out _context);
                    _ownDevice = true;
                }
                if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8)
                {
                    converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
                    bitmap = converted;
                }
                int width = bitmap.PixelWidth;
                int height = bitmap.PixelHeight;
                if (width <= 0 || height <= 0)
                {
                    return false;
                }
                EnsureTextures(width, height);

                using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
                var plane = buffer.GetPlaneDescription(0);
                using var reference = buffer.CreateReference();
                ((IMemoryBufferByteAccess)reference).GetBuffer(out byte* source, out _);
                source += plane.StartIndex;

                int hr = _context.Map(_uploadTexture, 0, D3D11_MAP.D3D11_MAP_WRITE, 0, out var mapped);
                if (hr != 0)
                {
                    Marshal.ThrowExceptionForHR(hr);
                }
                try
                {
                    var target = (byte*)mapped.pData;
                    for (int y = 0; y < height; y++)
                    {
                        var sourceRow = (uint*)(source + (long)y * plane.Stride);
                        var targetRow = (uint*)(target + (long)y * mapped.RowPitch);
                        for (int x = 0; x < width; x++)
                        {
                            targetRow[x] = sourceRow[x] | 0xFF000000;
                        }
                    }
                }
                finally
                {
                    _context.Unmap(_uploadTexture, 0);
                }
                _context.CopyResource(_sharedTexture, _uploadTexture);
                SharedFrameInterop.Flush(_context);
                _hasFrame = true;
                _copyFailureLogged = false;
                return true;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException or ArgumentException)
            {
                // Once until a frame works again: a format which can't be read fails for every frame
                if (!_copyFailureLogged)
                {
                    _copyFailureLogged = true;
                    Log.Warn($"Copying a frame of the capture device '{Device.Name}' ({Format} {Format?.Subtype}) failed: {ex.Message}");
                }
                return false;
            }
            finally
            {
                converted?.Dispose();
            }
        }

        /// <summary>
        /// The texture the CPU writes and the shared texture, new when the size changed
        /// </summary>
        private void EnsureTextures(int width, int height)
        {
            if (_sharedTexture != null && _size.Width == width && _size.Height == height && (_uploadTexture != null || !_ownDevice))
            {
                return;
            }
            ReleaseTextures();
            if (!_ownDevice)
            {
                // Frames on the graphics card only need the shared texture
                _sharedTexture = SharedFrameInterop.CreateSharedTexture(_device, width, height, out _sharedHandle);
                _size = new NativeSize(width, height);
                _sharedVersion++;
                return;
            }
            var desc = new D3D11_TEXTURE2D_DESC
            {
                Width = width,
                Height = height,
                MipLevels = 1,
                ArraySize = 1,
                Format = SharedFrameInterop.DXGI_FORMAT_B8G8R8A8_UNORM,
                SampleDesc = new DXGI_SAMPLE_DESC { Count = 1, Quality = 0 },
                Usage = D3D11_USAGE.D3D11_USAGE_STAGING,
                BindFlags = 0,
                CPUAccessFlags = D3D11_CPU_ACCESS_FLAG.D3D11_CPU_ACCESS_WRITE,
                MiscFlags = 0
            };
            _device.CreateTexture2D(ref desc, IntPtr.Zero, out _uploadTexture);
            _sharedTexture = SharedFrameInterop.CreateSharedTexture(_device, width, height, out _sharedHandle);
            _size = new NativeSize(width, height);
            _sharedVersion++;
        }

        /// <inheritdoc />
        public async Task<Bitmap> GetFrameAsync(CancellationToken cancellationToken = default)
        {
            // The Direct3D objects are bound to the MTA
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            cancellationToken.ThrowIfCancellationRequested();
            lock (_sync)
            {
                if (_disposed || !_hasFrame || _sharedTexture == null || _device == null)
                {
                    return null;
                }
                return TransformTextureToBitmap(_sharedTexture, _device, _context);
            }
        }

        /// <summary>
        /// Wait for a picture which isn't black: a device can send black frames at the start, a capture card without signal sends
        /// black (or a "no signal" picture), a camera needs a moment for its exposure.
        /// </summary>
        /// <param name="settle">Frames which arrive earlier than this after the start are skipped (exposure of a camera)</param>
        /// <param name="timeout">How long to wait at most</param>
        /// <param name="cancellationToken">CancellationToken</param>
        /// <returns>The picture, null when the device sent no picture or only black ones in time</returns>
        public async Task<Bitmap> WaitForPictureAsync(TimeSpan settle, TimeSpan timeout, CancellationToken cancellationToken = default)
        {
            var started = DateTime.UtcNow;
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutSource.CancelAfter(timeout);
            // Not disposed: an event which is being raised can still release it after the wait ended
            var frameSignal = new SemaphoreSlim(0);
            void OnFrame(object sender, EventArgs e) => frameSignal.Release();
            void OnClose(object sender, EventArgs e)
            {
                try
                {
                    timeoutSource.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // The wait is over
                }
            }
            FrameArrived += OnFrame;
            Closed += OnClose;
            try
            {
                int seen = 0;
                while (true)
                {
                    // A picture which arrived before the wait started counts too
                    if (FrameCount == seen)
                    {
                        try
                        {
                            await frameSignal.WaitAsync(timeoutSource.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                            return null;
                        }
                        continue;
                    }
                    seen = FrameCount;
                    if (DateTime.UtcNow - started < settle)
                    {
                        continue;
                    }
                    var picture = await GetFrameAsync(cancellationToken).ConfigureAwait(false);
                    if (picture != null && !PictureCheck.IsBlack(picture))
                    {
                        return picture;
                    }
                    picture?.Dispose();
                }
            }
            finally
            {
                FrameArrived -= OnFrame;
                Closed -= OnClose;
            }
        }

        private void ReleaseTextures()
        {
            if (_uploadTexture != null)
            {
                Marshal.ReleaseComObject(_uploadTexture);
                _uploadTexture = null;
            }
            if (_sharedTexture != null)
            {
                Marshal.ReleaseComObject(_sharedTexture);
                _sharedTexture = null;
                _sharedHandle = IntPtr.Zero;
            }
            _hasFrame = false;
            PublishFrame();
        }

        /// <summary>
        /// Release the textures and the device they are on, under _sync
        /// </summary>
        private void ReleaseDevice()
        {
            ReleaseTextures();
            if (_context != null)
            {
                Marshal.ReleaseComObject(_context);
                _context = null;
            }
            if (_device != null)
            {
                Marshal.ReleaseComObject(_device);
                _device = null;
            }
            _devicePointer = IntPtr.Zero;
            _ownDevice = false;
        }

        public void Dispose()
        {
            MediaFrameReader reader;
            MediaCapture mediaCapture;
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;
                reader = _reader;
                mediaCapture = _mediaCapture;
                _reader = null;
                _mediaCapture = null;
            }
            // Outside the lock: stopping the reader waits for a frame which is being handled
            if (reader != null)
            {
                reader.FrameArrived -= OnFrameArrived;
                reader.Dispose();
            }
            if (mediaCapture != null)
            {
                mediaCapture.Failed -= OnFailed;
                mediaCapture.Dispose();
            }
            lock (_sync)
            {
                ReleaseDevice();
            }
        }

        /// <summary>
        /// Direct access to the memory of a SoftwareBitmap buffer
        /// </summary>
        [ComImport]
        [Guid("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private unsafe interface IMemoryBufferByteAccess
        {
            void GetBuffer(out byte* buffer, out uint capacity);
        }
    }

    /// <summary>
    /// Why a capture device can't be used
    /// </summary>
    public enum CaptureDeviceProblem
    {
        /// <summary>
        /// No such device is connected
        /// </summary>
        NotFound,
        /// <summary>
        /// Windows doesn't allow desktop apps to use the camera (privacy settings)
        /// </summary>
        AccessDenied,
        /// <summary>
        /// Another program uses the device and doesn't share it
        /// </summary>
        InUse,
        /// <summary>
        /// The device didn't start
        /// </summary>
        Failed
    }

    /// <summary>
    /// A capture device can't be used, see <see cref="Problem"/>
    /// </summary>
    public sealed class CaptureDeviceException : Exception
    {
        public CaptureDeviceException(CaptureDeviceProblem problem, string deviceName, string message, Exception innerException = null) : base(message, innerException)
        {
            Problem = problem;
            DeviceName = deviceName;
        }

        public CaptureDeviceProblem Problem { get; }

        /// <summary>
        /// The name of the device, or what was asked for when it isn't connected
        /// </summary>
        public string DeviceName { get; }
    }
}
