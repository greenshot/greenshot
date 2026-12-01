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

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// Hides the mouse cursor of the whole desktop, also over other applications (the laser pointer in the pointer mode, where the
/// mouse is over the applications below GreenBoard). The Magnification API does this (MagShowSystemCursor), see
/// https://learn.microsoft.com/windows/win32/api/magnification/nf-magnification-magshowsystemcursor
/// The cursor comes back with <see cref="Show"/>, and when Greenshot exits.
/// TODO: move to Dapplo.Windows (no Magnification API there yet), Greenshot then only uses it.
/// </summary>
internal static class SystemCursor
{
    private static bool _initialized;
    private static bool _hidden;

    public static void Hide()
    {
        if (_hidden)
        {
            return;
        }
        if (!_initialized)
        {
            _initialized = NativeMethods.MagInitialize();
            if (!_initialized)
            {
                return;
            }
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Show();
            AppDomain.CurrentDomain.UnhandledException += (_, _) => Show();
        }
        _hidden = NativeMethods.MagShowSystemCursor(false);
    }

    public static void Show()
    {
        if (!_hidden)
        {
            return;
        }
        _hidden = false;
        NativeMethods.MagShowSystemCursor(true);
    }

    private static class NativeMethods
    {
        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagInitialize();

        [DllImport("Magnification.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool MagShowSystemCursor([MarshalAs(UnmanagedType.Bool)] bool showCursor);
    }
}
