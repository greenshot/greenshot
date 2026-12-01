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
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;
using Greenshot.Base.Interfaces;
using Greenshot.Plugin.Stamps.Views;

namespace Greenshot.Plugin.Stamps.Library;

/// <summary>
/// The stamps library for other parts than the editor panel, see <see cref="IStampProvider"/>
/// </summary>
internal sealed class StampProvider : IStampProvider
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(StampProvider));
    private readonly Func<StampLibrary> _library;

    public StampProvider(Func<StampLibrary> library)
    {
        _library = library;
    }

    public IReadOnlyList<StampInfo> GetStamps() =>
        _library().Stamps.Select(stamp => new StampInfo(stamp.Key, stamp.Name, stamp.Category)).ToList();

    public void ShowManager(Window owner) => StampsWindow.Show(_library(), owner);

    public BitmapSource CreateImage(string key, int maxSize)
    {
        var stamp = _library().Stamps.FirstOrDefault(s => string.Equals(s.Key, key, StringComparison.OrdinalIgnoreCase));
        if (stamp == null)
        {
            return null;
        }
        try
        {
            return StampImages.CreateThumbnail(stamp, maxSize);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Can't read the stamp {stamp.FullPath}", ex);
            return null;
        }
    }
}
