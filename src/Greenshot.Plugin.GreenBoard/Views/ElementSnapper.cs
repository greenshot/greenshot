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
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Automation;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Desktop;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using log4net;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The parts of the application under GreenBoard which UI Automation knows (buttons, fields, paragraphs of a browser page), to snap
/// shapes, arrows and the spotlight to them. The element trees are read in the background, a lookup only uses what is read already:
/// the first lookup over a window finds nothing, the next ones do. The trees are read again after a while, the applications live on.
/// </summary>
internal sealed class ElementSnapper : IDisposable
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(ElementSnapper));
    // Small enough for a button or a check box
    private const int MinimumAreaSize = 12;
    // Deeper than the capture window, the snapping wants the small parts
    private const int MaximumAreaDepth = 12;
    private static readonly TimeSpan MaximumAge = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan FollowInterval = TimeSpan.FromMilliseconds(16);
    private static readonly TimeSpan FollowIdleInterval = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan FollowIdleDelay = TimeSpan.FromSeconds(10);

    private readonly Func<IntPtr> _ownWindow;
    private readonly Dictionary<IntPtr, (UiAutomationArea Root, Stopwatch Age)> _trees = new();
    private readonly CancellationTokenSource _cancellation = new();
    private IntPtr _reading;
    // Follows the parts drawings were snapped to, made with the first one
    private UiAutomationTracker _tracker;

    /// <param name="ownWindow">GreenBoard's window: the windows below it are the applications</param>
    public ElementSnapper(Func<IntPtr> ownWindow)
    {
        _ownWindow = ownWindow;
    }

    /// <summary>
    /// The areas at the point, the deepest first, the window itself last; empty while nothing is read yet
    /// </summary>
    /// <param name="screenPoint">in pixels of the screen</param>
    public IReadOnlyList<UiAutomationArea> AreasAt(NativePoint screenPoint)
    {
        var window = WindowBelowAt(screenPoint);
        if (window == IntPtr.Zero)
        {
            return Array.Empty<UiAutomationArea>();
        }
        if (!_trees.TryGetValue(window, out var tree) || tree.Age.Elapsed > MaximumAge)
        {
            _ = ReadAsync(window);
        }
        return tree.Root?.GetAreasAt(screenPoint) ?? (IReadOnlyList<UiAutomationArea>)Array.Empty<UiAutomationArea>();
    }

    /// <summary>
    /// The area at the point, <paramref name="level"/> 0 the deepest, every level up the area around it (not the window itself)
    /// </summary>
    /// <returns>null when there is none</returns>
    public NativeRect? BoundsAt(NativePoint screenPoint, int level) => AreaAt(screenPoint, level, out _)?.Bounds;

    /// <summary>
    /// Follow the area at the point (see <see cref="BoundsAt"/>) while it moves: the content of its window scrolls, the window moves
    /// </summary>
    /// <returns>IObservable with the bounds as they change (on a background thread), null when there is no area</returns>
    /// <param name="screenPoint">NativePoint</param>
    /// <param name="level">see <see cref="BoundsAt"/></param>
    /// <param name="bounds">where the area was when it was read, the drawing was made there</param>
    public IObservable<UiAutomationTrackedBounds> Follow(NativePoint screenPoint, int level, out NativeRect bounds)
    {
        var area = AreaAt(screenPoint, level, out var window);
        bounds = area?.Bounds ?? NativeRect.Empty;
        if (area == null)
        {
            return null;
        }
        // Faster than the defaults (33 ms, 250 ms after 3 s without a change): the drawing should stay on the part while it scrolls,
        // also on the first scroll after a pause. A few drawings cost one request per tick each.
        _tracker ??= new UiAutomationTracker(FollowInterval, FollowIdleInterval, FollowIdleDelay);
        return _tracker.Track(window, area);
    }

    private UiAutomationArea AreaAt(NativePoint screenPoint, int level, out IntPtr window)
    {
        window = WindowBelowAt(screenPoint);
        var areas = AreasAt(screenPoint);
        // The last one is the window, a shape around the whole window isn't what snapping is for
        var candidates = new List<UiAutomationArea>();
        for (int i = 0; i < areas.Count - 1; i++)
        {
            var bounds = areas[i].Bounds;
            if (!bounds.IsEmpty && (candidates.Count == 0 || candidates[candidates.Count - 1].Bounds != bounds))
            {
                candidates.Add(areas[i]);
            }
        }
        if (candidates.Count == 0)
        {
            return null;
        }
        return candidates[Math.Max(0, Math.Min(level, candidates.Count - 1))];
    }

    /// <summary>
    /// Read again from now on, e.g. after the mode changed and the applications got clicks
    /// </summary>
    public void Forget() => _trees.Clear();

    private async Task ReadAsync(IntPtr window)
    {
        if (_reading != IntPtr.Zero)
        {
            return;
        }
        _reading = window;
        try
        {
            var root = await UiAutomationAreas.FindAreasAsync(window, MaximumAreaDepth, MinimumAreaSize, cancellationToken: _cancellation.Token);
            _trees[window] = (root, Stopwatch.StartNew());
        }
        catch (OperationCanceledException)
        {
            // Closed
        }
        catch (Exception ex)
        {
            // Not every application supports UI Automation, it gets no snapping
            Log.Debug($"Couldn't read the elements of window {window}", ex);
            _trees[window] = (null, Stopwatch.StartNew());
        }
        finally
        {
            _reading = IntPtr.Zero;
        }
    }

    /// <summary>
    /// The first visible top level window below GreenBoard which covers the point: the application the user sees there
    /// </summary>
    private IntPtr WindowBelowAt(NativePoint screenPoint)
    {
        var own = _ownWindow();
        if (own == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }
        for (var handle = User32Api.GetWindow(own, GetWindowCommands.GW_HWNDNEXT); handle != IntPtr.Zero;
             handle = User32Api.GetWindow(handle, GetWindowCommands.GW_HWNDNEXT))
        {
            if (!User32Api.IsWindowVisible(handle))
            {
                continue;
            }
            var window = InteropWindowFactory.CreateFor(handle);
            if (!window.IsVisible() || window.IsMinimized())
            {
                continue;
            }
            var info = window.GetInfo();
            // Windows which let the clicks through (other overlays) aren't what the user points at
            if ((info.ExtendedStyle & ExtendedWindowStyleFlags.WS_EX_TRANSPARENT) != 0)
            {
                continue;
            }
            if (info.Bounds.Contains(screenPoint))
            {
                return handle;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        _cancellation.Dispose();
        _tracker?.Dispose();
        _tracker = null;
    }
}
