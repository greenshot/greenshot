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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Greenshot.Base.Controls;
using Greenshot.Base.Interfaces.Video;
using Greenshot.Base.Languages;
using Greenshot.Base.Wpf;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The settings of GreenBoard: how the zoom and the break behave, and its keys, starting from a baseline (Greenshot, ZoomIt or
/// PowerPoint) with the user's own changes. It writes into the draft of the settings window, so Cancel throws the changes away.
/// </summary>
public sealed class GreenBoardSettingsView : UserControl
{
    public GreenBoardSettingsView(IGreenBoardConfiguration configuration)
    {
        DataContext = configuration;
        Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new System.Uri("/Greenshot.Base;component/Wpf/Styles/GreenshotStyles.xaml", System.UriKind.Relative)
        });
        var texts = Texts.Get<IGreenBoardLanguage>();
        var editor = new KeyMapEditor(GreenBoardKeys.Actions(texts), GreenBoardKeys.Baselines, configuration.KeyBaseline,
            configuration.KeyOverrides ?? new Dictionary<string, string>());
        // A new dictionary each time, so the ini sees the change
        editor.Changed += (_, _) =>
        {
            configuration.KeyBaseline = editor.BaselineId;
            configuration.KeyOverrides = new Dictionary<string, string>(editor.Overrides);
        };
        var zoomFollows = new CheckBox { Content = texts.SettingZoomFollowsUntilClick, Margin = new Thickness(0, 0, 0, 6) };
        zoomFollows.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(IGreenBoardConfiguration.ZoomFollowsUntilClick)) { Mode = BindingMode.TwoWay });
        var zoomMouseMonitor = new CheckBox { Content = texts.SettingZoomMonitorWithMouse, Margin = new Thickness(0, 0, 0, 6) };
        zoomMouseMonitor.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(IGreenBoardConfiguration.ZoomMonitorWithMouse)) { Mode = BindingMode.TwoWay });
        var breakHides = new CheckBox { Content = texts.SettingBreakHides, Margin = new Thickness(0, 0, 0, 6) };
        breakHides.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(IGreenBoardConfiguration.BreakHidesWhenLeft)) { Mode = BindingMode.TwoWay });
        var breakMinutes = new TextBox { Width = 60, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        breakMinutes.SetBinding(TextBox.TextProperty, new Binding(nameof(IGreenBoardConfiguration.BreakMinutes)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var breakLabel = new Label { Content = texts.SettingBreakMinutes, Target = breakMinutes, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        var audio = new ComboBox { SelectedValuePath = nameof(ComboBoxItem.Tag), MinWidth = 200, Margin = new Thickness(8, 0, 0, 0) };
        foreach (var (source, text) in new[]
                 {
                     (AudioCaptureSource.None, texts.RecordingAudioNone),
                     (AudioCaptureSource.SystemAudio, texts.RecordingAudioSystem),
                     (AudioCaptureSource.Microphone, texts.RecordingAudioMicrophone),
                     (AudioCaptureSource.SystemAudioAndMicrophone, texts.RecordingAudioBoth)
                 })
        {
            audio.Items.Add(new ComboBoxItem { Content = text, Tag = source });
        }
        audio.SetBinding(Selector.SelectedValueProperty, new Binding(nameof(IGreenBoardConfiguration.RecordingAudio)) { Mode = BindingMode.TwoWay });
        var audioLabel = new Label { Content = texts.SettingRecordingAudio, Target = audio, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        var directory = new TextBox { MinWidth = 260, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        directory.SetBinding(TextBox.TextProperty, new Binding(nameof(IGreenBoardConfiguration.RecordingDirectory)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
        var browse = new Button { Content = "…", ToolTip = texts.RecordingDirectoryBrowse, Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(4, 0, 0, 0) };
        AutomationProperties.SetName(browse, texts.RecordingDirectoryBrowse);
        browse.Click += (_, _) =>
        {
            var folder = FileDialogs.PickFolder(Window.GetWindow(this), texts.RecordingDirectoryBrowse, string.IsNullOrWhiteSpace(directory.Text) ? null : directory.Text);
            if (folder != null)
            {
                configuration.RecordingDirectory = folder;
            }
        };
        var directoryLabel = new Label { Content = texts.SettingRecordingDirectory, Target = directory, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock { Text = texts.LabelBehavior, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) },
                zoomFollows,
                zoomMouseMonitor,
                new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Children = { breakLabel, breakMinutes } },
                breakHides,
                new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Children = { audioLabel, audio } },
                new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Children = { directoryLabel, directory, browse } },
                new TextBlock { Text = texts.LabelKeys, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 6) },
                editor
            }
        };
    }
}
