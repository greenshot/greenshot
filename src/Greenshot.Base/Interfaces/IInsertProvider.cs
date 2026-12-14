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
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// Something a plugin offers to insert, e.g. a QR code, for parts like GreenBoard which don't know the plugin. The provider
    /// asks for what it needs itself (in a window of its own) and gives back a picture which is drawn again at every size.
    /// Plugins register it with IPluginServices.AddService / AddServices, a provider which isn't available isn't registered.
    /// On the UI thread.
    /// </summary>
    public interface IInsertProvider
    {
        /// <summary>
        /// The name shown to the user, in the current language, e.g. "QR / Barcode"
        /// </summary>
        string Name { get; }

        /// <summary>
        /// One or two characters for a button or menu entry, e.g. "▦"
        /// </summary>
        string Symbol { get; }

        /// <summary>
        /// Ask the user what to insert
        /// </summary>
        /// <param name="owner">the window the questions belong to and stay above (e.g. a window which is always on top), null for none</param>
        /// <param name="cancellationToken">CancellationToken</param>
        /// <returns>what to insert, null when the user cancelled</returns>
        Task<InsertContent> CreateAsync(Window owner, CancellationToken cancellationToken = default);
    }

    /// <summary>
    /// What an <see cref="IInsertProvider"/> gives to insert: a picture which is drawn for the size it is shown at, so it stays sharp
    /// </summary>
    public sealed class InsertContent
    {
        private readonly Func<int, BitmapSource> _render;

        /// <param name="name">what it is, for screen readers and tooltips, e.g. the link of a QR code</param>
        /// <param name="aspectRatio">width / height</param>
        /// <param name="render">draws it with the given width in pixels, returns a frozen BitmapSource or null</param>
        public InsertContent(string name, double aspectRatio, Func<int, BitmapSource> render)
        {
            if (double.IsNaN(aspectRatio) || aspectRatio <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(aspectRatio));
            }
            Name = name ?? string.Empty;
            AspectRatio = aspectRatio;
            _render = render ?? throw new ArgumentNullException(nameof(render));
        }

        /// <summary>
        /// What it is, for screen readers and tooltips
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Width / height
        /// </summary>
        public double AspectRatio { get; }

        /// <summary>
        /// The picture with the given width in pixels (the height follows the aspect ratio)
        /// </summary>
        /// <returns>frozen BitmapSource, null when it can't be drawn</returns>
        public BitmapSource Render(int width) => width <= 0 ? null : _render(width);
    }
}
