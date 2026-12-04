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
using System.Linq;
using System.Windows.Input;
using Dapplo.Ini;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Plugin.GreenBoard.Recipes;

namespace Greenshot.Plugin.GreenBoard;

/// <summary>
/// The actions of GreenBoard which have keys, and the baselines to start from: Greenshot (ZoomIt's keys, PowerPoint's Ctrl keys of
/// the slide show where ZoomIt has nothing, and GreenBoard's own), ZoomIt and PowerPoint. The ids are the names in the ini
/// (KeyOverrides), they stay the same over versions.
/// </summary>
internal static class GreenBoardKeys
{
    internal const string Pen = "pen";
    internal const string Highlighter = "highlighter";
    internal const string CustomColor = "color.custom";
    internal const string Text = "text";
    internal const string Blur = "blur";
    internal const string Redact = "redact";
    internal const string Emoji = "emoji";
    internal const string Stamp = "stamp";
    internal const string Select = "select";
    internal const string Thicker = "thicker";
    internal const string Thinner = "thinner";
    internal const string Undo = "undo";
    internal const string Clear = "clear";
    internal const string Delete = "delete";
    internal const string Board = "board";
    internal const string Whiteboard = "board.white";
    internal const string Blackboard = "board.black";
    internal const string Camera = "camera";
    internal const string MirrorActive = "mirror.active";
    internal const string MirrorList = "mirror.list";
    internal const string Pointer = "pointer";
    internal const string Cursor = "cursor";
    internal const string Laser = "laser";
    internal const string Spotlight = "spotlight";
    internal const string SpotlightElement = "spotlight.element";
    internal const string Step = "step";
    internal const string Snapping = "snapping";
    internal const string SnapLarger = "snap.larger";
    internal const string SnapSmaller = "snap.smaller";
    internal const string Freeze = "freeze";
    internal const string Zoom = "zoom";
    internal const string Copy = "copy";
    internal const string Save = "save";
    internal const string Destination = "destination";
    internal const string Clock = "clock";
    internal const string Break = "break";
    internal const string Monitor = "monitor";
    internal const string BarMonitor = "bar.monitor";
    internal const string HoldLine = "hold.line";
    internal const string HoldRectangle = "hold.rectangle";
    internal const string HoldEllipse = "hold.ellipse";
    internal const string HoldArrow = "hold.arrow";
    internal const string HoldNoSnap = "hold.nosnap";
    internal const string TextRight = "text.right";
    internal const string CenterCursor = "cursor.center";
    internal const string HideDrawings = "drawings.hide";
    internal const string RegionCopy = "region.copy";
    internal const string RegionSave = "region.save";
    internal const string RegionText = "region.text";
    internal const string WheelSize = "wheel.size";
    internal const string WheelZoom = "wheel.zoom";
    internal const string WheelSpotlight = "wheel.spotlight";
    internal const string ClickClose = "click.close";
    internal const string Help = "help";
    internal const string Close = "close";

    /// <summary>
    /// The colours of the palette, in its order: red, green, blue, yellow, orange, pink, black, white
    /// </summary>
    internal static readonly string[] ColorIds = { "red", "green", "blue", "yellow", "orange", "pink", "black", "white" };

    private static readonly Func<IGreenBoardLanguage, string>[] ColorNames =
    {
        texts => texts.ColorRed, texts => texts.ColorGreen, texts => texts.ColorBlue, texts => texts.ColorYellow,
        texts => texts.ColorOrange, texts => texts.ColorPink, texts => texts.ColorBlack, texts => texts.ColorWhite
    };

    // ZoomIt's pen colours: R, G, B, Y, O, P
    private static readonly Key[] ColorLetters = { Key.R, Key.G, Key.B, Key.Y, Key.O, Key.P, Key.None, Key.None };

    internal static string PenColor(int index) => "pen." + ColorIds[index];

    internal static string HighlighterColor(int index) => "highlighter." + ColorIds[index];

    internal static string ColorNumber(int index) => "color." + (index + 1);

