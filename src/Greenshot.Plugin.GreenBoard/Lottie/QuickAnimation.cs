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
using System.Globalization;

namespace Greenshot.Plugin.GreenBoard.Lottie;

/// <summary>
/// Where a quick animation shows on the monitor
/// </summary>
public enum QuickAnimationPlace
{
    Middle,
    /// <summary>The whole monitor (as large as fits, in the middle), e.g. confetti over everything; the size isn't used</summary>
    Whole,
    Top,
    Bottom,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
    /// <summary>Where the mouse is when the key is pressed</summary>
    Mouse
}

/// <summary>
/// A quick animation: Q and its number (1 to 9) play it at its place, once (it goes away at its end, e.g. fireworks or a cheer over
/// the whole monitor) or in a loop until Q and its number again; Shift+Q opens a panel to play them with the mouse. It isn't a drawing: no selection, no undo. In the ini (QuickAnimations) as "animation; place; size; Once|Loop".
/// </summary>
internal sealed class QuickAnimation
{
    /// <summary>The number of quick animations: Q and 1 to 9</summary>
    internal const int Count = 9;

    private const int DefaultSize = 50;

    public QuickAnimation(string animation, QuickAnimationPlace place, int size, bool loop)
    {
        Animation = animation ?? string.Empty;
        Place = place;
        Size = Math.Max(5, Math.Min(100, size));
        Loop = loop;
    }

    /// <summary>The key of the animation (see <see cref="AnimationLibrary"/>), empty: none</summary>
    public string Animation { get; }

    public QuickAnimationPlace Place { get; }

    /// <summary>The height in percent of the monitor's height, 5 to 100</summary>
    public int Size { get; }

    public bool Loop { get; }

    /// <summary>
    /// The ini name of the quick animation with the number (1 to 9)
    /// </summary>
    internal static string Name(int number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// The quick animation with the number from the setting; without an entry 1 is Greenshot's fireworks and 2 its cheer (confetti
    /// over the whole monitor), both once
    /// </summary>
    internal static QuickAnimation Of(IDictionary<string, string> setting, int number)
    {
        if (setting != null && setting.TryGetValue(Name(number), out string value))
        {
            return Parse(value);
        }
        return number switch
        {
            1 => new QuickAnimation(AnimationLibrary.OwnPrefix + "fireworks.json", QuickAnimationPlace.Middle, 70, false),
            2 => new QuickAnimation(AnimationLibrary.OwnPrefix + "cheer.json", QuickAnimationPlace.Whole, 100, false),
            _ => new QuickAnimation(string.Empty, QuickAnimationPlace.Middle, DefaultSize, false)
        };
    }

    internal static QuickAnimation Parse(string value)
    {
        var parts = (value ?? string.Empty).Split(';');
        string animation = parts[0].Trim();
        var place = parts.Length > 1 && Enum.TryParse(parts[1].Trim(), true, out QuickAnimationPlace parsed) ? parsed : QuickAnimationPlace.Middle;
        int size = parts.Length > 2 && int.TryParse(parts[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int percent) ? percent : DefaultSize;
        bool loop = parts.Length > 3 && string.Equals(parts[3].Trim(), "Loop", StringComparison.OrdinalIgnoreCase);
        return new QuickAnimation(animation, place, size, loop);
    }

    public override string ToString() => string.Join("; ", Animation, Place, Size.ToString(CultureInfo.InvariantCulture), Loop ? "Loop" : "Once");

    /// <summary>
    /// The size of the animation on a monitor: its height the percentage of the monitor's, never wider than the monitor; the whole
    /// screen fits it to the monitor whatever the percentage
    /// </summary>
    internal static System.Windows.Size SizeOn(QuickAnimation quick, System.Windows.Size monitor, System.Windows.Size animation)
    {
        double height = quick.Place == QuickAnimationPlace.Whole ? monitor.Height : monitor.Height * quick.Size / 100;
        var size = new System.Windows.Size(height * animation.Width / animation.Height, height);
        return size.Width > monitor.Width ? new System.Windows.Size(monitor.Width, monitor.Width * animation.Height / animation.Width) : size;
    }

    /// <summary>
    /// The top left corner of an animation of the size on a monitor of the size, a margin from the edges; at the mouse it is centred
    /// there and kept on the monitor
    /// </summary>
    internal static System.Windows.Point TopLeft(QuickAnimationPlace place, System.Windows.Size monitor, System.Windows.Size size, System.Windows.Point mouse)
    {
        double margin = monitor.Height / 20;
        double left = (monitor.Width - size.Width) / 2;
        double top = (monitor.Height - size.Height) / 2;
        double right = monitor.Width - size.Width - margin;
        double bottom = monitor.Height - size.Height - margin;
        return place switch
        {
            QuickAnimationPlace.Top => new System.Windows.Point(left, margin),
            QuickAnimationPlace.Bottom => new System.Windows.Point(left, bottom),
            QuickAnimationPlace.TopLeft => new System.Windows.Point(margin, margin),
            QuickAnimationPlace.TopRight => new System.Windows.Point(right, margin),
            QuickAnimationPlace.BottomLeft => new System.Windows.Point(margin, bottom),
            QuickAnimationPlace.BottomRight => new System.Windows.Point(right, bottom),
            QuickAnimationPlace.Mouse => new System.Windows.Point(
                Math.Max(0, Math.Min(monitor.Width - size.Width, mouse.X - size.Width / 2)),
                Math.Max(0, Math.Min(monitor.Height - size.Height, mouse.Y - size.Height / 2))),
            _ => new System.Windows.Point(left, top)
        };
    }
}
