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
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.DesktopWindowsManager;
using Dapplo.Windows.Gdi32.SafeHandles;
using Dapplo.Windows.Messages.Enums;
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
        private HwndSource _hwndSource;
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
            if (hwndSource != null)
            {
                // WPF removes WS_EX_LAYERED from a window which it renders with the graphics card, click-through needs it
                seeThrough._hwndSource = hwndSource;
                hwndSource.AddHook(seeThrough.KeepLayeredWhenClickThrough);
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
        /// WPF's HwndTarget removes WS_EX_LAYERED in WM_STYLECHANGING from a window which it renders with the graphics card (no
        /// AllowsTransparency). Windows only lets clicks through a layered window, so keep it while the window is click-through and don't
        /// let WPF see the change. WPF keeps rendering with the graphics card, DWM composes the window with the layered alpha at 255.
        /// The way to keep the style is from https://lindexi-blog.vercel.app/posts/WPF-制作支持点击穿透的高性能的透明背景异形窗口 (lindexi),
        /// WPF enforcing WS_EX_LAYERED is described in https://learn.microsoft.com/en-us/archive/blogs/dwayneneed/transparent-windows-in-wpf
        /// and done in HwndTarget: https://github.com/dotnet/wpf/blob/4d8df4924e8be3d2279e022346649e8f862166ab/src/Microsoft.DotNet.Wpf/src/PresentationCore/System/Windows/InterOp/HwndTarget.cs#L1144-L1170
        /// </summary>
        private IntPtr KeepLayeredWhenClickThrough(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (!_isClickThrough || msg != (int)WindowsMessages.WM_STYLECHANGING || wParam.ToInt64() != (int)WindowLongIndex.GWL_EXSTYLE)
            {
                return IntPtr.Zero;
            }
            var styleStruct = Marshal.PtrToStructure<StyleStruct>(lParam);
            styleStruct.StyleNew |= (uint)ExtendedWindowStyleFlags.WS_EX_LAYERED;
            Marshal.StructureToPtr(styleStruct, lParam, false);
            handled = true;
            return IntPtr.Zero;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StyleStruct
        {
            public uint StyleOld;
            public uint StyleNew;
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
        /// WPF removes WS_EX_LAYERED from a window which it renders with the graphics card, a hook keeps it while this is true.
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
                // Set first, the hook keeps WS_EX_LAYERED only while it is true
                _isClickThrough = value;
                if (!WindowStyleExtensions.SetClickThrough(_handle, value))
                {
                    Log.Warn($"Couldn't {(value ? "let the clicks through" : "take the clicks again in")} the see-through window.");
                    _isClickThrough = !value;
                }
            }
        }

        public void Dispose()
        {
            _hwndSource?.RemoveHook(KeepLayeredWhenClickThrough);
            _hwndSource = null;
            _transparentRegion?.Dispose();
            _transparentRegion = null;
        }
    }
}
