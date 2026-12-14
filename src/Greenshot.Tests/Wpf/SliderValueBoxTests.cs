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
using System.Windows.Threading;
using Greenshot.Base.Wpf;
using Xunit;

namespace Greenshot.Tests.Wpf
{
    /// <summary>
    /// The box next to a slider shows the value the slider has now
    /// </summary>
    public class SliderValueBoxTests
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
        public void Box_ShowsTheNewValue_WhenTheSliderMoves()
        {
            string atZero = null, atSeven = null;
            RunOnSta(() =>
            {
                var slider = new ValueSlider { Minimum = 0, Maximum = 100, ValueFormat = "{0:0} px", Value = 4 };
                var box = new SliderValueBox { Slider = slider };

                slider.Value = 0;
                atZero = box.Text;
                slider.Value = 7;
                atSeven = box.Text;
            });

            Assert.Equal("0 px", atZero);
            Assert.Equal("7 px", atSeven);
        }

        [Fact]
        public void TypedValue_IsKeptInTheRangeAndOnTheTicks()
        {
            double below = -1, rounded = -1;
            RunOnSta(() =>
            {
                var slider = new ValueSlider { Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true };
                slider.SetTypedValue(-20);
                below = slider.Value;
                slider.SetTypedValue(12);
                rounded = slider.Value;
            });

            Assert.Equal(0, below);
            Assert.Equal(10, rounded);
        }
    }
}
