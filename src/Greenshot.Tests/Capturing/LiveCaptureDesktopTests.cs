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
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Desktop;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using Greenshot.Base.Capturing;
using Greenshot.Base.Wpf;
using Xunit;
using Color = System.Drawing.Color;
using WpfColor = System.Windows.Media.Color;

namespace Greenshot.Tests.Capturing
{
    /// <summary>
    /// The see-through window, the live capture and its WPF image on the real desktop: small windows are shown for a moment,
    /// the screen is read back where they are. Every wait is for a condition, with a timeout.
    /// </summary>
    [Collection(TestCollections.Screen)]
    public class LiveCaptureDesktopTests
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
        private static readonly WpfColor Below = Colors.Blue;
        private static readonly WpfColor Square = Colors.Red;

        public LiveCaptureDesktopTests()
        {
            TestEnvironment.EnsureInitialized();
        }

        [InteractiveDesktopFact]
        public void SeeThroughWindow_IsClickThrough_ClicksGoToTheWindowBelow()
        {
            RunOnSta(() =>
            {
                var below = ShowWindow(Below, 100, 100, 300, 300);
                var (overlay, seeThrough) = ShowSeeThrough(100, 100, 300, 300, excludeFromCapture: false, layered: true);
                try
                {
                    var bounds = Bounds(overlay);
                    var center = Center(overlay);
                    // Inside the window, outside of the square in the middle
                    var beside = new NativePoint(bounds.X + bounds.Width / 8, bounds.Y + bounds.Height / 8);
                    Assert.True(PumpUntil(() => WindowFromPoint(center) == Handle(overlay)), "The see-through window isn't under its center");

                    seeThrough.IsClickThrough = true;
                    Assert.True(seeThrough.IsClickThrough, "Windows didn't let the clicks through");
                    Assert.True(PumpUntil(() => WindowFromPoint(center) == Handle(below)), "The clicks don't go to the window below");
                    // Still the square, still see-through
                    Assert.True(PumpUntil(() => IsColor(center, Square) && IsColor(beside, Below)),
                        $"Not see-through when click-through: square {PixelAt(center)}, beside {PixelAt(beside)}");

                    seeThrough.IsClickThrough = false;
                    Assert.True(PumpUntil(() => WindowFromPoint(center) == Handle(overlay)), "The see-through window doesn't get the clicks again");
                }
                finally
                {
                    seeThrough.Dispose();
                    overlay.Close();
                    below.Close();
                }
            });
        }

        [InteractiveDesktopFact]
        public void SeeThroughWindow_ShowsWhatIsBelow()
        {
            RunOnSta(() =>
            {
                var below = ShowWindow(Below, 100, 100, 300, 300);
                var (overlay, seeThrough) = ShowSeeThrough(100, 100, 300, 300, excludeFromCapture: false);
                try
                {
                    var bounds = Bounds(overlay);
                    var center = Center(overlay);
                    // Inside the window, outside of the square in the middle
                    var beside = new NativePoint(bounds.X + bounds.Width / 8, bounds.Y + bounds.Height / 8);

                    Assert.True(PumpUntil(() => IsColor(center, Square) && IsColor(beside, Below)),
                        $"Not see-through: square {PixelAt(center)}, beside {PixelAt(beside)}");

                    // WPF doesn't let this window (rendered with the graphics card) be layered, so no click-through
                    Assert.Throws<InvalidOperationException>(() => seeThrough.IsClickThrough = true);
                    Assert.False(seeThrough.IsClickThrough);
                    Assert.True(PumpUntil(() => WindowFromPoint(center) == Handle(overlay)), "The see-through window doesn't get the clicks");
                }
                finally
                {
                    seeThrough.Dispose();
                    overlay.Close();
                    below.Close();
                }
            });
        }

        [InteractiveDesktopFact]
        public void SeeThroughWindow_ExcludeFromCapture_NotInTheCaptureOfTheScreen()
        {
            RunOnSta(() =>
            {
                var below = ShowWindow(Below, 100, 100, 300, 300);
                var (overlay, seeThrough) = ShowSeeThrough(100, 100, 300, 300, excludeFromCapture: true);
                try
                {
                    var center = Center(overlay);
                    Assert.True(User32Api.GetWindowDisplayAffinity(Handle(overlay), out var affinity));
                    Assert.Equal(WindowDisplayAffinity.ExcludeFromCapture, affinity);
                    // The window is there (it gets the mouse), but the capture shows the window below
                    Assert.True(PumpUntil(() => WindowFromPoint(center) == Handle(overlay)), "The see-through window isn't under its center");
                    Assert.True(PumpUntil(() => IsColor(center, Below)), $"Not the window below: {PixelAt(center)}");
                    Assert.False(PumpUntil(() => IsColor(center, Square), TimeSpan.FromMilliseconds(500)), "The excluded window is in the capture");
                }
                finally
                {
                    seeThrough.Dispose();
                    overlay.Close();
                    below.Close();
                }
            });
        }

        [InteractiveDesktopFact]
        public void LiveCaptureSource_Window_FollowsItsContent()
        {
            Assert.SkipUnless(LiveCaptureSource.IsSupported, "Windows Graphics Capture isn't supported");
            RunOnSta(() =>
            {
                var source = ShowWindow(Colors.Lime, 100, 100, 300, 200);
                LiveCaptureSource capture = null;
                try
                {
                    capture = Await(LiveCaptureSource.StartForWindowAsync(Handle(source)));
                    Assert.NotNull(capture);
                    Assert.True(PumpUntil(() => FrameCenterIs(capture, Colors.Lime)), "The first frame doesn't show the window");

                    source.Background = new SolidColorBrush(Colors.Magenta);
                    Assert.True(PumpUntil(() => FrameCenterIs(capture, Colors.Magenta)), "No new frame after the window changed");
                }
                finally
                {
                    capture?.Dispose();
                    source.Close();
                }
            });
        }

