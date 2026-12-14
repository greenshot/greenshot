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
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using Dapplo.Windows.Shell32;
using Greenshot.Base.Controls;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Base.Interfaces.Video;
using Greenshot.Base.Languages;
using Greenshot.Base.Wpf;
using Greenshot.Base.Threading;
using Greenshot.Plugin.GreenBoard.Lottie;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The settings of GreenBoard: how the zoom and the break behave, and its keys, starting from a baseline (Greenshot, ZoomIt or
/// PowerPoint) with the user's own changes. It writes into the draft of the settings window, so Cancel throws the changes away.
/// </summary>
public sealed class GreenBoardSettingsView : UserControl
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(GreenBoardSettingsView));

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
        // The animations: turning them on downloads the player (once), cancelling or a failed download turns them off again
        var animations = new CheckBox { Content = texts.SettingAnimations, Margin = new Thickness(0, 0, 0, 6) };
        animations.SetBinding(ToggleButton.IsCheckedProperty, new Binding(nameof(IGreenBoardConfiguration.Animations)) { Mode = BindingMode.TwoWay });
        animations.Checked += (_, _) => PrepareAnimationsAsync(configuration, animations).FireAndLog("Animation player download", Log);
        var openAnimations = new Button { Content = texts.OpenAnimationsFolder, Padding = new Thickness(8, 2, 8, 2), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 6) };
        openAnimations.Click += (_, _) => OpenAnimationsFolder();
        var breakAnimation = new ComboBox { SelectedValuePath = nameof(ComboBoxItem.Tag), MinWidth = 200, Margin = new Thickness(8, 0, 0, 0) };
        breakAnimation.Items.Add(new ComboBoxItem { Content = texts.BreakAnimationNone, Tag = string.Empty });
        breakAnimation.Items.Add(new ComboBoxItem { Content = texts.BreakAnimationRandom, Tag = "*" });
        foreach (var entry in AnimationLibrary.List(texts.AnimationsOwnCategory))
        {
            breakAnimation.Items.Add(new ComboBoxItem { Content = string.IsNullOrEmpty(entry.Category) ? entry.Name : $"{entry.Category}: {entry.Name}", Tag = entry.Key });
        }
        breakAnimation.SetBinding(Selector.SelectedValueProperty, new Binding(nameof(IGreenBoardConfiguration.BreakAnimation)) { Mode = BindingMode.TwoWay });
        breakAnimation.SetBinding(IsEnabledProperty, new Binding(nameof(IGreenBoardConfiguration.Animations)));
        var breakAnimationLabel = new Label { Content = texts.SettingBreakAnimation, Target = breakAnimation, Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        var quickAnimations = QuickAnimationsGrid(configuration, texts);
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
                Section(texts.LabelAnimations, new StackPanel
                {
                    Children =
                    {
                        animations,
                        new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6), Children = { breakAnimationLabel, breakAnimation } },
                        openAnimations,
                        AnimationSites(texts),
                        new TextBlock { Text = texts.SettingQuickAnimations, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) },
                        quickAnimations
                    }
                }),
                Section(texts.LabelKeys, editor)
            }
        };
    }

    /// <summary>
    /// Where to find more animations: links which open in the browser
    /// </summary>
    private static TextBlock AnimationSites(IGreenBoardLanguage texts)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
        text.Inlines.Add(new Run(texts.AnimationsFindMore));
        foreach (var (name, url) in AnimationLibrary.Sites)
        {
            text.Inlines.Add(new Run(" "));
            var link = new Hyperlink(new Run(name)) { NavigateUri = new Uri(url), ToolTip = url };
            link.RequestNavigate += (_, e) =>
            {
                DefaultBrowser.Open(e.Uri.AbsoluteUri);
                e.Handled = true;
            };
            text.Inlines.Add(link);
        }
        return text;
    }

    /// <summary>
    /// A group which is closed until it is opened, so the page isn't too long: the animations and the keys
    /// </summary>
    private static Expander Section(string header, UIElement content)
    {
        var expander = new Expander
        {
            Header = new TextBlock { Text = header, FontWeight = FontWeights.SemiBold },
            IsExpanded = false,
            Margin = new Thickness(0, 12, 0, 0),
            Content = new Border { Margin = new Thickness(0, 6, 0, 0), Child = content }
        };
        // The themed expander of Greenshot.Base (ExpanderStyles.xaml), the plain one where it isn't loaded
        expander.SetResourceReference(FrameworkElement.StyleProperty, "ExpanderStyle");
        AutomationProperties.SetName(expander, header);
        return expander;
    }

    /// <summary>
    /// Turned on: the player is downloaded when it isn't there yet; declined, cancelled or failed turns the animations off again
    /// </summary>
    private async System.Threading.Tasks.Task PrepareAnimationsAsync(IGreenBoardConfiguration configuration, CheckBox animations)
    {
        if (await LottieRuntime.PrepareAsync(Window.GetWindow(this)).ConfigureAwait(true))
        {
            return;
        }
        configuration.Animations = false;
        animations.IsChecked = false;
    }

    /// <summary>
    /// The Animations folder in Explorer, made when it isn't there yet
    /// </summary>
    internal static void OpenAnimationsFolder()
    {
        try
        {
            System.IO.Directory.CreateDirectory(AnimationLibrary.Directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AnimationLibrary.Directory) { UseShellExecute = true });
        }
        catch (System.Exception ex) when (ex is System.IO.IOException or System.UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Log.Warn($"Couldn't open {AnimationLibrary.Directory}", ex);
        }
    }

    /// <summary>
    /// One row for each quick animation: its keys (from the key map), the animation, the place, the size and loop. Each change
    /// writes a new dictionary into the setting QuickAnimations, so the ini sees it.
    /// </summary>
    private static Grid QuickAnimationsGrid(IGreenBoardConfiguration configuration, IGreenBoardLanguage texts)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        grid.SetBinding(IsEnabledProperty, new Binding(nameof(IGreenBoardConfiguration.Animations)));
        foreach (var width in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }
        void Cell(UIElement element, int row, int column)
        {
            if (element is FrameworkElement framework)
            {
                framework.Margin = new Thickness(0, 2, 8, 2);
                framework.VerticalAlignment = VerticalAlignment.Center;
            }
            Grid.SetRow(element, row);
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        string[] headers = { texts.QuickAnimationKey, texts.QuickAnimationAnimation, texts.QuickAnimationPlace, texts.QuickAnimationSize, texts.QuickAnimationLoop };
        for (int column = 0; column < headers.Length; column++)
        {
            Cell(new TextBlock { Text = headers[column], FontWeight = FontWeights.SemiBold }, 0, column);
        }
        var entries = AnimationLibrary.List(texts.AnimationsOwnCategory);
        var places = new (QuickAnimationPlace Place, string Text)[]
        {
            (QuickAnimationPlace.Middle, texts.PlaceMiddle), (QuickAnimationPlace.Whole, texts.PlaceWhole), (QuickAnimationPlace.Top, texts.PlaceTop), (QuickAnimationPlace.Bottom, texts.PlaceBottom),
            (QuickAnimationPlace.TopLeft, texts.PlaceTopLeft), (QuickAnimationPlace.TopRight, texts.PlaceTopRight),
            (QuickAnimationPlace.BottomLeft, texts.PlaceBottomLeft), (QuickAnimationPlace.BottomRight, texts.PlaceBottomRight),
            (QuickAnimationPlace.Mouse, texts.PlaceMouse)
        };
        // Q, 1 and so on: the key of the quick animations and the number
        string leader = KeyMap.DisplayText(GreenBoardKeys.KeysOf(GreenBoardKeys.Actions(texts), configuration, GreenBoardKeys.QuickAnimation));
        for (int number = 1; number <= QuickAnimation.Count; number++)
        {
            int row = number;
            int slot = number;
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var quick = QuickAnimation.Of(configuration.QuickAnimations, slot);
            Cell(new TextBlock { Text = leader.Length == 0 ? slot.ToString(System.Globalization.CultureInfo.CurrentCulture) : $"{leader}, {slot}" }, row, 0);

            var animation = new ComboBox { MinWidth = 180 };
            animation.Items.Add(new ComboBoxItem { Content = texts.BreakAnimationNone, Tag = string.Empty });
            foreach (var entry in entries)
            {
                animation.Items.Add(new ComboBoxItem { Content = string.IsNullOrEmpty(entry.Category) ? entry.Name : $"{entry.Category}: {entry.Name}", Tag = entry.Key });
            }
            animation.SelectedValuePath = nameof(ComboBoxItem.Tag);
            animation.SelectedValue = quick.Animation;
            AutomationProperties.SetName(animation, $"{texts.QuickAnimationAnimation} {slot}");
            var place = new ComboBox { SelectedValuePath = nameof(ComboBoxItem.Tag) };
            foreach (var (value, text) in places)
            {
                place.Items.Add(new ComboBoxItem { Content = text, Tag = value });
            }
            place.SelectedValue = quick.Place;
            AutomationProperties.SetName(place, $"{texts.QuickAnimationPlace} {slot}");
            var size = new TextBox { Width = 50, Text = quick.Size.ToString(System.Globalization.CultureInfo.CurrentCulture) };
            AutomationProperties.SetName(size, $"{texts.QuickAnimationSize} {slot}");
            var loop = new CheckBox { IsChecked = quick.Loop };
            AutomationProperties.SetName(loop, $"{texts.QuickAnimationLoop} {slot}");

            void Store()
            {
                int percent = int.TryParse(size.Text, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.CurrentCulture, out int parsed) ? parsed : 50;
                var changed = new QuickAnimation(animation.SelectedValue as string ?? string.Empty,
                    place.SelectedValue is QuickAnimationPlace chosen ? chosen : QuickAnimationPlace.Middle, percent, loop.IsChecked == true);
                var all = configuration.QuickAnimations == null ? new Dictionary<string, string>() : new Dictionary<string, string>(configuration.QuickAnimations);
                all[QuickAnimation.Name(slot)] = changed.ToString();
                configuration.QuickAnimations = all;
            }
            animation.SelectionChanged += (_, _) => Store();
            place.SelectionChanged += (_, _) => Store();
            size.LostFocus += (_, _) => Store();
            loop.Click += (_, _) => Store();
            Cell(animation, row, 1);
            Cell(place, row, 2);
            Cell(size, row, 3);
            Cell(loop, row, 4);
        }
        return grid;
    }
}
