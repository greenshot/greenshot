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
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using Dapplo.Windows.User32.Structs;
using Greenshot.Base.Hdr;
using Greenshot.Base.Native;
using Greenshot.Base.Native.DirectX;
using Greenshot.Base.Threading;
using log4net;
using Windows.Graphics;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using static Greenshot.Base.Native.WindowsGraphicsCaptureInterop;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// A live picture of a window or a monitor with Windows Graphics Capture, for as long as it is needed, e.g. to mirror what is
    /// presented into a window of a plugin (see <see cref="Wpf.LiveCaptureImage"/>), with drawings or a zoom on top.
    /// Every frame stays on the graphics card: it is copied into an 8-bit texture which WPF shows without a copy through the CPU.
    /// An HDR monitor is tone mapped on the graphics card like an HDR screenshot (<see cref="HdrToneMapper"/>), with a white level which
    /// follows the content smoothly (<see cref="HdrWhiteLevelEasing"/>), so the picture is right for a screen share or a recording.
    /// Windows leaves windows with WDA_EXCLUDEFROMCAPTURE out of a monitor (see <see cref="Wpf.SeeThroughWindow"/>), a window source
    /// contains only that window, also when other windows cover it. A minimized window sends no frames.
    /// It has its own Direct3D 11 device: the device of the screenshots is shared and can be released between them.
    /// </summary>
    public sealed class LiveCaptureSource : ILiveFrameSource
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(LiveCaptureSource));

        /// <summary>
        /// How often the brightness of an HDR picture is measured: it reads the whole frame back from the graphics card
        /// </summary>
        private static readonly TimeSpan HdrMeasureInterval = TimeSpan.FromMilliseconds(500);

        private readonly object _sync = new object();
        private readonly string _description;
        private readonly Func<GraphicsCaptureItem> _createItem;
        private readonly Func<IntPtr> _getMonitor;
        // A window of which only the content (client area) is shown, without title bar and frame
        private readonly IntPtr _contentOf;
        private CaptureRequest _request;
        private GraphicsCaptureItem _item;
        private ID3D11Device _device;
        private ID3D11DeviceContext _context;
        private IDirect3DDevice _winrtDevice;
        private SizeInt32 _poolSize;
        private ID3D11Texture2D _sharedTexture;
        private IntPtr _sharedHandle;
        private int _sharedVersion;
        private NativeSize _size;
        private bool _hasFrame;
        // HDR: the tone mapper, its target and the white level
        private HdrToneMapper _toneMapper;
        private ID3D11Texture2D _sdrTexture;
        private readonly HdrWhiteLevelEasing _whiteLevel = new HdrWhiteLevelEasing();
        private readonly Stopwatch _sinceMeasure = new Stopwatch();
        private readonly Stopwatch _sinceFrame = new Stopwatch();
        private float _measuredWhiteLevel;
        private float _peakInNits;
        private bool _disposed;

        private LiveCaptureSource(Func<GraphicsCaptureItem> createItem, Func<IntPtr> getMonitor, string description, IntPtr contentOf = default)
        {
            _createItem = createItem;
            _getMonitor = getMonitor;
            _description = description;
            _contentOf = contentOf;
        }

        /// <summary>
        /// True when Windows Graphics Capture can be used, see WindowsGraphicsCaptureInterop.IsSupported
        /// </summary>
        public static bool IsSupported => WindowsGraphicsCaptureInterop.IsSupported;

        /// <summary>
        /// Start a live capture of a top-level window
        /// </summary>
        /// <param name="window">The window or one of its child windows (its top-level window is captured)</param>
        /// <param name="includeCursor">true to have the mouse cursor in the picture</param>
        /// <param name="contentOnly">true for only the content of the window (its client area), without title bar and frame.
        /// Applications which draw their own title bar (e.g. browsers) have it in their content.</param>
        /// <returns>LiveCaptureSource, null when Windows Graphics Capture can't capture it</returns>
        public static Task<LiveCaptureSource> StartForWindowAsync(IntPtr window, bool includeCursor = false, bool contentOnly = false)
        {
            if (window == IntPtr.Zero)
            {
                return Task.FromResult<LiveCaptureSource>(null);
            }
            var root = User32Api.GetAncestor(window, GetAncestorFlags.GA_ROOT);
            var topLevel = root == IntPtr.Zero ? window : root;
            return StartAsync(new LiveCaptureSource(() => CreateCaptureItemForWindow(topLevel), () => HdrDisplayInfo.GetMonitorForWindow(topLevel), $"live window {topLevel}",
                contentOnly ? topLevel : IntPtr.Zero), includeCursor);
        }

        /// <summary>
        /// Start a live capture of a monitor
        /// </summary>
        /// <param name="monitor">The HMONITOR, e.g. DisplayInfo.MonitorHandle</param>
        /// <param name="includeCursor">true to have the mouse cursor in the picture</param>
        /// <returns>LiveCaptureSource, null when Windows Graphics Capture can't capture it</returns>
        public static Task<LiveCaptureSource> StartForMonitorAsync(IntPtr monitor, bool includeCursor = false)
        {
            if (monitor == IntPtr.Zero)
            {
                return Task.FromResult<LiveCaptureSource>(null);
            }
            return StartAsync(new LiveCaptureSource(() => CreateCaptureItemForMonitor(monitor), () => monitor, $"live monitor {monitor}"), includeCursor);
        }

        private static async Task<LiveCaptureSource> StartAsync(LiveCaptureSource source, bool includeCursor)
        {
            if (!IsSupported)
            {
                return null;
            }
            // The Direct3D objects are bound to the MTA, the frames arrive on it (free-threaded frame pool)
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            try
            {
                if (!source.Start(includeCursor))
                {
                    source.Dispose();
                    return null;
                }
                return source;
            }
            catch (Exception ex)
            {
                Log.Warn($"Starting the {source._description} failed: {ex.Message}", ex);
                source.Dispose();
                return null;
            }
        }

        private bool Start(bool includeCursor)
        {
            lock (_sync)
            {
                CreateD3D11Device(out _device, out _context);
                _winrtDevice = CreateID3DDeviceFromD3D11Device(_device);
                _request = new CaptureRequest(() => _item = _createItem(), _getMonitor, _description);
                // Two buffers: one is read while the next arrives
                StartCapture(_request, _winrtDevice, 2);
                if (_request.Session == null || _item == null)
                {
                    return false;
                }
                _request.Session.IsCursorCaptureEnabled = includeCursor;
                _poolSize = _item.Size;
                _size = new NativeSize(_poolSize.Width, _poolSize.Height);
                _item.Closed += (item, args) => OnClosed();
                _request.FramePool.FrameArrived += (pool, args) => OnFrameArrived();
                Log.Info($"Started the {_description}: {_size.Width}x{_size.Height}, HDR {_request.IsHdr}.");
            }
            // The first frame can arrive before the handler was attached, and Windows sends the next one only when something changes
            OnFrameArrived();
            return true;
        }

        /// <summary>
        /// The size of the picture in pixels, it changes with the size of the window
        /// </summary>
        public NativeSize Size
        {
            get
            {
                lock (_sync)
                {
                    return _size;
                }
            }
        }

        /// <summary>
        /// True when the source is on an HDR monitor: the picture is tone mapped
        /// </summary>
        public bool IsHdr => _request?.IsHdr == true;

        /// <summary>
        /// The mouse cursor is in the picture
        /// </summary>
        public bool IncludeCursor
        {
            get => _request?.Session?.IsCursorCaptureEnabled == true;
            set
            {
                lock (_sync)
                {
                    if (_request?.Session != null)
                    {
                        _request.Session.IsCursorCaptureEnabled = value;
                    }
                }
            }
        }

        /// <summary>
        /// A new picture is ready, raised on a thread of the thread pool. Windows only sends a frame when something changed.
        /// </summary>
        public event EventHandler FrameArrived;

        /// <summary>
        /// The window closed (or the monitor went away): no more frames, raised on a thread of the thread pool
        /// </summary>
        public event EventHandler Closed;

        /// <inheritdoc />
        public LiveFrame SharedFrame
        {
            get
            {
                lock (_sync)
                {
                    return _hasFrame ? new LiveFrame(_sharedHandle, _size, _sharedVersion) : new LiveFrame(IntPtr.Zero, NativeSize.Empty, _sharedVersion);
                }
            }
        }

        private void OnClosed()
        {
            Log.Info($"The {_description} ended, its window or monitor is gone.");
            Closed?.Invoke(this, EventArgs.Empty);
        }

        private void OnFrameArrived()
        {
            bool arrived;
            lock (_sync)
            {
                if (_disposed || _request?.FramePool == null)
                {
                    return;
                }
                using var frame = _request.FramePool.TryGetNextFrame();
                if (frame == null)
                {
                    return;
                }
                var contentSize = frame.ContentSize;
                if (contentSize.Width <= 0 || contentSize.Height <= 0)
                {
                    return;
                }
                if (contentSize.Width != _poolSize.Width || contentSize.Height != _poolSize.Height)
                {
                    // The window changed its size: the next frames have the new size, this one doesn't fit
                    _poolSize = contentSize;
                    _request.FramePool.Recreate(_winrtDevice, _request.IsHdr ? DirectXPixelFormat.R16G16B16A16Float : DirectXPixelFormat.B8G8R8A8UIntNormalized, 2, contentSize);
                    return;
                }
                arrived = CopyFrame(frame);
            }
            if (arrived)
            {
                FrameArrived?.Invoke(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// Copy (and tone map) the frame into the shared texture, under _sync
        /// </summary>
        private bool CopyFrame(Direct3D11CaptureFrame frame)
        {
            var texture = CreateTexture2DFromID3DSurface(frame.Surface);
            if (texture == null)
            {
                return false;
            }
            try
            {
                texture.GetDesc(out D3D11_TEXTURE2D_DESC desc);
                int width = desc.Width;
                int height = desc.Height;
                var content = ContentArea(width, height);
                EnsureSharedTexture(content.Width, content.Height);
                var picture = texture;
                if (_request.IsHdr)
                {
                    ToneMap(texture, width, height);
                    picture = _sdrTexture;
                }
                if (content.Width == width && content.Height == height)
                {
                    _context.CopyResource(_sharedTexture, picture);
                }
                else
                {
                    var box = new D3D11_BOX((uint)content.Left, (uint)content.Top, (uint)content.Right, (uint)content.Bottom);
                    _context.CopySubresourceRegion(_sharedTexture, 0, 0, 0, 0, picture, 0, ref box);
                }
                SharedFrameInterop.Flush(_context);
                _hasFrame = true;
                return true;
            }
            catch (COMException ex)
            {
                Log.Warn($"Copying a frame of the {_description} failed: {ex.Message}");
                return false;
            }
            finally
            {
                Marshal.ReleaseComObject(texture);
            }
        }

        /// <summary>
        /// The part of the frame which is shown: all of it, or the content of the window without title bar and frame
        /// </summary>
        private Rectangle ContentArea(int width, int height)
        {
            var all = new Rectangle(0, 0, width, height);
            if (_contentOf == IntPtr.Zero)
            {
                return all;
            }
            // The capture of a top-level window covers its visible frame (the extended frame bounds)
            var info = WindowInfo.Create();
            if (!User32Api.GetWindowInfo(_contentOf, ref info) || !TryGetExtendedFrameBounds(_contentOf, out var frame))
            {
                return all;
            }
            var client = info.ClientBounds;
            var content = new Rectangle(client.X - frame.X, client.Y - frame.Y, client.Width, client.Height);
            content.Intersect(all);
            return content.Width > 0 && content.Height > 0 ? content : all;
        }

        private void EnsureSharedTexture(int width, int height)
        {
            if (_sharedTexture != null && _size.Width == width && _size.Height == height)
            {
                return;
            }
            ReleaseShared();
            _sharedTexture = SharedFrameInterop.CreateSharedTexture(_device, width, height, out _sharedHandle);
            _size = new NativeSize(width, height);
            _sharedVersion++;
        }

        /// <summary>
        /// The target of the tone mapper in the size of the whole frame
        /// </summary>
        private void EnsureSdrTexture(int width, int height)
        {
            if (_sdrTexture != null)
            {
                _sdrTexture.GetDesc(out D3D11_TEXTURE2D_DESC desc);
                if (desc.Width == width && desc.Height == height)
                {
                    return;
                }
                Marshal.ReleaseComObject(_sdrTexture);
                _sdrTexture = null;
            }
            _sdrTexture = HdrToneMapper.CreateSdrTarget(_device, width, height);
        }

        /// <summary>
        /// Tone map the HDR frame into _sdrTexture; the brightness is measured every HdrMeasureInterval, the white level eased every frame
        /// </summary>
        private void ToneMap(ID3D11Texture2D hdrTexture, int width, int height)
        {
            var area = new Rectangle(0, 0, width, height);
            if (!_sinceMeasure.IsRunning || _sinceMeasure.Elapsed >= HdrMeasureInterval)
            {
                var (peakInNits, highlightShare) = HdrContent.Measure(hdrTexture, _device, _context, _request.SdrWhiteLevelInNits, area);
                _peakInNits = peakInNits;
                _measuredWhiteLevel = HdrContent.WhiteLevelInNits(_request.SdrWhiteLevelInNits, _request.DisplayPeakInNits, peakInNits, highlightShare);
                _sinceMeasure.Restart();
            }
            float whiteLevel = _whiteLevel.Next(_measuredWhiteLevel, _sinceFrame.IsRunning ? _sinceFrame.Elapsed : TimeSpan.Zero);
            _sinceFrame.Restart();
            _toneMapper ??= new HdrToneMapper(_device);
            EnsureSdrTexture(width, height);
            _toneMapper.ToneMapInto(hdrTexture, _sdrTexture, whiteLevel, _peakInNits, area);
        }

        /// <summary>
        /// The newest picture as a bitmap, e.g. to capture what is shown
        /// </summary>
        /// <returns>Bitmap (32bpp ARGB), null before the first frame</returns>
        public async Task<Bitmap> GetFrameAsync(CancellationToken cancellationToken = default)
        {
            // The Direct3D objects are bound to the MTA
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            cancellationToken.ThrowIfCancellationRequested();
            lock (_sync)
            {
                if (_disposed || !_hasFrame || _sharedTexture == null)
                {
                    return null;
                }
                return TransformTextureToBitmap(_sharedTexture, _device, _context);
            }
        }

        private void ReleaseTextures()
        {
            ReleaseShared();
            if (_sdrTexture != null)
            {
                Marshal.ReleaseComObject(_sdrTexture);
                _sdrTexture = null;
            }
        }

        private void ReleaseShared()
        {
            if (_sharedTexture != null)
            {
                Marshal.ReleaseComObject(_sharedTexture);
                _sharedTexture = null;
                _sharedHandle = IntPtr.Zero;
            }
            _hasFrame = false;
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed)
                {
                    return;
                }
                _disposed = true;
                _request?.Session?.Dispose();
                _request?.FramePool?.Dispose();
                if (_request != null)
                {
                    _request.Session = null;
                    _request.FramePool = null;
                }
                ReleaseTextures();
                _toneMapper?.Dispose();
                _toneMapper = null;
                (_winrtDevice as IDisposable)?.Dispose();
                _winrtDevice = null;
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
            }
        }
    }
}
