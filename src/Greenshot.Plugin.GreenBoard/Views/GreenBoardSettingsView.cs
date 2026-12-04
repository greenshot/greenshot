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
using System.Windows.Controls;
using Greenshot.Base.Languages;
using Greenshot.Base.Wpf;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The settings of GreenBoard: its keys, starting from a baseline (Greenshot, ZoomIt or PowerPoint) with the user's own changes.
/// It writes into the draft of the settings window, so Cancel throws the changes away.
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
        Content = new StackPanel
        {
            Margin = new Thickness(8),
            Children =
            {
                new TextBlock { Text = texts.LabelKeys, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) },
                editor
            }
        };
    }
}
