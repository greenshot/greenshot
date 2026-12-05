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
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SkiaSharp;
using SkiaSharp.Skottie;

namespace Greenshot.Plugin.GreenBoard.Lottie;

/// <summary>
/// Plays a Lottie animation in a WPF Image: Skottie draws each frame into the back buffer of a WriteableBitmap (Skia's CPU
/// rasterizer, the frame is then a picture like any other for WPF). The cost stays small: drawn at the size the picture has on the
/// screen (not the whole monitor), at most 30 frames a second, and only while the picture is shown.
/// </summary>
internal sealed class LottiePlayer : IDisposable
{
    // One clock for all players: one timer, not one per animation. Below the input (Background), the pen never waits for a frame
    private static readonly List<LottiePlayer> Playing = new List<LottiePlayer>();
    private static DispatcherTimer _clock;
    private const double MaxFps = 30;

    private readonly Image _target;
    private readonly Stopwatch _time = new Stopwatch();
    private Animation _animation;
    private WriteableBitmap _bitmap;
    private SKSurface _surface;
    private long _lastFrame = -1;
    private bool _disposed;
    private bool _ended;

    /// <param name="animation">the animation</param>
    /// <param name="target">the picture which shows it; it plays while the picture is loaded and visible</param>
    public LottiePlayer(LottieAnimation animation, Image target)
    {
        Animation = animation;
        _target = target;
        _animation = animation.Create();
        _target.Loaded += (_, _) => UpdatePlaying();
        _target.Unloaded += (_, _) => UpdatePlaying();
        _target.IsVisibleChanged += (_, _) => UpdatePlaying();
        _time.Start();
    }

    public LottieAnimation Animation { get; }

    /// <summary>
    /// False: it plays once, stops at its last frame and raises <see cref="Finished"/> (a quick animation, e.g. fireworks)
    /// </summary>
    public bool Loop { get; set; } = true;

    /// <summary>
    /// The animation played once to its end (only without <see cref="Loop"/>)
    /// </summary>
    public event EventHandler Finished;

    /// <summary>
    /// The picture in pixels for the longer side (keeps the shape); the current frame is drawn into it at once
    /// </summary>
    public ImageSource Resize(int longer)
    {
        if (_disposed) return _bitmap;
        double scale = longer / Math.Max(Animation.Size.Width, Animation.Size.Height);
        int width = Math.Max(1, (int)Math.Round(Animation.Size.Width * scale));
        int height = Math.Max(1, (int)Math.Round(Animation.Size.Height * scale));
        if (_bitmap == null || _bitmap.PixelWidth != width || _bitmap.PixelHeight != height)
        {
            _surface?.Dispose();
            _bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
            // The back buffer stays where it is for the life of the bitmap
            _surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), _bitmap.BackBuffer, _bitmap.BackBufferStride);
            _lastFrame = -1;
        }
        Render();
        return _bitmap;
    }

    /// <summary>
    /// One frame of an animation as a still picture (previews), at a point of its time from 0 to 1
    /// </summary>
    public static BitmapSource Still(LottieAnimation animation, int longer, double progress)
    {
        double scale = longer / Math.Max(animation.Size.Width, animation.Size.Height);
        int width = Math.Max(1, (int)Math.Round(animation.Size.Width * scale));
        int height = Math.Max(1, (int)Math.Round(animation.Size.Height * scale));
        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Pbgra32, null);
        using (var skottie = animation.Create())
        using (var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), bitmap.BackBuffer, bitmap.BackBufferStride))
        {
            bitmap.Lock();
            skottie.SeekFrameTime(TimeSpan.FromTicks((long)(animation.Duration.Ticks * Math.Max(0, Math.Min(1, progress)))), null);
            surface.Canvas.Clear(SKColors.Transparent);
            skottie.Render(surface.Canvas, SKRect.Create(width, height));
            surface.Canvas.Flush();
            bitmap.AddDirtyRect(new Int32Rect(0, 0, width, height));
            bitmap.Unlock();
        }
        bitmap.Freeze();
        return bitmap;
    }

    private void UpdatePlaying()
    {
        bool play = !_disposed && !_ended && _target.IsLoaded && _target.IsVisible;
        if (play && !Playing.Contains(this))
        {
            Playing.Add(this);
            if (_clock == null)
            {
                _clock = new DispatcherTimer(DispatcherPriority.Background, _target.Dispatcher) { Interval = TimeSpan.FromMilliseconds(1000 / MaxFps) };
                _clock.Tick += (_, _) =>
                {
                    foreach (var player in Playing.ToArray())
                    {
                        player.Render();
                    }
                };
            }
            _clock.Start();
        }
        else if (!play && Playing.Remove(this) && Playing.Count == 0)
        {
            _clock?.Stop();
        }
    }

    /// <summary>
    /// The frame of now, when it is another one than the one shown (at most 30 a second, fewer when the animation has fewer)
    /// </summary>
    private void Render()
    {
        if (_disposed || _bitmap == null || _animation == null) return;
        double seconds = Animation.Duration.TotalSeconds;
        double elapsed = _time.Elapsed.TotalSeconds;
        bool ended = !Loop && elapsed >= seconds;
        double position = seconds <= 0 ? 0 : ended ? seconds : elapsed % seconds;
        long frame = (long)(position * Math.Min(MaxFps, Animation.Fps > 0 ? Animation.Fps : MaxFps));
        if (frame == _lastFrame && !ended) return;
        _lastFrame = frame;
        _animation.SeekFrameTime(TimeSpan.FromSeconds(position), null);
        _bitmap.Lock();
        try
        {
            var canvas = _surface.Canvas;
            canvas.Clear(SKColors.Transparent);
            _animation.Render(canvas, SKRect.Create(_bitmap.PixelWidth, _bitmap.PixelHeight));
            canvas.Flush();
            _bitmap.AddDirtyRect(new Int32Rect(0, 0, _bitmap.PixelWidth, _bitmap.PixelHeight));
        }
        finally
        {
            _bitmap.Unlock();
        }
        if (ended)
        {
            _ended = true;
            UpdatePlaying();
            Finished?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// From the start again
    /// </summary>
    public void Restart()
    {
        _time.Restart();
        _lastFrame = -1;
        _ended = false;
        UpdatePlaying();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UpdatePlaying();
        _surface?.Dispose();
        _surface = null;
        _animation?.Dispose();
        _animation = null;
    }
}
