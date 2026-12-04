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
using System.Text;
using System.Windows.Input;
using Greenshot.Base.Languages;

namespace Greenshot.Base.Interfaces.Capture
{
    /// <summary>
    /// The mouse part of a <see cref="KeyMapChord"/>
    /// </summary>
    public enum KeyMouse
    {
        /// <summary>
        /// A key press, no mouse
        /// </summary>
        None,

        /// <summary>
        /// The mouse wheel, with the modifiers held
        /// </summary>
        Wheel,

        /// <summary>
        /// A click with the right mouse button, with the modifiers held
        /// </summary>
        RightClick,

        /// <summary>
        /// Keys held while drawing with the mouse (e.g. Shift for a line); the key is optional (e.g. Tab)
        /// </summary>
        Drag
    }

    /// <summary>
    /// A key with its modifiers, e.g. Ctrl+Shift+K, or a mouse input with the keys held, e.g. Ctrl+Wheel or Tab+Drag. In the ini it is
    /// written with the invariant names of WPF's Key (<see cref="ToString"/>, e.g. "Ctrl+Shift+K", "Space", "OemPeriod", "Ctrl+Wheel"),
    /// on the screen with <see cref="DisplayText"/>.
    /// </summary>
    public readonly struct KeyMapChord : IEquatable<KeyMapChord>
    {
        public KeyMapChord(Key key, ModifierKeys modifiers = ModifierKeys.None, KeyMouse mouse = KeyMouse.None)
        {
            Key = key;
            Modifiers = modifiers;
            Mouse = mouse;
        }

        public Key Key { get; }

        public ModifierKeys Modifiers { get; }

        public KeyMouse Mouse { get; }

        /// <summary>
        /// As the key help (F1) shows it; keys held while drawing are only the keys (e.g. "Ctrl+Shift")
        /// </summary>
        public string DisplayText
        {
            get
            {
                if (Mouse == KeyMouse.None)
                {
                    return CaptureKeyBinding.GetKeyText(Key, Modifiers);
                }
                string keys = Key == Key.None ? ModifierText(Modifiers, false) : CaptureKeyBinding.GetKeyText(Key, Modifiers);
                string mouse = Mouse switch
                {
                    KeyMouse.Wheel => Texts.Settings.KeyMapWheel,
                    KeyMouse.RightClick => Texts.Settings.KeyMapRightClick,
                    _ => null
                };
                if (mouse == null)
                {
                    return keys;
                }
                return keys.Length == 0 ? mouse : keys + "+" + mouse;
            }
        }

        public bool Equals(KeyMapChord other) => Key == other.Key && Modifiers == other.Modifiers && Mouse == other.Mouse;

        public override bool Equals(object obj) => obj is KeyMapChord other && Equals(other);

        public override int GetHashCode() => (((int)Key * 397) ^ (int)Modifiers) * 31 + (int)Mouse;

        public static bool operator ==(KeyMapChord left, KeyMapChord right) => left.Equals(right);

        public static bool operator !=(KeyMapChord left, KeyMapChord right) => !left.Equals(right);

        private static string ModifierText(ModifierKeys modifiers, bool trailingPlus)
        {
            var parts = new List<string>();
            if ((modifiers & ModifierKeys.Control) != 0)
            {
                parts.Add("Ctrl");
            }
            if ((modifiers & ModifierKeys.Alt) != 0)
            {
                parts.Add("Alt");
            }
            if ((modifiers & ModifierKeys.Shift) != 0)
            {
                parts.Add("Shift");
            }
            if ((modifiers & ModifierKeys.Windows) != 0)
            {
                parts.Add("Win");
            }
            string text = string.Join("+", parts);
            return trailingPlus && text.Length > 0 ? text + "+" : text;
        }

        public override string ToString()
        {
            var text = new StringBuilder(ModifierText(Modifiers, true));
            if (Key != Key.None)
            {
                text.Append(Key);
                if (Mouse != KeyMouse.None)
                {
                    text.Append('+');
                }
            }
            if (Mouse != KeyMouse.None)
            {
                text.Append(Mouse);
            }
            else if (text.Length > 0 && text[text.Length - 1] == '+')
            {
                text.Length--;
            }
            return text.ToString();
        }

        /// <summary>
        /// Read a key as <see cref="ToString"/> writes it, the names are not case sensitive
        /// </summary>
        public static bool TryParse(string text, out KeyMapChord chord)
        {
            chord = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            var parts = text.Trim().Split('+').Select(part => part.Trim()).ToArray();
            var modifiers = ModifierKeys.None;
            var key = Key.None;
            var mouse = KeyMouse.None;
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                bool last = i == parts.Length - 1;
                switch (part.ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModifierKeys.Control;
                        continue;
                    case "alt":
                        modifiers |= ModifierKeys.Alt;
                        continue;
                    case "shift":
                        modifiers |= ModifierKeys.Shift;
                        continue;
                    case "win":
                    case "windows":
                        modifiers |= ModifierKeys.Windows;
                        continue;
                }
                if (last && Enum.TryParse(part, true, out KeyMouse parsedMouse) && parsedMouse != KeyMouse.None && !char.IsDigit(part[0]))
                {
                    mouse = parsedMouse;
                    continue;
                }
                // One key, only names (a number would be any value of the enum); a modifier written last is a key alone
                if (key != Key.None || part.Length == 0 || char.IsDigit(part[0]) || !Enum.TryParse(part, true, out Key parsedKey) || parsedKey == Key.None)
                {
                    return false;
                }
                key = parsedKey;
            }
            if (mouse == KeyMouse.None && key == Key.None)
            {
                return false;
            }
            chord = new KeyMapChord(key, modifiers, mouse);
            return true;
        }