    /// <summary>
    /// The actions in the order of the key help (F1) and the editor
    /// </summary>
    internal static IReadOnlyList<KeyMapAction> Actions(IGreenBoardLanguage texts)
    {
        var actions = new List<KeyMapAction>
        {
            new KeyMapAction(Pen, () => texts.KeyPen),
            new KeyMapAction(Highlighter, () => texts.KeyHighlighter)
        };
        for (int i = 0; i < ColorIds.Length; i++)
        {
            int index = i;
            actions.Add(new KeyMapAction(PenColor(i), () => string.Format(texts.MapPenColor, ColorNames[index](texts))));
        }
        for (int i = 0; i < ColorIds.Length; i++)
        {
            int index = i;
            actions.Add(new KeyMapAction(HighlighterColor(i), () => string.Format(texts.MapHighlighterColor, ColorNames[index](texts))));
        }
        for (int i = 0; i < ColorIds.Length; i++)
        {
            int index = i;
            actions.Add(new KeyMapAction(ColorNumber(i), () => string.Format(texts.MapColor, ColorNames[index](texts))));
        }
        actions.AddRange(new[]
        {
            new KeyMapAction(CustomColor, () => texts.KeyCustomColor),
            // Keys held while drawing with the pen (ZoomIt)
            new KeyMapAction(HoldLine, () => texts.KeyHoldLine, input: KeyMouse.Drag),
            new KeyMapAction(HoldRectangle, () => texts.KeyHoldRectangle, input: KeyMouse.Drag),
            new KeyMapAction(HoldEllipse, () => texts.KeyHoldEllipse, input: KeyMouse.Drag),
            new KeyMapAction(HoldArrow, () => texts.KeyHoldArrow, input: KeyMouse.Drag),
            new KeyMapAction(HoldNoSnap, () => texts.KeyHoldNoSnap, input: KeyMouse.Drag),
            new KeyMapAction(Text, () => texts.KeyText),
            new KeyMapAction(TextRight, () => texts.KeyTextRight),
            new KeyMapAction(Blur, () => texts.KeyBlur),
            new KeyMapAction(Redact, () => texts.KeyRedact),
            new KeyMapAction(Emoji, () => texts.KeyEmoji),
            new KeyMapAction(Stamp, () => texts.KeyStamp),
            new KeyMapAction(Select, () => texts.KeySelect),
            new KeyMapAction(Thicker, () => texts.KeyThicker),
            new KeyMapAction(Thinner, () => texts.KeyThinner),
            new KeyMapAction(Undo, () => texts.KeyUndo),
            new KeyMapAction(Clear, () => texts.KeyClear),
            new KeyMapAction(Delete, () => texts.KeyDelete),
            new KeyMapAction(HideDrawings, () => texts.KeyHideDrawings),
            new KeyMapAction(Board, () => texts.KeyBoard),
            new KeyMapAction(Whiteboard, () => texts.KeyWhiteboard),
            new KeyMapAction(Blackboard, () => texts.KeyBlackboard),
            new KeyMapAction(Camera, () => texts.KeyCaptureCard),
            new KeyMapAction(MirrorActive, () => texts.KeyMirrorActive),
            new KeyMapAction(MirrorList, () => texts.KeyMirrorWindow),
            new KeyMapAction(Pointer, () => string.Format(texts.KeyPointer, GreenBoardRecipes.GetHotkey())),
            new KeyMapAction(Cursor, () => texts.KeyCursor),
            new KeyMapAction(CenterCursor, () => texts.KeyCenterCursor),
            new KeyMapAction(Laser, () => texts.KeyLaser),
            new KeyMapAction(Spotlight, () => texts.KeySpotlight),
            new KeyMapAction(SpotlightElement, () => texts.KeySpotlightElement),
            new KeyMapAction(Step, () => texts.KeyStep),
            new KeyMapAction(Snapping, () => texts.KeySnapping),
            new KeyMapAction(SnapLarger, () => texts.KeySnapLarger),
            new KeyMapAction(SnapSmaller, () => texts.KeySnapSmaller),
            new KeyMapAction(Freeze, () => texts.KeyFreeze),
            new KeyMapAction(Zoom, () => texts.KeyZoom),
            new KeyMapAction(Copy, () => texts.KeyCopy),
            new KeyMapAction(Save, () => texts.KeySave),
            new KeyMapAction(Destination, () => texts.KeyDestination),
            new KeyMapAction(RegionCopy, () => texts.KeyRegionCopy),
            new KeyMapAction(RegionSave, () => texts.KeyRegionSave),
            new KeyMapAction(RegionText, () => texts.KeyRegionText),
            new KeyMapAction(Clock, () => texts.KeyClock),
            new KeyMapAction(Break, () => texts.KeyBreak),
            new KeyMapAction(Monitor, () => texts.KeyMonitor),
            new KeyMapAction(BarMonitor, () => texts.KeyBarMonitor),
            // The wheel: the thickness (or the size of the text) while drawing, the zoom while zoomed, the spotlight
            new KeyMapAction(WheelSize, () => texts.KeyWheel, input: KeyMouse.Wheel, scope: "draw"),
            new KeyMapAction(WheelZoom, () => texts.KeyZoomWheel, input: KeyMouse.Wheel, scope: "zoom"),
            // While the spotlight is on its wheel comes first
            new KeyMapAction(WheelSpotlight, () => texts.KeyCtrlWheel, input: KeyMouse.Wheel, scope: "spotlight"),
            new KeyMapAction(ClickClose, () => texts.KeyClose, input: KeyMouse.RightClick),
            // The way to the keys and the way out stay where they are
            new KeyMapAction(Help, () => texts.KeyHelp, isFixed: true),
            new KeyMapAction(Close, () => texts.KeyClose, isFixed: true)
        });
        return actions;
    }

