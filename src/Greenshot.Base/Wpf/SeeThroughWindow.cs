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
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.DesktopWindowsManager;
using Dapplo.Windows.Gdi32.SafeHandles;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using log4net;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// Makes a WPF window see-through where it draws nothing, while WPF keeps rendering it with the graphics card: the window is not a
    /// layered window (no AllowsTransparency, which makes WPF render in software and copy every frame), DWM composes its alpha instead
    /// ("blur behind" on an empty region: Windows 8 and newer don't blur, they only blend). Used by the capture window on the live screen,
    /// and by plugins which draw over the screen (e.g. annotations or a pointer).
    /// The window gets every click, also where it is transparent, until <see cref="IsClickThrough"/> lets them through to the windows below,
    /// see docs/vNext/live-capture-for-plugins.md.
    /// On the UI thread, after the window has its handle (SourceInitialized).
    /// </summary>
    public sealed class SeeThroughWindow : IDisposable
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(SeeThroughWindow));
        private readonly IntPtr _handle;
        private SafeRegionHandle _transparentRegion;
        private bool _takesNoFocus;
        private bool _isClickThrough;

        private SeeThroughWindow(IntPtr handle)
        {
            _handle = handle;
        }

        /// <summary>
        /// Make the window see-through
        /// </summary>
        /// <param name="window">The window, its handle must exist</param>
        /// <param name="excludeFromCapture">true: Windows leaves the window out of every capture of the screen (also Greenshot's own, a screen
        /// share or a recording), so it never has to be hidden for a capture. false: it is in every capture, e.g. drawings which the audience
        /// of a screen share has to see.</param>
        /// <returns>SeeThroughWindow, dispose it when the window closed</returns>
        public static SeeThroughWindow Apply(Window window, bool excludeFromCapture)
        {
            if (window == null)
            {
                throw new ArgumentNullException(nameof(window));
            }
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                throw new InvalidOperationException("The window has no handle yet, apply it in or after SourceInitialized.");
            }
            var seeThrough = new SeeThroughWindow(handle);
            if (excludeFromCapture && !User32Api.SetWindowDisplayAffinity(handle, WindowDisplayAffinity.ExcludeFromCapture))
            {
                Log.Warn("Couldn't leave the see-through window out of the capture of the screen, it may show in a capture.");
            }

            // WPF renders with alpha, DWM uses it for a window with "blur behind" on an empty region
            var hwndSource = HwndSource.FromHwnd(handle);
            if (hwndSource?.CompositionTarget != null)
            {
                hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
            }
            seeThrough._transparentRegion = SafeRegionHandle.CreateRectRgn(0, 0, -1, -1);
            var blurBehind = new DwmBlurBehind
            {
                Enable = true,
                BlurRegion = seeThrough._transparentRegion.DangerousGetHandle()
            };
            var result = DwmApi.DwmEnableBlurBehindWindow(handle, ref blurBehind);
            if (result.Failed())
            {
                Log.Warn($"Couldn't make the window see-through: {result}");
            }
            return seeThrough;
        }

        /// <summary>
        /// True: the window doesn't take the focus from the application below when it is clicked (WS_EX_NOACTIVATE),
        /// its keys then come from a keyboard hook
        /// </summary>
        public bool TakesNoFocus
        {
            get => _takesNoFocus;
            set
            {
                _takesNoFocus = value;
                var exStyle = (ExtendedWindowStyleFlags)User32Api.GetWindowLongWrapper(_handle, WindowLongIndex.GWL_EXSTYLE);
                exStyle = value ? exStyle | ExtendedWindowStyleFlags.WS_EX_NOACTIVATE : exStyle & ~ExtendedWindowStyleFlags.WS_EX_NOACTIVATE;
                User32Api.SetWindowLongWrapper(_handle, WindowLongIndex.GWL_EXSTYLE, new IntPtr((uint)exStyle));
            }
        }

        /// <summary>
        /// True: the clicks go through the window to the windows below it, also of other applications (WS_EX_LAYERED | WS_EX_TRANSPARENT,
        /// with the layered alpha at 255 so the window stays as it is), e.g. a pointer or drawings which stay while the user works in the
        /// application below. False: the window gets the clicks again, e.g. to draw.
        /// </summary>
        public bool IsClickThrough
        {
            get => _isClickThrough;
            set
            {
                if (_isClickThrough == value)
                {
                    return;
                }
                if (!WindowStyleExtensions.SetClickThrough(_handle, value))
                {
                    Log.Warn($"Couldn't {(value ? "let the clicks through" : "take the clicks again in")} the see-through window.");
                    return;
                }
                _isClickThrough = value;
            }
        }

        public void Dispose()
        {
            _transparentRegion?.Dispose();
            _transparentRegion = null;
        }
    }
}
