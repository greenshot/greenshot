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
using System.Windows.Media;
using Greenshot.Base.Interfaces.Capture;

namespace Greenshot.Base.Wpf
{
    /// <summary>
    /// The key help of the capture window (F1) for other windows, e.g. of plugins: the panel with key caps and descriptions,
    /// drawn like the capture window draws it (<see cref="CaptureKeyHelp"/>, <see cref="CaptureToolStyle"/>), in device independent
    /// units, WPF scales it for the monitor. Set <see cref="Show"/> to fill it.
    /// </summary>
    public sealed class KeyHelpView : FrameworkElement
    {
        private CaptureToolStyle _style;
        private Size _contentSize;
        private Action<DrawingContext> _draw;

        public KeyHelpView()
        {
            IsHitTestVisible = false;
            SnapsToDevicePixels = true;
        }

        /// <summary>
        /// Show these rows, e.g. CaptureKeyHelp.GetRows of the registered keys
        /// </summary>
        /// <param name="title">The title</param>
        /// <param name="rows">The rows</param>
        /// <param name="maxRowsPerColumn">Rows per column, 0 for one column</param>
        public void Show(string title, IList<KeyHelpRow> rows, int maxRowsPerColumn = 0)
        {
            // A new style each time: the theme may have changed
            _style = new CaptureToolStyle(1.0);
            _contentSize = CaptureKeyHelp.Layout(_style, title, rows, maxRowsPerColumn, out _draw);
            InvalidateMeasure();
            InvalidateVisual();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (_style == null)
            {
                return new Size();
            }
            double padding = _style.PanelPadding;
            return new Size(Math.Ceiling(_contentSize.Width + 2 * padding), Math.Ceiling(_contentSize.Height + 2 * padding));
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (_style == null || _draw == null)
            {
                return;
            }
            _style.DrawPanel(drawingContext, new Rect(RenderSize));
            double padding = _style.PanelPadding;
            drawingContext.PushTransform(new TranslateTransform(padding, padding));
            _draw(drawingContext);
            drawingContext.Pop();
        }
    }
}
