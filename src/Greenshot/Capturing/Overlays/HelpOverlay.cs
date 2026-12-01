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
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Dapplo.Ini;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Base.Languages;

namespace Greenshot.Capturing.Overlays
{
    /// <summary>
    /// F1 shows or hides a panel with the keys which work now: those of the active tool first, then those which are always active.
    /// The list comes from the registered keys (ICaptureToolHost.KeyBindings, CaptureKeyHelp.GetRows), so keys of plugins are in it too,
    /// and the descriptions are read when the panel is shown, in the current language.
    /// Whether it is shown is remembered (CaptureHelpVisible), so it comes back with the next capture.
    /// </summary>
    public class HelpOverlay : CaptureOverlay
    {
        private static readonly ICoreConfiguration Conf = IniConfigRegistry.GetSection<ICoreConfiguration>();
        private bool _visible;

        public override void Attach(ICaptureToolHost host)
        {
            base.Attach(host);
            host.RegisterKey(this, Key.F1, ModifierKeys.None, () => Texts.Core.CaptureKeyHelp, Toggle);
            if (Conf.CaptureHelpVisible)
            {
                _visible = true;
                // Once the window is shown: then the monitor and its DPI are known
                _ = Dispatcher.CurrentDispatcher.BeginInvoke(new Action(() =>
                {
                    if (_visible)
                    {
                        ShowHelp();
                    }
                }), DispatcherPriority.ContextIdle);
            }
        }

        /// <summary>
        /// Another tool has other keys
        /// </summary>
        public override void OnToolChanged()
        {
            if (_visible)
            {
                ShowHelp();
            }
        }

        private void Toggle()
        {
            _visible = !_visible;
            Conf.CaptureHelpVisible = _visible;
            if (_visible)
            {
                ShowHelp();
            }
            else
            {
                Host.HidePanel(this);
            }
        }

        private void ShowHelp()
        {
            var style = Host.ToolStyle;
            var size = CaptureKeyHelp.Layout(style, Texts.Core.CaptureKeysTitle, CaptureKeyHelp.GetRows(Host.KeyBindings, Host.ActiveTool), 0, out var draw);
            Host.ShowPanel(this, size, draw);
        }
    }
}
