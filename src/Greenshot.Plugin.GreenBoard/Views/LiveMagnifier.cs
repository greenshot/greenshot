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
using System.Threading.Tasks;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.DesktopWindowsManager;
using Dapplo.Windows.Magnification.Enums;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using Greenshot.Base.Threading;
using log4net;
using DapploLiveMagnifier = Dapplo.Windows.Magnification.LiveMagnifier;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The live zoom (ZoomIt's LiveZoom, Ctrl+4): the Windows magnifier shows the monitor enlarged while the applications keep running.
/// Like ZoomIt it is a click-through window right below GreenBoard with a magnifier control (Dapplo's LiveMagnifier), which leaves
/// GreenBoard (and its bar) out of what it enlarges, so the drawings aren't enlarged twice. Screen shares and recordings see it, like the drawings.
/// This runs it on its own thread and paints one picture per frame of the screen.
/// </summary>
internal sealed class LiveMagnifier : IDisposable
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(LiveMagnifier));

    // Its own thread: the magnifier paints the whole monitor for every picture, on GreenBoard's thread that held up the drawing,
    // the laser and the mouse (they stuttered)
    private static readonly IStaWorker Worker = StaWorkers.Get("GreenBoard live zoom");
    private readonly object _lock = new();
    private DapploLiveMagnifier _magnifier;
    private SynchronizationContext _context;
    // What GreenBoard wants shown, taken over by the magnifier thread before each picture
    private NativeRect _wantedSource = NativeRect.Empty;
    private double _wantedZoom = 1;
    private bool _wantedCursor;
    // What the magnifier shows (only used on the magnifier thread)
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
            magnifier._magnifier = DapploLiveMagnifier.Start(monitor, below, excluded);
            if (magnifier._magnifier == null)
            {
                Log.Warn("The live zoom can't start: Windows has no magnifier, or its window can't be created");
                return false;
            }
            magnifier._context = SynchronizationContext.Current;
            magnifier.Paint();
            return true;
        });
        return created ? magnifier : null;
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
        var handle = _magnifier.MagnifierHandle;
        if (cursor != _cursor)
        {
            // TODO: Dapplo.Windows' LiveMagnifier only takes the magnifier styles at the start
            _cursor = cursor;
            var magnifiedCursor = (WindowStyleFlags)(int)MagnifierStyles.ShowMagnifiedCursor;
            var style = (WindowStyleFlags)User32Api.GetWindowLongWrapper(handle, WindowLongIndex.GWL_STYLE);
            var changed = cursor ? style | magnifiedCursor : style & ~magnifiedCursor;
            User32Api.SetWindowLongWrapper(handle, WindowLongIndex.GWL_STYLE, new IntPtr((long)changed));
        }
        if (source.IsEmpty)
        {
            _magnifier.Refresh();
        }
        else
        {
            _magnifier.Show(source, zoom);
        }
        // Paint now: the next picture is posted to this thread, with a posted message waiting Windows never sends WM_PAINT
        // TODO: Dapplo.Windows' LiveMagnifier.Refresh only invalidates, and User32Api has no UpdateWindow
        UpdateWindow(handle);
        // The next picture after the next frame of the screen, the other messages of the thread in between
        DwmApi.DwmFlush();
        _context.Post(_ => Paint(), null);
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
            // On its own thread: the windows are destroyed and it waits until they are gone from the screen
            _magnifier.Dispose();
        });
    }

    public void Dispose()
    {
        _ = StopAsync();
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateWindow(IntPtr hwnd);
}