    private static KeyMapChord[] Keys(params KeyMapChord[] chords) => chords;

    private static KeyMapChord K(Key key, ModifierKeys modifiers = ModifierKeys.None) => new KeyMapChord(key, modifiers);

    private static KeyMapChord Hold(ModifierKeys modifiers, Key key = Key.None) => new KeyMapChord(key, modifiers, KeyMouse.Drag);

    private static KeyMapChord Wheel(ModifierKeys modifiers = ModifierKeys.None) => new KeyMapChord(Key.None, modifiers, KeyMouse.Wheel);

    /// <summary>
    /// The actions which have ZoomIt's keys (v12.31) in the ZoomIt baseline, they are locked there
    /// </summary>
    private static IEnumerable<string> ZoomItKeys =>
        Enumerable.Range(0, 6).SelectMany(i => new[] { PenColor(i), HighlighterColor(i) }).Concat(new[]
        {
            HoldLine, HoldRectangle, HoldEllipse, HoldArrow, Text, TextRight, Blur, Thicker, Thinner, Undo, Clear, Whiteboard, Blackboard,
            CenterCursor, Copy, Save, RegionCopy, RegionSave, RegionText, Zoom, WheelSize, WheelZoom, Break, ClickClose, Close
        });

    /// <summary>
    /// The actions which have the keys of PowerPoint's slide show in the PowerPoint baseline, they are locked there
    /// </summary>
    private static IEnumerable<string> PowerPointKeys => new[]
    {
        Pen, Highlighter, Pointer, Clear, Cursor, Laser, Whiteboard, Blackboard, HideDrawings, Close
    };

    /// <summary>
    /// The Greenshot baseline takes the keys of ZoomIt and PowerPoint, those are locked; not where it differs (K cycles the boards,
    /// Space is the pointer, Ctrl+3 the clock, no right click)
    /// </summary>
    private static IEnumerable<string> GreenshotLocked => ZoomItKeys.Concat(PowerPointKeys)
        .Except(new[] { Whiteboard, Blackboard, CenterCursor, Break, ClickClose }).Concat(new[] { Help });

