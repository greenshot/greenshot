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

using System.ComponentModel;
using Dapplo.Ini.Internationalization.Attributes;

namespace Greenshot.Plugin.GreenBoard
{
    /// <summary>
    /// The texts of the [GreenBoard] section of greenshot.greenboard.{ietf}.ini, the English text is shown per property.
    /// </summary>
    [IniLanguageSection("GreenBoard", ModuleName = "greenboard")]
    public interface IGreenBoardLanguage : INotifyPropertyChanged
    {
        /// <summary>
        /// GreenBoard
        /// </summary>
        string Menu { get; }

        /// <summary>
        /// Label of the hotkey in Settings > Recipes
        /// </summary>
        string Hotkey { get; }

        /// <summary>
        /// GreenBoard
        /// </summary>
        string Title { get; }

        /// <summary>
        /// Pen (P)
        /// </summary>
        string Pen { get; }

        /// <summary>
        /// Highlighter (H)
        /// </summary>
        string Highlighter { get; }

        /// <summary>
        /// Line (L)
        /// </summary>
        string Line { get; }

        /// <summary>
        /// Arrow (A)
        /// </summary>
        string Arrow { get; }

        /// <summary>
        /// Rectangle (R)
        /// </summary>
        string Rectangle { get; }

        /// <summary>
        /// Ellipse (E)
        /// </summary>
        string Ellipse { get; }

        /// <summary>
        /// Text (T)
        /// </summary>
        string Text { get; }

        /// <summary>
        /// Colour {0} ({1})
        /// </summary>
        string Color { get; }

        /// <summary>
        /// red, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorRed { get; }

        /// <summary>
        /// green, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorGreen { get; }

        /// <summary>
        /// blue, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorBlue { get; }

        /// <summary>
        /// yellow, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorYellow { get; }

        /// <summary>
        /// orange, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorOrange { get; }

        /// <summary>
        /// pink, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorPink { get; }

        /// <summary>
        /// black, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorBlack { get; }

        /// <summary>
        /// white, the name of a colour of the bar (in the place of {0} of Color)
        /// </summary>
        string ColorWhite { get; }

        /// <summary>
        /// Pointer: the clicks go to the applications below (Space)
        /// </summary>
        string Pointer { get; }

        /// <summary>
        /// Undo (Ctrl+Z)
        /// </summary>
        string Undo { get; }

        /// <summary>
        /// Clear all (Delete)
        /// </summary>
        string Clear { get; }

        /// <summary>
        /// Next monitor (M)
        /// </summary>
        string NextMonitor { get; }

        /// <summary>
        /// Keys (F1)
        /// </summary>
        string Help { get; }

        /// <summary>
        /// Close GreenBoard (Esc)
        /// </summary>
        string Close { get; }

        /// <summary>
        /// Pointer: the clicks go to the applications below. {0} to draw again.
        /// </summary>
        string PointerHint { get; }

        /// <summary>
        /// Drawing. Space for the pointer, F1 for the keys, Esc closes.
        /// </summary>
        string DrawHint { get; }








        /// <summary>
        /// Select and move (S)
        /// </summary>
        string Select { get; }

        /// <summary>
        /// Hide the mouse cursor while drawing (C)
        /// </summary>
        string HideCursor { get; }

        /// <summary>
        /// Thickness {0}
        /// </summary>
        string ThicknessHint { get; }

        /// <summary>
        /// Text size {0}
        /// </summary>
        string TextSizeHint { get; }

        /// <summary>
        /// Mouse cursor hidden while drawing, C shows it again
        /// </summary>
        string CursorHiddenHint { get; }

        /// <summary>
        /// Mouse cursor shown
        /// </summary>
        string CursorShownHint { get; }


        /// <summary>
        /// Emoji (I)
        /// </summary>
        string Emoji { get; }

        /// <summary>
        /// Stamp (K)
        /// </summary>
        string Stamp { get; }

        /// <summary>
        /// No stamps: the Stamps plugin isn't there or its folder is empty
        /// </summary>
        string StampsNone { get; }

        /// <summary>
        /// Edit stamps...
        /// </summary>
        string EditStamps { get; }

        /// <summary>
        /// Spotlight around the mouse (F), Ctrl+mouse wheel sizes it
        /// </summary>
        string Spotlight { get; }

        /// <summary>
        /// Numbered step (N): each click places the next number
        /// </summary>
        string Step { get; }

        /// <summary>
        /// Shown when the element spotlight turns on
        /// </summary>
        string SpotlightElementHint { get; }

        /// <summary>
        /// Snapping on or off (Shift+S), hold Alt to draw without it
        /// </summary>
        string Snapping { get; }

        /// <summary>
        /// Shown when snapping turns on
        /// </summary>
        string SnappingOnHint { get; }

        /// <summary>
        /// Shown when snapping turns off
        /// </summary>
        string SnappingOffHint { get; }

        /// <summary>
        /// Tooltip of the grip: drag it, right click for the layout
        /// </summary>
        string MoveBarLayout { get; }

