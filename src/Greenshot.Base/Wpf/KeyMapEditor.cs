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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Base.Languages;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// Edits a key map: a baseline to start from (e.g. the keys of ZoomIt or PowerPoint) and the user's own keys on top of it.
    /// The keys of the baseline are locked, unlocking a row lets it record a new key; reset gives it the key of the baseline again.
    /// A key used by two actions is marked. The editor only changes <see cref="BaselineId"/> and <see cref="Overrides"/>, the owner
    /// stores them when <see cref="Changed"/> is raised.
    /// </summary>
    public sealed class KeyMapEditor : UserControl
    {
        private readonly IReadOnlyList<KeyMapAction> _actions;
        private readonly IReadOnlyList<KeyMapBaseline> _baselines;
        private readonly Dictionary<string, Row> _rows = new Dictionary<string, Row>();
        private readonly HashSet<string> _unlocked = new HashSet<string>();
        private readonly ComboBox _baselineBox;
        private Dictionary<string, string> _overrides;

        /// <param name="actions">What the keys do, in the order to show them</param>
        /// <param name="baselines">The baselines to pick from, the first is the default</param>
        /// <param name="baselineId">The baseline in use</param>
        /// <param name="overrides">The user's own keys: action id = keys (<see cref="KeyMapChord.FormatList"/>)</param>
        public KeyMapEditor(IReadOnlyList<KeyMapAction> actions, IReadOnlyList<KeyMapBaseline> baselines, string baselineId, IDictionary<string, string> overrides)
        {
            _actions = actions ?? throw new ArgumentNullException(nameof(actions));
            _baselines = baselines ?? throw new ArgumentNullException(nameof(baselines));
            BaselineId = KeyMap.FindBaseline(baselines, baselineId)?.Id;
            _overrides = overrides == null ? new Dictionary<string, string>() : new Dictionary<string, string>(overrides);
            _unlocked.UnionWith(_overrides.Keys);

            var texts = Texts.Settings;
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
            var label = new TextBlock { Text = texts.KeyMapBaseline, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            _baselineBox = new ComboBox { MinWidth = 160, DisplayMemberPath = nameof(KeyMapBaseline.Name), ItemsSource = baselines.ToList() };
            _baselineBox.SelectedItem = KeyMap.FindBaseline(baselines, BaselineId);
            AutomationProperties.SetName(_baselineBox, texts.KeyMapBaseline);
            _baselineBox.SelectionChanged += (_, _) =>
            {
                if (_baselineBox.SelectedItem is KeyMapBaseline baseline && baseline.Id != BaselineId)
                {
                    BaselineId = baseline.Id;
                    Refresh();
                    Changed?.Invoke(this, EventArgs.Empty);
                }
            };
            var resetAll = new Button { Content = texts.KeyMapResetAll, Padding = new Thickness(10, 2, 10, 2) };
            resetAll.Click += (_, _) =>
            {
                _overrides = new Dictionary<string, string>();
                _unlocked.Clear();
                Refresh();
                Changed?.Invoke(this, EventArgs.Empty);
            };
            DockPanel.SetDock(label, Dock.Left);
            DockPanel.SetDock(_baselineBox, Dock.Left);
            DockPanel.SetDock(resetAll, Dock.Right);
            top.Children.Add(label);
            top.Children.Add(_baselineBox);
            top.Children.Add(resetAll);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < actions.Count; i++)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var row = new Row(this, actions[i]);
                row.AddTo(grid, i);
                _rows[actions[i].Id] = row;
            }

            var panel = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            panel.Children.Add(top);
            panel.Children.Add(grid);
            Content = panel;
            Refresh();
        }

        /// <summary>
        /// The baseline picked
        /// </summary>
        public string BaselineId { get; private set; }

        /// <summary>
        /// The user's own keys, a new dictionary after each change
        /// </summary>
        public IDictionary<string, string> Overrides => new Dictionary<string, string>(_overrides);

        /// <summary>
        /// True when a key is used by two actions
        /// </summary>
        public bool HasConflicts => KeyMap.Conflicts(_actions, Baseline, _overrides).Count > 0;

        /// <summary>
        /// The baseline or the user's keys changed
        /// </summary>
        public event EventHandler Changed;

        private KeyMapBaseline Baseline => KeyMap.FindBaseline(_baselines, BaselineId);

        private void SetKeys(KeyMapAction action, IReadOnlyList<KeyMapChord> chords)
        {
            var baselineKeys = Baseline?.KeysOf(action.Id) ?? Array.Empty<KeyMapChord>();
            if (chords.SequenceEqual(baselineKeys))
            {
                _overrides.Remove(action.Id);
            }
            else
            {
                _overrides[action.Id] = KeyMapChord.FormatList(chords);
            }
            Refresh();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Reset(KeyMapAction action)
        {
            _overrides.Remove(action.Id);
            _unlocked.Remove(action.Id);
            Refresh();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Refresh()
        {
            var baseline = Baseline;
            var conflicts = KeyMap.Conflicts(_actions, baseline, _overrides);
            foreach (var action in _actions)
            {
                conflicts.TryGetValue(action.Id, out var conflict);
                // Only the keys of the mimicked application are locked, the others can be changed right away
                bool locked = baseline?.IsLocked(action.Id) ?? true;
                _rows[action.Id].Show(KeyMap.KeysOf(action, baseline, _overrides), _overrides.ContainsKey(action.Id), locked, _unlocked.Contains(action.Id), conflict);
            }
        }

        /// <summary>
        /// One action: what it does, its keys (a box which records a key when unlocked), lock, remove and reset
        /// </summary>
        private sealed class Row
        {
            private readonly KeyMapEditor _editor;
            private readonly KeyMapAction _action;
            private readonly TextBlock _description;
            private readonly TextBox _keys;
            private readonly ToggleButton _lock;
            private readonly Button _remove;
            private readonly Button _reset;
            private string _shownKeys = string.Empty;

            public Row(KeyMapEditor editor, KeyMapAction action)
            {
                _editor = editor;
                _action = action;
                var texts = Texts.Settings;
                _description = new TextBlock { Text = action.Description, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 8, 2) };
                _keys = new TextBox { IsReadOnly = true, IsReadOnlyCaretVisible = false, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 4, 2) };
                AutomationProperties.SetName(_keys, action.Description);
                _keys.PreviewKeyDown += OnKeyDown;
                _keys.PreviewMouseWheel += OnMouseWheel;
                _keys.PreviewMouseRightButtonDown += OnRightClick;
                if (action.Input == KeyMouse.RightClick)
                {
                    // The right click is recorded, it opens no menu
                    ContextMenuService.SetIsEnabled(_keys, false);
                }
                _keys.GotKeyboardFocus += (_, _) =>
                {
                    if (IsRecording)
                    {
                        _keys.Text = _action.Input switch
                        {
                            KeyMouse.Wheel => texts.KeyMapPressWheel,
                            KeyMouse.RightClick => texts.KeyMapPressClick,
                            KeyMouse.Drag => texts.KeyMapPressHold,
                            _ => texts.KeyMapPressKey
                        };
                    }
                };
                _keys.LostKeyboardFocus += (_, _) => _keys.Text = _shownKeys;
                _lock = new ToggleButton { Width = 28, MinWidth = 0, Padding = new Thickness(0), Margin = new Thickness(0, 2, 2, 2), FontFamily = new FontFamily("Segoe MDL2 Assets"), Focusable = true };
                _lock.Click += (_, _) =>
                {
                    if (_lock.IsChecked == true)
                    {
                        _editor._unlocked.Add(_action.Id);
                        _editor.Refresh();
                        _keys.Focus();
                    }
                    else
                    {
                        _editor.Reset(_action);
                    }
                };
                _remove = new Button { Content = "", Width = 28, MinWidth = 0, Padding = new Thickness(0), Margin = new Thickness(0, 2, 2, 2), FontFamily = new FontFamily("Segoe MDL2 Assets"), ToolTip = texts.KeyMapRemove };
                AutomationProperties.SetName(_remove, texts.KeyMapRemove);
                _remove.Click += (_, _) => _editor.SetKeys(_action, Array.Empty<KeyMapChord>());
                _reset = new Button { Content = "", Width = 28, MinWidth = 0, Padding = new Thickness(0), Margin = new Thickness(0, 2, 0, 2), FontFamily = new FontFamily("Segoe MDL2 Assets"), ToolTip = texts.KeyMapReset };
                AutomationProperties.SetName(_reset, texts.KeyMapReset);
                _reset.Click += (_, _) => _editor.Reset(_action);
                if (action.IsFixed)
                {
                    _lock.IsEnabled = false;
                    _remove.Visibility = Visibility.Hidden;
                    _reset.Visibility = Visibility.Hidden;
                    _keys.ToolTip = texts.KeyMapFixed;
                }
            }

            private bool IsRecording => !_action.IsFixed && _lock.IsChecked == true;

            public void AddTo(Grid grid, int row)
            {
                void Place(UIElement element, int column)
                {
                    Grid.SetRow(element, row);
                    Grid.SetColumn(element, column);
                    grid.Children.Add(element);
                }
                Place(_description, 0);
                Place(_keys, 1);
                Place(_lock, 2);
                Place(_remove, 3);
                Place(_reset, 4);
            }

            public void Show(IReadOnlyList<KeyMapChord> chords, bool isOwn, bool locked, bool unlocked, IReadOnlyList<(KeyMapChord Key, KeyMapAction Other)> conflicts)
            {
                var texts = Texts.Settings;
                _shownKeys = chords.Count == 0 ? texts.KeyMapNoKey : KeyMap.DisplayText(chords);
                if (!_keys.IsKeyboardFocusWithin || !IsRecording)
                {
                    _keys.Text = _shownKeys;
                }
                _keys.FontWeight = isOwn ? FontWeights.SemiBold : FontWeights.Normal;
                bool open = !_action.IsFixed && (!locked || unlocked || isOwn);
                _lock.IsChecked = open;
                // Without a lock of the baseline there is nothing to unlock
                _lock.Visibility = locked || _action.IsFixed ? Visibility.Visible : Visibility.Hidden;
                // Lock and unlock (Segoe MDL2 Assets)
                _lock.Content = open ? "" : "";
                string lockText = _action.IsFixed ? texts.KeyMapFixed : open ? texts.KeyMapReset : texts.KeyMapUnlock;
                _lock.ToolTip = lockText;
                AutomationProperties.SetName(_lock, lockText);
                _remove.IsEnabled = open && chords.Count > 0;
                _reset.IsEnabled = isOwn;
                if (conflicts != null && conflicts.Count > 0)
                {
                    string others = string.Join(", ", conflicts.Select(conflict => $"{conflict.Key.DisplayText}: {conflict.Other.Description}"));
                    string message = string.Format(texts.KeyMapConflict, others);
                    _keys.ToolTip = message;
                    AutomationProperties.SetHelpText(_keys, message);
                    _keys.SetBinding(Control.BorderBrushProperty, ThemeBinding("ErrorBrush"));
                    _keys.BorderThickness = new Thickness(2);
                }
                else
                {
                    _keys.ToolTip = _action.IsFixed ? texts.KeyMapFixed : null;
                    AutomationProperties.SetHelpText(_keys, string.Empty);
                    BindingOperations.ClearBinding(_keys, Control.BorderBrushProperty);
                    _keys.ClearValue(Control.BorderThicknessProperty);
                }
            }

            private static Binding ThemeBinding(string brush) => new Binding
            {
                Path = new PropertyPath($"(0).{brush}", ThemeScope.ThemeProperty),
                RelativeSource = new RelativeSource(RelativeSourceMode.Self)
            };

            /// <summary>
            /// Unlocked: the key pressed is the new key. Tab and Shift+Tab move on, a modifier alone waits for its key. For keys held
            /// while drawing the keys held are the new keys (Tab too); for the wheel and the right click the keys only wait for the mouse.
            /// </summary>
            private void OnKeyDown(object sender, KeyEventArgs e)
            {
                if (!IsRecording)
                {
                    return;
                }
                var key = e.Key == Key.System ? e.SystemKey : e.Key;
                bool modifier = key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;
                if (_action.Input == KeyMouse.Drag)
                {
                    if (key is Key.ImeProcessed or Key.DeadCharProcessed or Key.None)
                    {
                        return;
                    }
                    e.Handled = true;
                    // Ctrl, then Shift: Ctrl+Shift; another key (e.g. Tab) is held with them
                    Record(new KeyMapChord(modifier ? Key.None : key, Keyboard.Modifiers, KeyMouse.Drag));
                    return;
                }
                if (key == Key.Tab || _action.Input != KeyMouse.None)
                {
                    return;
                }
                e.Handled = true;
                if (modifier || key is Key.ImeProcessed or Key.DeadCharProcessed or Key.None)
                {
                    return;
                }
                Record(new KeyMapChord(key, Keyboard.Modifiers));
            }

            private void OnMouseWheel(object sender, MouseWheelEventArgs e)
            {
                if (IsRecording && _action.Input == KeyMouse.Wheel)
                {
                    e.Handled = true;
                    Record(new KeyMapChord(Key.None, Keyboard.Modifiers, KeyMouse.Wheel));
                }
            }

            private void OnRightClick(object sender, MouseButtonEventArgs e)
            {
                if (IsRecording && _action.Input == KeyMouse.RightClick)
                {
                    e.Handled = true;
                    Record(new KeyMapChord(Key.None, Keyboard.Modifiers, KeyMouse.RightClick));
                }
            }

            private void Record(KeyMapChord chord)
            {
                _editor.SetKeys(_action, new[] { chord });
                _keys.Text = _shownKeys;
            }
        }
    }
}
