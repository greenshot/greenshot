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

using System.Collections.Generic;
using System.ComponentModel;
using Dapplo.Ini.Attributes;
using Dapplo.Ini.Interfaces;
using Dapplo.Ini.WindowsPolicies;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Video;

namespace Greenshot.Plugin.GreenBoard;

/// <summary>
/// What GreenBoard remembers
/// </summary>
[IniSection("GreenBoard")]
[Description("Greenshot GreenBoard plugin configuration (beta)")]
public interface IGreenBoardConfiguration : IIniSection
{
    [Description("True when the note that GreenBoard is a beta feature was shown, it shows only the first time")]
    [DefaultValue(false)]
    bool BetaNoticeShown { get; set; }

    [Description("True when shapes, arrows and steps snap to the buttons and fields under the mouse (Shift+S)")]
    [DefaultValue(true)]
    bool Snapping { get; set; }

    [Description("How the bar shows its buttons: Row, Column or Block (right click on the bar)")]
    [DefaultValue(GreenBoardBarLayout.Row)]
    GreenBoardBarLayout BarLayout { get; set; }

    [Description("Where you put the bar: its top left corner on the screen in pixels, e.g. 40,300; empty for the place of its layout (row at the bottom, column on the left, block in the bottom left corner)")]
    [DefaultValue("")]
    [NotAdministrable]
    string BarLocation { get; set; }

    [Description("True when the bar shows a name under each button (right click on the bar)")]
    [DefaultValue(true)]
    bool BarNames { get; set; }

    [Description("Your own colour of the bar (the + after the colours), e.g. #FF8800, empty for none")]
    [DefaultValue("")]
    string CustomColor { get; set; }

    [Description("True when the sound of the camera or capture card plays while it is the background (right click on its button)")]
    [DefaultValue(true)]
    bool CaptureCardSound { get; set; }

    [Description("The volume of the sound of the camera or capture card, 0 to 100")]
    [DefaultValue(100)]
    int CaptureCardVolume { get; set; }

    [Description("True when a mirrored window shows only its content, without title bar and frame")]
    [DefaultValue(true)]
    bool MirrorContentOnly { get; set; }

    [Description("The keys to start from: Greenshot, ZoomIt or PowerPoint (Settings > Plugins > GreenBoard)")]
    [DefaultValue("Greenshot")]
    string KeyBaseline { get; set; }

    [Description("The keys you changed, as action=keys (e.g. pen=\"Ctrl+P, Q\"), an empty value for no key; the other actions keep the keys of KeyBaseline")]
    Dictionary<string, string> KeyOverrides { get; set; }

    [Description("True for the zoom of ZoomIt: the view follows the mouse until a click starts drawing, a right click lets it follow again. False: you draw at once, the view follows the mouse between the strokes")]
    [DefaultValue(false)]
    bool ZoomFollowsUntilClick { get; set; }

    [Description("True when the live zoom shows the monitor with the mouse, also when it is another one than GreenBoard's: the presenter zooms into their own screen for the audience")]
    [DefaultValue(true)]
    bool ZoomMonitorWithMouse { get; set; }

    [Description("The length of a break in minutes, 0 for a break until the next full or half hour")]
    [DefaultValue(0)]
    int BreakMinutes { get; set; }

    [Description("True when the break hides when you switch to another window (Alt+Tab, like ZoomIt), the GreenBoard hotkey shows it again")]
    [DefaultValue(false)]
    bool BreakHidesWhenLeft { get; set; }

    [Description("The sound in the videos of R (like ZoomIt's Ctrl+5): None, SystemAudio, Microphone or SystemAudioAndMicrophone")]
    [DefaultValue(AudioCaptureSource.None)]
    AudioCaptureSource RecordingAudio { get; set; }

    [Description("The folder for the videos of R; empty is Videos\\Greenshot")]
    [DefaultValue("")]
    string RecordingDirectory { get; set; }

    [Description("True when GreenBoard plays Lottie animations (.json, .lottie); turning it on downloads the player (libSkiaSharp.dll of Skia, about 5 MB) once")]
    [DefaultValue(false)]
    [PolicyCategory(PolicyCategories.Common)]
    bool Animations { get; set; }

    [Description("The animation of the break: empty for none, * for a random one, else its file in the Animations folder next to greenshot.ini (greenshot:name for Greenshot's own)")]
    [DefaultValue("*")]
    string BreakAnimation { get; set; }

    [Description("The quick animations, each on its own key (Alt+1 to Alt+4): number=\"animation; place; size in % of the monitor's height; Once or Loop\", e.g. 1=\"greenshot:fireworks.json; Middle; 70; Once\". Places: Middle, Top, Bottom, TopLeft, TopRight, BottomLeft, BottomRight, Mouse")]
    Dictionary<string, string> QuickAnimations { get; set; }
}

/// <summary>
/// How the bar of GreenBoard shows its buttons
/// </summary>
public enum GreenBoardBarLayout
{
    /// <summary>
    /// One long row, at the bottom of the monitor
    /// </summary>
    Row,

    /// <summary>
    /// One column, at the side of a monitor
    /// </summary>
    Column,

    /// <summary>
    /// A compact block, e.g. on your own monitor
    /// </summary>
    Block
}
