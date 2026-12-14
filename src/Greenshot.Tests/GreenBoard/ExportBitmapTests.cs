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
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Greenshot.Plugin.GreenBoard.Views;
using Xunit;

namespace Greenshot.Tests.GreenBoard
{
    /// <summary>
    /// The export turns what WPF renders (premultiplied Pbgra32) into an image for Greenshot
    /// </summary>
    public class ExportBitmapTests
    {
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

        [Fact]
        public void ToGdiBitmap_RenderedPicture_KeepsColourAndTransparency()
        {
            System.Drawing.Color opaque = default, halfTransparent = default, empty = default;
            RunOnSta(() =>
            {
                var canvas = new System.Windows.Controls.Canvas { Width = 30, Height = 10 };
                var red = new Rectangle { Width = 10, Height = 10, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0, 0)) };
                var halfBlue = new Rectangle { Width = 10, Height = 10, Fill = new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0xFF)) };
                System.Windows.Controls.Canvas.SetLeft(halfBlue, 10);
                canvas.Children.Add(red);
                canvas.Children.Add(halfBlue);
                canvas.Measure(new Size(30, 10));
                canvas.Arrange(new Rect(0, 0, 30, 10));
                var rendered = new RenderTargetBitmap(30, 10, 96, 96, PixelFormats.Pbgra32);
                rendered.Render(canvas);

                using var bitmap = GreenBoardWindow.ToGdiBitmap(rendered);
                opaque = bitmap.GetPixel(5, 5);
                halfTransparent = bitmap.GetPixel(15, 5);
                empty = bitmap.GetPixel(25, 5);
            });

            Assert.Equal(System.Drawing.Color.FromArgb(0xFF, 0xFF, 0, 0).ToArgb(), opaque.ToArgb());
            // Straight alpha: the blue stays full blue, only the alpha is half
            Assert.InRange(halfTransparent.A, 0x7E, 0x82);
            Assert.InRange(halfTransparent.B, 0xFC, 0xFF);
            Assert.Equal(0, empty.A);
        }
    }
}
