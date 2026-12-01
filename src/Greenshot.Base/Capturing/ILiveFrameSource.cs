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
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Windows.Common.Structs;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// A live picture which stays on the graphics card, shown by <see cref="Wpf.LiveCaptureImage"/>: a window or a monitor
    /// (<see cref="LiveCaptureSource"/>) or a camera, a capture card or a document camera (<see cref="CaptureDeviceSource"/>).
    /// </summary>
    public interface ILiveFrameSource : IDisposable
    {
        /// <summary>
        /// The size of the picture in pixels, it can change while the source runs
        /// </summary>
        NativeSize Size { get; }

        /// <summary>
        /// A new picture is ready, raised on a thread of the thread pool
        /// </summary>
        event EventHandler FrameArrived;

        /// <summary>
        /// The source ended (a window closed, a monitor or a device went away): no more frames, raised on a thread of the thread pool
        /// </summary>
        event EventHandler Closed;

        /// <summary>
        /// The texture with the newest picture, shared with other Direct3D devices: an 8-bit B8G8R8A8 texture which can be opened by its handle.
        /// The version changes when the source creates a new texture, e.g. after a size change. The handle is zero before the first frame.
        /// </summary>
        LiveFrame SharedFrame { get; }

        /// <summary>
        /// The newest picture as a bitmap, e.g. to capture what is shown
        /// </summary>
        /// <returns>Bitmap (32bpp ARGB), null before the first frame</returns>
        Task<Bitmap> GetFrameAsync(CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// The shared texture of an <see cref="ILiveFrameSource"/>
    /// </summary>
    public readonly struct LiveFrame
    {
        public LiveFrame(IntPtr sharedHandle, NativeSize size, int version)
        {
            SharedHandle = sharedHandle;
            Size = size;
            Version = version;
        }

        /// <summary>
        /// The shared handle of the texture (IDXGIResource.GetSharedHandle), zero when there is no picture yet
        /// </summary>
        public IntPtr SharedHandle { get; }

        /// <summary>
        /// The size of the texture in pixels
        /// </summary>
        public NativeSize Size { get; }

        /// <summary>
        /// A new version means a new texture: open it again
        /// </summary>
        public int Version { get; }
    }
}
