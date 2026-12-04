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
            Assert.True(KeyChord.TryParse(text, out var chord));
            Assert.Equal(new KeyChord(key, modifiers), chord);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Ctrl+")]
        [InlineData("Hyper+K")]
        [InlineData("44")]
        [InlineData("None")]
        [InlineData("NoSuchKey")]
        public void TryParse_RejectsWhatIsNoKey(string text)
        {
            Assert.False(KeyChord.TryParse(text, out _));
        }

        [Fact]
        public void FormatList_ParseList_RoundTrip()
        {
            var chords = new[] { new KeyChord(Key.Up), new KeyChord(Key.OemPlus), new KeyChord(Key.D3, ModifierKeys.Control | ModifierKeys.Shift) };
            string text = KeyChord.FormatList(chords);
            Assert.Equal("Up, OemPlus, Ctrl+Shift+D3", text);
            Assert.Equal(chords, KeyChord.ParseList(text));
        }

        [Fact]
        public void ParseList_LeavesOutUnreadableAndDoubleKeys()
        {
            Assert.Equal(new[] { new KeyChord(Key.A), new KeyChord(Key.B) }, KeyChord.ParseList("A, nonsense, B, a"));
            Assert.Empty(KeyChord.ParseList(""));
        }

        [Fact]
        public void With_MovesTheKeyToTheChangedAction()
        {
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyChord[]>
            {
                ["one"] = new[] { new KeyChord(Key.W), new KeyChord(Key.X) },
                ["two"] = new[] { new KeyChord(Key.Y) }
            });
            var other = baseline.With("other", () => "Other", new Dictionary<string, KeyChord[]>
            {
                ["two"] = new[] { new KeyChord(Key.W) },
                ["three"] = new KeyChord[0]
            });
            Assert.Equal(new[] { new KeyChord(Key.X) }, other.KeysOf("one"));
            Assert.Equal(new[] { new KeyChord(Key.W) }, other.KeysOf("two"));
            Assert.Empty(other.KeysOf("three"));
            // The baseline it came from stays as it was
            Assert.Equal(2, baseline.KeysOf("one").Count);
        }

        [Fact]
        public void KeysOf_OwnKeysWin_ExceptForFixedActions()
        {
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyChord[]>
            {
                ["pen"] = new[] { new KeyChord(Key.P, ModifierKeys.Control) },
                ["close"] = new[] { new KeyChord(Key.Escape) }
            });
            var overrides = new Dictionary<string, string> { ["pen"] = "Q", ["close"] = "Q" };
            Assert.Equal(new[] { new KeyChord(Key.Q) }, KeyMap.KeysOf(new KeyMapAction("pen", () => "Pen"), baseline, overrides));
            Assert.Equal(new[] { new KeyChord(Key.Escape) }, KeyMap.KeysOf(new KeyMapAction("close", () => "Close", isFixed: true), baseline, overrides));
            // An empty value is no key
            Assert.Empty(KeyMap.KeysOf(new KeyMapAction("pen", () => "Pen"), baseline, new Dictionary<string, string> { ["pen"] = "" }));
        }

        [Fact]
        public void Conflicts_NamesBothActions()
        {
            var pen = new KeyMapAction("pen", () => "Pen");
            var text = new KeyMapAction("text", () => "Text");
            var baseline = new KeyMapBaseline("base", () => "Base", new Dictionary<string, KeyChord[]>
            {
                ["pen"] = new[] { new KeyChord(Key.P) },
                ["text"] = new[] { new KeyChord(Key.T) }
            });
            Assert.Empty(KeyMap.Conflicts(new[] { pen, text }, baseline, null));
            var conflicts = KeyMap.Conflicts(new[] { pen, text }, baseline, new Dictionary<string, string> { ["text"] = "P" });
            Assert.Equal(text, conflicts["pen"].Single().Other);
            Assert.Equal(pen, conflicts["text"].Single().Other);
            Assert.Equal(new KeyChord(Key.P), conflicts["pen"].Single().Key);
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
            Assert.Equal(new[] { new KeyChord(Key.W) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.Whiteboard));
            Assert.Equal(new[] { new KeyChord(Key.B), new KeyChord(Key.OemPeriod) }, GreenBoardKeys.Baselines[2].KeysOf(GreenBoardKeys.Blackboard));
            Assert.Equal(new[] { new KeyChord(Key.D3, ModifierKeys.Control) }, GreenBoardKeys.Baselines[1].KeysOf(GreenBoardKeys.Break));
        }

        [Fact]
        public void FindBaseline_UnknownIdIsTheFirst()
        {
            Assert.Equal("Greenshot", KeyMap.FindBaseline(GreenBoardKeys.Baselines, "nothing").Id);
            Assert.Equal("ZoomIt", KeyMap.FindBaseline(GreenBoardKeys.Baselines, "zoomit").Id);
        }
    }
}
