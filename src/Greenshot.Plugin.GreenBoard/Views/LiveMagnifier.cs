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
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Threading;
using System.Windows.Interop;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Kernel32;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using log4net;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The live zoom (ZoomIt's LiveZoom, Ctrl+4): the Windows magnifier shows the monitor enlarged while the applications keep running.
/// Like ZoomIt it is a click-through window right below GreenBoard with a magnifier control, which leaves GreenBoard (and its bar)
/// out of what it enlarges, so the drawings aren't enlarged twice. Screen shares and recordings see it, like the drawings.
/// See https://learn.microsoft.com/windows/win32/api/magnification/ and the magnifier in ZoomIt (PowerToys src/modules/ZoomIt).
/// TODO: Dapplo.Windows has no Magnification API, CreateWindowEx, InvalidateRect, UpdateWindow or DwmFlush yet; Greenshot then only uses them
/// (/mnt/project-files/dapplo/dapplo-windows-pinvoke-cleanup-prompt.md).
/// </summary>
internal sealed class LiveMagnifier : IDisposable
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LiveMagnifier));
    private const string MagnifierClass = "Magnifier";
    private const int MaxExcluded = 2;
    // MS_SHOWMAGNIFIEDCURSOR
    private const uint MagnifiedCursorStyle = 0x0001;

    // Its own thread: the magnifier paints the whole monitor for every picture, on GreenBoard's thread that held up the drawing,
    // the laser and the mouse (they stuttered)
    private static readonly IStaWorker Worker = StaWorkers.Get("GreenBoard live zoom");
    private readonly object _lock = new();
    private HwndSource _host;
    private IntPtr _magnifier;
    private SynchronizationContext _context;
    // What GreenBoard wants shown, taken over by the magnifier thread before each picture
    private NativeRect _wantedSource = NativeRect.Empty;
    private double _wantedZoom = 1;
    private bool _wantedCursor;
    // What the magnifier shows (only used on the magnifier thread)
    private NativeRect _source = NativeRect.Empty;
    private double _zoom;
    private bool _cursor;
    private bool _stopped;
    private Task _stopping;

    private LiveMagnifier()
    {
    }

    /// <summary>
    /// The magnifier over the monitor, right below <paramref name="below"/>
    /// </summary>
    /// <param name="monitor">The monitor in pixels</param>
    /// <param name="below">GreenBoard's window: the magnifier is placed right below it</param>
    /// <param name="excluded">The windows which the magnifier leaves out: GreenBoard and its bar</param>
    /// <returns>null when Windows has no magnifier for it</returns>
    public static async Task<LiveMagnifier> StartAsync(NativeRect monitor, IntPtr below, params IntPtr[] excluded)
    {
        var magnifier = new LiveMagnifier();
        bool created = await Worker.RunAsync(() =>
        {
            if (!magnifier.Create(monitor, below, excluded))
            {
                return false;
            }
            magnifier._context = SynchronizationContext.Current;
            magnifier.Paint();
            return true;
        });
        return created ? magnifier : null;
    }

    private bool Create(NativeRect monitor, IntPtr below, IntPtr[] excluded)
    {
        if (!MagnificationApi.Initialize())
        {
            return false;
        }
        try
        {
            _host = new HwndSource(new HwndSourceParameters("GreenBoard live zoom")
            {
                PositionX = monitor.X,
                PositionY = monitor.Y,
                Width = monitor.Width,
                Height = monitor.Height,
                WindowStyle = unchecked((int)(NativeMethods.WS_POPUP | NativeMethods.WS_CLIPCHILDREN)),
                // Not in the taskbar or Alt+Tab, never active, the clicks go through to the applications
                ExtendedWindowStyle = NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE
            });
            var handle = _host.Handle;
            // The magnifier needs a layered host, opaque
            var exStyle = (ExtendedWindowStyleFlags)User32Api.GetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE);
            User32Api.SetExtendedWindowStyle(handle, exStyle | ExtendedWindowStyleFlags.WS_EX_LAYERED);
            User32Api.SetLayeredWindowAttributes(handle, 0, 255, LayeredWindowAttributeFlags.Alpha);
            _magnifier = NativeMethods.CreateWindowEx(0, MagnifierClass, "GreenBoard magnifier", NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE,
                0, 0, monitor.Width, monitor.Height, handle, IntPtr.Zero, Kernel32Api.GetModuleHandle(null), IntPtr.Zero);
            if (_magnifier == IntPtr.Zero)
            {
                Log.WarnFormat("The magnifier window can't be created: {0}", Marshal.GetLastWin32Error());
                _host.Dispose();
                return false;
            }
            var left = excluded.Where(window => window != IntPtr.Zero).Take(MaxExcluded).ToArray();
            if (!MagnificationApi.MagSetWindowFilterList(_magnifier, MagnificationApi.MW_FILTERMODE_EXCLUDE, left.Length, left) && left.Length > 1)
            {
                // At least GreenBoard itself, the bar is out of every capture anyway
                MagnificationApi.MagSetWindowFilterList(_magnifier, MagnificationApi.MW_FILTERMODE_EXCLUDE, 1, left.Take(1).ToArray());
            }
            User32Api.SetWindowPos(handle, below, monitor.X, monitor.Y, monitor.Width, monitor.Height, WindowPos.SWP_NOACTIVATE | WindowPos.SWP_SHOWWINDOW);
            return true;
        }
        catch (Exception ex)
        {
            Log.Warn("The live zoom can't start", ex);
            _host?.Dispose();
            return false;
        }
    }

    /// <summary>
    /// Shows the source rectangle (pixels of the screen) enlarged by the zoom, from the next picture on
    /// </summary>
    public void Show(NativeRect source, double zoom)
    {
        lock (_lock)
        {
            _wantedSource = source;
            _wantedZoom = zoom;
        }
    }

    /// <summary>
    /// The mouse cursor in the enlarged picture (MS_SHOWMAGNIFIEDCURSOR), for a zoom of another monitor; on the same monitor the real
    /// cursor is where it points
    /// </summary>
    public void ShowCursor(bool show)
    {
        lock (_lock)
        {
            _wantedCursor = show;
        }
    }

    /// <summary>
    /// One picture per frame of the screen, on the magnifier thread: the magnifier doesn't repaint by itself. DwmFlush waits for
    /// the next frame, the messages of the thread are handled in between
    /// </summary>
    private void Paint()
    {
        if (_stopped)
        {
            return;
        }
        NativeRect source;
        double zoom;
        bool cursor;
        lock (_lock)
        {
            source = _wantedSource;
            zoom = _wantedZoom;
            cursor = _wantedCursor;
        }
        if (cursor != _cursor)
        {
            _cursor = cursor;
            var style = (WindowStyleFlags)User32Api.GetWindowLongWrapper(_magnifier, WindowLongIndex.GWL_STYLE);
            var changed = cursor ? style | (WindowStyleFlags)MagnifiedCursorStyle : style & ~(WindowStyleFlags)MagnifiedCursorStyle;
            User32Api.SetWindowLongWrapper(_magnifier, WindowLongIndex.GWL_STYLE, new IntPtr((long)changed));
        }
        if (zoom != _zoom)
        {
            _zoom = zoom;
            var transform = new MagnificationApi.MagTransform { M11 = (float)zoom, M22 = (float)zoom, M33 = 1 };
            MagnificationApi.MagSetWindowTransform(_magnifier, ref transform);
        }
        if (!source.IsEmpty && !source.Equals(_source))
        {
            _source = source;
            MagnificationApi.MagSetWindowSource(_magnifier, new NativeMethods.Rect { Left = source.Left, Top = source.Top, Right = source.Right, Bottom = source.Bottom });
        }
        NativeMethods.InvalidateRect(_magnifier, IntPtr.Zero, false);
        NativeMethods.UpdateWindow(_magnifier);
        // The next picture after the next frame of the screen, the other messages of the thread in between
        Flush();
        _context.Post(_ => Paint(), null);
    }

    private static void Flush()
    {
        try
        {
            NativeMethods.DwmFlush();
        }
        catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is COMException)
        {
            Log.Debug("DwmFlush failed", ex);
        }
    }

    /// <summary>
    /// Ends the live zoom; the task is done when the magnifier is gone from the screen, before the monitor is captured (the
    /// freeze of the live zoom)
    /// </summary>
    public Task StopAsync()
    {
        return _stopping ??= Worker.RunAsync(() =>
        {
            _stopped = true;
            // The magnifier control is a child, it goes with its host
            _host.Dispose();
            Flush();
        });
    }

    public void Dispose()
    {
        _ = StopAsync();
    }

    internal static class NativeMethods
    {
        public const uint WS_POPUP = 0x80000000;
        public const uint WS_CLIPCHILDREN = 0x02000000;
        public const uint WS_CHILD = 0x40000000;
        public const uint WS_VISIBLE = 0x10000000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        public static extern IntPtr CreateWindowEx(int exStyle, string className, string windowName, uint style, int x, int y, int width, int height,
            IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

        [DllImport("dwmapi.dll", PreserveSig = false)]
        public static extern void DwmFlush();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateWindow(IntPtr hwnd);
    }

    /// <summary>
    /// Magnification.dll, initialized once for the process (also for <see cref="SystemCursor"/>)
    /// </summary>
    internal static class MagnificationApi
    {
        public const int MW_FILTERMODE_EXCLUDE = 0;
        private static bool? _initialized;

        [StructLayout(LayoutKind.Sequential)]
        public struct MagTransform
        {
            public float M11, M12, M13, M21, M22, M23, M31, M32, M33;
        }

        /// <summary>
        /// MagInitialize, once; false when Windows has no magnifier
        /// </summary>
        public static bool Initialize()
        {
            if (_initialized == null)
            {
                try
                {
                    _initialized = MagInitialize();
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
                {
                    _initialized = false;
                }
            }
            return _initialized.Value;
        }

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MagInitialize();

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagShowSystemCursor([MarshalAs(UnmanagedType.Bool)] bool showCursor);

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagSetWindowSource(IntPtr hwnd, NativeMethods.Rect rect);

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagSetWindowTransform(IntPtr hwnd, ref MagTransform transform);

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagSetWindowFilterList(IntPtr hwnd, int filterMode, int count, IntPtr[] windows);
    }
}
