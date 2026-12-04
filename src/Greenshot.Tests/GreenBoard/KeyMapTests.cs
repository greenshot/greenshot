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
using System.Linq;
using System.Windows.Input;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Plugin.GreenBoard;
using Xunit;

namespace Greenshot.Tests.GreenBoard
{
    /// <summary>
    /// The key map: keys as text in the ini, the baselines and the user's own keys, keys used twice
    /// </summary>
    public class KeyMapTests
    {
        [Theory]
        [InlineData("Ctrl+Shift+K", Key.K, ModifierKeys.Control | ModifierKeys.Shift)]
        [InlineData("space", Key.Space, ModifierKeys.None)]
        [InlineData(" Shift + OemPeriod ", Key.OemPeriod, ModifierKeys.Shift)]
        [InlineData("Win+Alt+F1", Key.F1, ModifierKeys.Windows | ModifierKeys.Alt)]
        public void TryParse_ReadsNamesAndModifiers(string text, Key key, ModifierKeys modifiers)
        {
            Assert.True(KeyMapChord.TryParse(text, out var chord));
            Assert.Equal(new KeyMapChord(key, modifiers), chord);
        }

        [Theory]
        [InlineData("Ctrl+Wheel", Key.None, ModifierKeys.Control, KeyMouse.Wheel)]
        [InlineData("wheel", Key.None, ModifierKeys.None, KeyMouse.Wheel)]
        [InlineData("RightClick", Key.None, ModifierKeys.None, KeyMouse.RightClick)]
        [InlineData("Ctrl+Shift+Drag", Key.None, ModifierKeys.Control | ModifierKeys.Shift, KeyMouse.Drag)]
        [InlineData("Tab+Drag", Key.Tab, ModifierKeys.None, KeyMouse.Drag)]
        public void TryParse_ReadsTheMouse(string text, Key key, ModifierKeys modifiers, KeyMouse mouse)
        {
            var expected = new KeyMapChord(key, modifiers, mouse);
            Assert.True(KeyMapChord.TryParse(text, out var chord));
            Assert.Equal(expected, chord);
            // And writes it back the same
            Assert.True(KeyMapChord.TryParse(expected.ToString(), out var again));
            Assert.Equal(expected, again);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Shift")]
        [InlineData("Drag+Shift")]
        [InlineData("A+B")]
        [InlineData("Ctrl+")]
        [InlineData("Hyper+K")]
        [InlineData("44")]
        [InlineData("None")]
        [InlineData("NoSuchKey")]
        public void TryParse_RejectsWhatIsNoKey(string text)
        {
            Assert.False(KeyMapChord.TryParse(text, out _));
        }

        [Fact]
        public void FormatList_ParseList_RoundTrip()
        {
            var chords = new[] { new KeyMapChord(Key.Up), new KeyMapChord(Key.OemPlus), new KeyMapChord(Key.D3, ModifierKeys.Control | ModifierKeys.Shift) };
            string text = KeyMapChord.FormatList(chords);
            Assert.Equal("Up, OemPlus, Ctrl+Shift+D3", text);
            Assert.Equal(chords, KeyMapChord.ParseList(text));
        }

        [Fact]
        public void ParseList_LeavesOutUnreadableAndDoubleKeys()
        {
            Assert.Equal(new[] { new KeyMapChord(Key.A), new KeyMapChord(Key.B) }, KeyMapChord.ParseList("A, nonsense, B, a"));
            Assert.Empty(KeyMapChord.ParseList(""));
        }

        [Fact]
        public void With_MovesTheKeyToTheChangedAction()
        {
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyMapChord[]>
            {
                ["one"] = new[] { new KeyMapChord(Key.W), new KeyMapChord(Key.X) },
                ["two"] = new[] { new KeyMapChord(Key.Y) }
            });
            var other = baseline.With("other", () => "Other", new Dictionary<string, KeyMapChord[]>
            {
                ["two"] = new[] { new KeyMapChord(Key.W) },
                ["three"] = new KeyMapChord[0]
            });
            Assert.Equal(new[] { new KeyMapChord(Key.X) }, other.KeysOf("one"));
            Assert.Equal(new[] { new KeyMapChord(Key.W) }, other.KeysOf("two"));
            Assert.Empty(other.KeysOf("three"));
            // The baseline it came from stays as it was
            Assert.Equal(2, baseline.KeysOf("one").Count);
        }

