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
using System.Windows.Interop;
using System.Windows.Media;
using log4net;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// The graphics card for a window which needs it to be smooth (e.g. dragging over a large image), while Greenshot otherwise draws
    /// without it (HardwareRendering off, see GreenshotApplication). Direct3D is only switched on while such a window is open: WPF frees
    /// its device about half a minute after the process is back to software, as long as the process started in software.
    /// On the UI thread.
    /// </summary>
    public static class HardwareRendering
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(HardwareRendering));
        private static int _users;
        private static bool _switched;

        /// <summary>
        /// Use the graphics card until the result is disposed; call it before the window is created
        /// </summary>
        public static IDisposable Use()
        {
            if (_users++ == 0 && RenderOptions.ProcessRenderMode == RenderMode.SoftwareOnly)
            {
                Log.Info("A window needs the graphics card, hardware rendering is on while it is open.");
                RenderOptions.ProcessRenderMode = RenderMode.Default;
                _switched = true;
            }

            return new Release();
        }

        private sealed class Release : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                if (--_users == 0 && _switched)
                {
                    _switched = false;
                    RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                    Log.Info("Hardware rendering is off again.");
                }
            }
        }
    }
}
