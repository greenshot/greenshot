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
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Dapplo.Windows.User32;
using Greenshot.Base.Capturing;
using Greenshot.Base.Native.DirectX;
using log4net;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// Shows an <see cref="ILiveFrameSource"/> (a window or monitor with <see cref="LiveCaptureSource"/>, a camera or capture card with
    /// <see cref="CaptureDeviceSource"/>): an Image whose source is a D3DImage on the shared texture of the source, so a frame
    /// goes from the source to the screen without a copy through the CPU. Zoom it like any element (RenderTransform, a Viewbox, a clip),
    /// WPF scales it on the graphics card. Draw on top of it with other elements, they are in the same window.
    /// Use it in a window which renders with the graphics card (<see cref="HardwareRendering.Use"/>), otherwise WPF copies every frame
    /// in software. On the UI thread; dispose it (or set CaptureSource to null) before the source is disposed.
    /// </summary>
    public sealed class LiveCaptureImage : Image, IDisposable
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(LiveCaptureImage));
        private readonly D3DImage _d3dImage = new D3DImage();
        private ILiveFrameSource _captureSource;
        private IntPtr _device9Ex;
        private IntPtr _surface;
        private int _surfaceVersion = -1;
        private int _presentPending;
        // A frame waits at most this long (ms) for the input to pause, about two frames at 30 fps
        private const long MaxWait = 66;
        private long _pendingSince;
        private int _forcedPending;
        private bool _disposed;

        public LiveCaptureImage()
        {
            Source = _d3dImage;
            Stretch = System.Windows.Media.Stretch.Uniform;
            _d3dImage.IsFrontBufferAvailableChanged += OnFrontBufferAvailableChanged;
        }

        /// <summary>
        /// The live picture which is shown, null for none
        /// </summary>
        public ILiveFrameSource CaptureSource
        {
            get => _captureSource;
            set
            {
                if (ReferenceEquals(_captureSource, value))
                {
                    return;
                }
                if (_captureSource != null)
                {
                    _captureSource.FrameArrived -= OnFrameArrived;
                }
                ReleaseSurface();
                _captureSource = value;
                if (_captureSource != null)
                {
                    _captureSource.FrameArrived += OnFrameArrived;
                    Present();
                }
            }
        }

        /// <summary>
        /// A frame arrived on a thread of the pool: show it on the UI thread, at most one waits (frames between are skipped).
        /// With the priority of input the mouse and pen messages which are waiting go first: drawing on a live picture stays smooth.
        /// But a pen sends its input without a pause, then the frame would wait as long as it draws: after <see cref="MaxWait"/>
        /// a frame goes ahead of the input.
        /// </summary>
        private void OnFrameArrived(object sender, EventArgs e)
        {
            long now = Environment.TickCount;
            if (Interlocked.Exchange(ref _presentPending, 1) == 1)
            {
                if (now - Interlocked.Read(ref _pendingSince) > MaxWait && Interlocked.Exchange(ref _forcedPending, 1) == 0)
                {
                    _ = Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(PresentPending));
                }
                return;
            }
            Interlocked.Exchange(ref _pendingSince, now);
            _ = Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(PresentPending));
        }

        /// <summary>
        /// The waiting frame, from either request: the other one finds nothing new and shows the same texture again
        /// </summary>
        private void PresentPending()
        {
            Interlocked.Exchange(ref _forcedPending, 0);
            Interlocked.Exchange(ref _presentPending, 0);
            Present();
        }

        private void Present()
        {
            if (_disposed || _captureSource == null || !_d3dImage.IsFrontBufferAvailable)
            {
                return;
            }
            var frame = _captureSource.SharedFrame;
            var sharedHandle = frame.SharedHandle;
            var size = frame.Size;
            var version = frame.Version;
            if (sharedHandle == IntPtr.Zero || size.Width <= 0 || size.Height <= 0)
            {
                return;
            }
            try
            {
                _d3dImage.Lock();
                try
                {
                    if (version != _surfaceVersion)
                    {
                        // A new texture (first frame or new size): open it on WPF's side
                        ReleaseSurfaceLocked();
                        if (_device9Ex == IntPtr.Zero)
                        {
                            _device9Ex = SharedFrameInterop.CreateDirect3D9ExDevice(User32Api.GetDesktopWindow());
                        }
                        _surface = SharedFrameInterop.OpenSharedSurface(_device9Ex, sharedHandle, size.Width, size.Height);
                        _surfaceVersion = version;
                        // Software fallback: also shown when WPF renders in software, then copied by WPF
                        _d3dImage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, _surface, true);
                    }
                    _d3dImage.AddDirtyRect(new Int32Rect(0, 0, _d3dImage.PixelWidth, _d3dImage.PixelHeight));
                }
                finally
                {
                    _d3dImage.Unlock();
                }
            }
            catch (Exception ex) when (ex is COMException or ArgumentException or InvalidOperationException)
            {
                Log.Warn($"Showing the live capture failed: {ex.Message}");
                ReleaseSurface();
            }
        }

        /// <summary>
        /// The device of WPF was lost (e.g. a remote session, the screen locked): the surface is opened again when it is back
        /// </summary>
        private void OnFrontBufferAvailableChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (_d3dImage.IsFrontBufferAvailable)
            {
                _surfaceVersion = -1;
                Present();
            }
        }

        private void ReleaseSurface()
        {
            if (_surface == IntPtr.Zero)
            {
                _surfaceVersion = -1;
                return;
            }
            _d3dImage.Lock();
            try
            {
                ReleaseSurfaceLocked();
            }
            finally
            {
                _d3dImage.Unlock();
            }
        }

        /// <summary>
        /// Release the surface, while the D3DImage is locked
        /// </summary>
        private void ReleaseSurfaceLocked()
        {
            _surfaceVersion = -1;
            if (_surface == IntPtr.Zero)
            {
                return;
            }
            _d3dImage.SetBackBuffer(D3DResourceType.IDirect3DSurface9, IntPtr.Zero);
            Marshal.Release(_surface);
            _surface = IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            CaptureSource = null;
            _disposed = true;
            _d3dImage.IsFrontBufferAvailableChanged -= OnFrontBufferAvailableChanged;
            if (_device9Ex != IntPtr.Zero)
            {
                Marshal.Release(_device9Ex);
                _device9Ex = IntPtr.Zero;
            }
        }
    }
}