        /// <summary>
        /// Bar layout: one row
        /// </summary>
        string BarRow { get; }

        /// <summary>
        /// Bar layout: one column
        /// </summary>
        string BarColumn { get; }

        /// <summary>
        /// Bar layout: a compact block
        /// </summary>
        string BarBlock { get; }

        /// <summary>
        /// Your own colour (9)
        /// </summary>
        string CustomColor { get; }

        /// <summary>
        /// Pick your own colour
        /// </summary>
        string PickColor { get; }

        /// <summary>
        /// Whiteboard button (W)
        /// </summary>
        string Whiteboard { get; }

        /// <summary>
        /// Blackboard button (K)
        /// </summary>
        string Blackboard { get; }

        /// <summary>
        /// Spotlight on: Ctrl+mouse wheel sizes it, F turns it off
        /// </summary>
        string SpotlightHint { get; }

        /// <summary>
        /// Clock and timer (W)
        /// </summary>
        string Clock { get; }

        /// <summary>
        /// Clock and timer
        /// </summary>
        string ClockTitle { get; }

        /// <summary>
        /// Current time
        /// </summary>
        string ClockCurrentTime { get; }

        /// <summary>
        /// Count down to a time
        /// </summary>
        string ClockUntil { get; }

        /// <summary>
        /// Count down a duration
        /// </summary>
        string ClockFor { get; }

        /// <summary>
        /// The time of day, e.g. 15:15
        /// </summary>
        string ClockUntilExample { get; }

        /// <summary>
        /// Minutes, e.g. 10, or 10:30 with seconds, or 1:00:00
        /// </summary>
        string ClockForExample { get; }

        /// <summary>
        /// until {0}
        /// </summary>
        string ClockUntilCaption { get; }

        /// <summary>
        /// left
        /// </summary>
        string ClockForCaption { get; }

        /// <summary>
        /// Show
        /// </summary>
        string ClockShow { get; }

        /// <summary>
        /// Hide
        /// </summary>
        string ClockHide { get; }



        /// <summary>
        /// Count down
        /// </summary>
        string ClockPresets { get; }

        /// <summary>
        /// {0} min
        /// </summary>
        string ClockMinutes { get; }

        /// <summary>
        /// Add time
        /// </summary>
        string ClockAdd { get; }

        /// <summary>
        /// Count down to
        /// </summary>
        string ClockUntilNext { get; }

        /// <summary>
        /// Camera or capture card as the background (V), right click picks the device
        /// </summary>
        string CaptureCard { get; }

        /// <summary>
        /// Tooltip of the Window button: mirror a window as the background (Shift+W)
        /// </summary>
        string MirrorWindow { get; }

        /// <summary>
        /// The menu of the Window button when there is no window to mirror
        /// </summary>
        string MirrorNone { get; }

        /// <summary>
        /// Menu item: a mirrored window without its title bar and frame
        /// </summary>
        string MirrorContentOnly { get; }

        /// <summary>
        /// {0} (the window title) is mirrored as the background, V shows the desktop again
        /// </summary>
        string MirrorHint { get; }

        /// <summary>
        /// The window {0} can't be mirrored
        /// </summary>
        string MirrorFailed { get; }

        /// <summary>
        /// {0} is the background, V shows the desktop again
        /// </summary>
        string CaptureCardHint { get; }

        /// <summary>
        /// The camera or capture card {0} can't be opened
        /// </summary>
        string CaptureCardFailed { get; }

        /// <summary>
        /// Looking for cameras and capture cards...
        /// </summary>
        string CaptureCardSearching { get; }

        /// <summary>
        /// No camera or capture card found
        /// </summary>
        string CaptureCardNone { get; }

        /// <summary>
        /// Play its sound (menu of the camera or capture card)
        /// </summary>
        string CaptureCardSound { get; }

        /// <summary>
        /// Volume (menu of the camera or capture card)
        /// </summary>
        string CaptureCardVolume { get; }

        /// <summary>
        /// The sound of {0} can't be played (the microphone isn't allowed, or no speakers)
        /// </summary>
        string CaptureCardSoundFailed { get; }

        /// <summary>
        /// No pointer over a background: the clicks would go to applications which can't be seen
        /// </summary>
        string BackgroundNoPointer { get; }



        /// <summary>
        /// Laser pointer button
        /// </summary>
        string Laser { get; }

        /// <summary>
        /// Laser pointer switched on
        /// </summary>
        string LaserHint { get; }

        /// <summary>
        /// Laser pointer switched off
        /// </summary>
        string LaserOffHint { get; }


        /// <summary>
        /// "Experimental:" before the beta notice, the same as the collage
        /// </summary>
        string ExperimentalTitle { get; }

