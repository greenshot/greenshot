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

namespace Greenshot.Base.Interfaces.Capture
{
    /// <summary>
    /// A key with its modifiers, e.g. Ctrl+Shift+K. In the ini it is written with the invariant names of WPF's Key
    /// (<see cref="ToString"/>, e.g. "Ctrl+Shift+K", "Space", "OemPeriod"), on the screen with <see cref="DisplayText"/>.
    /// </summary>
    public readonly struct KeyChord : IEquatable<KeyChord>
    {
        public KeyChord(Key key, ModifierKeys modifiers = ModifierKeys.None)
        {
            Key = key;
            Modifiers = modifiers;
        }

        public Key Key { get; }

        public ModifierKeys Modifiers { get; }

        /// <summary>
        /// As the key help (F1) shows it
        /// </summary>
        public string DisplayText => CaptureKeyBinding.GetKeyText(Key, Modifiers);

        public bool Equals(KeyChord other) => Key == other.Key && Modifiers == other.Modifiers;

        public override bool Equals(object obj) => obj is KeyChord other && Equals(other);

        public override int GetHashCode() => ((int)Key * 397) ^ (int)Modifiers;

        public static bool operator ==(KeyChord left, KeyChord right) => left.Equals(right);

        public static bool operator !=(KeyChord left, KeyChord right) => !left.Equals(right);

        public override string ToString()
        {
            var text = new StringBuilder();
            if ((Modifiers & ModifierKeys.Control) != 0)
            {
                text.Append("Ctrl+");
            }
            if ((Modifiers & ModifierKeys.Alt) != 0)
            {
                text.Append("Alt+");
            }
            if ((Modifiers & ModifierKeys.Shift) != 0)
            {
                text.Append("Shift+");
            }
            if ((Modifiers & ModifierKeys.Windows) != 0)
            {
                text.Append("Win+");
            }
            return text.Append(Key).ToString();
        }

        /// <summary>
        /// Read a key as <see cref="ToString"/> writes it, the names are not case sensitive
        /// </summary>
        public static bool TryParse(string text, out KeyChord chord)
        {
            chord = default;
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }
            var parts = text.Trim().Split('+');
            var modifiers = ModifierKeys.None;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    case "ctrl":
                    case "control":
                        modifiers |= ModifierKeys.Control;
                        break;
                    case "alt":
                        modifiers |= ModifierKeys.Alt;
                        break;
                    case "shift":
                        modifiers |= ModifierKeys.Shift;
                        break;
                    case "win":
                    case "windows":
                        modifiers |= ModifierKeys.Windows;
                        break;
                    default:
                        return false;
                }
            }
            var keyName = parts[parts.Length - 1].Trim();
            // Only names, a number would be any value of the enum
            if (keyName.Length == 0 || char.IsDigit(keyName[0]) || !Enum.TryParse(keyName, true, out Key key) || key == Key.None)
            {
                return false;
            }
            chord = new KeyChord(key, modifiers);
            return true;
        }

        /// <summary>
        /// Several keys as one text for the ini, e.g. "Up, OemPlus, Add"; empty for none
        /// </summary>
        public static string FormatList(IEnumerable<KeyChord> chords) => string.Join(", ", chords ?? Enumerable.Empty<KeyChord>());

        /// <summary>
        /// The keys of <see cref="FormatList"/>, what can't be read is left out
        /// </summary>
        public static IReadOnlyList<KeyChord> ParseList(string text)
        {
            var chords = new List<KeyChord>();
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
        public KeyMapAction(string id, Func<string> description, bool isFixed = false)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An id is needed", nameof(id));
            }
            Id = id;
            _description = description ?? throw new ArgumentNullException(nameof(description));
            IsFixed = isFixed;
        }

        public string Id { get; }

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
        private readonly Dictionary<string, IReadOnlyList<KeyChord>> _keys;

        public KeyMapBaseline(string id, Func<string> name, IDictionary<string, KeyChord[]> keys)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            _name = name ?? throw new ArgumentNullException(nameof(name));
            _keys = (keys ?? new Dictionary<string, KeyChord[]>()).ToDictionary(pair => pair.Key, pair => (IReadOnlyList<KeyChord>)pair.Value.Distinct().ToList());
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
        /// The keys of the action, none when the baseline has nothing for it
        /// </summary>
        public IReadOnlyList<KeyChord> KeysOf(string actionId) =>
            actionId != null && _keys.TryGetValue(actionId, out var chords) ? chords : Array.Empty<KeyChord>();

        /// <summary>
        /// A baseline which is this one with some actions on other keys. A key given to an action here is taken away from the
        /// action which had it, an action set to no keys has none.
        /// </summary>
        public KeyMapBaseline With(string id, Func<string> name, IDictionary<string, KeyChord[]> changes)
        {
            var keys = _keys.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
            var taken = new HashSet<KeyChord>(changes.Values.SelectMany(chords => chords));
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
            return new KeyMapBaseline(id, name, keys);
        }
    }

    /// <summary>
    /// The keys in use: those of the chosen baseline, except the actions the user gave other keys (overrides, in the ini as
    /// action id = keys, see <see cref="KeyChord.FormatList"/>; an empty value is no key).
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
        public static IReadOnlyList<KeyChord> KeysOf(KeyMapAction action, KeyMapBaseline baseline, IDictionary<string, string> overrides)
        {
            if (!action.IsFixed && overrides != null && overrides.TryGetValue(action.Id, out var own))
            {
                return KeyChord.ParseList(own);
            }
            return baseline?.KeysOf(action.Id) ?? Array.Empty<KeyChord>();
        }

        /// <summary>
        /// The actions with a key which another action has too, with that key
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<(KeyChord Key, KeyMapAction Other)>> Conflicts(IReadOnlyList<KeyMapAction> actions,
            KeyMapBaseline baseline, IDictionary<string, string> overrides)
        {
            var owners = new Dictionary<KeyChord, List<KeyMapAction>>();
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
            var conflicts = new Dictionary<string, IReadOnlyList<(KeyChord, KeyMapAction)>>();
            foreach (var owner in owners.Where(pair => pair.Value.Count > 1))
            {
                foreach (var action in owner.Value)
                {
                    var others = owner.Value.Where(other => other != action).Select(other => (owner.Key, other));
                    conflicts[action.Id] = conflicts.TryGetValue(action.Id, out var existing) ? existing.Concat(others).ToList() : others.ToList();
                }
            }
            return conflicts;
        }

        /// <summary>
        /// The keys as the user reads them, e.g. "Space, Ctrl+A"; empty for none
        /// </summary>
        public static string DisplayText(IEnumerable<KeyChord> chords) => string.Join(", ", chords.Select(chord => chord.DisplayText));
    }
}
