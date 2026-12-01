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

namespace Greenshot.Base.Hdr;

/// <summary>
/// The white level of a live (moving) HDR picture: the measured white level (see <see cref="HdrContent.WhiteLevelInNits"/>) changes
/// with every scene, the shown one follows it smoothly, so the picture doesn't pump when a bright window opens or a video cuts.
/// Eased in log space (brightness is perceived logarithmically): halfway to the target after <see cref="HalfTime"/>.
/// </summary>
internal sealed class HdrWhiteLevelEasing
{
    /// <summary>
    /// After this time the shown white level is halfway to the measured one
    /// </summary>
    internal static readonly TimeSpan HalfTime = TimeSpan.FromMilliseconds(400);

    private float? _current;

    /// <summary>
    /// The white level which is shown now, 0 before the first measurement
    /// </summary>
    internal float Current => _current ?? 0;

    /// <summary>
    /// Move towards the measured white level
    /// </summary>
    /// <param name="measuredInNits">The white level of the newest measurement, in nits</param>
    /// <param name="elapsed">Time since the previous call</param>
    /// <returns>The white level to show, in nits; the first measurement is taken as it is</returns>
    internal float Next(float measuredInNits, TimeSpan elapsed)
    {
        if (measuredInNits <= 0 || float.IsNaN(measuredInNits) || float.IsInfinity(measuredInNits))
        {
            return Current;
        }
        if (_current == null)
        {
            _current = measuredInNits;
            return measuredInNits;
        }
        if (elapsed <= TimeSpan.Zero)
        {
            return _current.Value;
        }
        // The share of the remaining (log) distance which is left after the elapsed time
        double remaining = Math.Pow(0.5, elapsed.TotalMilliseconds / HalfTime.TotalMilliseconds);
        double logCurrent = Math.Log(_current.Value);
        double logTarget = Math.Log(measuredInNits);
        _current = (float)Math.Exp(logTarget + (logCurrent - logTarget) * remaining);
        return _current.Value;
    }
}
