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


using System.Collections.Generic;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// The stamps of the stamps library, for other parts than the editor (e.g. GreenBoard). The Stamps plugin offers it, when it
    /// isn't there (no plugin, not a beta tester) there are no stamps. On the UI thread.
    /// </summary>
    public interface IStampProvider
    {
        /// <summary>
        /// The stamps as they are now
        /// </summary>
        IReadOnlyList<StampInfo> GetStamps();

        /// <summary>
        /// The image of the stamp, at most <paramref name="maxSize"/> pixels wide and high (it isn't enlarged)
        /// </summary>
        /// <param name="key">StampInfo.Key</param>
        /// <param name="maxSize">the side of the square it fits into, in pixels</param>
        /// <returns>frozen BitmapSource, null when the stamp is gone or can't be read</returns>
        BitmapSource CreateImage(string key, int maxSize);

        /// <summary>
        /// Show the stamps in a window of their own, to add, name, tag, move and delete them (without the editor). One window at a time.
        /// </summary>
        /// <param name="owner">the window it belongs to and stays above (e.g. a window which is always on top), null for none</param>
        void ShowManager(Window owner);
    }

    /// <summary>
    /// A stamp of the stamps library
    /// </summary>
    public sealed class StampInfo
    {
        public StampInfo(string key, string name, string category)
        {
            Key = key;
            Name = name;
            Category = category ?? string.Empty;
        }

        /// <summary>
        /// The stamp in the library: its path in the stamps folder, with /
        /// </summary>
        public string Key { get; }

        /// <summary>
        /// The name shown to the user
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The category (sub folder, with /), empty for none
        /// </summary>
        public string Category { get; }

        public override string ToString() => Name;
    }
}