        [Fact]
        public void KeysOf_OwnKeysWin_ExceptForFixedActions()
        {
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyMapChord[]>
            {
                ["pen"] = new[] { new KeyMapChord(Key.P, ModifierKeys.Control) },
                ["close"] = new[] { new KeyMapChord(Key.Escape) }
            });
            var overrides = new Dictionary<string, string> { ["pen"] = "Q", ["close"] = "Q" };
            Assert.Equal(new[] { new KeyMapChord(Key.Q) }, KeyMap.KeysOf(new KeyMapAction("pen", () => "Pen"), baseline, overrides));
            Assert.Equal(new[] { new KeyMapChord(Key.Escape) }, KeyMap.KeysOf(new KeyMapAction("close", () => "Close", isFixed: true), baseline, overrides));
            // An empty value is no key
            Assert.Empty(KeyMap.KeysOf(new KeyMapAction("pen", () => "Pen"), baseline, new Dictionary<string, string> { ["pen"] = "" }));
        }

        [Fact]
        public void Conflicts_NamesBothActions()
        {
            var pen = new KeyMapAction("pen", () => "Pen");
            var text = new KeyMapAction("text", () => "Text");
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyMapChord[]>
            {
                ["pen"] = new[] { new KeyMapChord(Key.P) },
                ["text"] = new[] { new KeyMapChord(Key.T) }
            });
            Assert.Empty(KeyMap.Conflicts(new[] { pen, text }, baseline, null));
            var conflicts = KeyMap.Conflicts(new[] { pen, text }, baseline, new Dictionary<string, string> { ["text"] = "P" });
            Assert.Equal(text, conflicts["pen"].Single().Other);
            Assert.Equal(pen, conflicts["text"].Single().Other);
            Assert.Equal(new KeyMapChord(Key.P), conflicts["pen"].Single().Key);
        }

        [Fact]
        public void Conflicts_NotBetweenScopes()
        {
            var size = new KeyMapAction("size", () => "Size", input: KeyMouse.Wheel, scope: "draw");
            var zoom = new KeyMapAction("zoom", () => "Zoom", input: KeyMouse.Wheel, scope: "zoom");
            var other = new KeyMapAction("other", () => "Other", input: KeyMouse.Wheel);
            var wheel = new KeyMapChord(Key.None, ModifierKeys.None, KeyMouse.Wheel);
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyMapChord[]>
            {
                ["size"] = new[] { wheel },
                ["zoom"] = new[] { wheel }
            });
            Assert.Empty(KeyMap.Conflicts(new[] { size, zoom, other }, baseline, null));
            // Without a scope it clashes with both
            var conflicts = KeyMap.Conflicts(new[] { size, zoom, other }, baseline, new Dictionary<string, string> { ["other"] = "Wheel" });
            Assert.Equal(2, conflicts["other"].Count);
            Assert.Single(conflicts["size"]);
        }

        [Fact]
        public void GreenBoardBaselines_HaveNoKeyTwice_AndKnowOnlyActions()
        {
            // The descriptions aren't read here, so no texts are needed
            var actions = GreenBoardKeys.Actions(null);
            var ids = new HashSet<string>(actions.Select(action => action.Id));
            Assert.Equal(actions.Count, ids.Count);
            Assert.Equal(new[] { "Greenshot", "ZoomIt", "PowerPoint" }, GreenBoardKeys.Baselines.Select(baseline => baseline.Id));
            foreach (var baseline in GreenBoardKeys.Baselines)
            {
                Assert.Empty(KeyMap.Conflicts(actions, baseline, null));
                // Every key belongs to an action of the list
                Assert.All(actions, action => Assert.NotNull(baseline.KeysOf(action.Id)));
            }
            Assert.Equal(new[] { new KeyMapChord(Key.W) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.Whiteboard));
            Assert.Equal(new[] { new KeyMapChord(Key.B), new KeyMapChord(Key.OemPeriod) }, GreenBoardKeys.Baselines[2].KeysOf(GreenBoardKeys.Blackboard));
            Assert.Equal(new[] { new KeyMapChord(Key.D3, ModifierKeys.Control) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.Break));
            // ZoomIt: Space centres the cursor, so the pointer keeps only Ctrl+A; Ctrl+wheel the thickness, a right click leaves
            Assert.Equal(new[] { new KeyMapChord(Key.Space) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.CenterCursor));
            Assert.Equal(new[] { new KeyMapChord(Key.A, ModifierKeys.Control) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.Pointer));
            Assert.Equal(new[] { new KeyMapChord(Key.None, ModifierKeys.Control, KeyMouse.Wheel) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.WheelSize));
            Assert.Equal(new[] { new KeyMapChord(Key.None, ModifierKeys.None, KeyMouse.RightClick) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.ClickClose));
        }

        [Fact]
        public void Baselines_LockOnlyTheKeysOfTheMimickedApplication()
        {
            var zoomIt = GreenBoardKeys.Baselines[1];
            var powerPoint = GreenBoardKeys.Baselines[2];
            Assert.True(zoomIt.IsLocked(GreenBoardKeys.Whiteboard));
            Assert.True(zoomIt.IsLocked(GreenBoardKeys.PenColor(0)));
            // GreenBoard's own: ZoomIt has no laser
            Assert.False(zoomIt.IsLocked(GreenBoardKeys.Laser));
            Assert.True(powerPoint.IsLocked(GreenBoardKeys.Laser));
            Assert.False(powerPoint.IsLocked(GreenBoardKeys.Text));
            // Greenshot copies nobody, nothing is locked
            Assert.False(GreenBoardKeys.Baselines[0].IsLocked(GreenBoardKeys.Board));
            Assert.False(GreenBoardKeys.Baselines[0].IsLocked(GreenBoardKeys.Pen));
            // Without a list all are locked
            Assert.True(new KeyMapBaseline("x", () => "x", new Dictionary<string, KeyMapChord[]>()).IsLocked("anything"));
        }

        [Fact]
        public void GreenshotBaseline_HasOneKeyForEachAction()
        {
            foreach (var action in GreenBoardKeys.Actions(null))
            {
                Assert.True(GreenBoardKeys.Greenshot.KeysOf(action.Id).Count <= 1, action.Id);
            }
            // Only the numbers pick a colour
            Assert.Empty(GreenBoardKeys.Greenshot.KeysOf(GreenBoardKeys.PenColor(0)));
            Assert.Equal(new[] { new KeyMapChord(Key.D1) }, GreenBoardKeys.Greenshot.KeysOf(GreenBoardKeys.ColorNumber(0)));
        }

        [Fact]
        public void ZoomItBaseline_HasZoomItsKeysForEveryFunction()
        {
            var zoomIt = GreenBoardKeys.Baselines[1];
            // Up and Down: the zoom while the view follows the mouse, else the thickness, on a break its time (one key, three scopes)
            foreach (var id in new[] { GreenBoardKeys.Thicker, GreenBoardKeys.ZoomIn, GreenBoardKeys.BreakLonger })
            {
                Assert.Equal(new[] { new KeyMapChord(Key.Up) }, zoomIt.KeysOf(id));
            }
            Assert.Equal(new[] { new KeyMapChord(Key.D4, ModifierKeys.Control) }, zoomIt.KeysOf(GreenBoardKeys.LiveZoom));
            Assert.Equal(new[] { new KeyMapChord(Key.D4, ModifierKeys.Control | ModifierKeys.Shift) }, zoomIt.KeysOf(GreenBoardKeys.LiveDraw));
            Assert.Equal(new[] { new KeyMapChord(Key.D5, ModifierKeys.Control) }, zoomIt.KeysOf(GreenBoardKeys.Record));
            Assert.Equal(new[] { new KeyMapChord(Key.D5, ModifierKeys.Control | ModifierKeys.Shift) }, zoomIt.KeysOf(GreenBoardKeys.RecordRegion));
            Assert.Equal(new[] { new KeyMapChord(Key.D5, ModifierKeys.Control | ModifierKeys.Alt) }, zoomIt.KeysOf(GreenBoardKeys.RecordWindow));
            Assert.Equal(new[] { new KeyMapChord(Key.None, ModifierKeys.Control, KeyMouse.Wheel) }, zoomIt.KeysOf(GreenBoardKeys.WheelBreak));
            // R is the red pen there, not the recording of Greenshot's keys
            Assert.Equal(new[] { new KeyMapChord(Key.R) }, zoomIt.KeysOf(GreenBoardKeys.PenColor(0)));
            Assert.Equal(new[] { new KeyMapChord(Key.R) }, GreenBoardKeys.Greenshot.KeysOf(GreenBoardKeys.Record));
            Assert.Equal(new[] { new KeyMapChord(Key.Z) }, GreenBoardKeys.Greenshot.KeysOf(GreenBoardKeys.LiveZoom));
        }

        [Fact]
        public void FindBaseline_UnknownIdIsTheFirst()
        {
            Assert.Equal("Greenshot", KeyMap.FindBaseline(GreenBoardKeys.Baselines, "nothing").Id);
            Assert.Equal("ZoomIt", KeyMap.FindBaseline(GreenBoardKeys.Baselines, "zoomit").Id);
        }
    }
}
