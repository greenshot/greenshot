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
using System.Windows.Interop;
using Dapplo.Windows.Common.Structs;
using log4net;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The live zoom (ZoomIt's LiveZoom, Ctrl+4): the Windows magnifier shows the monitor enlarged while the applications keep running.
/// Like ZoomIt it is a click-through window right below GreenBoard with a magnifier control, which leaves GreenBoard (and its bar)
/// out of what it enlarges, so the drawings aren't enlarged twice. Screen shares and recordings see it, like the drawings.
/// See https://learn.microsoft.com/windows/win32/api/magnification/ and the magnifier in ZoomIt (PowerToys src/modules/ZoomIt).
/// TODO: move the Magnification API and DwmFlush to Dapplo.Windows (it has neither yet), Greenshot then only uses them.
/// </summary>
internal sealed class LiveMagnifier : IDisposable
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LiveMagnifier));
    private const string MagnifierClass = "Magnifier";
    private const int MaxExcluded = 2;

    private readonly HwndSource _host;
    private readonly IntPtr _magnifier;
    private NativeRect _source = NativeRect.Empty;
    private double _zoom;

    private LiveMagnifier(HwndSource host, IntPtr magnifier)
    {
        _host = host;
        _magnifier = magnifier;
    }

    /// <summary>
    /// The magnifier over the monitor, right below <paramref name="below"/>
    /// </summary>
    /// <param name="monitor">The monitor in pixels</param>
    /// <param name="below">GreenBoard's window: the magnifier is placed right below it</param>
    /// <param name="excluded">The windows which the magnifier leaves out: GreenBoard and its bar</param>
    /// <returns>null when Windows has no magnifier for it</returns>
    public static LiveMagnifier Start(NativeRect monitor, IntPtr below, params IntPtr[] excluded)
    {
        if (!MagnificationApi.Initialize())
        {
            return null;
        }
        HwndSource host = null;
        try
        {
            host = new HwndSource(new HwndSourceParameters("GreenBoard live zoom")
            {
                PositionX = monitor.X,
                PositionY = monitor.Y,
                Width = monitor.Width,
                Height = monitor.Height,
                WindowStyle = unchecked((int)(NativeMethods.WS_POPUP | NativeMethods.WS_CLIPCHILDREN)),
                // Not in the taskbar or Alt+Tab, never active, the clicks go through to the applications
                ExtendedWindowStyle = NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE
            });
            var handle = host.Handle;
            // The magnifier needs a layered host, opaque
            int exStyle = NativeMethods.GetWindowLong(handle, NativeMethods.GWL_EXSTYLE);
            NativeMethods.SetWindowLong(handle, NativeMethods.GWL_EXSTYLE, exStyle | NativeMethods.WS_EX_LAYERED);
            NativeMethods.SetLayeredWindowAttributes(handle, 0, 255, NativeMethods.LWA_ALPHA);
            var magnifier = NativeMethods.CreateWindowEx(0, MagnifierClass, "GreenBoard magnifier", NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE,
                0, 0, monitor.Width, monitor.Height, handle, IntPtr.Zero, NativeMethods.GetModuleHandle(null), IntPtr.Zero);
            if (magnifier == IntPtr.Zero)
            {
                Log.WarnFormat("The magnifier window can't be created: {0}", Marshal.GetLastWin32Error());
                host.Dispose();
                return null;
            }
            var left = excluded.Where(window => window != IntPtr.Zero).Take(MaxExcluded).ToArray();
            if (!MagnificationApi.MagSetWindowFilterList(magnifier, MagnificationApi.MW_FILTERMODE_EXCLUDE, left.Length, left) && left.Length > 1)
            {
                // At least GreenBoard itself, the bar is out of every capture anyway
                MagnificationApi.MagSetWindowFilterList(magnifier, MagnificationApi.MW_FILTERMODE_EXCLUDE, 1, left.Take(1).ToArray());
            }
            NativeMethods.SetWindowPos(handle, below, monitor.X, monitor.Y, monitor.Width, monitor.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
            return new LiveMagnifier(host, magnifier);
        }
        catch (Exception ex)
        {
            Log.Warn("The live zoom can't start", ex);
            host?.Dispose();
            return null;
        }
    }

    /// <summary>
    /// Shows the source rectangle (pixels of the screen) enlarged by the zoom
    /// </summary>
    public void Show(NativeRect source, double zoom)
    {
        if (zoom != _zoom)
        {
            _zoom = zoom;
            var transform = new MagnificationApi.MagTransform { M11 = (float)zoom, M22 = (float)zoom, M33 = 1 };
            MagnificationApi.MagSetWindowTransform(_magnifier, ref transform);
        }
        if (!source.Equals(_source))
        {
            _source = source;
            MagnificationApi.MagSetWindowSource(_magnifier, new NativeMethods.Rect { Left = source.Left, Top = source.Top, Right = source.Right, Bottom = source.Bottom });
        }
        Refresh();
    }

    /// <summary>
    /// The magnifier shows what is on the monitor now; called every frame, the magnifier doesn't repaint by itself
    /// </summary>
    public void Refresh()
    {
        NativeMethods.InvalidateRect(_magnifier, IntPtr.Zero, false);
    }

    public void Dispose()
    {
        // The magnifier control is a child, it goes with its host
        _host.Dispose();
        // Gone from the screen before the caller captures it (the freeze of the live zoom)
        try
        {
            NativeMethods.DwmFlush();
        }
        catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is COMException)
        {
            Log.Debug("DwmFlush failed", ex);
        }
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
        public const int WS_EX_LAYERED = 0x00080000;
        public const int GWL_EXSTYLE = -20;
        public const uint LWA_ALPHA = 0x2;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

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

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint colorKey, byte alpha, uint flags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        [DllImport("dwmapi.dll", PreserveSig = false)]
        public static extern void DwmFlush();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, [MarshalAs(UnmanagedType.Bool)] bool erase);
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
