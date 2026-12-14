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
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The clock of GreenBoard: a round, see-through card with large digits and a ring. The current time (the ring runs with the
/// seconds), or a countdown to a time of day or for a duration: the ring empties, green, orange in the last fifth (at most two
/// minutes), red in the last 30 seconds. After zero it pulses and counts on in red ("+1:23").
/// </summary>
internal sealed class ClockWidget : Grid
{
    private enum Mode
    {
        Clock,
        Countdown
    }

    private const double Size = 190;
    private const double RingThickness = 7;
    private static readonly Color ClockColor = Color.FromRgb(0x6A, 0xA9, 0xFF);
    private static readonly Color GoodColor = Color.FromRgb(0x4C, 0xC3, 0x8A);
    private static readonly Color HurryColor = Color.FromRgb(0xFF, 0xB0, 0x20);
    private static readonly Color LateColor = Color.FromRgb(0xFF, 0x5A, 0x4E);

    private readonly TextBlock _digits;
    private readonly TextBlock _caption;
    private readonly Path _ring;
    private readonly SolidColorBrush _ringBrush = new SolidColorBrush(ClockColor);
    private readonly DispatcherTimer _timer;
    private Mode _mode = Mode.Clock;
    private DateTime _end;
    private TimeSpan _total;
    private bool _overtime;
    private string _countdownCaption;

    public ClockWidget()
    {
        Width = Size;
        Height = Size;
        var face = new Ellipse
        {
            Fill = new RadialGradientBrush(Color.FromArgb(0xE6, 0x2A, 0x2D, 0x36), Color.FromArgb(0xE6, 0x16, 0x18, 0x1E)),
            Stroke = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)),
            StrokeThickness = 1,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.45 }
        };
        var track = new Ellipse
        {
            Stroke = new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)),
            StrokeThickness = RingThickness,
            Margin = new Thickness(14)
        };
        _ring = new Path
        {
            Stroke = _ringBrush,
            StrokeThickness = RingThickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        _digits = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI Light"),
            FontSize = 46,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 10)
        };
        _caption = new TextBlock
        {
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 62, 0, 0)
        };
        Children.Add(face);
        Children.Add(track);
        Children.Add(_ring);
        Children.Add(_digits);
        Children.Add(_caption);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (_, _) => Update();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                Update();
                _timer.Start();
            }
            else
            {
                _timer.Stop();
            }
        };
    }

    /// <summary>
    /// The current time
    /// </summary>
    public void ShowClock()
    {
        _mode = Mode.Clock;
        StopPulse();
        Update();
    }

    /// <summary>
    /// Count down until the time, the ring shows what is left of the time from now on
    /// </summary>
    public void CountDownTo(DateTime end, string caption)
    {
        StartCountdown(end, end - DateTime.Now, caption);
    }

    /// <summary>
    /// Count down the duration from now on
    /// </summary>
    public void CountDownFor(TimeSpan duration, string caption)
    {
        StartCountdown(DateTime.Now + duration, duration, caption);
    }

    /// <summary>
    /// A countdown is shown (not the current time)
    /// </summary>
    public bool IsCountingDown => _mode == Mode.Countdown;

    /// <summary>
    /// More (or less, negative) time for the countdown. Over time, added time counts from now.
    /// </summary>
    public void AddTime(TimeSpan time)
    {
        if (_mode != Mode.Countdown)
        {
            return;
        }
        var now = DateTime.Now;
        if (_end < now && time > TimeSpan.Zero)
        {
            _end = now;
            _total = TimeSpan.Zero;
        }
        _end += time;
        var left = _end - now;
        _total += time;
        if (_total < left)
        {
            _total = left;
        }
        if (_total <= TimeSpan.Zero)
        {
            _total = TimeSpan.FromSeconds(1);
        }
        _overtime = false;
        StopPulse();
        Update();
    }

    /// <summary>
    /// The next full or half hours after now, e.g. at 15:07 15:30 and 16:00
    /// </summary>
    internal static DateTime[] NextHalfHours(DateTime now, int count)
    {
        var mark = now.Date.AddHours(now.Hour).AddMinutes(now.Minute < 30 ? 30 : 60);
        var marks = new DateTime[count];
        for (int i = 0; i < count; i++)
        {
            marks[i] = mark.AddMinutes(30 * i);
        }
        return marks;
    }

    public void Stop() => _timer.Stop();

    private void StartCountdown(DateTime end, TimeSpan total, string caption)
    {
        _mode = Mode.Countdown;
        _end = end;
        _total = total <= TimeSpan.Zero ? TimeSpan.FromSeconds(1) : total;
        _countdownCaption = caption;
        _overtime = false;
        StopPulse();
        Update();
    }

    private void Update()
    {
        var now = DateTime.Now;
        if (_mode == Mode.Clock)
        {
            _digits.Text = now.ToString("t", CultureInfo.CurrentCulture);
            _caption.Text = now.ToString("ddd d MMM", CultureInfo.CurrentCulture);
            _ringBrush.Color = ClockColor;
            SetRing((now.Second + now.Millisecond / 1000d) / 60d);
            return;
        }

        var left = _end - now;
        if (left > TimeSpan.Zero)
        {
            _digits.Text = Format(TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds)));
            _caption.Text = _countdownCaption;
            double fraction = left.TotalSeconds / _total.TotalSeconds;
            _ringBrush.Color = left.TotalSeconds <= 30 ? LateColor
                : left.TotalSeconds <= Math.Min(120, _total.TotalSeconds / 5) ? HurryColor
                : GoodColor;
            _digits.Foreground = Brushes.White;
            SetRing(fraction);
            return;
        }

        // Over time: counts on in red
        _digits.Text = "+" + Format(TimeSpan.FromSeconds(Math.Floor(-left.TotalSeconds)));
        _caption.Text = _countdownCaption;
        _ringBrush.Color = LateColor;
        _digits.Foreground = new SolidColorBrush(LateColor);
        SetRing(1);
        if (!_overtime)
        {
            _overtime = true;
            var pulse = new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(450)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(4) };
            BeginAnimation(OpacityProperty, pulse);
        }
    }

    private void StopPulse()
    {
        BeginAnimation(OpacityProperty, null);
        Opacity = 1;
        _digits.Foreground = Brushes.White;
    }

    private static string Format(TimeSpan time) =>
        time.TotalHours >= 1
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", (int)time.TotalHours, time.Minutes, time.Seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", time.Minutes, time.Seconds);

    /// <summary>
    /// The ring from the top, clockwise, for the fraction (0 to 1)
    /// </summary>
    private void SetRing(double fraction)
    {
        fraction = Math.Max(0, Math.Min(1, fraction));
        double radius = Size / 2 - 14 - RingThickness / 2;
        var center = new Point(Size / 2, Size / 2);
        if (fraction >= 0.9999)
        {
            _ring.Data = new EllipseGeometry(center, radius, radius);
            return;
        }
        if (fraction <= 0.0001)
        {
            _ring.Data = null;
            return;
        }
        double angle = fraction * 2 * Math.PI;
        var start = new Point(center.X, center.Y - radius);
        var end = new Point(center.X + radius * Math.Sin(angle), center.Y - radius * Math.Cos(angle));
        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(end, new System.Windows.Size(radius, radius), 0, fraction > 0.5, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        _ring.Data = geometry;
    }

    /// <summary>
    /// The end of a countdown to a time of day: "15:15" today, tomorrow when it has passed
    /// </summary>
    internal static bool TryParseTimeOfDay(string text, DateTime now, out DateTime end)
    {
        end = default;
        if (!TimeSpan.TryParseExact((text ?? string.Empty).Trim(), new[] { @"h\:mm", @"hh\:mm", @"h\.mm", @"hh\.mm" }, CultureInfo.InvariantCulture, out var time)
            || time.TotalHours >= 24)
        {
            return false;
        }
        end = now.Date + time;
        if (end <= now)
        {
            end = end.AddDays(1);
        }
        return true;
    }

    /// <summary>
    /// A duration: "10" minutes, "10:30" minutes and seconds, "1:00:00" hours, minutes and seconds
    /// </summary>
    internal static bool TryParseDuration(string text, out TimeSpan duration)
    {
        duration = default;
        string[] parts = (text ?? string.Empty).Trim().Split(':');
        if (parts.Length is < 1 or > 3)
        {
            return false;
        }
        var numbers = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]) || (i > 0 && numbers[i] >= 60))
            {
                return false;
            }
        }
        duration = parts.Length switch
        {
            1 => TimeSpan.FromMinutes(numbers[0]),
            2 => new TimeSpan(0, numbers[0], numbers[1]),
            _ => new TimeSpan(numbers[0], numbers[1], numbers[2])
        };
        return duration > TimeSpan.Zero && duration < TimeSpan.FromDays(1);
    }
}
