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

using System.Windows.Controls;

namespace Greenshot.Plugin.RapidOcr.Views;

public partial class RapidOcrConfigurationView : UserControl
{
    public RapidOcrConfigurationView(IRapidOcrConfiguration configuration)
    {
        DataContext = configuration;
        InitializeComponent();
        // Two radio buttons for the enum: set from the setting, each sets it when chosen
        AccurateButton.IsChecked = configuration.Models != RapidOcrModels.Fast;
        FastButton.IsChecked = configuration.Models == RapidOcrModels.Fast;
        AccurateButton.Checked += (_, _) => configuration.Models = RapidOcrModels.Accurate;
        FastButton.Checked += (_, _) => configuration.Models = RapidOcrModels.Fast;
    }
}