        /// <summary>
        /// GreenBoard is a beta feature, shown the first time
        /// </summary>
        string ExperimentalNotice { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyPen { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHighlighter { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyPenColor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHighlighterColor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyColorNumber { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHoldLine { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHoldRectangle { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHoldEllipse { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHoldArrow { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyText { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyEmoji { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyStamp { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeySelect { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyThicker { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyThinner { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyUndo { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyClear { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyDelete { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyWhiteboard { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyBlackboard { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyCaptureCard { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyMirrorWindow { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyPointer { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyCursor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyLaser { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeySpotlight { get; }

        /// <summary>
        /// Key help: spotlight on the element under the mouse
        /// </summary>
        string KeySpotlightElement { get; }

        /// <summary>
        /// Key help: numbered step
        /// </summary>
        string KeyStep { get; }

        /// <summary>
        /// Key help: snap to the larger element
        /// </summary>
        string KeySnapLarger { get; }

        /// <summary>
        /// Key help: snap to the smaller element
        /// </summary>
        string KeySnapSmaller { get; }

        /// <summary>
        /// Key help: snapping on or off
        /// </summary>
        string KeySnapping { get; }

        /// <summary>
        /// Key help: your own colour
        /// </summary>
        string KeyCustomColor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyClock { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyMonitor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyBarMonitor { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyHelp { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyClose { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyWheelName { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyWheel { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyCtrlWheel { get; }

        /// <summary>
        /// The frozen zoom
        /// </summary>
        string Zoom { get; }

        /// <summary>
        /// The frozen zoom
        /// </summary>
        string ZoomStartHint { get; }

        /// <summary>
        /// The frozen zoom
        /// </summary>
        string ZoomHint { get; }

        /// <summary>
        /// The frozen zoom
        /// </summary>
        string ZoomFailed { get; }

        /// <summary>
        /// The frozen zoom
        /// </summary>
        string KeyZoom { get; }

        /// <summary>
        /// Clock settings: the break, full screen
        /// </summary>
        string ClockBreak { get; }

        /// <summary>
        /// The title on the break screen
        /// </summary>
        string ClockBreakTitle { get; }

        /// <summary>
        /// Key help: Ctrl+Shift+3 starts a break
        /// </summary>
        string KeyBreak { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string Freeze { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string FreezeHint { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string ExportDestination { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string ExportFailed { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string KeyFreeze { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string KeyCopy { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string KeySave { get; }

        /// <summary>
        /// Freeze and export
        /// </summary>
        string KeyDestination { get; }

        /// <summary>
        /// Blur pen tooltip
        /// </summary>
        string Blur { get; }

        /// <summary>
        /// Redact box tooltip
        /// </summary>
        string Redact { get; }

        /// <summary>
        /// Hint when the blur pen froze the monitor
        /// </summary>
        string BlurFrozenHint { get; }

        /// <summary>
        /// Key help: blur pen
        /// </summary>
        string KeyBlur { get; }

        /// <summary>
        /// Key help: redact box
        /// </summary>
        string KeyRedact { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Pointer
        /// </summary>
        string LabelPointer { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Select
        /// </summary>
        string LabelSelect { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Pen
        /// </summary>
        string LabelPen { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Highlighter
        /// </summary>
        string LabelHighlighter { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Line
        /// </summary>
        string LabelLine { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Arrow
        /// </summary>
        string LabelArrow { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Rectangle
        /// </summary>
        string LabelRectangle { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Ellipse
        /// </summary>
        string LabelEllipse { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Text
        /// </summary>
        string LabelText { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Step
        /// </summary>
        string LabelStep { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Blur
        /// </summary>
        string LabelBlur { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Redact
        /// </summary>
        string LabelRedact { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Emoji
        /// </summary>
        string LabelEmoji { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Stamp
        /// </summary>
        string LabelStamp { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Colour
        /// </summary>
        string LabelColor { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Snap
        /// </summary>
        string LabelSnap { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Cursor
        /// </summary>
        string LabelCursor { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Undo
        /// </summary>
        string LabelUndo { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Clear
        /// </summary>
        string LabelClear { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Laser
        /// </summary>
        string LabelLaser { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Spotlight
        /// </summary>
        string LabelSpotlight { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Zoom
        /// </summary>
        string LabelZoom { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Freeze
        /// </summary>
        string LabelFreeze { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Clock
        /// </summary>
        string LabelClock { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Whiteboard
        /// </summary>
        string LabelWhiteboard { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Blackboard
        /// </summary>
        string LabelBlackboard { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Camera
        /// </summary>
        string LabelCamera { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Window (to mirror)
        /// </summary>
        string LabelWindow { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Share
        /// </summary>
        string LabelShare { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Monitor
        /// </summary>
        string LabelMonitor { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Keys
        /// </summary>
        string LabelKeys { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Close
        /// </summary>
        string LabelClose { get; }

        /// <summary>
        /// The bar: the mouse and the keys go to GreenBoard
        /// </summary>
        string InputGreenBoard { get; }

        /// <summary>
        /// The bar: the mouse and the keys go to the applications below (pointer)
        /// </summary>
        string InputApplications { get; }

        /// <summary>
        /// Right click menu of the bar: a name under each button
        /// </summary>
        string BarNames { get; }
    }
}
