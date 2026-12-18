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
using System.Drawing;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Greenshot.Base.Interfaces;
using Greenshot.Editor.Drawing;
using Greenshot.Editor.Forms;
using Xunit;

namespace Greenshot.Tests.Editor
{
    /// <summary>
    /// While a crop waits for Confirm or Cancel the tools and menus of the editor are disabled. Undo and redo have to be disabled too:
    /// an undo of an earlier step changes the image under the crop rectangle, and Confirm would cut another area than the selected one.
    /// </summary>
    public class CropPendingUndoTests
    {
        public CropPendingUndoTests() => TestEnvironment.EnsureInitialized();

        private static ToolStripItem GetEditorItem(ImageEditorForm editor, string name)
            => (ToolStripItem)typeof(ImageEditorForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(editor);

        private static void RunOnStaThread(Action action)
        {
            Exception failure = null;
            var uiThread = new Thread(() =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
            });
            uiThread.SetApartmentState(ApartmentState.STA);
            uiThread.Start();
            Assert.True(uiThread.Join(TimeSpan.FromSeconds(30)), "The editor test timed out.");
            if (failure != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void PendingCrop_DisablesUndoAndRedo_UntilItIsCancelled()
        {
            RunOnStaThread(() =>
            {
                using var surface = new Surface(new Bitmap(600, 360));
                surface.AddElement(new RectangleContainer(surface) { Left = 50, Top = 50, Width = 100, Height = 80 }, true);
                using var editor = new ImageEditorForm(surface, true, false);
                editor.Show();
                Application.DoEvents();
                var undo = GetEditorItem(editor, "btnUndo");
                var undoMenu = GetEditorItem(editor, "undoToolStripMenuItem");
                Assert.True(surface.CanUndo);
                Assert.True(undo.Enabled);
                Assert.True(undoMenu.Enabled);

                surface.DrawingMode = DrawingModes.Crop;
                Assert.True(surface.ProcessCanvasKey(Keys.Enter));
                Application.DoEvents();

                Assert.True(surface.CanUndo);
                Assert.False(undo.Enabled);
                Assert.False(undoMenu.Enabled);

                surface.ConfirmCrop(false);
                Application.DoEvents();

                Assert.True(undo.Enabled);
                Assert.True(undoMenu.Enabled);
                editor.Hide();
            });
        }
    }
}
