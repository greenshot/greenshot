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

namespace Greenshot.Base.Interfaces.Video
{
    /// <summary>
    /// Specifies the audio source to record alongside video.
    /// </summary>
    public enum AudioCaptureSource
    {
        /// <summary>
        /// No audio is recorded (video only).
        /// </summary>
        None,

        /// <summary>
        /// Record system audio / what you hear (speaker loopback via WASAPI).
        /// </summary>
        SystemAudio,

        /// <summary>
        /// Record default microphone input via WASAPI.
        /// </summary>
        Microphone,

        /// <summary>
        /// Record both system audio and microphone mixed together.
        /// </summary>
        SystemAudioAndMicrophone,

        /// <summary>
        /// Record the audio of a camera or capture card, e.g. the sound of its HDMI signal
        /// </summary>
        CaptureDevice
    }
}