        [InteractiveDesktopFact]
        public void LiveCaptureImage_ShowsTheLiveCapture()
        {
            Assert.SkipUnless(LiveCaptureSource.IsSupported, "Windows Graphics Capture isn't supported");
            RunOnSta(() =>
            {
                var source = ShowWindow(Colors.Lime, 100, 100, 300, 200);
                LiveCaptureSource capture = null;
                LiveCaptureImage image = null;
                Window stage = null;
                try
                {
                    capture = Await(LiveCaptureSource.StartForWindowAsync(Handle(source)));
                    Assert.NotNull(capture);
                    image = new LiveCaptureImage { CaptureSource = capture, Stretch = Stretch.Fill };
                    stage = ShowWindow(Colors.Black, 450, 100, 300, 200);
                    stage.Content = image;
                    var center = Center(stage);

                    Assert.True(PumpUntil(() => IsColor(center, Colors.Lime)), $"The image doesn't show the capture: {PixelAt(center)}");

                    source.Background = new SolidColorBrush(Colors.Magenta);
                    Assert.True(PumpUntil(() => IsColor(center, Colors.Magenta)), $"The image doesn't follow the capture: {PixelAt(center)}");
                }
                finally
                {
                    image?.Dispose();
                    stage?.Close();
                    capture?.Dispose();
                    source.Close();
                }
            });
        }

        /// <summary>
        /// An opaque, borderless window on top, which doesn't take the focus
        /// </summary>
        private static Window ShowWindow(WpfColor color, double left, double top, double width, double height)
        {
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = left,
                Top = top,
                Width = width,
                Height = height,
                Background = new SolidColorBrush(color)
            };
            window.Show();
            return window;
        }

        /// <summary>
        /// A see-through window with a red square in the middle, everything else transparent.
        /// layered: AllowsTransparency, needed for click-through
        /// </summary>
        private static (Window Window, SeeThroughWindow SeeThrough) ShowSeeThrough(double left, double top, double width, double height, bool excludeFromCapture, bool layered = false)
        {
            var window = new Window
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = layered,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = left,
                Top = top,
                Width = width,
                Height = height,
                Background = System.Windows.Media.Brushes.Transparent,
                Content = new System.Windows.Shapes.Rectangle { Width = width / 3, Height = height / 3, Fill = new SolidColorBrush(Square) }
            };
            new WindowInteropHelper(window).EnsureHandle();
            var seeThrough = SeeThroughWindow.Apply(window, excludeFromCapture);
            window.Show();
            return (window, seeThrough);
        }

        private static IntPtr Handle(Window window) => new WindowInteropHelper(window).Handle;

        private static NativeRect Bounds(Window window) => InteropWindowFactory.CreateFor(Handle(window)).GetInfo().Bounds;

        private static NativePoint Center(Window window)
        {
            var bounds = Bounds(window);
            return new NativePoint(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        }

        private static IntPtr WindowFromPoint(NativePoint point) => WindowFromPointNative(new NativePointStruct { X = point.X, Y = point.Y });

        /// <summary>
        /// The pixel of the screen as Windows composes it (also what DWM blends)
        /// </summary>
        private static Color PixelAt(NativePoint point)
        {
            using var bitmap = new Bitmap(1, 1);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(point.X, point.Y, 0, 0, new System.Drawing.Size(1, 1));
            }
            return bitmap.GetPixel(0, 0);
        }

        private static bool IsColor(NativePoint point, WpfColor expected) => IsClose(PixelAt(point), expected);

        private static bool IsClose(Color actual, WpfColor expected) =>
            Math.Abs(actual.R - expected.R) <= 8 && Math.Abs(actual.G - expected.G) <= 8 && Math.Abs(actual.B - expected.B) <= 8;

        private static bool FrameCenterIs(LiveCaptureSource capture, WpfColor expected)
        {
            using var frame = Await(capture.GetFrameAsync());
            return frame != null && IsClose(frame.GetPixel(frame.Width / 2, frame.Height / 2), expected);
        }

        /// <summary>
        /// Keep the dispatcher running (rendering, the frames of the live image) until the condition is met or the time is up
        /// </summary>
        private static bool PumpUntil(Func<bool> condition, TimeSpan? timeout = null)
        {
            var end = DateTime.UtcNow + (timeout ?? Timeout);
            while (true)
            {
                Pump();
                if (condition())
                {
                    return true;
                }
                if (DateTime.UtcNow >= end)
                {
                    return false;
                }
            }
        }

        /// <summary>
        /// Run the dispatcher for a short moment
        /// </summary>
        private static void Pump()
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(30) };
            timer.Tick += (sender, args) =>
            {
                timer.Stop();
                frame.Continue = false;
            };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        /// <summary>
        /// Wait for a task on the STA thread while the dispatcher runs
        /// </summary>
        private static T Await<T>(Task<T> task)
        {
            Assert.True(PumpUntil(() => task.IsCompleted), "The task didn't finish in time");
            return task.GetAwaiter().GetResult();
        }

        private static void RunOnSta(Action action)
        {
            Exception threadEx = null;
            var thread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    threadEx = ex;
                }
                finally
                {
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (threadEx != null)
            {
                throw new Exception("Failed on the STA thread", threadEx);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePointStruct
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", EntryPoint = "WindowFromPoint")]
        private static extern IntPtr WindowFromPointNative(NativePointStruct point);
    }
}
