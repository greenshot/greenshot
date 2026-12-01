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
        /// P pen, H highlighter, L line, A arrow, R rectangle, E ellipse, T text
        /// </summary>
        string HelpTools { get; }

        /// <summary>
        /// 1 to 7: red, green, blue, yellow, orange, black, white
        /// </summary>
        string HelpColors { get; }

        /// <summary>
        /// Mouse wheel or + and -: thicker or thinner
        /// </summary>
        string HelpThickness { get; }

        /// <summary>
        /// Ctrl+Z undo, Delete clear all
        /// </summary>
        string HelpEdit { get; }

        /// <summary>
        /// Space: pointer, the clicks go to the applications below. {0}: draw again
        /// </summary>
        string HelpPointer { get; }

        /// <summary>
        /// M: next monitor
        /// </summary>
        string HelpMonitor { get; }

        /// <summary>
        /// Esc: close GreenBoard, the drawings are gone
        /// </summary>
        string HelpClose { get; }

        /// <summary>
        /// Select and move (S)
        /// </summary>
        string Select { get; }

        /// <summary>
        /// Hide the mouse cursor while drawing (C)
        /// </summary>
        string HideCursor { get; }

        /// <summary>
        /// Drag to move the bar
        /// </summary>
        string MoveBar { get; }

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
        /// C: hide or show the mouse cursor while drawing
        /// </summary>
        string HelpCursor { get; }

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
        /// F: spotlight around the mouse, Ctrl+mouse wheel sizes it
        /// </summary>
        string HelpSpotlight { get; }

        /// <summary>
        /// W: clock, countdown to a time or for a duration; drag it to move it
        /// </summary>
        string HelpClock { get; }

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
        /// V: a camera or capture card as the background, or the desktop again
        /// </summary>
        string HelpCaptureCard { get; }

        /// <summary>
        /// W: whiteboard, K: blackboard
        /// </summary>
        string HelpBoard { get; }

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
        /// Ctrl+L: laser pointer
        /// </summary>
        string HelpLaser { get; }

        /// <summary>
        /// "Experimental:" before the beta notice, the same as the collage
        /// </summary>
        string ExperimentalTitle { get; }

        /// <summary>
        /// GreenBoard is a beta feature, shown the first time
        /// </summary>
        string ExperimentalNotice { get; }
    }
}