    private static KeyMapBaseline _greenshot;
    private static IReadOnlyList<KeyMapBaseline> _baselines;

    /// <summary>
    /// The keys of GreenBoard: ZoomIt's, PowerPoint's Ctrl keys of the slide show where ZoomIt has nothing, and its own
    /// </summary>
    internal static KeyMapBaseline Greenshot => _greenshot ??= CreateGreenshot();

    private static KeyMapBaseline CreateGreenshot()
    {
        var keys = new Dictionary<string, KeyMapChord[]>
        {
            [Pen] = Keys(K(Key.P, ModifierKeys.Control)),
            [Highlighter] = Keys(K(Key.I, ModifierKeys.Control)),
            [CustomColor] = Keys(K(Key.D9)),
            [Text] = Keys(K(Key.T)),
            [Blur] = Keys(K(Key.X)),
            [Redact] = Keys(K(Key.X, ModifierKeys.Shift)),
            [Emoji] = Keys(K(Key.OemPeriod), K(Key.Decimal)),
            [Stamp] = Keys(K(Key.K, ModifierKeys.Control | ModifierKeys.Shift)),
            [Select] = Keys(K(Key.S)),
            [Thicker] = Keys(K(Key.Up), K(Key.OemPlus), K(Key.Add)),
            [Thinner] = Keys(K(Key.Down), K(Key.OemMinus), K(Key.Subtract)),
            [Undo] = Keys(K(Key.Z, ModifierKeys.Control)),
            [Clear] = Keys(K(Key.E)),
            [Delete] = Keys(K(Key.Delete), K(Key.Back)),
            [Board] = Keys(K(Key.K)),
            [Camera] = Keys(K(Key.V)),
            [MirrorActive] = Keys(K(Key.W)),
            [MirrorList] = Keys(K(Key.W, ModifierKeys.Shift)),
            [Pointer] = Keys(K(Key.Space), K(Key.A, ModifierKeys.Control)),
            [Cursor] = Keys(K(Key.C), K(Key.H, ModifierKeys.Control)),
            [Laser] = Keys(K(Key.L, ModifierKeys.Control)),
            [Spotlight] = Keys(K(Key.F)),
            [SpotlightElement] = Keys(K(Key.F, ModifierKeys.Shift)),
            [Step] = Keys(K(Key.N)),
            [Snapping] = Keys(K(Key.S, ModifierKeys.Shift)),
            [SnapLarger] = Keys(K(Key.PageUp)),
            [SnapSmaller] = Keys(K(Key.PageDown)),
            [Freeze] = Keys(K(Key.L)),
            [Zoom] = Keys(K(Key.D1, ModifierKeys.Control)),
            [Copy] = Keys(K(Key.C, ModifierKeys.Control)),
            [Save] = Keys(K(Key.S, ModifierKeys.Control)),
            [Destination] = Keys(K(Key.D, ModifierKeys.Control)),
            [Clock] = Keys(K(Key.D3, ModifierKeys.Control)),
            [Break] = Keys(K(Key.D3, ModifierKeys.Control | ModifierKeys.Shift)),
            [Monitor] = Keys(K(Key.M)),
            [BarMonitor] = Keys(K(Key.M, ModifierKeys.Shift)),
            [HoldLine] = Keys(Hold(ModifierKeys.Shift)),
            [HoldRectangle] = Keys(Hold(ModifierKeys.Control)),
            [HoldEllipse] = Keys(Hold(ModifierKeys.None, Key.Tab)),
            [HoldArrow] = Keys(Hold(ModifierKeys.Control | ModifierKeys.Shift)),
            [HoldNoSnap] = Keys(Hold(ModifierKeys.Alt)),
            [TextRight] = Keys(K(Key.T, ModifierKeys.Shift)),
            // PowerPoint's show or hide the ink
            [HideDrawings] = Keys(K(Key.M, ModifierKeys.Control)),
            // ZoomIt's region (snip) and crop keys
            [RegionCopy] = Keys(K(Key.D6, ModifierKeys.Control), K(Key.C, ModifierKeys.Control | ModifierKeys.Shift)),
            [RegionSave] = Keys(K(Key.D6, ModifierKeys.Control | ModifierKeys.Shift), K(Key.S, ModifierKeys.Control | ModifierKeys.Shift)),
            [RegionText] = Keys(K(Key.D6, ModifierKeys.Control | ModifierKeys.Alt)),
            [WheelSize] = Keys(Wheel(), Wheel(ModifierKeys.Control)),
            [WheelZoom] = Keys(Wheel()),
            [WheelSpotlight] = Keys(Wheel(ModifierKeys.Control)),
            [Help] = Keys(K(Key.F1)),
            [Close] = Keys(K(Key.Escape))
        };
        for (int i = 0; i < ColorIds.Length; i++)
        {
            // The number pad works the same (CaptureKeyRegistry)
            keys[ColorNumber(i)] = Keys(K(Key.D1 + i));
            if (ColorLetters[i] != Key.None)
            {
                keys[PenColor(i)] = Keys(K(ColorLetters[i]));
                keys[HighlighterColor(i)] = Keys(K(ColorLetters[i], ModifierKeys.Shift));
            }
        }
        return new KeyMapBaseline("Greenshot", () => "Greenshot", keys, GreenshotLocked);
    }

