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
using System.Linq;
using System.Threading.Tasks;
using log4net;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// A camera, capture card or document camera, as Windows lists it (Media Foundation, a frame source group with a colour source)
    /// </summary>
    public sealed class CaptureDeviceInfo
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDeviceInfo));

        public CaptureDeviceInfo(string id, string name, IReadOnlyList<CaptureDeviceFormat> formats)
        {
            Id = id ?? string.Empty;
            Name = name ?? string.Empty;
            Formats = formats ?? Array.Empty<CaptureDeviceFormat>();
        }

        /// <summary>
        /// The id of the device (of its frame source group): stays the same while the device is plugged into the same port.
        /// Devices are remembered by it, their names aren't unique (two cameras of one type) and can't always be read correctly.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The name Windows shows, e.g. "UGREEN 25173"
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The formats Greenshot can use, once per size and frame rate, the largest first
        /// </summary>
        public IReadOnlyList<CaptureDeviceFormat> Formats { get; }

        public override string ToString() => Name;

        /// <summary>
        /// The capture devices which are connected now
        /// </summary>
        /// <returns>The devices, an empty list when there are none or Windows can't list them</returns>
        public static async Task<IReadOnlyList<CaptureDeviceInfo>> FindAllAsync()
        {
            var devices = new List<CaptureDeviceInfo>();
            try
            {
                var groups = await MediaFrameSourceGroup.FindAllAsync().AsTask().ConfigureAwait(false);
                foreach (var group in groups)
                {
                    var sourceInfo = FindColorSource(group);
                    if (sourceInfo == null)
                    {
                        continue;
                    }
                    var formats = sourceInfo.VideoProfileMediaDescription
                        ?.Select(d => new CaptureDeviceFormat((int)d.Width, (int)d.Height, d.FrameRate, d.Subtype))
                        ?? Enumerable.Empty<CaptureDeviceFormat>();
                    devices.Add(new CaptureDeviceInfo(group.Id, group.DisplayName, CaptureDeviceFormat.Distinct(formats)));
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Listing the capture devices failed: {ex.Message}", ex);
            }
            return devices;
        }

        /// <summary>
        /// Find a device by its id, or else by its name (a recipe written by hand), case insensitive
        /// </summary>
        /// <param name="devices">The connected devices</param>
        /// <param name="idOrName">Id or name, null or empty for none</param>
        /// <returns>CaptureDeviceInfo or null</returns>
        public static CaptureDeviceInfo Find(IEnumerable<CaptureDeviceInfo> devices, string idOrName)
        {
            if (devices == null || string.IsNullOrWhiteSpace(idOrName))
            {
                return null;
            }
            var list = devices.ToList();
            return list.FirstOrDefault(d => string.Equals(d.Id, idOrName, StringComparison.OrdinalIgnoreCase))
                   ?? list.FirstOrDefault(d => string.Equals(d.Name, idOrName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The colour video source of a group: the picture of a camera or capture card (not infrared or depth)
        /// </summary>
        internal static MediaFrameSourceInfo FindColorSource(MediaFrameSourceGroup group)
        {
            return group.SourceInfos.FirstOrDefault(i => i.SourceKind == MediaFrameSourceKind.Color && i.MediaStreamType == MediaStreamType.VideoRecord)
                   ?? group.SourceInfos.FirstOrDefault(i => i.SourceKind == MediaFrameSourceKind.Color && i.MediaStreamType == MediaStreamType.VideoPreview);
        }
    }
}