        /// <summary>
        /// Several keys as one text for the ini, e.g. "Up, OemPlus, Add"; empty for none
        /// </summary>
        public static string FormatList(IEnumerable<KeyMapChord> chords) => string.Join(", ", chords ?? Enumerable.Empty<KeyMapChord>());

        /// <summary>
        /// The keys of <see cref="FormatList"/>, what can't be read is left out
        /// </summary>
        public static IReadOnlyList<KeyMapChord> ParseList(string text)
        {
            var chords = new List<KeyMapChord>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return chords;
            }
            foreach (var part in text.Split(','))
            {
                if (TryParse(part, out var chord) && !chords.Contains(chord))
                {
                    chords.Add(chord);
                }
            }
            return chords;
        }
    }

    /// <summary>
    /// Something a key does, as the key map editor lists it
    /// </summary>
    public sealed class KeyMapAction
    {
        private readonly Func<string> _description;

        /// <param name="id">Stays the same over versions, it is the name in the ini</param>
        /// <param name="description">What the key does, in the language of the user</param>
        /// <param name="isFixed">true for a key which can't be changed (e.g. Esc, the way out)</param>
        /// <param name="input">What the editor records for it: keys (None), the wheel, a right click or keys held while drawing</param>
        /// <param name="scope">Actions of two different scopes are never active at the same time, so they may share a key
        /// (e.g. the wheel zooms while zoomed and changes the thickness else); null clashes with every action</param>
        public KeyMapAction(string id, Func<string> description, bool isFixed = false, KeyMouse input = KeyMouse.None, string scope = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An id is needed", nameof(id));
            }
            Id = id;
            _description = description ?? throw new ArgumentNullException(nameof(description));
            IsFixed = isFixed;
            Input = input;
            Scope = scope;
        }

        public string Id { get; }

        public KeyMouse Input { get; }

        public string Scope { get; }

        public string Description => _description() ?? Id;

        public bool IsFixed { get; }
    }

    /// <summary>
    /// The keys of all actions as another program has them (e.g. ZoomIt or PowerPoint), the starting point of the key map;
    /// the user's own keys are kept apart (<see cref="KeyMap"/>).
    /// </summary>
    public sealed class KeyMapBaseline
    {
        private readonly Func<string> _name;
        private readonly Dictionary<string, IReadOnlyList<KeyMapChord>> _keys;
        private readonly HashSet<string> _locked;

        /// <param name="id">The name in the ini</param>
        /// <param name="name">The name shown to the user</param>
        /// <param name="keys">The keys of the actions</param>
        /// <param name="locked">The actions whose keys are those of the application this baseline mimics: they are locked in the editor,
        /// the others can be changed right away; null locks all</param>
        public KeyMapBaseline(string id, Func<string> name, IDictionary<string, KeyMapChord[]> keys, IEnumerable<string> locked = null)
        {
            _locked = locked == null ? null : new HashSet<string>(locked);
            Id = id ?? throw new ArgumentNullException(nameof(id));
            _name = name ?? throw new ArgumentNullException(nameof(name));
            _keys = (keys ?? new Dictionary<string, KeyMapChord[]>()).ToDictionary(pair => pair.Key, pair => (IReadOnlyList<KeyMapChord>)pair.Value.Distinct().ToList());
        }

        /// <summary>
        /// The name in the ini, it stays the same over versions
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The name shown to the user
        /// </summary>
        public string Name => _name() ?? Id;

        /// <summary>
        /// True when the keys of the action are those of the application this baseline mimics, the editor locks them
        /// </summary>
        public bool IsLocked(string actionId) => actionId != null && (_locked == null || _locked.Contains(actionId));

        /// <summary>
        /// The keys of the action, none when the baseline has nothing for it
        /// </summary>
        public IReadOnlyList<KeyMapChord> KeysOf(string actionId) =>
            actionId != null && _keys.TryGetValue(actionId, out var chords) ? chords : Array.Empty<KeyMapChord>();

        /// <summary>
        /// A baseline which is this one with some actions on other keys. A key given to an action here is taken away from the
        /// action which had it, an action set to no keys has none.
        /// </summary>
        /// <param name="locked">The actions whose keys are those of the mimicked application, see the constructor</param>
        public KeyMapBaseline With(string id, Func<string> name, IDictionary<string, KeyMapChord[]> changes, IEnumerable<string> locked = null)
        {
            var keys = _keys.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
            var taken = new HashSet<KeyMapChord>(changes.Values.SelectMany(chords => chords));
            foreach (var actionId in keys.Keys.ToList())
            {
                if (!changes.ContainsKey(actionId))
                {
                    keys[actionId] = keys[actionId].Where(chord => !taken.Contains(chord)).ToArray();
                }
            }
            foreach (var change in changes)
            {
                keys[change.Key] = change.Value;
            }
            return new KeyMapBaseline(id, name, keys, locked);
        }
    }

    /// <summary>
    /// The keys in use: those of the chosen baseline, except the actions the user gave other keys (overrides, in the ini as
    /// action id = keys, see <see cref="KeyMapChord.FormatList"/>; an empty value is no key).
    /// </summary>
    public static class KeyMap
    {
        /// <summary>
        /// The baseline with the id, the first one when there is none with it
        /// </summary>
        public static KeyMapBaseline FindBaseline(IReadOnlyList<KeyMapBaseline> baselines, string id) =>
            baselines.FirstOrDefault(baseline => string.Equals(baseline.Id, id, StringComparison.OrdinalIgnoreCase)) ?? baselines.FirstOrDefault();

        /// <summary>
        /// The keys of the action now: the user's own when the action has them (and isn't fixed), else those of the baseline
        /// </summary>
        public static IReadOnlyList<KeyMapChord> KeysOf(KeyMapAction action, KeyMapBaseline baseline, IDictionary<string, string> overrides)
        {
            if (!action.IsFixed && overrides != null && overrides.TryGetValue(action.Id, out var own))
            {
                return KeyMapChord.ParseList(own);
            }
            return baseline?.KeysOf(action.Id) ?? Array.Empty<KeyMapChord>();
        }

        /// <summary>
        /// The actions with a key which another action has too, with that key
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<(KeyMapChord Key, KeyMapAction Other)>> Conflicts(IReadOnlyList<KeyMapAction> actions,
            KeyMapBaseline baseline, IDictionary<string, string> overrides)
        {
            var owners = new Dictionary<KeyMapChord, List<KeyMapAction>>();
            foreach (var action in actions)
            {
                foreach (var chord in KeysOf(action, baseline, overrides))
                {
                    if (!owners.TryGetValue(chord, out var list))
                    {
                        list = new List<KeyMapAction>();
                        owners.Add(chord, list);
                    }
                    list.Add(action);
                }
            }
            var conflicts = new Dictionary<string, IReadOnlyList<(KeyMapChord, KeyMapAction)>>();
            foreach (var owner in owners.Where(pair => pair.Value.Count > 1))
            {
                foreach (var action in owner.Value)
                {
                    var others = owner.Value.Where(other => other != action && SameScope(action, other)).Select(other => (owner.Key, other)).ToList();
                    if (others.Count == 0)
                    {
                        continue;
                    }
                    conflicts[action.Id] = conflicts.TryGetValue(action.Id, out var existing) ? existing.Concat(others).ToList() : others.ToList();
                }
            }
            return conflicts;
        }

        private static bool SameScope(KeyMapAction one, KeyMapAction other) => one.Scope == null || other.Scope == null || one.Scope == other.Scope;

        /// <summary>
        /// The keys as the user reads them, e.g. "Space, Ctrl+A"; empty for none
        /// </summary>
        public static string DisplayText(IEnumerable<KeyMapChord> chords) => string.Join(", ", chords.Select(chord => chord.DisplayText));
    }
}
