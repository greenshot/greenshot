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

using Greenshot.Base.Capturing;
using Xunit;

namespace Greenshot.Tests.Capturing
{
    /// <summary>
    /// The audio endpoint of a capture card for WASAPI, from the id Windows.Devices.Enumeration gives its audio input
    /// </summary>
    public class CaptureDeviceAudioTests
    {
        [Fact]
        public void ToEndpointId_TakesTheEndpointFromTheDeviceInterfaceId()
        {
            const string input = @"\\?\SWD#MMDEVAPI#{0.0.1.00000000}.{5c3a1b9e-8d4f-4a2b-9c7e-1f2d3e4a5b6c}#{2eef81be-33fa-4800-9670-1cd474972c3f}";
            Assert.Equal("{0.0.1.00000000}.{5c3a1b9e-8d4f-4a2b-9c7e-1f2d3e4a5b6c}", CaptureDeviceAudio.ToEndpointId(input));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(@"\\?\USB#VID_3188&PID_1000&MI_00#7&1a2b3c4d&0&0000#{e5323777-f976-4f5b-9b55-b94699c46e44}\global")]
        [InlineData(@"\\?\SWD#MMDEVAPI#")]
        public void ToEndpointId_IsNullForOtherIds(string input)
        {
            Assert.Null(CaptureDeviceAudio.ToEndpointId(input));
        }
    }
}
