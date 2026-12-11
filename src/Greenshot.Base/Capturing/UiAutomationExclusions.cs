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
using System.Linq;
using Dapplo.Ini;
using Dapplo.Windows.Desktop;
using Greenshot.Base.Core;
using log4net;

namespace Greenshot.Base.Capturing
{
    /// <summary>
    /// Programs Greenshot never asks through UI Automation (<see cref="ICoreConfiguration.UiAutomationExcludedProcesses"/>): no text of
    /// the application, no areas in the window capture, no snapping. For a program whose own UI Automation support hangs or is slow
    /// when it is asked; its windows are still captured as pixels, the OCR reads them.
    /// </summary>
    public static class UiAutomationExclusions
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(UiAutomationExclusions));

        /// <summary>
        /// The process name as the setting keeps it: trimmed, without quotes and without .exe
        /// </summary>
        public static string Normalize(string processName)
        {
            string name = (processName ?? string.Empty).Trim().Trim('"').Trim();
            if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                name = name.Substring(0, name.Length - 4).Trim();
            }
            return name;
        }

        /// <summary>
        /// True when Greenshot may not ask the program with this process name through UI Automation
        /// </summary>
        /// <param name="processName">with or without .exe</param>
        public static bool IsExcluded(string processName)
        {
            var excluded = IniConfigRegistry.GetSection<ICoreConfiguration>()?.UiAutomationExcludedProcesses;
            if (excluded == null || excluded.Count == 0 || string.IsNullOrWhiteSpace(processName))
            {
                return false;
            }
            string name = Normalize(processName);
            return excluded.Any(e => string.Equals(Normalize(e), name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// True when Greenshot may not ask the program of the window through UI Automation
        /// </summary>
        /// <param name="window">handle of the window</param>
        public static bool IsExcluded(IntPtr window)
        {
            var excluded = IniConfigRegistry.GetSection<ICoreConfiguration>()?.UiAutomationExcludedProcesses;
            if (excluded == null || excluded.Count == 0 || window == IntPtr.Zero)
            {
                return false;
            }
            string processName;
            try
            {
                processName = InteropWindowFactory.CreateFor(window).GetProcessName();
            }
            catch (Exception ex)
            {
                Log.Debug($"No program name for window {window}", ex);
                return false;
            }
            if (!IsExcluded(processName))
            {
                return false;
            }
            Log.Debug($"{processName}: not asked through UI Automation (UiAutomationExcludedProcesses)");
            return true;
        }
    }
}