    /// <summary>
    /// Greenshot, ZoomIt and PowerPoint (slide show)
    /// </summary>
    internal static IReadOnlyList<KeyMapBaseline> Baselines => _baselines ??= new[]
    {
        Greenshot,
        // ZoomIt: W the whiteboard, K the blackboard, Ctrl+3 starts the break, Space centres the cursor, Ctrl+wheel the thickness,
        // a right click leaves
        Greenshot.With("ZoomIt", () => "ZoomIt", new Dictionary<string, KeyMapChord[]>
        {
            [CenterCursor] = Keys(K(Key.Space)),
            [WheelSize] = Keys(Wheel(ModifierKeys.Control)),
            [WheelSpotlight] = Keys(Wheel(ModifierKeys.Control)),
            [ClickClose] = Keys(new KeyMapChord(Key.None, ModifierKeys.None, KeyMouse.RightClick)),
            [Whiteboard] = Keys(K(Key.W)),
            [Blackboard] = Keys(K(Key.K)),
            [Break] = Keys(K(Key.D3, ModifierKeys.Control)),
            [Clock] = Keys(K(Key.D3, ModifierKeys.Control | ModifierKeys.Shift)),
            [Board] = Keys(),
            [MirrorActive] = Keys()
        }, ZoomItKeys),
        // The slide show of PowerPoint: B or . a black screen, W or , a white screen; Ctrl+P, Ctrl+I, Ctrl+A, Ctrl+L, Ctrl+H and E
        // are the same as Greenshot's
        Greenshot.With("PowerPoint", () => "PowerPoint", new Dictionary<string, KeyMapChord[]>
        {
            [Blackboard] = Keys(K(Key.B), K(Key.OemPeriod)),
            [Whiteboard] = Keys(K(Key.W), K(Key.OemComma)),
            [Board] = Keys(),
            [MirrorActive] = Keys()
        }, PowerPointKeys)
    };

    /// <summary>
    /// The baseline in the configuration
    /// </summary>
    internal static KeyMapBaseline Current(IGreenBoardConfiguration configuration) => KeyMap.FindBaseline(Baselines, configuration?.KeyBaseline);

    /// <summary>
    /// The keys of the action with the configuration: the user's own, else those of the baseline
    /// </summary>
    internal static IReadOnlyList<KeyMapChord> KeysOf(IReadOnlyList<KeyMapAction> actions, IGreenBoardConfiguration configuration, string actionId)
    {
        var action = actions.FirstOrDefault(a => a.Id == actionId);
        return action == null ? Array.Empty<KeyMapChord>() : KeyMap.KeysOf(action, Current(configuration), configuration?.KeyOverrides);
    }

    internal static IGreenBoardConfiguration Configuration => IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
}
