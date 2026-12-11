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
using System.Collections.ObjectModel;
using System.Linq;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;

namespace Greenshot.Settings.ViewModels
{
    /// <summary>
    /// "Never ask these programs through UI Automation" on the Expert tab (UiAutomationExcludedProcesses)
    /// </summary>
    public partial class SettingsViewModel
    {
        private string _newUiAutomationExcludedProcess;

        /// <summary>
        /// Programs Greenshot never asks through UI Automation, written back on save
        /// </summary>
        public ObservableCollection<string> UiAutomationExcludedProcesses { get; private set; }

        /// <summary>
        /// The text of the "add a program" box
        /// </summary>
        public string NewUiAutomationExcludedProcess
        {
            get => _newUiAutomationExcludedProcess;
            set
            {
                if (_newUiAutomationExcludedProcess != value)
                {
                    _newUiAutomationExcludedProcess = value;
                    OnPropertyChanged();
                }
            }
        }

        private void InitializeUiAutomationExclusions()
        {
            UiAutomationExcludedProcesses = new ObservableCollection<string>();
            foreach (string name in CoreConfiguration.UiAutomationExcludedProcesses ?? new List<string>())
            {
                AddUiAutomationExcludedProcess(name);
            }
        }

        /// <summary>
        /// Adds a process name (".exe" is removed, case doesn't matter, duplicates are ignored); false when nothing was added
        /// </summary>
        public bool AddUiAutomationExcludedProcess(string processName)
        {
            string name = UiAutomationExclusions.Normalize(processName);
            if (name.Length == 0 || UiAutomationExcludedProcesses.Any(e => string.Equals(e, name, System.StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }
            UiAutomationExcludedProcesses.Add(name);
            return true;
        }

        /// <summary>
        /// Writes the list back, unless the administrator fixed it
        /// </summary>
        public void SaveUiAutomationExclusions()
        {
            if (UiAutomationExcludedProcesses != null && !CoreConfiguration.IsConstant(nameof(ICoreConfiguration.UiAutomationExcludedProcesses)))
            {
                CoreConfiguration.UiAutomationExcludedProcesses = UiAutomationExcludedProcesses.ToList();
            }
        }
    }
}
