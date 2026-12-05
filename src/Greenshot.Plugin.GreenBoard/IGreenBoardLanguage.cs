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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string PenKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string HighlighterKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string TextKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string PointerKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string UndoKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string ClearKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string NextMonitorKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string DrawHintKeys { get; }








        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string SelectKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string HideCursorKeys { get; }

        /// <summary>
        /// Thickness {0}
        /// </summary>
        string ThicknessHint { get; }

        /// <summary>
        /// Text size {0}
        /// </summary>
        string TextSizeHint { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string CursorHiddenHintKeys { get; }

        /// <summary>
        /// Mouse cursor shown
        /// </summary>
        string CursorShownHint { get; }


        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string EmojiKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string StampKeys { get; }

        /// <summary>
        /// No stamps: the Stamps plugin isn't there or its folder is empty
        /// </summary>
        string StampsNone { get; }

        /// <summary>
        /// Edit stamps...
        /// </summary>
        string EditStamps { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string SpotlightKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string StepKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string SpotlightElementHintKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string SnappingKeys { get; }

        /// <summary>
        /// Shown when snapping turns on
        /// </summary>
        string SnappingOnHint { get; }

        /// <summary>
        /// Shown when snapping turns off
        /// </summary>
        string SnappingOffHint { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string MoveBarLayoutKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string CustomColorKeys { get; }

        /// <summary>
        /// Pick your own colour
        /// </summary>
        string PickColor { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string BoardKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string SpotlightHintKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string ClockKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string CaptureCardKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string MirrorWindowKeys { get; }

        /// <summary>
        /// The menu of the Window button when there is no window to mirror
        /// </summary>
        string MirrorNone { get; }

        /// <summary>
        /// Menu item: a mirrored window without its title bar and frame
        /// </summary>
        string MirrorContentOnly { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string MirrorHintKeys { get; }

        /// <summary>
        /// The window {0} can't be mirrored
        /// </summary>
        string MirrorFailed { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string CaptureCardHintKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string LaserKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string LaserHintKeys { get; }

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
        /// Key map: the pen in a colour, {0} the colour
        /// </summary>
        string MapPenColor { get; }

        /// <summary>
        /// Key map: the highlighter in a colour, {0} the colour
        /// </summary>
        string MapHighlighterColor { get; }

        /// <summary>
        /// Key map: a colour, {0} the colour
        /// </summary>
        string MapColor { get; }

        /// <summary>
        /// Key help: the whiteboard
        /// </summary>
        string KeyWhiteboard { get; }

        /// <summary>
        /// Key help: the blackboard
        /// </summary>
        string KeyBlackboard { get; }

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
        /// Key help: remove the selected drawing, without a selection the last one
        /// </summary>
        string KeyDeleteDrawing { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyBoard { get; }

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
        string KeyMirrorActive { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string ZoomStartHintKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string FreezeKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string FreezeHintKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string ExportDestinationKeys { get; }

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
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string BlurKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string RedactKeys { get; }

        /// <summary>
        /// The tooltip or hint, {0} (and {1}) the keys of now (key map)
        /// </summary>
        string BlurFrozenHintKeys { get; }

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
        /// Name under a button when the bar shows names: Board
        /// </summary>
        string LabelBoard { get; }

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

        /// <summary>
        /// Key help: held while drawing, no snapping
        /// </summary>
        string KeyHoldNoSnap { get; }

        /// <summary>
        /// Key help: right-aligned text
        /// </summary>
        string KeyTextRight { get; }

        /// <summary>
        /// Key help: hide or show the drawings
        /// </summary>
        string KeyHideDrawings { get; }

        /// <summary>
        /// Key help: the mouse cursor to the middle
        /// </summary>
        string KeyCenterCursor { get; }

        /// <summary>
        /// Key help: copy a region
        /// </summary>
        string KeyRegionCopy { get; }

        /// <summary>
        /// Key help: save a region
        /// </summary>
        string KeyRegionSave { get; }

        /// <summary>
        /// Key help: the text of a region (OCR)
        /// </summary>
        string KeyRegionText { get; }

        /// <summary>
        /// Key help: the wheel while zoomed
        /// </summary>
        string KeyZoomWheel { get; }

        /// <summary>
        /// Hint: drag around the region
        /// </summary>
        string RegionHint { get; }

        /// <summary>
        /// Hint: drawings hidden, {0} the keys which show them
        /// </summary>
        string DrawingsHiddenHint { get; }

        /// <summary>
        /// Hint: drawings shown
        /// </summary>
        string DrawingsShownHint { get; }

        /// <summary>
        /// Key help: a right click does what Esc does (ZoomIt)
        /// </summary>
        string KeyClickClose { get; }

        /// <summary>
        /// Key help: zoom into the live monitor, on a frozen monitor into its picture
        /// </summary>
        string KeyLiveZoom { get; }

        /// <summary>
        /// Key help: zoom in while the view follows the mouse
        /// </summary>
        string KeyZoomIn { get; }

        /// <summary>
        /// Key help: zoom out while the view follows the mouse
        /// </summary>
        string KeyZoomOut { get; }

        /// <summary>
        /// Key help: draw on the live monitor (ZoomIt's LiveDraw)
        /// </summary>
        string KeyLiveDraw { get; }

        /// <summary>
        /// Key help: switch whether the live zoom shows the monitor with the mouse, also another one
        /// </summary>
        string KeyZoomMouseMonitor { get; }

        /// <summary>
        /// Hint: the live zoom shows the monitor with the mouse again
        /// </summary>
        string ZoomMouseMonitorOnHint { get; }

        /// <summary>
        /// Hint: the live zoom stays on GreenBoard's monitor
        /// </summary>
        string ZoomMouseMonitorOffHint { get; }

        /// <summary>
        /// Key help: record a video of the monitor
        /// </summary>
        string KeyRecord { get; }

        /// <summary>
        /// Key help: record a video of a region
        /// </summary>
        string KeyRecordRegion { get; }

        /// <summary>
        /// Key help: record a video of the window under the mouse
        /// </summary>
        string KeyRecordWindow { get; }

        /// <summary>
        /// Key help: a break with a countdown, its length in the settings
        /// </summary>
        string KeyBreakTimer { get; }

        /// <summary>
        /// Key help: a minute more for the break
        /// </summary>
        string KeyBreakLonger { get; }

        /// <summary>
        /// Key help: a minute less for the break
        /// </summary>
        string KeyBreakShorter { get; }

        /// <summary>
        /// Key help: the wheel on a break
        /// </summary>
        string KeyBreakWheel { get; }

        /// <summary>
        /// Hint: the live zoom started, {0} the keys which end it
        /// </summary>
        string LiveZoomHintKeys { get; }

        /// <summary>
        /// Tooltip of the zoom button, {0} its keys
        /// </summary>
        string ZoomButtonKeys { get; }

        /// <summary>
        /// Tooltip of the record button, {0} its keys
        /// </summary>
        string RecordKeys { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Record
        /// </summary>
        string LabelRecord { get; }

        /// <summary>
        /// Hint: drag around the region to record
        /// </summary>
        string RecordRegionHint { get; }

        /// <summary>
        /// Hint: the video is saved, {0} the file
        /// </summary>
        string RecordingSavedHint { get; }

        /// <summary>
        /// Hint: the video can't be recorded, {0} why
        /// </summary>
        string RecordingFailed { get; }

        /// <summary>
        /// Settings: the heading of the behaviour options
        /// </summary>
        string LabelBehavior { get; }

        /// <summary>
        /// Settings: ZoomIt's zoom, the view follows the mouse until a click
        /// </summary>
        string SettingZoomFollowsUntilClick { get; }

        /// <summary>
        /// Settings: the length of a break in minutes
        /// </summary>
        string SettingBreakMinutes { get; }

        /// <summary>
        /// Settings: the break hides when another window is activated
        /// </summary>
        string SettingBreakHides { get; }

        /// <summary>
        /// Settings: the sound in the videos
        /// </summary>
        string SettingRecordingAudio { get; }

        /// <summary>
        /// Settings: videos without sound
        /// </summary>
        string RecordingAudioNone { get; }

        /// <summary>
        /// Settings: videos with the sound of the computer
        /// </summary>
        string RecordingAudioSystem { get; }

        /// <summary>
        /// Settings: videos with the microphone
        /// </summary>
        string RecordingAudioMicrophone { get; }

        /// <summary>
        /// Settings: videos with the sound of the computer and the microphone
        /// </summary>
        string RecordingAudioBoth { get; }

        /// <summary>
        /// Settings: the folder for the videos
        /// </summary>
        string SettingRecordingDirectory { get; }

        /// <summary>
        /// Settings: tooltip of the button which picks the folder for the videos
        /// </summary>
        string RecordingDirectoryBrowse { get; }

        /// <summary>
        /// Settings: the live zoom shows the monitor with the mouse
        /// </summary>
        string SettingZoomMonitorWithMouse { get; }

        /// <summary>
        /// Settings: the heading of the animation options
        /// </summary>
        string LabelAnimations { get; }

        /// <summary>
        /// Settings: play Lottie animations, turning it on downloads the player
        /// </summary>
        string SettingAnimations { get; }

        /// <summary>
        /// Settings and the animation picker: opens the Animations folder
        /// </summary>
        string OpenAnimationsFolder { get; }

        /// <summary>
        /// Settings: the line before the links to sites with free animations
        /// </summary>
        string AnimationsFindMore { get; }

        /// <summary>
        /// Settings: the animation shown in the break
        /// </summary>
        string SettingBreakAnimation { get; }

        /// <summary>
        /// Settings: no animation in the break
        /// </summary>
        string BreakAnimationNone { get; }

        /// <summary>
        /// Settings: a random animation in each break
        /// </summary>
        string BreakAnimationRandom { get; }

        /// <summary>
        /// Title of the download window of the animation player
        /// </summary>
        string AnimationsDownloadTitle { get; }

        /// <summary>
        /// The question before the download: {0} MB, {1} a line break, {2} where it comes from, {3} the folder
        /// </summary>
        string AnimationsDownloadQuestion { get; }

        /// <summary>
        /// The button which downloads
        /// </summary>
        string AnimationsDownloadButton { get; }

        /// <summary>
        /// The button which downloads nothing
        /// </summary>
        string AnimationsDownloadLater { get; }

        /// <summary>
        /// Shown while downloading
        /// </summary>
        string AnimationsDownloadRunning { get; }

        /// <summary>
        /// The button which closes the window while the download goes on
        /// </summary>
        string AnimationsDownloadInform { get; }

        /// <summary>
        /// MB received of MB
        /// </summary>
        string AnimationsDownloadProgress { get; }

        /// <summary>
        /// The download ended, the player is there
        /// </summary>
        string AnimationsDownloadReady { get; }

        /// <summary>
        /// The download was cancelled
        /// </summary>
        string AnimationsDownloadCancelled { get; }

        /// <summary>
        /// The download failed, {0} the reason
        /// </summary>
        string AnimationsDownloadFailed { get; }

        /// <summary>
        /// The button which closes the window after the download
        /// </summary>
        string AnimationsDownloadClose { get; }

        /// <summary>
        /// The tooltip or hint, {0} the keys of now (key map)
        /// </summary>
        string AnimationKeys { get; }

        /// <summary>
        /// Name under a button when the bar shows names: Animation
        /// </summary>
        string LabelAnimation { get; }

        /// <summary>
        /// Key help (F1): what the key does
        /// </summary>
        string KeyAnimation { get; }

        /// <summary>
        /// No animations to pick: {0} the folder
        /// </summary>
        string AnimationsNone { get; }

        /// <summary>
        /// The category of Greenshot's own animations in the picker
        /// </summary>
        string AnimationsOwnCategory { get; }

        /// <summary>
        /// An animation which can't be played, {0} its name
        /// </summary>
        string AnimationFailed { get; }

        /// <summary>
        /// The animations are off or the player isn't there
        /// </summary>
        string AnimationsOff { get; }
    

        /// <summary>
        /// Key help (F1) and key map: Q and then the number of a quick animation
        /// </summary>
        string KeyQuickAnimation { get; }

        /// <summary>
        /// Key help (F1) and key map: the panel of the quick animations
        /// </summary>
        string KeyQuickAnimationPanel { get; }

        /// <summary>
        /// Hint after the key of the quick animations: {0} the numbers and names
        /// </summary>
        string QuickAnimationChoose { get; }

        /// <summary>
        /// The title of the panel of the quick animations and the name of its button
        /// </summary>
        string LabelQuickAnimations { get; }

        /// <summary>
        /// Tooltip of the bar button of the panel, {0} its keys
        /// </summary>
        string QuickAnimationPanelKeys { get; }

        /// <summary>
        /// A place on the monitor: the whole monitor
        /// </summary>
        string PlaceWhole { get; }

        /// <summary>
        /// Settings: the heading of the quick animations
        /// </summary>
        string SettingQuickAnimations { get; }

        /// <summary>
        /// Settings: the column of the keys
        /// </summary>
        string QuickAnimationKey { get; }

        /// <summary>
        /// Settings: the column of the animations
        /// </summary>
        string QuickAnimationAnimation { get; }

        /// <summary>
        /// Settings: the column of the places
        /// </summary>
        string QuickAnimationPlace { get; }

        /// <summary>
        /// Settings: the column of the sizes
        /// </summary>
        string QuickAnimationSize { get; }

        /// <summary>
        /// Settings: the column of loop or once
        /// </summary>
        string QuickAnimationLoop { get; }

        /// <summary>
        /// Hint: the quick animation {0} has no animation
        /// </summary>
        string QuickAnimationNone { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceMiddle { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceTop { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceBottom { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceTopLeft { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceTopRight { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceBottomLeft { get; }

        /// <summary>
        /// A place on the monitor
        /// </summary>
        string PlaceBottomRight { get; }

        /// <summary>
        /// A place on the monitor: where the mouse is
        /// </summary>
        string PlaceMouse { get; }
    }
}
