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
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Windows.Forms;
using System.Windows.Interop;
using Dapplo.Ini;
using Dapplo.Windows.Clipboard;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Desktop;
using Dapplo.Windows.Dpi;
using Dapplo.Windows.Kernel32;
using Dapplo.Windows.Shell32;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using Dapplo.Windows.User32.Structs;
using Greenshot.Base;
using Greenshot.Base.Controls;
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Effects;
using Greenshot.Base.Hdr;
using Greenshot.Base.Help;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Base.Interfaces.Forms;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Triggers;
using Greenshot.Base.Wpf;
using Greenshot.Editor.Configuration;
using Greenshot.Editor.Controls;
using Greenshot.Editor.Destinations;
using Greenshot.Editor.Drawing;
using Greenshot.Editor.Drawing.Emoji;
using Greenshot.Editor.Drawing.Fields;
using Greenshot.Editor.Drawing.Fields.Binding;
using Greenshot.Editor.Helpers;
using Greenshot.Editor.Panels;
using Greenshot.Editor.Panels.Effects;
using Greenshot.Editor.Tabs;
using Greenshot.Base.Threading;
using Greenshot.Editor.Views;
using log4net;
using System.Threading.Tasks;
using Greenshot.Base.Core.Export;
using Greenshot.Base.Languages;
using Greenshot.Base.Expressions;

namespace Greenshot.Editor.Forms
{
    /// <summary>
    /// The ImageEditorForm is the editor for Greenshot
    /// </summary>
    public partial class ImageEditorForm : EditorForm, IEditorWindow
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(ImageEditorForm));
        private static readonly IEditorConfiguration EditorConfiguration = IniConfigHelper.EnsureSection<IEditorConfiguration>(() => new EditorConfigurationImpl());
        private static readonly ICoreConfiguration CoreConfiguration = IniConfigHelper.EnsureSection<ICoreConfiguration>(() => new CoreConfigurationImpl());

        private static readonly List<string> IgnoreDestinations = new()
        {
            nameof(WellKnownDestinations.Picker),
            nameof(WellKnownDestinations.DestinationWindow),
            EditorDestination.DESIGNATION
        };

        // The open editor windows, the tabs are changed under the same lock: Editors can be read from other threads
        private static readonly List<ImageEditorForm> OpenWindowList = new();
        private static readonly object OpenWindowsLock = new();
        private static ImageEditorForm _lastActiveWindow;

        // The surface of the selected tab
        private Surface _surface;
        // The badges are markers, the same in every language; their tooltips are translated
        private const string HdrBadge = "HDR";
        private const string OcrBadge = "OCR";
        private ToolStripStatusLabel _hdrLabel;
        private ToolStripStatusLabel _ocrLabel;
        private Font _hdrActiveFont;
        private Font _hdrLostFont;
        private List<BidirectionalBinding> _fieldBindings = new();
        private ToolStripButton[] _toolbarButtons;
        private bool _showWithoutActivation;

        private bool _originalBoldCheckState;
        private bool _originalItalicCheckState;

        // whether part of the editor controls are disabled depending on selected item(s)
        private bool _controlsDisabledDueToConfirmable;

        // A number field or the font list of a tool bar has the focus, the keys go there
        private bool _toolBarFieldFocused;

        // The context menu of the tabs (Apps key or Shift+F10 on the tab strip, or a right click): what is done there with the mouse
        private ContextMenuStrip _tabContextMenu;
        private ToolStripMenuItem _newImageTabMenuItem;
        private ToolStripMenuItem _closeTabTabMenuItem;
        private ToolStripMenuItem _moveTabLeftMenuItem;
        private ToolStripMenuItem _moveTabRightMenuItem;
        private ToolStripMenuItem _moveTabToNewWindowMenuItem;

        // Used for tracking the mouse scroll wheel changes
        private DateTime _zoomStartTime = DateTime.Now;

        /// <summary>
        /// All provided zoom values (in percents) in ascending order.
        /// </summary>
        private readonly Fraction[] ZOOM_VALUES = new Fraction[]
        {
            (1, 4), (1, 2), (2, 3), (3, 4), (1, 1), (2, 1), (3, 1), (4, 1), (6, 1)
        };

        /// <inheritdoc />
        public ISurface CurrentSurface => _surface;

        // Raised from FormClosed: Form.Closed is the old event of WinForms
        private EventHandler _editorWindowClosed;

        /// <inheritdoc />
        event EventHandler IEditorWindow.Closed
        {
            add => _editorWindowClosed += value;
            remove => _editorWindowClosed -= value;
        }

        /// <summary>
        /// The captures in the open editor windows (every tab is an editor), sorted by title
        /// </summary>
        public static List<IImageEditor> Editors
        {
            get
            {
                lock (OpenWindowsLock)
                {
                    return OpenWindowList.SelectMany(window => window.tabStrip.Tabs)
                        .OrderBy(tab => tab.CaptureDetails?.Title, StringComparer.Ordinal)
                        .Cast<IImageEditor>()
                        .ToList();
                }
            }
        }

        /// <summary>
        /// The open editor windows
        /// </summary>
        internal static IReadOnlyList<ImageEditorForm> OpenWindows
        {
            get
            {
                lock (OpenWindowsLock)
                {
                    return OpenWindowList.ToList();
                }
            }
        }

        /// <summary>
        /// Show the capture in an editor: as a new tab of the editor window which was active last when an open editor
        /// should be used, else in a new editor window.
        /// </summary>
        /// <param name="surface">The capture, the editor takes it over</param>
        /// <param name="useOpenEditor">true to add a tab to an open editor window, when there is one; null to use the setting</param>
        /// <param name="matchSizeToCapture">null to use the setting</param>
        /// <returns>The tab of the capture</returns>
        public static EditorTab Open(ISurface surface, bool? useOpenEditor = null, bool? matchSizeToCapture = null)
        {
            ThreadAssert.IsUi(nameof(Open));
            // Without tabs every capture gets its own window
            bool addTab = (useOpenEditor ?? EditorConfiguration.OpenCaptureAsTab) && EditorConfiguration.EditorTabs;
            var window = addTab ? _lastActiveWindow ?? OpenWindows.LastOrDefault() : null;
            // A window which is closing (its question or its saves are running) doesn't get new captures
            if (window == null || window.IsDisposed || window._closing)
            {
                window = new ImageEditorForm(surface, !surface.Modified, matchSizeToCapture);
                window.Show();
                window.Activate();
                return window.SelectedTab;
            }

            var tab = window.AddTab(surface, !surface.Modified, fitWindow: true);
            if (window.WindowState == FormWindowState.Minimized)
            {
                window.WindowState = FormWindowState.Normal;
            }

            window.BringToFront();
            window.Activate();
            return tab;
        }

        /// <summary>
        /// The tab which is shown in the last active editor window (else in another open window), the window is brought to the front.
        /// Minimized windows are restored. Modified or not, the tab is returned.
        /// </summary>
        /// <returns>The shown tab, null when no open window shows a capture</returns>
        internal static EditorTab ShowLastActiveTab()
        {
            ThreadAssert.IsUi(nameof(ShowLastActiveTab));
            var candidates = new List<ImageEditorForm>();
            if (_lastActiveWindow != null)
            {
                candidates.Add(_lastActiveWindow);
            }
            candidates.AddRange(OpenWindows.Where(window => window != _lastActiveWindow));

            var window = candidates.FirstOrDefault(w => !w.IsDisposed && !w._closing && w.SelectedTab?.Surface != null);
            if (window == null)
            {
                return null;
            }

            if (window.WindowState == FormWindowState.Minimized)
            {
                window.WindowState = FormWindowState.Normal;
            }

            window.BringToFront();
            window.Activate();
            return window.SelectedTab;
        }

        /// <summary>
        /// The tabs of this window, from left to right
        /// </summary>
        internal IReadOnlyList<EditorTab> Tabs => tabStrip.Tabs;

        /// <summary>
        /// The tab which is shown
        /// </summary>
        internal EditorTab SelectedTab => tabStrip.SelectedTab;

        internal EditorTabStrip TabStrip => tabStrip;

        /// <summary>
        /// The question about the changed captures is shown or their saves run, the window closes afterwards
        /// </summary>
        internal bool IsClosing => _closing;

        /// <summary>
        /// A window for a tab which is dragged out of another window is shown without taking the focus (which would end the drag)
        /// </summary>
        protected override bool ShowWithoutActivation => _showWithoutActivation;

        /// <summary>
        /// Adjust the icons etc to the supplied DPI settings
        /// </summary>
        /// <param name="oldDpi"></param>
        /// <param name="newDpi"></param>
        protected override void DpiChangedHandler(int oldDpi, int newDpi)
        {
            ApplyDpi(newDpi);

            // The framework's own DPI-triggered scaling runs after this handler returns, and it resizes
            // the canvas control along with every other control on the form - even though the canvas size
            // must always be image-size * zoom-factor in device pixels, independent of monitor DPI. Redo
            // the adjustment once that scaling has completed, so the canvas ends up at its correct size
            // instead of being left clipped.
            if (!IsDisposed && !Disposing && IsHandleCreated)
            {
                BeginInvoke(new MethodInvoker(() =>
                {
                    if (IsDisposed || Disposing || _surface?.Image == null)
                    {
                        return;
                    }

                    _surface.AdjustToDpi(DeviceDpi);
                    if (_fitToCaptureAfterDpiChange && WindowState == FormWindowState.Normal)
                    {
                        // Toolbar heights don't scale exactly with the DPI, fit the window to the capture once more
                        PerformLayout();
                        Size = GetOptimalWindowSize();
                    }

                    _fitToCaptureAfterDpiChange = false;
                    AlignCanvasPositionAfterResize();
                }));
            }
        }

        /// <summary>
        /// Show the icons in the size for the DPI of the display the editor is on, and size the grippers.
        /// Called when the editor is created, when it moves to a display with another DPI and when the icon size setting changes.
        /// Drop downs get the same size when they open, see IconBinder.
        /// </summary>
        /// <param name="dpi">int with the DPI of the editor window</param>
        private void ApplyDpi(int dpi)
        {
            int pixelSize = 0;
            WithLayoutSuspended(() =>
            {
                foreach (var toolStrip in EditorToolStrips)
                {
                    pixelSize = IconBinder.ApplyForDpi(toolStrip, dpi, "the editor");
                }
            });

            propertiesToolStrip.MinimumSize = new Size(150, pixelSize + 10);
            ApplyPanelDockSize();
            if (pixelSize != _emojiButtonSize)
            {
                AssignEmojiButtonImageAsync(pixelSize).FireAndLog("Render the emoji button image", Log);
            }

            foreach (var tab in Tabs)
            {
                tab.Surface.AdjustToDpi(dpi);
            }
        }

        private bool? _matchSizeToCapture;
        // The user answered the question about the changed captures, the window closes without asking again
        private bool _closeConfirmed;
        // The question about the changed captures is shown, or their saves run
        private bool _closing;
        private bool MatchSizeToCapture => _matchSizeToCapture ?? EditorConfiguration.MatchSizeToCapture;

        /// <summary>
        /// Open a new image (the size and the color are in the settings) like a capture: as a tab or in its own window
        /// </summary>
        public static EditorTab OpenNewImage() => Open(CreateNewImage());

        /// <summary>
        /// A new image, with the size and the color from the settings
        /// </summary>
        private static Surface CreateNewImage()
        {
            var size = EditorConfiguration.DefaultEditorSize;
            var image = ImageHelper.CreateEmpty(Math.Max(1, size.Width), Math.Max(1, size.Height), PixelFormat.Format32bppArgb, EditorConfiguration.NewImageColor, 96f, 96f);
            var surface = new Surface(image);
            surface.CaptureDetails.Title = Texts.Editor.NewImage;
            return surface;
        }

        public ImageEditorForm(ISurface surface, bool outputMade, bool? matchSizeToCapture = null)
        {
            _matchSizeToCapture = matchSizeToCapture;
            Initialize(useStoredPlacement: true);
            AddTab(surface, outputMade, fitWindow: true);
            // Workaround: As the cursor is (mostly) selected on the surface a funny artifact is visible, this fixes it.
            HideToolstripItems();
        }

        /// <summary>
        /// A window for a tab which was dragged out of another window, it is shown at the bounds without taking the focus
        /// </summary>
        private ImageEditorForm(EditorTab tab, Rectangle bounds)
        {
            _showWithoutActivation = true;
            Initialize(useStoredPlacement: false);
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            InsertTab(tab, 0);
        }

        /// <summary>
        /// The colors of the window from the editor theme setting (see <see cref="EditorTheme"/>): light and high contrast keep the
        /// system colors, dark uses the dark palette. The capture and the elements are not changed.
        /// </summary>
        private void ApplyTheme()
        {
            var theme = EditorTheme.Current;
            BackColor = theme.Background;
            ForeColor = theme.Foreground;
            foreach (Control control in new Control[]
                     {
                         topToolStripContainer.TopToolStripPanel, topToolStripContainer.LeftToolStripPanel, topToolStripContainer.BottomToolStripPanel,
                         topToolStripContainer.ContentPanel, tableLayoutPanel1, toolsToolStrip, menuStrip1, destinationsToolStrip, propertiesToolStrip,
                         statusStrip1, tabStrip
                     })
            {
                control.BackColor = theme.Background;
                control.ForeColor = theme.Foreground;
            }

            panel1.BackColor = theme.CanvasSurround;
            // The combo boxes and number fields in the property bar
            foreach (ToolStripItem item in propertiesToolStrip.Items)
            {
                if (item is ToolStripControlHost { Control: { } hosted })
                {
                    hosted.BackColor = theme.Window;
                    hosted.ForeColor = theme.WindowText;
                }
            }

            foreach (var toolStrip in new[] { toolsToolStrip, destinationsToolStrip, propertiesToolStrip })
            {
                toolStrip.OverflowButton.DropDown.BackColor = theme.MenuBackground;
            }

            foreach (ToolStrip toolStrip in new ToolStrip[] { menuStrip1, statusStrip1, fileSavedStatusContextMenu, zoomMenuStrip, _tabContextMenu })
            {
                if (toolStrip != null)
                {
                    EditorTheme.ApplyRenderer(toolStrip);
                }
            }

            statusLabel.ForeColor = theme.Foreground;
            ApplyPanelDockTheme();
            if (IsHandleCreated)
            {
                WindowFrameTheme.Update(Handle);
            }

            Invalidate(true);
        }

        /// <summary>
        /// The title bar follows the editor theme setting, not Greenshot's theme
        /// </summary>
        protected override Func<bool> IsDarkTitleBar => () => EditorTheme.Current.IsDark;

        /// <summary>
        /// The images of the controls, embedded as plain files (see EmbeddedResources). They are assigned here and not in the
        /// designer: the designer would put them into the .resx as binary data, which needs System.Resources.Extensions.
        /// Never set an Image in the designer, add the file to Resources and a line here.
        /// </summary>
        private void ApplyImages() => WithLayoutSuspended(BindImages);

        /// <summary>
        /// The tool strips and menus of the editor, the drop downs of their items are found by <see cref="WithLayoutSuspended"/>
        /// </summary>
        private ToolStrip[] EditorToolStrips => new ToolStrip[] { menuStrip1, toolsToolStrip, destinationsToolStrip, propertiesToolStrip, statusStrip1, zoomMenuStrip, fileSavedStatusContextMenu };

        /// <summary>
        /// Every image which is set lays out its tool strip or menu again, with about 85 images that took most of the time to open
        /// the editor (issue #1792). The layout of the tool strips, their drop downs and the panels they are on is suspended
        /// while the action runs, everything is laid out once at the end.
        /// </summary>
        private void WithLayoutSuspended(Action action)
        {
            var controls = new List<Control>
            {
                topToolStripContainer, topToolStripContainer.TopToolStripPanel, topToolStripContainer.LeftToolStripPanel, topToolStripContainer.BottomToolStripPanel
            };
            foreach (var toolStrip in EditorToolStrips)
            {
                AddWithDropDowns(toolStrip, controls);
            }

            // A DPI change can come before the controls exist
            controls.RemoveAll(control => control == null);
            controls.ForEach(control => control.SuspendLayout());
            try
            {
                action();
            }
            finally
            {
                // The drop downs first, then the strips they belong to and the panels the strips are on
                for (int i = controls.Count - 1; i >= 0; i--)
                {
                    controls[i].ResumeLayout(true);
                }
            }
        }

        private static void AddWithDropDowns(ToolStrip toolStrip, List<Control> controls)
        {
            if (toolStrip == null)
            {
                return;
            }

            controls.Add(toolStrip);
            foreach (ToolStripItem item in toolStrip.Items)
            {
                if (item is ToolStripDropDownItem { HasDropDownItems: true } dropDownItem)
                {
                    AddWithDropDowns(dropDownItem.DropDown, controls);
                }
            }
        }

        private void BindImages()
        {
            IconBinder.Bind(btnCursor, IconSource.FromResource(typeof(ImageEditorForm), "btnCursor.Image"));
            IconBinder.Bind(btnRect, IconSource.FromResource(typeof(ImageEditorForm), "btnRect.Image"));
            IconBinder.Bind(btnEllipse, IconSource.FromResource(typeof(ImageEditorForm), "btnEllipse.Image"));
            IconBinder.Bind(btnLine, IconSource.FromResource(typeof(ImageEditorForm), "btnLine.Image"));
            IconBinder.Bind(btnArrow, IconSource.FromResource(typeof(ImageEditorForm), "btnArrow.Image"));
            IconBinder.Bind(btnFreehand, IconSource.FromResource(typeof(ImageEditorForm), "btnFreehand.Image"));
            IconBinder.Bind(btnText, IconSource.FromResource(typeof(ImageEditorForm), "btnText.Image"));
            IconBinder.Bind(btnSpeechBubble, IconSource.FromResource(typeof(ImageEditorForm), "btnSpeechBubble.Image"));
            IconBinder.Bind(btnStepLabel, IconSource.FromResource(typeof(ImageEditorForm), "btnStepLabel01.Image"));
            IconBinder.Bind(btnHighlight, IconSource.FromResource(typeof(ImageEditorForm), "btnHighlight.Image"));
            IconBinder.Bind(btnObfuscate, IconSource.FromResource(typeof(ImageEditorForm), "btnObfuscate.Image"));
            IconBinder.Bind(toolStripSplitButton1, IconSource.FromResource(typeof(ImageEditorForm), "toolStripSplitButton1.Image"));
            IconBinder.Bind(btnResize, IconSource.FromResource(typeof(ImageEditorForm), "btnResize.Image"));
            IconBinder.Bind(btnCrop, IconSource.FromResource(typeof(ImageEditorForm), "btnCrop.Image"));
            IconBinder.Bind(rotateCwToolstripButton, IconSource.FromResource(typeof(ImageEditorForm), "rotateCwToolstripButton.Image"));
            IconBinder.Bind(rotateCcwToolstripButton, IconSource.FromResource(typeof(ImageEditorForm), "rotateCcwToolstripButton.Image"));
            IconBinder.Bind(undoToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "undoToolStripMenuItem.Image"));
            IconBinder.Bind(redoToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "redoToolStripMenuItem.Image"));
            IconBinder.Bind(cutToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "cutToolStripMenuItem.Image"));
            IconBinder.Bind(copyToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "copyToolStripMenuItem.Image"));
            IconBinder.Bind(pasteToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "pasteToolStripMenuItem.Image"));
            IconBinder.Bind(preferencesToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "preferencesToolStripMenuItem.Image"));
            IconBinder.Bind(addRectangleToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "addRectangleToolStripMenuItem.Image"));
            IconBinder.Bind(addEllipseToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "addEllipseToolStripMenuItem.Image"));
            IconBinder.Bind(drawLineToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "drawLineToolStripMenuItem.Image"));
            IconBinder.Bind(drawArrowToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "drawArrowToolStripMenuItem.Image"));
            IconBinder.Bind(drawFreehandToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "drawFreehandToolStripMenuItem.Image"));
            IconBinder.Bind(addTextBoxToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "addTextBoxToolStripMenuItem.Image"));
            IconBinder.Bind(addSpeechBubbleToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnSpeechBubble.Image"));
            IconBinder.Bind(addCounterToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnStepLabel01.Image"));
            IconBinder.Bind(removeObjectToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "removeObjectToolStripMenuItem.Image"));
            IconBinder.Bind(helpToolStripMenuItem1, IconSource.FromResource(typeof(ImageEditorForm), "helpToolStripMenuItem1.Image"));
            IconBinder.Bind(btnSave, IconSource.FromResource(typeof(ImageEditorForm), "btnSave.Image"));
            IconBinder.Bind(btnClipboard, IconSource.FromResource(typeof(ImageEditorForm), "btnClipboard.Image"));
            IconBinder.Bind(btnPrint, IconSource.FromResource(typeof(ImageEditorForm), "btnPrint.Image"));
            IconBinder.Bind(btnDelete, IconSource.FromResource(typeof(ImageEditorForm), "btnDelete.Image"));
            IconBinder.Bind(btnCut, IconSource.FromResource(typeof(ImageEditorForm), "btnCut.Image"));
            IconBinder.Bind(btnCopy, IconSource.FromResource(typeof(ImageEditorForm), "btnCopy.Image"));
            IconBinder.Bind(btnPaste, IconSource.FromResource(typeof(ImageEditorForm), "btnPaste.Image"));
            IconBinder.Bind(btnUndo, IconSource.FromResource(typeof(ImageEditorForm), "btnUndo.Image"));
            IconBinder.Bind(btnRedo, IconSource.FromResource(typeof(ImageEditorForm), "btnRedo.Image"));
            IconBinder.Bind(btnSettings, IconSource.FromResource(typeof(ImageEditorForm), "btnSettings.Image"));
            IconBinder.Bind(btnHelp, IconSource.FromResource(typeof(ImageEditorForm), "btnHelp.Image"));
            IconBinder.Bind(obfuscateModeButton, IconSource.FromResource(typeof(ImageEditorForm), "obfuscateModeButton.Image"));
            IconBinder.Bind(pixelizeToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "pixelizeToolStripMenuItem.Image"));
            IconBinder.Bind(blurToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "blurToolStripMenuItem.Image"));
            IconBinder.Bind(btnCropDefault, IconSource.FromResource(typeof(ImageEditorForm), "btnCrop.Image"));
            IconBinder.Bind(btnCropVertical, IconSource.FromResource(typeof(ImageEditorForm), "CropVertical.Image"));
            IconBinder.Bind(btnCropHorizontal, IconSource.FromResource(typeof(ImageEditorForm), "CropHorizontal.Image"));
            IconBinder.Bind(btnCropAuto, IconSource.FromResource(typeof(ImageEditorForm), "AutoCrop.Image"));
            foreach (ToolStripItem cutMarkItem in cutMarkStyleButton.DropDownItems)
            {
                cutMarkItem.Image = CreateCutMarkPreview((CutMarkStyle)cutMarkItem.Tag);
                // The pictures fill the whole item, this keeps them apart
                cutMarkItem.Padding = new Padding(0, 3, 0, 3);
            }
            IconBinder.Bind(highlightModeButton, IconSource.FromResource(typeof(ImageEditorForm), "highlightModeButton.Image"));
            IconBinder.Bind(textHighlightMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "textHighlightMenuItem.Image"));
            IconBinder.Bind(areaHighlightMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "areaHighlightMenuItem.Image"));
            IconBinder.Bind(grayscaleHighlightMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "grayscaleHighlightMenuItem.Image"));
            IconBinder.Bind(magnifyMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "magnifyMenuItem.Image"));
            IconBinder.Bind(btnFillColor, IconSource.FromResource(typeof(ImageEditorForm), "btnFillColor.Image"));
            IconBinder.Bind(btnLineColor, IconSource.FromResource(typeof(ImageEditorForm), "btnLineColor.Image"));
            IconBinder.Bind(fontBoldButton, IconSource.FromResource(typeof(ImageEditorForm), "fontBoldButton.Image"));
            IconBinder.Bind(fontItalicButton, IconSource.FromResource(typeof(ImageEditorForm), "fontItalicButton.Image"));
            IconBinder.Bind(textVerticalAlignmentButton, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignMiddle.Image"));
            IconBinder.Bind(alignTopToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignTop.Image"));
            IconBinder.Bind(alignMiddleToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignMiddle.Image"));
            IconBinder.Bind(alignBottomToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignBottom.Image"));
            IconBinder.Bind(arrowHeadsDropDownButton, IconSource.FromResource(typeof(ImageEditorForm), "arrowHeadsDropDownButton.Image"));
            IconBinder.Bind(arrowHeadStartMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "arrowHeadStartMenuItem.Image"));
            IconBinder.Bind(arrowHeadEndMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "arrowHeadEndMenuItem.Image"));
            IconBinder.Bind(arrowHeadBothMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "arrowHeadBothMenuItem.Image"));
            IconBinder.Bind(arrowHeadNoneMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "arrowHeadNoneMenuItem.Image"));
            IconBinder.Bind(shadowButton, IconSource.FromResource(typeof(ImageEditorForm), "shadowButton.Image"));
            IconBinder.Bind(btnConfirm, IconSource.FromResource(typeof(ImageEditorForm), "btnConfirm.Image"));
            IconBinder.Bind(btnApplyToImage, IconSource.FromResource(typeof(ImageEditorForm), "btnConfirm.Image"));
            IconBinder.Bind(btnCancel, IconSource.FromResource(typeof(ImageEditorForm), "btnCancel.Image"));
            IconBinder.Bind(closeAllToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "closeToolStripMenuItem.Image"));
            IconBinder.Bind(closeToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "closeToolStripMenuItem.Image"));
            IconBinder.Bind(textHorizontalAlignmentButton, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignCenter.Image"));
            IconBinder.Bind(alignLeftToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignLeft.Image"));
            IconBinder.Bind(alignCenterToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignCenter.Image"));
            IconBinder.Bind(alignRightToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "btnAlignRight.Image"));
            IconBinder.Bind(zoomInMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "zoomInMenuItem.Image"));
            IconBinder.Bind(zoomOutMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "zoomOutMenuItem.Image"));
            IconBinder.Bind(zoomBestFitMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "zoomBestFitMenuItem.Image"));
            IconBinder.Bind(zoomActualSizeMenuItem, IconSource.FromResource(typeof(ImageEditorForm), "zoomActualSizeMenuItem.Image"));
            IconBinder.Bind(zoomStatusDropDownBtn, IconSource.FromResource(typeof(ImageEditorForm), "zoomStatusDropDownBtn.Image"));
        }

        private void Initialize(bool useStoredPlacement)
        {
            ThreadAssert.IsUi(nameof(ImageEditorForm));
            var timing = new StartupTiming();

            //
            // The InitializeComponent() call is required for Windows Forms designer support.
            //
            InitializeComponent();
            timing.Mark("InitializeComponent");
            ApplyImages();
            timing.Mark("Images");
            EventHandler themeChangedHandler = (s, e) =>
            {
                if (IsDisposed || Disposing || !IsHandleCreated)
                {
                    return;
                }

                // Raised on the UI thread, BeginInvoke also covers another thread
                BeginInvoke(new MethodInvoker(() =>
                {
                    if (!IsDisposed && !Disposing)
                    {
                        ApplyTheme();
                    }
                }));
            };
            EditorTheme.Changed += themeChangedHandler;
            FormClosed += (s, e) => EditorTheme.Changed -= themeChangedHandler;
            CreateHdrLabel();
            CreateOcrLabel();
            // Before the texts are applied
            CreateTabContextMenu();
            timing.Mark("Badges");
            InitializePanels();
            timing.Mark("Panels");
            ApplyTheme();
            timing.Mark("Theme");
            InitializeLanguage();
            timing.Mark("InitializeLanguage");
            // Add the destinations after the form is loaded, this is needed for the dynamic destinations which need the handle of the form
            Load += (s, eventArgs) =>
            {
                AddDestinations();
                UpdateRecipesMenu();
            };

            EventHandler recipesChangedHandler = (s, e) =>
            {
                // Raised from file watchers and flows: always marshal to the UI thread
                var ui = SimpleServiceProvider.Current.GetInstance<IUiDispatcher>(isOptional: true) ?? InlineUiDispatcher.Instance;
                ui.InvokeAsync(() =>
                {
                    if (IsDisposed || Disposing) return;
                    UpdateRecipesMenu();
                }).FireAndLog("Update the editor recipes menu", Log);
            };

            var recipeManager = SimpleServiceProvider.Current.GetInstance<IRecipeManager>(isOptional: true);
            if (recipeManager != null)
            {
                recipeManager.RecipesChanged += recipesChangedHandler;
                FormClosed += (s, e) =>
                {
                    recipeManager.RecipesChanged -= recipesChangedHandler;
                };
            }

            // Keep paste enabled/disabled while the editor is open and something else is copied
            Load += (s, e) => SubscribeToClipboardChanges();
            FormClosed += (s, e) =>
            {
                _clipboardSubscription?.Dispose();
                _clipboardSubscription = null;
            };

            tabStrip.TabSelected += (s, e) => SelectTab(e.Tab);
            tabStrip.TabCloseRequested += (s, e) => CloseTabAsync(e.Tab).FireAndLog("Close a tab of the editor", Log);
            tabStrip.NewTabRequested += (s, e) => AddNewImageTab();
            Activated += (s, e) => _lastActiveWindow = this;
            // The keys reach the canvas without F6
            Shown += (s, e) => FocusCanvas(fromKeyboard: false);
            FormClosed += (s, e) => CloseAllTabs();
            FormClosed += (s, e) => _editorWindowClosed?.Invoke(this, EventArgs.Empty);
            // Also when the window is disposed without closing it
            Disposed += (s, e) => RemoveFromOpenWindows();

            timing.Mark("Events");
            if (useStoredPlacement)
            {
                // Make sure the editor is placed on the same location as the last editor was on close
                // But only if this still exists, else it will be reset (BUG-1812)
                WindowPlacement editorWindowPlacement = EditorConfigurationHelper.GetEditorPlacement(EditorConfiguration);
                NativeRect screenBounds = DisplayInfo.ScreenBounds;
                if (!screenBounds.Contains(editorWindowPlacement.NormalPosition))
                {
                    EditorConfigurationHelper.ResetEditorPlacement(EditorConfiguration);
                }

                timing.Mark("ScreenBounds");
                ApplyStoredPlacement();
                timing.Mark("Placement");
            }

            UpdateUi();
            timing.Mark("UpdateUi");

            // The handle exists and the editor is placed: size the icons for the display it is on.
            // A DPI change only happens when the editor moves, an editor which opens on a 150% display needs this.
            ApplyDpi(DeviceDpi);
            PropertyChangedEventHandler iconSizeChangedHandler = (s, e) =>
            {
                if (e.PropertyName != nameof(ICoreConfiguration.IconSize))
                {
                    return;
                }

                var ui = SimpleServiceProvider.Current.GetInstance<IUiDispatcher>(isOptional: true) ?? InlineUiDispatcher.Instance;
                ui.InvokeAsync(() =>
                {
                    if (IsDisposed || Disposing) return;
                    ApplyDpi(DeviceDpi);
                }).FireAndLog("Apply the icon size to the editor", Log);
            };
            coreConfiguration.PropertyChanged += iconSizeChangedHandler;
            FormClosed += (s, e) => coreConfiguration.PropertyChanged -= iconSizeChangedHandler;
            timing.Mark("Icons");

            // Workaround: for the MouseWheel event which doesn't get to the panel
            MouseWheel += PanelMouseWheel;

            lock (OpenWindowsLock)
            {
                OpenWindowList.Add(this);
            }

            timing.Mark("Rest");
            Log.Debug("Editor constructed: " + timing);
        }

        /// <summary>
        /// Place the editor where the last editor was closed.
        /// With a "show" command SetWindowPlacement would already show the unfinished form, every change after that
        /// (surface, size, texts) would be laid out and painted again. The form is shown by Show(), maximized if it was.
        /// </summary>
        private void ApplyStoredPlacement()
        {
            var placement = EditorConfigurationHelper.GetEditorPlacement(EditorConfiguration);
            bool maximized = placement.ShowCmd == ShowWindowCommands.Maximize;
            placement.ShowCmd = ShowWindowCommands.Hide;
            InteropWindowFactory.CreateFor(Handle).SetPlacement(placement);
            if (maximized)
            {
                WindowState = FormWindowState.Maximized;
            }
        }

        /// <summary>
        /// The emoji button image is rendered with ImageSharp, which takes long the first time (loading and JIT-compiling
        /// ImageSharp, parsing the Twemoji font). It's rendered in the background once and shared by all editors,
        /// the button gets it when it's available.
        /// </summary>
        private async Task AssignEmojiButtonImageAsync(int pixelSize)
        {
            _emojiButtonSize = pixelSize;
            var image = await EmojiRenderer.GetSharedBitmapAsync(EmojiRenderer.EmojiButtonEmoji, pixelSize).ConfigureAwait(true);
            // Another size can be wanted in the meantime (the editor moved to another display)
            if (image == null || IsDisposed || Disposing || _emojiButtonSize != pixelSize)
            {
                return;
            }

            // Rendered in the size of the icons, the tool strip mustn't scale it
            btnEmoji.ImageScaling = ToolStripItemImageScaling.None;
            btnEmoji.Image = image;
        }

        private int _emojiButtonSize;

        /// <summary>
        /// Measures the phases of the editor startup, for the log
        /// </summary>
        private sealed class StartupTiming
        {
            private readonly System.Diagnostics.Stopwatch _stopwatch = System.Diagnostics.Stopwatch.StartNew();
            private readonly System.Text.StringBuilder _phases = new();
            private long _last;

            public void Mark(string phase)
            {
                long now = _stopwatch.ElapsedMilliseconds;
                _phases.Append(phase).Append(' ').Append(now - _last).Append(" ms, ");
                _last = now;
            }

            public override string ToString() => $"{_phases}total {_stopwatch.ElapsedMilliseconds} ms";
        }

        /// <summary>
        /// Add a capture as a new tab and show it
        /// </summary>
        /// <param name="surface">The capture, the tab takes it over</param>
        /// <param name="outputMade">true when the capture was already exported, closing it doesn't ask to save it then</param>
        /// <param name="fitWindow">true to fit the window to the capture, when the setting asks for it</param>
        internal EditorTab AddTab(ISurface surface, bool outputMade, bool fitWindow)
        {
            var editorSurface = (Surface)surface;
            editorSurface.Modified = !outputMade;
            editorSurface.TransparencyBackgroundBrush = new TextureBrush(GreenshotResources.GetImage("Checkerboard.Image"), WrapMode.Tile);
            var tab = new EditorTab(editorSurface);
            InsertTab(tab, Tabs.Count);
            if (fitWindow && MatchSizeToCapture)
            {
                Size = GetOptimalWindowSize();
                AlignCanvasPositionAfterResize();
            }

            // Use best fit, for those capture modes where we can get huge images, and for a capture which doesn't fit on the screen
            // the window is on: a capture of a big screen shows completely in an editor on a smaller one (#1791)
            if (editorSurface.CaptureDetails.CaptureMode is CaptureMode.File or CaptureMode.Clipboard || !FitsOnScreen(editorSurface.Image.Size))
            {
                ZoomBestFitMenuItemClick(this, EventArgs.Empty);
            }

            return tab;
        }

        /// <summary>
        /// Insert a tab, a new one or one from another window, and show it
        /// </summary>
        private void InsertTab(EditorTab tab, int index)
        {
            lock (OpenWindowsLock)
            {
                tabStrip.Insert(index, tab);
            }

            tab.Window = this;
            tab.Changed += TabChanged;
            UpdateTabStripVisibility();
            SelectTab(tab);
        }

        /// <summary>
        /// Without tabs in the settings the tabs are hidden, unless the window has more than one (e.g. the setting was just changed)
        /// </summary>
        private void UpdateTabStripVisibility()
        {
            tabStrip.Visible = EditorConfiguration.EditorTabs || Tabs.Count > 1;
        }

        /// <summary>
        /// Take the tab out of this window, its capture stays open. The tab to the right (or left) of it is shown instead.
        /// </summary>
        private void RemoveTab(EditorTab tab)
        {
            int index = tabStrip.IndexOf(tab);
            if (tab == SelectedTab)
            {
                HideSelectedTab();
            }

            tab.Changed -= TabChanged;
            tab.Window = null;
            lock (OpenWindowsLock)
            {
                tabStrip.Remove(tab);
            }

            UpdateTabStripVisibility();
            if (Tabs.Count > 0 && SelectedTab == null)
            {
                SelectTab(Tabs[Math.Min(index, Tabs.Count - 1)]);
            }
        }

        /// <summary>
        /// Move the tab into another editor window, at the index. This window closes when it was its last tab.
        /// </summary>
        internal void MoveTab(EditorTab tab, ImageEditorForm target, int index)
        {
            RemoveTab(tab);
            if (tab.Surface.CurrentDpi != target.DeviceDpi && DeviceDpi != target.DeviceDpi)
            {
                tab.Surface.AdjustToDpi(target.DeviceDpi);
            }

            target.InsertTab(tab, index);
            if (Tabs.Count == 0)
            {
                Close();
            }
        }

        /// <summary>
        /// Move the tab into a new editor window at the location, with the size of this window
        /// </summary>
        internal ImageEditorForm DetachTab(EditorTab tab, Point location)
        {
            var size = WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size;
            RemoveTab(tab);
            var window = new ImageEditorForm(tab, new Rectangle(location, size));
            window.Show();
            // Activating the window later shows it in front of the others
            window._showWithoutActivation = false;
            return window;
        }

        /// <summary>
        /// A new image (the size and the color are in the settings) as a new tab, like the "+" after the tabs
        /// </summary>
        private void AddNewImageTab()
        {
            // Nothing to save before something is drawn on the new image
            AddTab(CreateNewImage(), outputMade: true, fitWindow: false);
        }

        /// <summary>
        /// Move the selected tab one place to the left (-1) or to the right (+1), like dragging it there
        /// </summary>
        private void MoveSelectedTab(int offset)
        {
            var tab = SelectedTab;
            int index = tabStrip.IndexOf(tab) + offset;
            if (tab == null || index < 0 || index >= Tabs.Count)
            {
                return;
            }

            lock (OpenWindowsLock)
            {
                tabStrip.MoveTab(tab, index);
            }
        }

        /// <summary>
        /// Move the selected tab into a new window, a bit below this one: like dragging it out of the window
        /// </summary>
        private void MoveSelectedTabToNewWindow()
        {
            var tab = SelectedTab;
            if (tab == null || Tabs.Count < 2)
            {
                return;
            }

            var location = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location;
            int offset = SystemInformation.CaptionHeight;
            var window = DetachTab(tab, new Point(location.X + offset, location.Y + offset));
            window.Activate();
            window.FocusCanvas(fromKeyboard: true);
        }

        /// <summary>
        /// The context menu of the tab strip, for the selected tab. It gives the keyboard what is done with the mouse on the tabs.
        /// </summary>
        private void CreateTabContextMenu()
        {
            _newImageTabMenuItem = new ToolStripMenuItem();
            _newImageTabMenuItem.Click += (s, e) => AddNewImageTab();
            _closeTabTabMenuItem = new ToolStripMenuItem
            {
                ShortcutKeys = Keys.Control | Keys.W
            };
            _closeTabTabMenuItem.Click += (s, e) => CloseTabAsync(SelectedTab).FireAndLog("Close a tab of the editor", Log);
            _moveTabLeftMenuItem = new ToolStripMenuItem
            {
                ShortcutKeys = Keys.Control | Keys.Shift | Keys.PageUp
            };
            _moveTabLeftMenuItem.Click += (s, e) => MoveSelectedTab(-1);
            _moveTabRightMenuItem = new ToolStripMenuItem
            {
                ShortcutKeys = Keys.Control | Keys.Shift | Keys.PageDown
            };
            _moveTabRightMenuItem.Click += (s, e) => MoveSelectedTab(1);
            _moveTabToNewWindowMenuItem = new ToolStripMenuItem();
            _moveTabToNewWindowMenuItem.Click += (s, e) => MoveSelectedTabToNewWindow();

            _tabContextMenu = new ContextMenuStrip(components);
            _tabContextMenu.Items.AddRange(new ToolStripItem[]
            {
                _newImageTabMenuItem, new ToolStripSeparator(), _moveTabLeftMenuItem, _moveTabRightMenuItem, _moveTabToNewWindowMenuItem,
                new ToolStripSeparator(), _closeTabTabMenuItem
            });
            _tabContextMenu.Opening += (s, e) =>
            {
                int index = tabStrip.IndexOf(SelectedTab);
                _closeTabTabMenuItem.Enabled = index >= 0;
                _moveTabLeftMenuItem.Enabled = index > 0;
                _moveTabRightMenuItem.Enabled = index >= 0 && index < Tabs.Count - 1;
                _moveTabToNewWindowMenuItem.Enabled = index >= 0 && Tabs.Count > 1;
            };
            tabStrip.ContextMenuStrip = _tabContextMenu;
        }

        /// <summary>
        /// Close the tab and its capture, without asking. The window closes with its last tab.
        /// </summary>
        /// <param name="tab">EditorTab of this window</param>
        internal void CloseTab(EditorTab tab)
        {
            RemoveTab(tab);
            tab.Dispose();
            if (Tabs.Count == 0)
            {
                Close();
            }
        }

        /// <summary>
        /// Close the tab like the user does: a changed capture is saved first when the user wants it, the user can cancel
        /// </summary>
        private async Task CloseTabAsync(EditorTab tab)
        {
            if (_closing || !await ConfirmCloseAsync(new[] { tab }))
            {
                return;
            }

            if (tab.Window == this)
            {
                CloseTab(tab);
            }
        }

        /// <summary>
        /// Close the window like the user does: the changed captures are saved first when the user wants it, the user can cancel.
        /// </summary>
        /// <returns>true when the window is closed</returns>
        public async Task<bool> CloseAsync()
        {
            if (_closing)
            {
                // The question or a save is running already
                return false;
            }

            _closing = true;
            try
            {
                // Not inside the FormClosing event, the window is closed at the end
                await Task.Yield();
                if (IsDisposed)
                {
                    return true;
                }

                if (!await ConfirmCloseAsync(Tabs.ToList()))
                {
                    return false;
                }

                if (!IsDisposed)
                {
                    _closeConfirmed = true;
                    Close();
                }

                return IsDisposed;
            }
            finally
            {
                _closing = false;
            }
        }

        /// <summary>
        /// Close all editor windows like the user does, one after the other
        /// </summary>
        /// <returns>false when the user cancelled, a window stays open</returns>
        public static async Task<bool> CloseAllAsync()
        {
            foreach (var window in OpenWindows)
            {
                if (!window.IsDisposed && !await window.CloseAsync())
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Ask what happens with the changed captures of the tabs and save them when the user wants it:
        /// for one capture "Do you want to save the screenshot?", for more one question with the list of them: save all, discard all or cancel.
        /// Saving stops at a capture which isn't saved (e.g. its file dialog was cancelled).
        /// </summary>
        /// <returns>true when the tabs can be closed, false when the user cancelled or a capture wasn't saved</returns>
        private async Task<bool> ConfirmCloseAsync(IReadOnlyList<EditorTab> tabs)
        {
            var changedTabs = tabs.Where(tab => tab.Surface.Modified).ToList();
            if (changedTabs.Count == 0 || EditorConfiguration.SuppressSaveDialogAtClose)
            {
                return true;
            }

            // Show the (first) changed capture
            SelectTab(changedTabs[0]);
            WindowHelper.ToForeground(Handle);
            bool save;
            if (changedTabs.Count == 1)
            {
                const int saveOne = 0, cancelOne = 2;
                int choice = Greenshot.Base.Wpf.ThemedMessageBox.ShowChoice(Handle, Texts.Editor.CloseOnSaveTitle, Texts.Editor.CloseOnSave, System.Windows.MessageBoxImage.Question,
                    new[] { Texts.Editor.Save, Texts.Editor.Close, Texts.Core.Cancel }, saveOne, cancelOne);
                if (choice == cancelOne)
                {
                    return false;
                }

                save = choice == saveOne;
            }
            else
            {
                const int saveAll = 0, cancel = 2;
                const int maximumListed = 10;
                var titles = changedTabs.Take(maximumListed).Select(tab => "• " + tab.Title);
                if (changedTabs.Count > maximumListed)
                {
                    titles = titles.Concat(new[] { "…" });
                }

                string text = Texts.Editor.CloseOnSaveAll + Environment.NewLine + Environment.NewLine + string.Join(Environment.NewLine, titles);
                int choice = Greenshot.Base.Wpf.ThemedMessageBox.ShowChoice(Handle, Texts.Editor.CloseOnSaveAllTitle, text, System.Windows.MessageBoxImage.Question,
                    new[] { Texts.Editor.SaveAll, Texts.Editor.DiscardAll, Texts.Core.Cancel }, saveAll, cancel);
                if (choice == cancel)
                {
                    return false;
                }

                save = choice == saveAll;
            }

            if (!save)
            {
                return true;
            }

            foreach (var tab in changedTabs)
            {
                if (tab.Window != this || !tab.Surface.Modified)
                {
                    // Closed, moved or saved in the meantime
                    continue;
                }

                SelectTab(tab);
                if (!await SaveAsync(tab.Surface) || tab.Surface.Modified)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Save the capture to its file, or with the file dialog when it has none
        /// </summary>
        /// <returns>true when it was saved</returns>
        private static async Task<bool> SaveAsync(Surface surface)
        {
            var designation = surface.LastSaveFullPath == null ? WellKnownDestinations.FileDialog : WellKnownDestinations.FileNoDialog;
            var destination = DestinationHelper.GetDestination(designation.ToString());
            if (destination == null)
            {
                return false;
            }

            var result = await DestinationExporter.ExportAsync(destination, surface, surface.CaptureDetails, manuallyInitiated: true);
            return result.IsSucceeded;
        }

        /// <summary>
        /// Close the captures of the window
        /// </summary>
        private void CloseAllTabs()
        {
            RemoveFromOpenWindows();
            HideSelectedTab();
            foreach (var tab in Tabs.ToList())
            {
                tab.Changed -= TabChanged;
                tab.Window = null;
                lock (OpenWindowsLock)
                {
                    tabStrip.Remove(tab);
                }

                tab.Dispose();
            }

            // The memory of the closed captures is collected once Greenshot is idle (and trimmed with MinimizeWorkingSetSize)
            PooledMemory.ReleaseWhenIdle();
        }

        private void RemoveFromOpenWindows()
        {
            lock (OpenWindowsLock)
            {
                OpenWindowList.Remove(this);
            }

            if (_lastActiveWindow == this)
            {
                _lastActiveWindow = null;
            }
        }

        /// <summary>
        /// Show the tab
        /// </summary>
        internal void SelectTab(EditorTab tab)
        {
            if (tab == SelectedTab && _surface == tab.Surface)
            {
                return;
            }

            // Selected with the keys of the tab strip: the strip keeps the focus
            bool tabStripFocused = tabStrip.Focused;
            HideSelectedTab();
            tabStrip.SelectedTab = tab;
            ShowSelectedTab();
            if (tabStripFocused)
            {
                tabStrip.Select();
            }
            else
            {
                // The keys go to the shown surface, not to a tool bar control which got the focus from the hidden surface
                FocusCanvas(fromKeyboard: false);
            }
        }

        private void SelectTabAt(int index)
        {
            if (Tabs.Count > 1)
            {
                SelectTab(Tabs[(index + Tabs.Count) % Tabs.Count]);
            }
        }

        /// <summary>
        /// Show the surface of the selected tab, with its tools and status
        /// </summary>
        private void ShowSelectedTab()
        {
            var tab = SelectedTab;
            _surface = tab.Surface;
            panel1.Controls.Add(_surface);
            BindSurface();

            dimensionsLabel.Text = _surface.Image.Width + "x" + _surface.Image.Height;
            UpdateZoomControls(_surface.ZoomFactor);
            UpdateHdrLabel();
            UpdateOcrLabel();
            AlignCanvasPositionAfterResize();
            panel1.AutoScrollPosition = tab.ScrollPosition;

            ShowDrawingMode(_surface.DrawingMode);
            UpdateDestinationButtons();
            ShowTabState(tab, announce: false);
            RefreshEditorControls();
            ShowSurfaceInPanels();
        }

        /// <summary>
        /// Give the keys to the canvas, the surface of the selected tab. In a window which isn't active the canvas gets the focus
        /// when the window is activated.
        /// </summary>
        /// <param name="fromKeyboard">true for F6 or Esc: the canvas shows its focus frame at once</param>
        internal void FocusCanvas(bool fromKeyboard)
        {
            if (fromKeyboard)
            {
                _surface?.SelectFromKeyboard();
            }
            else
            {
                _surface?.Select();
            }
        }

        /// <summary>
        /// Take the surface of the selected tab out of the window, the tab keeps the scroll position
        /// </summary>
        private void HideSelectedTab()
        {
            var tab = SelectedTab;
            if (tab == null || _surface == null)
            {
                return;
            }

            tab.ScrollPosition = new Point(-panel1.AutoScrollPosition.X, -panel1.AutoScrollPosition.Y);
            UnbindSurface();
            // Removing the surface can move the focus (e.g. a text being edited loses it), the handlers mustn't change the hidden surface
            var surface = _surface;
            _surface = null;
            panel1.Controls.Remove(surface);
            tabStrip.SelectedTab = null;
            _panelContext?.SetSurface(null);
        }

        private void BindSurface()
        {
            _surface.MovingElementChanged += SurfaceMovingElementChanged;
            _surface.DrawingModeChanged += Surface_DrawingModeChanged;
            _surface.SurfaceSizeChanged += SurfaceSizeChanged;
            _surface.SurfaceExpanded += SurfaceExpanded;
            _surface.ForegroundColorChanged += ForegroundColorChanged;
            _surface.BackgroundColorChanged += BackgroundColorChanged;
            _surface.LineThicknessChanged += LineThicknessChanged;
            _surface.ShadowChanged += ShadowChanged;
            _surface.ImageChanged += SurfaceImageChanged;
            _surface.TextRecognitionChanged += SurfaceTextRecognitionChanged;
            _surface.ElementsChanged += SurfaceElementsChanged;
            _surface.PropertiesRequested += SurfacePropertiesRequested;
            _surface.FieldAggregator.FieldChanged += FieldAggregatorFieldChanged;
            BindFieldControls();
        }

        private void UnbindSurface()
        {
            _surface.MovingElementChanged -= SurfaceMovingElementChanged;
            _surface.DrawingModeChanged -= Surface_DrawingModeChanged;
            _surface.SurfaceSizeChanged -= SurfaceSizeChanged;
            _surface.SurfaceExpanded -= SurfaceExpanded;
            _surface.ForegroundColorChanged -= ForegroundColorChanged;
            _surface.BackgroundColorChanged -= BackgroundColorChanged;
            _surface.LineThicknessChanged -= LineThicknessChanged;
            _surface.ShadowChanged -= ShadowChanged;
            _surface.ImageChanged -= SurfaceImageChanged;
            _surface.TextRecognitionChanged -= SurfaceTextRecognitionChanged;
            _surface.ElementsChanged -= SurfaceElementsChanged;
            _surface.PropertiesRequested -= SurfacePropertiesRequested;
            _surface.FieldAggregator.FieldChanged -= FieldAggregatorFieldChanged;
            foreach (var binding in _fieldBindings)
            {
                binding.Dispose();
            }

            _fieldBindings.Clear();
        }

        /// <summary>
        /// Replace the surface of the tab (used to show another capture in the same tab)
        /// </summary>
        internal void ReplaceSurface(EditorTab tab, Surface surface)
        {
            if (tab.Surface.Modified)
            {
                throw new InvalidOperationException("The capture of the tab is modified, it can't be replaced.");
            }

            bool selected = tab == SelectedTab;
            if (selected)
            {
                HideSelectedTab();
            }

            surface.TransparencyBackgroundBrush = new TextureBrush(GreenshotResources.GetImage("Checkerboard.Image"), WrapMode.Tile);
            tab.ReplaceSurface(surface);
            tab.ScrollPosition = Point.Empty;
            if (selected)
            {
                SelectTab(tab);
            }

            Activate();
            WindowHelper.ToForeground(Handle);
        }

        /// <summary>
        /// The title or the status of a tab changed
        /// </summary>
        private void TabChanged(object sender, EventArgs e)
        {
            tabStrip.UpdateTab((EditorTab)sender);
            if (sender == SelectedTab)
            {
                ShowTabState(SelectedTab, announce: true);
            }
        }

        /// <summary>
        /// Show the title and the status message of the tab
        /// </summary>
        /// <param name="tab">EditorTab</param>
        /// <param name="announce">true when the status message is new, a screen reader says it; not when another tab is shown</param>
        private void ShowTabState(EditorTab tab, bool announce)
        {
            string description = tab.Surface.LastSaveFullPath ?? tab.Surface.CaptureDetails?.Title;
            Text = string.IsNullOrEmpty(description) ? Texts.Editor.Title : description + " - " + Texts.Editor.Title;
            UpdateStatusLabel(tab.StatusText ?? string.Empty, tab.StatusIsFileSaved ? fileSavedStatusContextMenu : null, tab.StatusIsError, announce);
        }

        private void UpdateUi()
        {
            // Disable access to the settings, for feature #3521446
            preferencesToolStripMenuItem.Visible = !coreConfiguration.DisableSettings;
            toolStripSeparator12.Visible = !coreConfiguration.DisableSettings;
            toolStripSeparator11.Visible = !coreConfiguration.DisableSettings;
            btnSettings.Visible = !coreConfiguration.DisableSettings;

            // Text obfuscation is only available for beta testers
            obfuscateTextToolStripMenuItem.Visible = CoreConfiguration.IsBetaTester;

            // Make sure Double-buffer is enabled
            SetStyle(ControlStyles.DoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            // resizing the panel is futile, since it is docked. however, it seems
            // to fix the bug (?) with the vscrollbar not being able to shrink to
            // a smaller size than the initial panel size (as set by the forms designer)
            panel1.Height = 10;

            _toolbarButtons = new[]
            {
                btnCursor, btnRect, btnEllipse, btnText, btnLine, btnArrow, btnFreehand, btnHighlight, btnObfuscate, btnCrop, btnStepLabel, btnSpeechBubble, btnEmoji
            };
            //toolbarDropDownButtons = new ToolStripDropDownButton[]{btnBlur, btnPixeliate, btnTextHighlighter, btnAreaHighlighter, btnMagnifier};

            AddPanelMenuItems(pluginToolStripMenuItem);
            pluginToolStripMenuItem.Visible = pluginToolStripMenuItem.DropDownItems.Count > 0;
        }

        /// <summary>
        /// Workaround for having a border around the dropdown
        /// See: https://stackoverflow.com/questions/9560812/change-border-of-toolstripcombobox-with-flat-style
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void PropertiesToolStrip_Paint(object sender, PaintEventArgs e)
        {
            using Pen cbBorderPen = new Pen(EditorTheme.Current.IsDark ? EditorTheme.Current.Border : SystemColors.ActiveBorder);
            // Loop over all items in the propertiesToolStrip
            foreach (ToolStripItem item in propertiesToolStrip.Items)
            {
                // Only ToolStripComboBox that are visible
                if (item is not ToolStripComboBox { Visible: true } cb)
                {
                    continue;
                }

                if (cb.ComboBox == null) continue;

                // Calculate the rectangle
                var r = new NativeRect(cb.ComboBox.Location.X - 1, cb.ComboBox.Location.Y - 1, cb.ComboBox.Size.Width + 1, cb.ComboBox.Size.Height + 1);

                // Draw the rectangle
                e.Graphics.DrawRectangle(cbBorderPen, r);
            }
        }

        /// <summary>
        /// Get all the destinations and display them in the file menu and the buttons
        /// </summary>
        private void AddDestinations()
        {
            // Create export buttons
            foreach (IDestination destination in DestinationHelper.GetAllDestinations())
            {
                var descriptor = destination.Descriptor;
                if (descriptor.Priority <= 2)
                {
                    continue;
                }

                if (descriptor.IconKey == null)
                {
                    continue;
                }

                try
                {
                    AddDestinationButton(destination);
                }
                catch (Exception addingException)
                {
                    Log.WarnFormat("Problem adding destination {0}", destination.Designation);
                    Log.Warn("Exception: ", addingException);
                }
            }

            UpdateDestinationButtons();
        }

        /// <summary>
        /// Show the destination buttons which are available for the capture of the selected tab
        /// </summary>
        private void UpdateDestinationButtons()
        {
            foreach (ToolStripItem item in destinationsToolStrip.Items)
            {
                if (item.Tag is IDestination destination)
                {
                    item.Visible = destination.IsAvailableFor(_surface.CaptureDetails);
                }
            }
        }

        /// <summary>
        /// Export the surface of this editor to the destination, in the background.
        /// </summary>
        private void ExportTo(IDestination destination)
        {
            DestinationExporter.StartExport(destination, _surface);
        }

        private void AddDestinationButton(IDestination toolstripDestination)
        {
            var descriptor = toolstripDestination.Descriptor;
            if (descriptor.HasDynamicDestinations)
            {
                ToolStripSplitButton destinationButton = new()
                {
                    DisplayStyle = ToolStripItemDisplayStyle.Image,
                    Size = new Size(23, 22),
                    Text = descriptor.DisplayName,
                    Tag = toolstripDestination,
                };
                DestinationMenuBuilder.AssignIcon(destinationButton, descriptor.IconKey);

                // The ButtonClick, this is for the icon, exports to the destination itself
                destinationButton.ButtonClick += delegate { ExportTo(toolstripDestination); };

                // Generate the entries for the drop down: the destination itself and its dynamic destinations
                int generation = 0;
                bool reopening = false;
                destinationButton.DropDownOpening += delegate
                {
                    if (reopening)
                    {
                        // Shown again after the dynamic destinations were added, the items are complete
                        reopening = false;
                        return;
                    }

                    ClearItems(destinationButton.DropDownItems);
                    destinationButton.DropDownItems.Add(DestinationMenuBuilder.CreateMenuItem(toolstripDestination, _surface.CaptureDetails, ExportTo, addDynamics: false));
                    // Only the latest opening adds its items (a slow COM server could answer after the next opening)
                    int currentGeneration = ++generation;
                    AddDynamicDestinationItemsAsync(destinationButton, toolstripDestination, () => currentGeneration == generation, () => reopening = true)
                        .FireAndLog($"Dynamic destinations of {toolstripDestination.Designation}", Log);
                };

                destinationsToolStrip.Items.Insert(destinationsToolStrip.Items.IndexOf(toolStripSeparator16), destinationButton);
            }
            else
            {
                ToolStripButton destinationButton = new ToolStripButton();
                destinationsToolStrip.Items.Insert(destinationsToolStrip.Items.IndexOf(toolStripSeparator16), destinationButton);
                destinationButton.DisplayStyle = ToolStripItemDisplayStyle.Image;
                destinationButton.Size = new Size(23, 22);
                destinationButton.Text = descriptor.DisplayName;
                destinationButton.Tag = toolstripDestination;
                destinationButton.Click += delegate { ExportTo(toolstripDestination); };
                DestinationMenuBuilder.AssignIcon(destinationButton, descriptor.IconKey);
            }
        }

        /// <summary>
        /// Add the dynamic destinations to the drop down when they arrive (the destination may have to ask a COM server).
        /// </summary>
        private async Task AddDynamicDestinationItemsAsync(ToolStripSplitButton destinationButton, IDestination destination, Func<bool> isCurrent, Action beforeReopen)
        {
            // Loaded on the thread pool, the continuation is back on the UI thread
            var subDestinations = await DestinationMenuBuilder.LoadDynamicDestinationsAsync(destination, _surface.CaptureDetails).ConfigureAwait(true);
            if (destinationButton.IsDisposed || !isCurrent())
            {
                return;
            }

            // The drop down is shown already, it must be hidden while its items change
            DestinationMenuBuilder.UpdateDropDownItems(destinationButton, () =>
            {
                foreach (var subDestination in subDestinations.Where(d => d != null).OrderBy(d => d, DestinationComparer.Instance))
                {
                    destinationButton.DropDownItems.Add(DestinationMenuBuilder.CreateMenuItem(subDestination, _surface.CaptureDetails, ExportTo, addDynamics: false));
                }
            }, beforeReopen);
        }

        /// <summary>
        /// According to some information I found, the clear doesn't work correctly when the shortcutkeys are set?
        /// This helper method takes care of this.
        /// </summary>
        /// <param name="items"></param>
        private void ClearItems(ToolStripItemCollection items)
        {
            foreach (var item in items)
            {
                if (item is ToolStripMenuItem menuItem && menuItem.ShortcutKeys != Keys.None)
                {
                    menuItem.ShortcutKeys = Keys.None;
                }
            }

            items.Clear();
        }

        private void FileMenuDropDownOpening(object sender, EventArgs eventArgs)
        {
            ClearItems(fileStripMenuItem.DropDownItems);

            // Add the destinations
            foreach (IDestination destination in DestinationHelper.GetAllDestinations())
            {
                if (IgnoreDestinations.Contains(destination.Designation))
                {
                    continue;
                }

                if (!destination.IsAvailableFor(_surface.CaptureDetails))
                {
                    continue;
                }

                ToolStripMenuItem item = DestinationMenuBuilder.CreateMenuItem(destination, _surface.CaptureDetails, ExportTo);
                item.ShortcutKeys = DestinationMenuBuilder.ToKeys(destination.Descriptor.Shortcut);
                fileStripMenuItem.DropDownItems.Add(item);
            }

            // add the elements after the destinations
            fileStripMenuItem.DropDownItems.Add(toolStripSeparator9);
            // Only provide the close all if there is more then one editor open, otherwise it doesn't make sense and clutters the UI
            if (OpenWindows.Count > 1)
            {
                fileStripMenuItem.DropDownItems.Add(closeAllToolStripMenuItem);
            }
            // Closing the only tab is the same as closing the window
            if (Tabs.Count > 1)
            {
                fileStripMenuItem.DropDownItems.Add(closeTabToolStripMenuItem);
                closeTabToolStripMenuItem.ShortcutKeys = Keys.Control | Keys.W;
            }
            fileStripMenuItem.DropDownItems.Add(closeToolStripMenuItem);
            // reassign the close shortcuts besause ClearItems above removes them
            closeToolStripMenuItem.ShortcutKeys = Keys.Alt | Keys.F4;
        }

        /// <summary>
        /// This is called when the foreground color of the select element chances, used for shortcuts
        /// </summary>
        /// <param name="sender">object</param>
        /// <param name="eventArgs">SurfaceForegroundColorEventArgs</param>
        private void ForegroundColorChanged(object sender, SurfaceForegroundColorEventArgs eventArgs)
        {
            _surface.FieldAggregator.GetField(FieldType.LINE_COLOR).Value = eventArgs.Color;
        }

        /// <summary>
        /// This is called when the background color of the select element chances, used for shortcuts
        /// </summary>
        /// <param name="sender">object</param>
        /// <param name="eventArgs">SurfaceBackgroundColorEventArgs</param>
        private void BackgroundColorChanged(object sender, SurfaceBackgroundColorEventArgs eventArgs)
        {
            _surface.FieldAggregator.GetField(FieldType.FILL_COLOR).Value = eventArgs.Color;
        }

        /// <summary>
        /// This is called when the line thickness of the select element chances, used for shortcuts
        /// </summary>
        /// <param name="sender">object</param>
        /// <param name="eventArgs">SurfaceLineThicknessEventArgs</param>
        private void LineThicknessChanged(object sender, SurfaceLineThicknessEventArgs eventArgs)
        {
            _surface.FieldAggregator.GetField(FieldType.LINE_THICKNESS).Value = eventArgs.Thickness;
        }

        /// <summary>
        /// This is called when the shadow of the select element chances, used for shortcuts
        /// </summary>
        /// <param name="sender">object</param>
        /// <param name="eventArgs">SurfaceShadowEventArgs</param>
        private void ShadowChanged(object sender, SurfaceShadowEventArgs eventArgs)
        {
            _surface.FieldAggregator.GetField(FieldType.SHADOW).Value = eventArgs.HasShadow;
        }

        /// <summary>
        /// Shows whether the capture has HDR content and can be saved as HDR file (JPEG XR), next to its size
        /// </summary>
        private void CreateHdrLabel()
        {
            // Active: dark text on amber, like a badge; lost: grey and struck through, so it doesn't depend on the color alone
            _hdrActiveFont = new Font(statusStrip1.Font, FontStyle.Bold);
            _hdrLostFont = new Font(statusStrip1.Font, FontStyle.Bold | FontStyle.Strikeout);
            _hdrLabel = new ToolStripStatusLabel
            {
                Name = "hdrLabel",
                BorderSides = ToolStripStatusLabelBorderSides.All,
                BorderStyle = Border3DStyle.Sunken,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Font = _hdrActiveFont,
                Padding = new Padding(4, 0, 4, 0),
                Visible = false
            };
            statusStrip1.Items.Insert(statusStrip1.Items.IndexOf(dimensionsLabel) + 1, _hdrLabel);
            // A StatusStrip shows no tooltips by default, the badges explain themselves in theirs
            statusStrip1.ShowItemToolTips = true;
            Disposed += (sender, args) =>
            {
                _hdrActiveFont.Dispose();
                _hdrLostFont.Dispose();
            };
        }

        private void UpdateHdrLabel()
        {
            if (_hdrLabel == null)
            {
                return;
            }
            // Without highlights or colors outside sRGB the capture is shown as a normal one; decided without making the HDR image
            bool hasHdr = _surface != null && _surface.HdrState != HdrState.None;
            _hdrLabel.Visible = hasHdr;
            if (!hasHdr)
            {
                return;
            }
            bool canWriteHdr = HdrExport.CanWriteHdr(_surface);
            _hdrLabel.Text = HdrBadge;
            // Enabled also when it's lost: a disabled item shows no tooltip which says why
            _hdrLabel.Font = canWriteHdr ? _hdrActiveFont : _hdrLostFont;
            _hdrLabel.BackColor = canWriteHdr ? Color.FromArgb(255, 196, 0) : Color.Empty;
            _hdrLabel.ForeColor = canWriteHdr ? Color.Black : EditorTheme.Current.Muted;
            _hdrLabel.ToolTipText = canWriteHdr ? Texts.Editor.HdrBadgeTooltip : Texts.Editor.HdrBadgeLostTooltip;
            _hdrLabel.AccessibleName = HdrBadge + ": " + _hdrLabel.ToolTipText;
        }

        private void SurfaceImageChanged(object sender, EventArgs e)
        {
            UpdateHdrLabel();
            UpdateOcrLabel();
        }

        /// <summary>
        /// Shows whether the text of the capture is known (OCR), which blur and pixelate fit their strength to, next to the HDR badge
        /// </summary>
        private void CreateOcrLabel()
        {
            // The same look as the HDR badge
            _ocrLabel = new ToolStripStatusLabel
            {
                Name = "ocrLabel",
                BorderSides = ToolStripStatusLabelBorderSides.All,
                BorderStyle = Border3DStyle.Sunken,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Font = _hdrActiveFont,
                Padding = new Padding(4, 0, 4, 0),
                Visible = false
            };
            statusStrip1.Items.Insert(statusStrip1.Items.IndexOf(_hdrLabel) + 1, _ocrLabel);
        }

        // The surface runs the OCR from the UI thread and raises this there
        private void SurfaceTextRecognitionChanged(object sender, EventArgs e) => UpdateOcrLabel();

        private void UpdateOcrLabel()
        {
            if (_ocrLabel == null)
            {
                return;
            }
            // OCR is quick: while it runs the badge isn't shown yet
            var state = _surface?.TextRecognitionState ?? TextRecognitionState.None;
            _ocrLabel.Visible = state != TextRecognitionState.None && state != TextRecognitionState.Running;
            if (!_ocrLabel.Visible)
            {
                return;
            }
            bool found = state == TextRecognitionState.Found;
            _ocrLabel.Text = OcrBadge;
            // Found: dark text on light blue, like a badge; failed: grey and struck through, so it doesn't depend on the color alone
            _ocrLabel.Font = state == TextRecognitionState.Failed ? _hdrLostFont : _hdrActiveFont;
            _ocrLabel.BackColor = found ? Color.FromArgb(150, 205, 255) : Color.Empty;
            _ocrLabel.ForeColor = found ? Color.Black : EditorTheme.Current.Muted;
            _ocrLabel.ToolTipText = state switch
            {
                TextRecognitionState.Found => Texts.Editor.OcrBadgeFoundTooltip,
                TextRecognitionState.NoText => Texts.Editor.OcrBadgeNoTextTooltip,
                _ => string.Format(Texts.Editor.OcrBadgeFailedTooltip, _surface.TextRecognitionError)
            };
            _ocrLabel.AccessibleName = OcrBadge + ": " + _ocrLabel.ToolTipText;
        }

        /// <summary>
        /// This is called when the size of the surface chances, used for resizing and displaying the size information
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceSizeChanged(object sender, EventArgs e)
        {
            if (MatchSizeToCapture)
            {
                Size = GetOptimalWindowSize();
            }

            dimensionsLabel.Text = _surface.Image.Width + "x" + _surface.Image.Height;
            AlignCanvasPositionAfterResize();
        }

        /// <summary>
        /// This is called when expanding the surface in one direction, used to accomodate shifting an object to one side.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceExpanded(object sender, EventArgs e)
        {
            UpdateUndoRedoSurfaceDependencies();
        }

        private void SurfaceMovingElementChanged(object sender, SurfaceElementEventArgs e)
        {
            RefreshEditorControls();
            _panelContext?.OnSelectionChanged();
            _panelHost?.UpdateAutomatic();
        }

        private void Surface_DrawingModeChanged(object source, SurfaceDrawingModeEventArgs eventArgs)
        {
            ShowDrawingMode(eventArgs.DrawingMode);
            RefreshEditorControls();
            _panelContext?.OnDrawingModeChanged();
            _panelHost?.UpdateAutomatic();
        }

        /// <summary>
        /// Check the tool button of the drawing mode
        /// </summary>
        private void ShowDrawingMode(DrawingModes drawingMode)
        {
            switch (drawingMode)
            {
                case DrawingModes.None:
                    SetButtonChecked(btnCursor);
                    break;
                case DrawingModes.Ellipse:
                    SetButtonChecked(btnEllipse);
                    break;
                case DrawingModes.Rect:
                    SetButtonChecked(btnRect);
                    break;
                case DrawingModes.Text:
                    SetButtonChecked(btnText);
                    break;
                case DrawingModes.SpeechBubble:
                    SetButtonChecked(btnSpeechBubble);
                    break;
                case DrawingModes.StepLabel:
                    SetButtonChecked(btnStepLabel);
                    break;
                case DrawingModes.Line:
                    SetButtonChecked(btnLine);
                    break;
                case DrawingModes.Arrow:
                    SetButtonChecked(btnArrow);
                    break;
                case DrawingModes.Crop:
                    SetButtonChecked(btnCrop);
                    break;
                case DrawingModes.Highlight:
                    SetButtonChecked(btnHighlight);
                    break;
                case DrawingModes.Obfuscate:
                    SetButtonChecked(btnObfuscate);
                    break;
                case DrawingModes.Path:
                    SetButtonChecked(btnFreehand);
                    break;
                case DrawingModes.Emoji:
                    SetButtonChecked(btnEmoji);
                    break;
            }
        }

        private void BtnSaveClick(object sender, EventArgs e)
        {
            Save(_surface);
        }

        /// <summary>
        /// Save the capture to its file, or ask for the file when it wasn't saved yet (the save runs in the background)
        /// </summary>
        private static void Save(Surface surface)
        {
            var destinationDesignation = surface.LastSaveFullPath == null ? WellKnownDestinations.FileDialog : WellKnownDestinations.FileNoDialog;
            DestinationHelper.StartExport(destinationDesignation, surface);
        }

        private void BtnClipboardClick(object sender, EventArgs e)
        {
            DestinationHelper.StartExport(WellKnownDestinations.Clipboard, _surface);
        }

        private void BtnPrintClick(object sender, EventArgs e)
        {
            // The BeginInvoke is a solution for the printdialog not having focus
            BeginInvoke((MethodInvoker)delegate { DestinationHelper.StartExport(WellKnownDestinations.Printer, _surface); });
        }

        private void CloseToolStripMenuItemClick(object sender, EventArgs e)
        {
            CloseEditor(closeAllOpenEditors: false);
        }

        private void CloseAllToolStripMenuItemClick(object sender, EventArgs e)
        {
            CloseEditor(closeAllOpenEditors: true);
        }

        private void CloseTabToolStripMenuItemClick(object sender, EventArgs e)
        {
            CloseTabAsync(SelectedTab).FireAndLog("Close a tab of the editor", Log);
        }

        /// <summary>
        /// Closes this editor window or all open editor windows
        /// </summary>
        /// <param name="closeAllOpenEditors"></param>
        private void CloseEditor(bool closeAllOpenEditors)
        {
            if (closeAllOpenEditors)
            {
                CloseAllAsync().FireAndLog("Close all editor windows", Log);
            }
            else
            {
                Close();
            }
        }

        private void BtnEllipseClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Ellipse;
            RefreshFieldControls();
        }

        private void BtnCursorClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.None;
            RefreshFieldControls();
        }

        private void BtnRectClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Rect;
            RefreshFieldControls();
        }

        private void BtnTextClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Text;
            RefreshFieldControls();
        }

        private void BtnSpeechBubbleClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.SpeechBubble;
            RefreshFieldControls();
        }

        private void BtnStepLabelClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.StepLabel;
            RefreshFieldControls();
        }

        private void BtnEmojiClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Emoji;
            RefreshFieldControls();
        }

        private void BtnLineClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Line;
            RefreshFieldControls();
        }

        private void BtnArrowClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Arrow;
            RefreshFieldControls();
        }

        private void BtnCropClick(object sender, EventArgs e)
        {
            if (_surface.DrawingMode == DrawingModes.Crop) return;

            _surface.DrawingMode = DrawingModes.Crop;
            InitCropMode((CropContainer.CropModes)_surface.FieldAggregator.GetField(FieldType.CROPMODE).Value);
            RefreshFieldControls();
        }

        private void BtnHighlightClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Highlight;
            RefreshFieldControls();
        }

        private void BtnObfuscateClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Obfuscate;
            RefreshFieldControls();
        }

        private void BtnFreehandClick(object sender, EventArgs e)
        {
            _surface.DrawingMode = DrawingModes.Path;
            RefreshFieldControls();
        }

        private void SetButtonChecked(ToolStripButton btn)
        {
            UncheckAllToolButtons();
            btn.Checked = true;
        }

        private void UncheckAllToolButtons()
        {
            if (_toolbarButtons != null)
            {
                foreach (ToolStripButton butt in _toolbarButtons)
                {
                    butt.Checked = false;
                }
            }
        }

        private void AddRectangleToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnRectClick(sender, e);
        }

        private void DrawFreehandToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnFreehandClick(sender, e);
        }

        private void AddEllipseToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnEllipseClick(sender, e);
        }

        private void AddTextBoxToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnTextClick(sender, e);
        }

        private void AddSpeechBubbleToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnSpeechBubbleClick(sender, e);
        }

        private void AddCounterToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnStepLabelClick(sender, e);
        }

        private void DrawLineToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnLineClick(sender, e);
        }

        private void DrawArrowToolStripMenuItemClick(object sender, EventArgs e)
        {
            BtnArrowClick(sender, e);
        }

        private void RemoveObjectToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.RemoveSelectedElements();
        }

        private void BtnDeleteClick(object sender, EventArgs e)
        {
            RemoveObjectToolStripMenuItemClick(sender, e);
        }

        private void CutToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.CutSelectedElements();
            UpdateClipboardSurfaceDependencies();
        }

        private void BtnCutClick(object sender, EventArgs e)
        {
            CutToolStripMenuItemClick(sender, e);
        }

        /// <summary>
        /// Copy the selected elements, or the image when nothing is selected (Edit > Copy, Ctrl+C).
        /// </summary>
        private void CopyToolStripMenuItemClick(object sender, EventArgs e)
        {
            if (EditorCopyHelper.GetCopyTarget(_surface.HasSelectedElements) == EditorCopyTarget.Image)
            {
                // The same as the clipboard destination (Ctrl+Shift+C), the export runs in the background
                DestinationHelper.StartExport(WellKnownDestinations.Clipboard, _surface);
            }
            else
            {
                _surface.CopySelectedElements();
            }

            UpdateClipboardSurfaceDependencies();
        }

        private void BtnCopyClick(object sender, EventArgs e)
        {
            CopyToolStripMenuItemClick(sender, e);
        }

        private void PasteToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.PasteElementFromClipboard();
            UpdateClipboardSurfaceDependencies();
        }

        private void BtnPasteClick(object sender, EventArgs e)
        {
            PasteToolStripMenuItemClick(sender, e);
        }

        private void UndoToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.Undo();
            UpdateUndoRedoSurfaceDependencies();
            // An undo can remove or bring back a counter, the counter button shows the next number (BUG-1673)
            RefreshEditorControls();
        }

        private void BtnUndoClick(object sender, EventArgs e)
        {
            UndoToolStripMenuItemClick(sender, e);
        }

        private void RedoToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.Redo();
            UpdateUndoRedoSurfaceDependencies();
            RefreshEditorControls();
        }

        private void BtnRedoClick(object sender, EventArgs e)
        {
            RedoToolStripMenuItemClick(sender, e);
        }

        private void DuplicateToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.DuplicateSelectedElements();
            UpdateClipboardSurfaceDependencies();
        }

        private void UpOneLevelToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.PullElementsUp();
        }

        private void DownOneLevelToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.PushElementsDown();
        }

        private void UpToTopToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.PullElementsToTop();
        }

        private void DownToBottomToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.PushElementsToBottom();
        }


        private void HelpToolStripMenuItem1Click(object sender, EventArgs e)
        {
            AsyncCommand.Run(HelpFileLoader.LoadHelpAsync, "Load the help");
        }

        private void AboutToolStripMenuItemClick(object sender, EventArgs e)
        {
            var shell = SimpleServiceProvider.Current.GetInstance<IGreenshotShell>();
            shell.ShowAbout();
        }

        private void PreferencesToolStripMenuItemClick(object sender, EventArgs e)
        {
            var shell = SimpleServiceProvider.Current.GetInstance<IGreenshotShell>();
            shell.ShowSetting();
        }

        private void BtnSettingsClick(object sender, EventArgs e)
        {
            PreferencesToolStripMenuItemClick(sender, e);
        }

        private void BtnHelpClick(object sender, EventArgs e)
        {
            HelpToolStripMenuItem1Click(sender, e);
        }

        private void ImageEditorFormActivated(object sender, EventArgs e)
        {
            UpdateClipboardSurfaceDependencies();
            UpdateUndoRedoSurfaceDependencies();
        }

        private void ImageEditorFormFormClosing(object sender, FormClosingEventArgs e)
        {
            // When the application must end there is no time to ask and to save, at the end of the session the editor state is saved
            // (see RestartManagerHelper), the exit of Greenshot closes the editors with CloseAllAsync first.
            bool mustClose = e.CloseReason is CloseReason.ApplicationExitCall or CloseReason.WindowsShutDown or CloseReason.TaskManagerClosing;
            if (!_closeConfirmed && !mustClose && (_closing || Tabs.Any(tab => tab.Surface.Modified)))
            {
                // The saves run in the background: the window closes when they are done
                e.Cancel = true;
                CloseAsync().FireAndLog("Close the editor with changed captures", Log);
                return;
            }

            // persist our geometry string.
            EditorConfigurationHelper.SetEditorPlacement(EditorConfiguration, InteropWindowFactory.CreateFor(Handle).GetPlacement());
            IniConfigRegistry.Get().Save();
        }

        private void ImageEditorFormKeyDown(object sender, KeyEventArgs e)
        {
            // LOG.Debug("Got key event "+e.KeyCode + ", " + e.Modifiers);
            // avoid conflict with other shortcuts and
            // make sure there's no selected element claiming input focus
            // While a crop waits for Confirm or Cancel the tools and menus are disabled, so are their keys: else another tool
            // leaves the crop rectangle behind (BUG-3291). Esc which didn't reach the canvas (e.g. the tool bar has the focus) cancels the crop.
            if (_controlsDisabledDueToConfirmable)
            {
                if (e.KeyCode == Keys.Escape && e.Modifiers == Keys.None)
                {
                    BtnCancelClick(sender, e);
                }

                return;
            }

            if (e.Modifiers.Equals(Keys.None) && CanvasHasKeys)
            {
                switch (e.KeyCode)
                {
                    case Keys.Escape:
                        BtnCursorClick(sender, e);
                        break;
                    case Keys.R:
                        BtnRectClick(sender, e);
                        break;
                    case Keys.E:
                        BtnEllipseClick(sender, e);
                        break;
                    case Keys.L:
                        BtnLineClick(sender, e);
                        break;
                    case Keys.F:
                        BtnFreehandClick(sender, e);
                        break;
                    case Keys.A:
                        BtnArrowClick(sender, e);
                        break;
                    case Keys.T:
                        BtnTextClick(sender, e);
                        break;
                    case Keys.S:
                        BtnSpeechBubbleClick(sender, e);
                        break;
                    case Keys.I:
                        BtnStepLabelClick(sender, e);
                        break;
                    case Keys.H:
                        BtnHighlightClick(sender, e);
                        break;
                    case Keys.O:
                        BtnObfuscateClick(sender, e);
                        break;
                    case Keys.C:
                        if (_surface.DrawingMode == DrawingModes.Crop)
                        {
                            CycleCropMode();
                        }
                        else
                        {
                            BtnCropClick(sender, e);
                        }
                        break;
                    case Keys.M:
                        BtnEmojiClick(sender, e);
                        break;
                    case Keys.Z:
                        BtnResizeClick(sender, e);
                        break;
                }
            }
            else if (e.Modifiers.Equals(Keys.Control))
            {
                switch (e.KeyCode)
                {
                    case Keys.Z:
                        UndoToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.Y:
                        RedoToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.Q: // Dropshadow Ctrl + Q
                        AddDropshadowToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.B: // Border Ctrl + B
                        AddBorderToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.T: // Torn edge Ctrl + T
                        TornEdgesToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.I: // Invert Ctrl + I
                        InvertToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.G: // Grayscale Ctrl + G
                        GrayscaleToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.Delete: // Clear capture, use transparent background Ctrl + Delete
                        ClearToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.Oemcomma: // Rotate CCW Ctrl + ,
                        RotateCcwToolstripButtonClick(sender, e);
                        break;
                    case Keys.OemPeriod: // Rotate CW Ctrl + .
                        RotateCwToolstripButtonClick(sender, e);
                        break;
                    case Keys.Add: // Ctrl + Num+
                    case Keys.Oemplus: // Ctrl + +
                        ZoomInMenuItemClick(sender, e);
                        break;
                    case Keys.Subtract: // Ctrl + Num-
                    case Keys.OemMinus: // Ctrl + -
                        ZoomOutMenuItemClick(sender, e);
                        break;
                    case Keys.NumPad0: // Ctrl + Num0
                    case Keys.D0: // Ctrl + 0
                        ZoomSetValueMenuItemClick(zoomActualSizeMenuItem, e);
                        break;
                    case Keys.NumPad9: // Ctrl + Num9
                    case Keys.D9: // Ctrl + 9
                        ZoomBestFitMenuItemClick(sender, e);
                        break;
                }
            }
            else if (e.Modifiers.Equals(Keys.Control | Keys.Shift))
            {
                switch (e.KeyCode)
                {
                    case Keys.Add: // Ctrl + Shift + Num+
                    case Keys.Oemplus: // Ctrl + Shift + +
                        EnlargeCanvasToolStripMenuItemClick(sender, e);
                        break;
                    case Keys.Subtract: // Ctrl + Shift + Num-
                    case Keys.OemMinus: // Ctrl + Shift + -
                        ShrinkCanvasToolStripMenuItemClick(sender, e);
                        break;
                }
            }
        }

        /// <summary>
        /// This is a "work-around" for the MouseWheel event which doesn't get to the panel
        /// </summary>
        /// <param name="sender">object</param>
        /// <param name="e">MouseEventArgs</param>
        private void PanelMouseWheel(object sender, MouseEventArgs e)
        {
            if (System.Windows.Forms.Control.ModifierKeys.Equals(Keys.Control))
            {
                if (_zoomStartTime.AddMilliseconds(100) < DateTime.Now) //waiting for next zoom step 100 ms
                {
                    _zoomStartTime = DateTime.Now;
                    if (e.Delta > 0)
                    {
                        ZoomInMenuItemClick(sender, e);
                    }
                    else if (e.Delta < 0)
                    {
                        ZoomOutMenuItemClick(sender, e);
                    }
                }
            }

            panel1.Focus();
        }

        /// <summary>
        /// A text field has the focus: one of a tool bar, the text of an element on the canvas, or the panel area (its lists and fields
        /// use the plain keys). Its keys stay with it.
        /// </summary>
        private bool IsTyping => _toolBarFieldFocused || _surface?.KeysLocked == true || PanelDockHasFocus;

        /// <summary>
        /// The menu, a tool bar or the tabs have the focus, they use the arrow keys, Enter and so on themselves
        /// </summary>
        private bool ToolBarsHaveFocus => menuStrip1.ContainsFocus || toolsToolStrip.ContainsFocus || propertiesToolStrip.ContainsFocus
                                          || destinationsToolStrip.ContainsFocus || tabStrip.ContainsFocus;

        /// <summary>
        /// The single keys (the letters of the tools, the arrows, Enter, Esc...) go to the canvas, unless the focus is in a text field,
        /// the menu, a tool bar or the tabs
        /// </summary>
        private bool CanvasHasKeys => _surface != null && !IsTyping && !ToolBarsHaveFocus;

        /// <summary>
        /// The keys which work while a text field has the focus: the combinations with Ctrl or Alt (Ctrl+Tab, Ctrl+W, the shortcuts of the
        /// menu and the destinations) and the function keys (F6), but not the keys a text field uses itself.
        /// </summary>
        internal static bool WorksWhileTyping(Keys keys)
        {
            var keyCode = keys & Keys.KeyCode;
            var modifiers = keys & Keys.Modifiers;
            if (keyCode is >= Keys.F1 and <= Keys.F24)
            {
                return true;
            }

            // AltGr is Ctrl+Alt, it types characters like @ or €
            if ((modifiers & Keys.Control) == 0 || (modifiers & Keys.Alt) != 0)
            {
                return (modifiers & Keys.Alt) != 0 && (modifiers & Keys.Control) == 0;
            }

            switch (keyCode)
            {
                // Move and select by word, delete a word, copy and paste with Insert
                case Keys.Left:
                case Keys.Right:
                case Keys.Up:
                case Keys.Down:
                case Keys.Home:
                case Keys.End:
                case Keys.Back:
                case Keys.Delete:
                case Keys.Insert:
                    return false;
                // Select all, copy, cut, paste, undo and redo of the text field
                case Keys.A:
                case Keys.C:
                case Keys.V:
                case Keys.X:
                case Keys.Z:
                case Keys.Y:
                    return (modifiers & Keys.Shift) != 0;
                default:
                    return true;
            }
        }

        protected override bool ProcessKeyPreview(ref Message msg)
        {
            // While a text field has the focus, the KeyDown handler of the window only gets the combinations which work while typing
            if (IsTyping)
            {
                bool keyDown = msg.Msg is (int)Dapplo.Windows.Messages.Enums.WindowsMessages.WM_KEYDOWN or (int)Dapplo.Windows.Messages.Enums.WindowsMessages.WM_SYSKEYDOWN;
                var keys = (Keys)unchecked((int)(long)msg.WParam) | ModifierKeys;
                if (!keyDown || !WorksWhileTyping(keys))
                {
                    return false;
                }
            }

            return base.ProcessKeyPreview(ref msg);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            // Escape cancels the drag of a tab
            if (keys == Keys.Escape && tabStrip.CancelDrag())
            {
                return true;
            }

            if (_surface == null)
            {
                return false;
            }

            // Edit > Copy is always enabled, its Ctrl+C must not take the key from a text field (e.g. the font or the zoom in the toolbar)
            if (keys == (Keys.Control | Keys.C) && EditorCopyHelper.IsTextInput(EditorCopyHelper.GetFocusedControl()))
            {
                return false;
            }

            // F6 and Shift+F6 move between the menu, the tool bars, the canvas and the tabs
            if (keys is Keys.F6 or (Keys.F6 | Keys.Shift))
            {
                FocusNextPart(keys == Keys.F6);
                return true;
            }

            if (LeavesToolBar(keys, Control.FromChildHandle(msg.HWnd)))
            {
                FocusCanvas(fromKeyboard: true);
                return true;
            }

            if (IsTyping && !WorksWhileTyping(keys))
            {
                // The key belongs to the text field
                return false;
            }

            if (ProcessTabKey(keys))
            {
                return true;
            }

            // Go through the destinations to check the EditorShortcut Keys
            // this way the menu entries don't need to be enabled.
            // This also fixes bugs #3526974 & #3527020
            foreach (IDestination destination in DestinationHelper.GetAllDestinations())
            {
                if (IgnoreDestinations.Contains(destination.Designation))
                {
                    continue;
                }

                if (!destination.IsAvailableFor(_surface.CaptureDetails))
                {
                    continue;
                }

                if (DestinationMenuBuilder.ToKeys(destination.Descriptor.Shortcut) == keys)
                {
                    ExportTo(destination);
                    return true;
                }
            }

            if (CanvasHasKeys && _surface.ProcessCmdKey(keys))
            {
                // The key also reaches the KeyDown handler of the window (Escape selects the cursor tool there)
                return false;
            }

            return base.ProcessCmdKey(ref msg, keys);
        }

        /// <summary>
        /// Esc in a tool bar or the tabs, or Enter in a number field (its value is taken when it loses the focus), go back to the canvas.
        /// Not while the font list is open (Esc closes it) and not in the menu, which gives the focus back by itself.
        /// </summary>
        private bool LeavesToolBar(Keys keys, Control focused)
        {
            // Esc in the panel area goes back to the canvas
            if (keys == Keys.Escape && PanelDockHasFocus)
            {
                return true;
            }

            if (keys == Keys.Enter)
            {
                return _toolBarFieldFocused && FindParent<NumericUpDown>(focused) != null;
            }

            if (keys != Keys.Escape || _surface?.KeysLocked == true || menuStrip1.ContainsFocus || !ToolBarsHaveFocus)
            {
                return false;
            }

            return FindParent<ComboBox>(focused) is not { DroppedDown: true };
        }

        private static T FindParent<T>(Control control) where T : Control
        {
            for (; control != null; control = control.Parent)
            {
                if (control is T found)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>
        /// F6 (forward) and Shift+F6 move the keyboard to the next part of the window: menu, tools, properties, destinations, canvas,
        /// panel area, tabs. Parts which can't be used are skipped: the hidden tab strip or panel area, an empty properties bar.
        /// </summary>
        private void FocusNextPart(bool forward)
        {
            const int canvasIndex = 4;
            var parts = new Control[] { menuStrip1, toolsToolStrip, propertiesToolStrip, destinationsToolStrip, _surface, _panelDock, tabStrip };
            int current = Array.FindIndex(parts, part => part != null && part.ContainsFocus);
            if (current < 0)
            {
                current = canvasIndex;
            }

            for (int step = 1; step < parts.Length; step++)
            {
                var part = parts[(current + (forward ? step : parts.Length - step)) % parts.Length];
                if (part == null || !part.Visible)
                {
                    continue;
                }

                switch (part)
                {
                    case MenuStripEx menuStrip:
                        menuStrip.SelectFirstItem();
                        return;
                    case ToolStripEx toolStrip when toolStrip.Items.Cast<ToolStripItem>().Any(item => item.Available && item.Enabled && item.CanSelect):
                        toolStrip.SelectFirstItem();
                        return;
                    case ToolStripEx:
                        continue;
                    case EditorTabStrip:
                        part.Select();
                        return;
                    case EditorPanelDock panelDock:
                        panelDock.FocusContent();
                        return;
                    default:
                        FocusCanvas(fromKeyboard: true);
                        return;
                }
            }
        }

        /// <summary>
        /// The keys of the tabs: Ctrl+W closes the tab, Ctrl+Tab and Ctrl+Page Down show the next tab, with Shift or Page Up the previous one,
        /// Ctrl+Shift+Page Up and Page Down move the tab to the left and to the right
        /// </summary>
        /// <returns>true when the key was handled</returns>
        private bool ProcessTabKey(Keys keys)
        {
            int index = tabStrip.IndexOf(SelectedTab);
            switch (keys)
            {
                case Keys.Control | Keys.W:
                    CloseTabAsync(SelectedTab).FireAndLog("Close a tab of the editor", Log);
                    return true;
                case Keys.Control | Keys.Tab:
                case Keys.Control | Keys.PageDown:
                    SelectTabAt(index + 1);
                    return true;
                case Keys.Control | Keys.Shift | Keys.Tab:
                case Keys.Control | Keys.PageUp:
                    SelectTabAt(index - 1);
                    return true;
                case Keys.Control | Keys.Shift | Keys.PageUp:
                    MoveSelectedTab(-1);
                    return true;
                case Keys.Control | Keys.Shift | Keys.PageDown:
                    MoveSelectedTab(1);
                    return true;
                default:
                    return false;
            }
        }

        private void UpdateUndoRedoSurfaceDependencies()
        {
            if (_surface == null)
            {
                return;
            }

            bool canUndo = _surface.CanUndo;
            btnUndo.Enabled = canUndo;
            undoToolStripMenuItem.Enabled = canUndo;
            // The text has a placeholder for the name of the action, the actions have no names (yet)
            string undoText = string.Format(Texts.Editor.Undo, string.Empty);
            btnUndo.Text = undoText;
            undoToolStripMenuItem.Text = undoText;

            bool canRedo = _surface.CanRedo;
            btnRedo.Enabled = canRedo;
            redoToolStripMenuItem.Enabled = canRedo;
            string redoText = string.Format(Texts.Editor.Redo, string.Empty);
            btnRedo.Text = redoText;
            redoToolStripMenuItem.Text = redoText;
        }

        private void UpdateClipboardSurfaceDependencies()
        {
            if (_surface == null)
            {
                return;
            }

            // check dependencies for the Surface
            bool hasItems = _surface.HasSelectedElements;
            bool actionAllowedForSelection = hasItems && !_controlsDisabledDueToConfirmable;

            // Copy always works (button and menu): without a selection it copies the image. Only a confirmable element (e.g. the crop) blocks it, like the whole menu.
            // buttons
            btnCut.Enabled = actionAllowedForSelection;
            btnCopy.Enabled = !_controlsDisabledDueToConfirmable;
            btnDelete.Enabled = actionAllowedForSelection;

            // menus
            removeObjectToolStripMenuItem.Enabled = actionAllowedForSelection;
            copyToolStripMenuItem.Enabled = !_controlsDisabledDueToConfirmable;
            cutToolStripMenuItem.Enabled = actionAllowedForSelection;
            duplicateToolStripMenuItem.Enabled = actionAllowedForSelection;

            // check dependencies for the Clipboard
            // This runs when the editor opens or is activated. Phase 1 only checks the formats, without opening the clipboard;
            // only when a file list, virtual files or HTML could contain an image, phase 2 looks at them in the background.
            bool? clipboardImage = ClipboardHelper.ContainsImageQuick();
            bool hasClipboard = DrawableContainerClipboard.IsAvailable || ClipboardHelper.ContainsText() || clipboardImage == true;
            SetPasteEnabled(hasClipboard);
            if (!hasClipboard && clipboardImage == null)
            {
                EnablePasteForClipboardImageAsync().FireAndLog("Check the clipboard for an image", Log);
            }
        }

        private IDisposable _clipboardSubscription;

        /// <summary>
        /// Update the paste commands when the clipboard changes. The update information arrives on the SharedMessageWindow thread
        /// without opening the clipboard; after a short throttle (the copying application may still be busy) the check runs on the UI thread.
        /// </summary>
        private void SubscribeToClipboardChanges()
        {
            var ui = SimpleServiceProvider.Current.GetInstance<IUiDispatcher>(isOptional: true) ?? InlineUiDispatcher.Instance;
            try
            {
                _clipboardSubscription = ClipboardNative.OnUpdate
                    // Every subscriber first gets the current state, which the form already checked
                    .Skip(1)
                    .Throttle(TimeSpan.FromMilliseconds(150))
                    .Subscribe(_ => ui.InvokeAsync(() =>
                    {
                        if (IsDisposed || Disposing) return;
                        UpdateClipboardSurfaceDependencies();
                    }).FireAndLog("Update the paste commands after a clipboard change", Log),
                    ex => Log.Warn("Clipboard change notifications stopped", ex));
            }
            catch (Exception ex)
            {
                // E.g. while the process is exiting the SharedMessageWindow isn't created anymore
                Log.Warn("Couldn't subscribe to clipboard changes", ex);
            }
        }

        private void SetPasteEnabled(bool hasClipboard)
        {
            btnPaste.Enabled = hasClipboard && !_controlsDisabledDueToConfirmable;
            pasteToolStripMenuItem.Enabled = hasClipboard && !_controlsDisabledDueToConfirmable;
        }

        /// <summary>
        /// Phase 2 of the clipboard check: continues on the UI thread, enables paste when the clipboard has an image after all
        /// </summary>
        private async Task EnablePasteForClipboardImageAsync()
        {
            if (await ClipboardHelper.ContainsImageAsync() && !IsDisposed)
            {
                SetPasteEnabled(true);
            }
        }

        /// <summary>
        /// Show the message in the status bar
        /// </summary>
        /// <param name="text">string</param>
        /// <param name="contextMenu">The menu of the status bar for the message, e.g. to open the folder of the saved file</param>
        /// <param name="isError">An error is red, and a screen reader says it at once</param>
        /// <param name="announce">true when the message is new, a screen reader says it</param>
        private void UpdateStatusLabel(string text, ContextMenuStrip contextMenu = null, bool isError = false, bool announce = true)
        {
            // The status bar is a live region, the change of the text is announced
            statusLabel.LiveSetting = !announce ? System.Windows.Forms.Automation.AutomationLiveSetting.Off
                : isError ? System.Windows.Forms.Automation.AutomationLiveSetting.Assertive
                : System.Windows.Forms.Automation.AutomationLiveSetting.Polite;
            statusLabel.Text = text;
            statusLabel.ForeColor = isError ? EditorTheme.Current.Error : EditorTheme.Current.Foreground;
            statusStrip1.ContextMenuStrip = contextMenu;
        }

        private void StatusLabelClicked(object sender, MouseEventArgs e)
        {
            ToolStrip ss = (StatusStrip)((ToolStripStatusLabel)sender).Owner;
            ss.ContextMenuStrip?.Show(ss, e.X, e.Y);
        }

        private void CopyPathMenuItemClick(object sender, EventArgs e)
        {
            ClipboardHelper.SetClipboardData(_surface.LastSaveFullPath);
        }

        private void OpenDirectoryMenuItemClick(object sender, EventArgs e)
        {
            Shell32Api.OpenFolderAndSelect(_surface.LastSaveFullPath);
        }

        /// <summary>
        /// Bind the controls of the properties tool bar to the fields of the surface, the controls show the values of the surface
        /// </summary>
        private void BindFieldControls()
        {
            Bind(btnFillColor, "SelectedColor", _surface.FieldAggregator.GetField(FieldType.FILL_COLOR), "Value", NotNullValidator.GetInstance());
            Bind(btnLineColor, "SelectedColor", _surface.FieldAggregator.GetField(FieldType.LINE_COLOR), "Value", NotNullValidator.GetInstance());
            Bind(lineThicknessUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.LINE_THICKNESS), "Value", DecimalIntConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(toothHeightUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.TOOTH_HEIGHT), "Value", DecimalIntConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(toothRangeUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.TOOTH_RANGE), "Value", DecimalIntConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(blurRadiusUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.BLUR_RADIUS), "Value", DecimalIntConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(magnificationFactorUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.MAGNIFICATION_FACTOR), "Value",
                DecimalIntConverter.GetInstance(), NotNullValidator.GetInstance());
            Bind(pixelSizeUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.PIXEL_SIZE), "Value", DecimalIntConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(brightnessUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.BRIGHTNESS), "Value", DecimalDoublePercentageConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(fontFamilyComboBox, "Text", _surface.FieldAggregator.GetField(FieldType.FONT_FAMILY), "Value", NotNullValidator.GetInstance());
            Bind(fontSizeUpDown, "Value", _surface.FieldAggregator.GetField(FieldType.FONT_SIZE), "Value", DecimalFloatConverter.GetInstance(),
                NotNullValidator.GetInstance());
            Bind(fontBoldButton, "Checked", _surface.FieldAggregator.GetField(FieldType.FONT_BOLD), "Value", NotNullValidator.GetInstance());
            Bind(fontItalicButton, "Checked", _surface.FieldAggregator.GetField(FieldType.FONT_ITALIC), "Value", NotNullValidator.GetInstance());
            Bind(textHorizontalAlignmentButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.TEXT_HORIZONTAL_ALIGNMENT), "Value",
                NotNullValidator.GetInstance());
            Bind(textVerticalAlignmentButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.TEXT_VERTICAL_ALIGNMENT), "Value",
                NotNullValidator.GetInstance());
            Bind(shadowButton, "Checked", _surface.FieldAggregator.GetField(FieldType.SHADOW), "Value", NotNullValidator.GetInstance());
            Bind(obfuscateModeButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.PREPARED_FILTER_OBFUSCATE), "Value");
            Bind(cutMarkStyleButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.CUT_MARK_STYLE), "Value");
            Bind(highlightModeButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.PREPARED_FILTER_HIGHLIGHT), "Value");
            Bind(arrowHeadsDropDownButton, "SelectedTag", _surface.FieldAggregator.GetField(FieldType.ARROWHEADS), "Value",
                NotNullValidator.GetInstance());
            Bind(counterUpDown, "Value", _surface, "CounterStart", DecimalIntConverter.GetInstance(), NotNullValidator.GetInstance());
        }

        private void Bind(INotifyPropertyChanged control, string controlPropertyName, INotifyPropertyChanged field, string fieldPropertyName,
            IBindingValidator validator = null) =>
            Bind(control, controlPropertyName, field, fieldPropertyName, null, validator);

        private void Bind(INotifyPropertyChanged control, string controlPropertyName, INotifyPropertyChanged field, string fieldPropertyName,
            IBindingConverter converter, IBindingValidator validator)
        {
            var binding = new BidirectionalBinding(control, controlPropertyName, field, fieldPropertyName, converter, validator);
            try
            {
                binding.UpdateControl();
            }
            catch (Exception ex)
            {
                Log.Warn($"Couldn't show the value of {fieldPropertyName} in {controlPropertyName}", ex);
            }

            _fieldBindings.Add(binding);
        }

        /// <summary>
        /// shows/hides field controls (2nd toolbar on top) depending on fields of selected elements
        /// </summary>
        private void RefreshFieldControls()
        {
            if (IsDisposed || Disposing) return;
            propertiesToolStrip.SuspendLayout();
            if (_surface.HasSelectedElements || _surface.DrawingMode != DrawingModes.None)
            {
                var props = (FieldAggregator)_surface.FieldAggregator;
                btnFillColor.Visible = props.HasFieldValue(FieldType.FILL_COLOR);
                btnLineColor.Visible = props.HasFieldValue(FieldType.LINE_COLOR);
                lineThicknessLabel.Visible = lineThicknessUpDown.Visible = props.HasFieldValue(FieldType.LINE_THICKNESS);
                toothHeightLabel.Visible = toothHeightUpDown.Visible = props.HasFieldValue(FieldType.TOOTH_HEIGHT);
                toothRangeLabel.Visible = toothRangeUpDown.Visible = props.HasFieldValue(FieldType.TOOTH_RANGE);
                btnApplyToImage.Visible = _surface.SelectedElements?.Any(element => element is CutMarkContainer or TornEdgeContainer) == true;
                blurRadiusLabel.Visible = blurRadiusUpDown.Visible = props.HasFieldValue(FieldType.BLUR_RADIUS);
                magnificationFactorLabel.Visible = magnificationFactorUpDown.Visible = props.HasFieldValue(FieldType.MAGNIFICATION_FACTOR);
                pixelSizeLabel.Visible = pixelSizeUpDown.Visible = props.HasFieldValue(FieldType.PIXEL_SIZE);
                brightnessLabel.Visible = brightnessUpDown.Visible = props.HasFieldValue(FieldType.BRIGHTNESS);
                arrowHeadsLabel.Visible = arrowHeadsDropDownButton.Visible = props.HasFieldValue(FieldType.ARROWHEADS);
                if (props.HasFieldValue(FieldType.ARROWHEADS))
                {
                    SyncArrowHeadControls((ArrowContainer.ArrowHeadCombination)props.GetFieldValue(FieldType.ARROWHEADS));
                }
                fontFamilyComboBox.Visible = props.HasFieldValue(FieldType.FONT_FAMILY);
                fontSizeLabel.Visible = fontSizeUpDown.Visible = props.HasFieldValue(FieldType.FONT_SIZE);
                fontBoldButton.Visible = props.HasFieldValue(FieldType.FONT_BOLD);
                fontItalicButton.Visible = props.HasFieldValue(FieldType.FONT_ITALIC);
                textHorizontalAlignmentButton.Visible = props.HasFieldValue(FieldType.TEXT_HORIZONTAL_ALIGNMENT);
                textVerticalAlignmentButton.Visible = props.HasFieldValue(FieldType.TEXT_VERTICAL_ALIGNMENT);
                shadowButton.Visible = props.HasFieldValue(FieldType.SHADOW);
                counterLabel.Visible = counterUpDown.Visible = props.HasFieldValue(FieldType.FLAGS) && ((FieldFlag)props.GetFieldValue(FieldType.FLAGS)).HasFlag(FieldFlag.COUNTER);

                btnConfirm.Visible = btnCancel.Visible = props.HasFieldValue(FieldType.FLAGS) && ((FieldFlag)props.GetFieldValue(FieldType.FLAGS)).HasFlag(FieldFlag.CONFIRMABLE);
                btnConfirm.Enabled = _surface.HasSelectedElements;

                obfuscateModeButton.Visible = props.HasFieldValue(FieldType.PREPARED_FILTER_OBFUSCATE);
                bool cropping = props.HasFieldValue(FieldType.CROPMODE);
                var cropMode = cropping ? (CropContainer.CropModes)props.GetFieldValue(FieldType.CROPMODE) : CropContainer.CropModes.Default;
                foreach (var cropModeButton in new[] { btnCropDefault, btnCropVertical, btnCropHorizontal, btnCropAuto })
                {
                    cropModeButton.Visible = cropping;
                    cropModeButton.Checked = cropping && Equals(cropModeButton.Tag, cropMode);
                }

                // The cut edges are for crop and crop out, or for selected cut or torn edges
                cutMarkLabel.Visible = cutMarkStyleButton.Visible = props.HasFieldValue(FieldType.CUT_MARK_STYLE);
                highlightModeButton.Visible = props.HasFieldValue(FieldType.PREPARED_FILTER_HIGHLIGHT);
            }
            else
            {
                HideToolstripItems();
            }

            propertiesToolStrip.ResumeLayout();
        }

        private void HideToolstripItems()
        {
            if (IsDisposed || Disposing) return;
            foreach (ToolStripItem toolStripItem in propertiesToolStrip.Items)
            {
                toolStripItem.Visible = false;
            }
        }

        /// <summary>
        /// refreshes all editor controls depending on selected elements and their fields
        /// </summary>

        private void RefreshEditorControls()
        {
            if (IsDisposed || Disposing) return;
            int stepLabels = _surface.CountStepLabels(null);
            // There are icons for 1 to 20 and 20+, a counter which starts at 0 shows the icon of 1 (BUG-2173)
            string stepLabelIcon = stepLabels <= 20 ? $"btnStepLabel{Math.Max(1, stepLabels):00}.Image" : "btnStepLabel20+.Image";
            // Binding the same icon again does nothing, so this is cheap when the count didn't change
            IconBinder.Bind(btnStepLabel, IconSource.FromResource(typeof(ImageEditorForm), stepLabelIcon));
            IconBinder.Bind(addCounterToolStripMenuItem, IconSource.FromResource(typeof(ImageEditorForm), stepLabelIcon));

            FieldAggregator props = (FieldAggregator)_surface.FieldAggregator;
            // if a confirmable element is selected, we must disable most of the controls
            // since we demand confirmation or cancel for confirmable element
            if (props.HasFieldValue(FieldType.FLAGS) && ((FieldFlag)props.GetFieldValue(FieldType.FLAGS) & FieldFlag.CONFIRMABLE) == FieldFlag.CONFIRMABLE)
            {
                // disable most controls
                if (!_controlsDisabledDueToConfirmable)
                {
                    ToolStripItemEndisabler.Disable(menuStrip1);
                    ToolStripItemEndisabler.Disable(destinationsToolStrip);
                    ToolStripItemEndisabler.Disable(toolsToolStrip);
                    ToolStripItemEndisabler.Enable(closeToolStripMenuItem);
                    ToolStripItemEndisabler.Enable(closeAllToolStripMenuItem);
                    ToolStripItemEndisabler.Enable(helpToolStripMenuItem);
                    ToolStripItemEndisabler.Enable(aboutToolStripMenuItem);
                    ToolStripItemEndisabler.Enable(preferencesToolStripMenuItem);
                    _controlsDisabledDueToConfirmable = true;
                }
            }
            else if (_controlsDisabledDueToConfirmable)
            {
                // re-enable disabled controls, confirmable element has either been confirmed or cancelled
                ToolStripItemEndisabler.Enable(menuStrip1);
                ToolStripItemEndisabler.Enable(destinationsToolStrip);
                ToolStripItemEndisabler.Enable(toolsToolStrip);
                _controlsDisabledDueToConfirmable = false;
            }

            // en/disable controls depending on whether an element is selected at all
            UpdateClipboardSurfaceDependencies();
            UpdateUndoRedoSurfaceDependencies();

            // Show/hide remove transparency menu item based on whether image has transparency
            if (_surface?.Image != null)
            {
                removeTransparencyToolStripMenuItem.Visible = Image.IsAlphaPixelFormat(_surface.Image.PixelFormat);
            }

            // en/disablearrage controls depending on hierarchy of selected elements
            bool actionAllowedForSelection = _surface.HasSelectedElements && !_controlsDisabledDueToConfirmable;
            bool push = actionAllowedForSelection && _surface.CanPushSelectionDown();
            bool pull = actionAllowedForSelection && _surface.CanPullSelectionUp();
            arrangeToolStripMenuItem.Enabled = push || pull;
            if (arrangeToolStripMenuItem.Enabled)
            {
                upToTopToolStripMenuItem.Enabled = pull;
                upOneLevelToolStripMenuItem.Enabled = pull;
                downToBottomToolStripMenuItem.Enabled = push;
                downOneLevelToolStripMenuItem.Enabled = push;
            }

            // finally show/hide field controls depending on the fields of selected elements
            RefreshFieldControls();
        }


        private void ArrowHeadsDropDownButtonDropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            SyncArrowHeadMenuChecked((ArrowContainer.ArrowHeadCombination)e.ClickedItem.Tag);
        }

        private void SyncArrowHeadControls(ArrowContainer.ArrowHeadCombination value)
        {
            arrowHeadsDropDownButton.SelectedTag = value;
            SyncArrowHeadMenuChecked(value);
        }

        private void SyncArrowHeadMenuChecked(ArrowContainer.ArrowHeadCombination value)
        {
            foreach (ToolStripItem item in arrowHeadsDropDownButton.DropDownItems)
            {
                if (item is ToolStripMenuItem menuItem)
                {
                    menuItem.Checked = menuItem.Tag != null && menuItem.Tag.Equals(value);
                }
            }
        }

        private void EditToolStripMenuItemClick(object sender, EventArgs e)
        {
            UpdateClipboardSurfaceDependencies();
            UpdateUndoRedoSurfaceDependencies();
        }

        private void FontPropertyChanged(object sender, EventArgs e)
        {
            // in case we forced another FontStyle before, reset it first.
            if (fontBoldButton != null && _originalBoldCheckState != fontBoldButton.Checked)
            {
                fontBoldButton.Checked = _originalBoldCheckState;
            }

            if (fontItalicButton != null && _originalItalicCheckState != fontItalicButton.Checked)
            {
                fontItalicButton.Checked = _originalItalicCheckState;
            }

            var fontFamily = fontFamilyComboBox.FontFamily;

            bool boldAvailable = fontFamily.IsStyleAvailable(FontStyle.Bold);
            if (fontBoldButton != null)
            {
                if (!boldAvailable)
                {
                    _originalBoldCheckState = fontBoldButton.Checked;
                    fontBoldButton.Checked = false;
                }

                fontBoldButton.Enabled = boldAvailable;
            }

            bool italicAvailable = fontFamily.IsStyleAvailable(FontStyle.Italic);
            if (fontItalicButton != null)
            {
                if (!italicAvailable)
                {
                    fontItalicButton.Checked = false;
                }

                fontItalicButton.Enabled = italicAvailable;
            }

            bool regularAvailable = fontFamily.IsStyleAvailable(FontStyle.Regular);
            if (regularAvailable)
            {
                return;
            }

            if (boldAvailable)
            {
                if (fontBoldButton != null)
                {
                    fontBoldButton.Checked = true;
                }
            }
            else if (italicAvailable)
            {
                if (fontItalicButton != null)
                {
                    fontItalicButton.Checked = true;
                }
            }
        }

        private void FieldAggregatorFieldChanged(object sender, FieldChangedEventArgs e)
        {
            // in addition to selection, deselection of elements, we need to
            // refresh toolbar if prepared filter mode is changed
            if (Equals(e.Field.FieldType, FieldType.PREPARED_FILTER_HIGHLIGHT))
            {
                RefreshFieldControls();
            }
        }

        private void FontBoldButtonClick(object sender, EventArgs e)
        {
            _originalBoldCheckState = fontBoldButton.Checked;
        }

        private void FontItalicButtonClick(object sender, EventArgs e)
        {
            _originalItalicCheckState = fontItalicButton.Checked;
        }

        private void ToolBarFocusableElementGotFocus(object sender, EventArgs e)
        {
            _toolBarFieldFocused = true;
        }

        private void ToolBarFocusableElementLostFocus(object sender, EventArgs e)
        {
            _toolBarFieldFocused = false;
        }

        private void SaveElementsToolStripMenuItemClick(object sender, EventArgs e)
        {
            string path = FileDialogs.PickFileToSave(Handle, "Greenshot templates (*.gst)|*.gst", Path.GetFileName(OutputTemplates.PreviewFileName(_surface.CaptureDetails)));
            if (path != null)
            {
                using Stream streamWrite = File.OpenWrite(path);
                _surface.SaveElementsToStream(streamWrite);
            }
        }

        private void LoadElementsToolStripMenuItemClick(object sender, EventArgs e)
        {
            string path = FileDialogs.PickFileToOpen(Handle, "Greenshot templates (*.gst)|*.gst");
            if (path != null)
            {
                using (Stream streamRead = File.OpenRead(path))
                {
                    _surface.LoadElementsFromStream(streamRead);
                }

                _surface.Refresh();
            }
        }

        private void DestinationToolStripMenuItemClick(object sender, EventArgs e)
        {
            IDestination clickedDestination = null;
            if (sender is Control control)
            {
                Control clickedControl = control;
                if (clickedControl.ContextMenuStrip != null)
                {
                    clickedControl.ContextMenuStrip.Show(Cursor.Position);
                    return;
                }

                clickedDestination = (IDestination)clickedControl.Tag;
            }
            else
            {
                if (sender is ToolStripMenuItem item)
                {
                    ToolStripMenuItem clickedMenuItem = item;
                    clickedDestination = (IDestination)clickedMenuItem.Tag;
                }
            }

            // The modified state is cleared when the export succeeds
            if (clickedDestination != null)
            {
                ExportTo(clickedDestination);
            }
        }

        protected void FilterPresetDropDownItemClicked(object sender, ToolStripItemClickedEventArgs e)
        {
            RefreshFieldControls();
            Invalidate(true);
        }

        private void CropModeButtonClick(object sender, EventArgs e)
        {
            SelectCropMode((CropContainer.CropModes)((ToolStripItem)sender).Tag);
        }

        /// <summary>
        /// Pressing C again while cropping goes to the next crop mode
        /// </summary>
        private void CycleCropMode()
        {
            var cropMode = (CropContainer.CropModes)_surface.FieldAggregator.GetField(FieldType.CROPMODE).Value;
            SelectCropMode(cropMode switch
            {
                CropContainer.CropModes.Default => CropContainer.CropModes.Vertical,
                CropContainer.CropModes.Vertical => CropContainer.CropModes.Horizontal,
                CropContainer.CropModes.Horizontal => CropContainer.CropModes.AutoCrop,
                _ => CropContainer.CropModes.Default
            });
        }

        /// <summary>
        /// A small picture of the cut mark style for the drop-down: two image parts with their edges and the gap between them
        /// </summary>
        /// <summary>
        /// A picture for a cut edge style: two parts with the edges of the style, the gap between them shows the transparency checker pattern.
        /// There is a transparent border, so the pictures in the drop down don't touch.
        /// </summary>
        private static Bitmap CreateCutMarkPreview(CutMarkStyle cutMarkStyle)
        {
            const int size = 16;
            const int border = 2;
            const int inner = size - 2 * border;
            var preview = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(preview);
            graphics.Clear(Color.Transparent);
            graphics.TranslateTransform(border, border);
            graphics.FillRectangle(Brushes.White, 0, 0, inner, inner);
            for (int y = 0; y < inner; y += 2)
            {
                for (int x = (y / 2) % 2 * 2; x < inner; x += 4)
                {
                    graphics.FillRectangle(Brushes.Silver, x, y, 2, 2);
                }
            }

            if (cutMarkStyle == CutMarkStyle.None)
            {
                graphics.FillRectangle(Brushes.SteelBlue, 0, 0, inner, inner);
                return preview;
            }

            const int toothHeight = 2;
            const int bandTop = 2;
            const int bandHeight = 8;
            var random = new Random(16);
            var firstEdge = CutOutHelper.CreateEdge(cutMarkStyle, inner, toothHeight, 4, random);
            var secondEdge = CutOutHelper.CreateEdge(cutMarkStyle, inner, toothHeight, 4, random);
            var before = new List<PointF> { new PointF(0, 0), new PointF(inner, 0) };
            before.AddRange(Enumerable.Reverse(firstEdge).Select(p => new PointF(p.X, bandTop + toothHeight - p.Y)));
            var after = secondEdge.Select(p => new PointF(p.X, bandTop + bandHeight - toothHeight + p.Y)).ToList();
            after.Add(new PointF(inner, inner));
            after.Add(new PointF(0, inner));
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPolygon(Brushes.SteelBlue, before.ToArray());
            graphics.FillPolygon(Brushes.SteelBlue, after.ToArray());
            return preview;
        }

        private void SelectCropMode(CropContainer.CropModes cropMode)
        {
            _surface.FieldAggregator.GetField(FieldType.CROPMODE).Value = cropMode;
            InitCropMode(cropMode);

            RefreshFieldControls();
            Invalidate(true);
        }

        private void InitCropMode(CropContainer.CropModes mode)
        {
            var cropArea = _surface.Elements.FirstOrDefault(c => c is CropContainer)?.Bounds;

            _surface.DrawingMode = DrawingModes.None;
            _surface.RemoveCropContainer();

            if (mode == CropContainer.CropModes.AutoCrop)
            {
                if (!_surface.AutoCrop(cropArea))
                {
                    //not AutoCrop possible automatic switch to default crop mode
                    _surface.DrawingMode = DrawingModes.Crop;
                    _surface.FieldAggregator.GetField(FieldType.CROPMODE).Value = CropContainer.CropModes.Default;
                    UpdateStatusLabel(Texts.Editor.AutocropNotPossible);
                }
            }
            else
            {
                _surface.DrawingMode = DrawingModes.Crop;
            }
            RefreshEditorControls();
        }

        private void SelectAllToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.SelectAllElements();
        }


        private void BtnConfirmClick(object sender, EventArgs e)
        {
            _surface.Confirm(true);
            RefreshEditorControls();
        }

        /// <summary>
        /// Draw the selected cut edges or torn edges into the image
        /// </summary>
        private void BtnApplyToImageClick(object sender, EventArgs e)
        {
            foreach (var element in _surface.SelectedElements.Where(element => element is CutMarkContainer or TornEdgeContainer).ToList())
            {
                _surface.ApplyElementToImage(element);
            }

            UpdateUndoRedoSurfaceDependencies();
            RefreshFieldControls();
        }

        private void BtnCancelClick(object sender, EventArgs e)
        {
            _surface.Confirm(false);
            RefreshEditorControls();
        }

        private readonly CaptureWindowMenuBuilder _captureWindowMenuBuilder = new CaptureWindowMenuBuilder();

        private void Insert_window_toolstripmenuitemMouseEnter(object sender, EventArgs e)
        {
            ToolStripMenuItem captureWindowMenuItem = (ToolStripMenuItem)sender;
            _captureWindowMenuBuilder.Fill(captureWindowMenuItem, Contextmenu_window_Click);
        }

        private void ObfuscateTextToolStripMenuItemClick(object sender, EventArgs e)
        {
            AsyncCommand.Run(ObfuscateTextAsync, "Obfuscate text");
        }

        private async Task ObfuscateTextAsync()
        {
            if (_surface?.CaptureDetails == null)
            {
                MessageBox.Show(Texts.Editor.ObfuscateTextNoCapture, Texts.Editor.ObfuscateTextTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            // The same OCR as for drawn obfuscations, once per image
            List<IOcrLineFeature> ocrLines;
            Cursor = Cursors.WaitCursor;
            try
            {
                ocrLines = await _surface.RecognizeTextAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(Texts.Editor.ObfuscateTextOcrFailed + ": " + ex.Message, Texts.Editor.ObfuscateTextTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            finally
            {
                Cursor = Cursors.Default;
            }

            if (ocrLines == null)
            {
                MessageBox.Show(Texts.Editor.ObfuscateTextNoOcrProvider, Texts.Editor.ObfuscateTextTitle, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!ocrLines.Any())
            {
                MessageBox.Show(Texts.Editor.ObfuscateTextNoText, Texts.Editor.ObfuscateTextTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var dialog = new TextObfuscationWindow(_surface, ocrLines);
            dialog.ShowDialog(this);
        }

        private void Contextmenu_window_Click(object sender, EventArgs e)
        {
            var clickedItem = (ToolStripMenuItem)sender;
            AsyncCommand.Run(() => CaptureWindowIntoEditorAsync((IInteropWindow)clickedItem.Tag), "Capture a window into the editor");
        }

        private async Task CaptureWindowIntoEditorAsync(IInteropWindow windowToCapture)
        {
            try
            {
                ICapture capture = new Capture();
                using (Graphics graphics = Graphics.FromHwnd(Handle))
                {
                    capture.CaptureDetails.DpiX = graphics.DpiY;
                    capture.CaptureDetails.DpiY = graphics.DpiY;
                }

                windowToCapture = WindowCapture.SelectCaptureWindow(windowToCapture);
                if (windowToCapture != null)
                {
                    // Continues on the UI thread (the context is captured), where the surface is changed
                    capture = await WindowCapture.CaptureWindowAsync(windowToCapture, capture).ConfigureAwait(true);
                    if (capture?.CaptureDetails != null && capture.Image != null)
                    {
                        ((Bitmap)capture.Image).SetResolution(capture.CaptureDetails.DpiX, capture.CaptureDetails.DpiY);
                        // Where the window is on the screen, when this editor shows a capture of the screen
                        _surface.AddNextImageContainer((Bitmap)capture.Image, capture.CaptureDetails.ScreenPosition);
                    }

                    Activate();
                    WindowHelper.ToForeground(Handle);
                }

                capture?.Dispose();
            }
            catch (Exception exception)
            {
                Log.Error(exception);
            }
        }

        /// <summary>
        /// Apply the effect (calculated on the thread pool), then update the undo/redo state
        /// </summary>
        private void ApplyEffect(IEffect effect)
        {
            AsyncCommand.Run(async () =>
            {
                await _surface.ApplyBitmapEffectAsync(effect);
                UpdateUndoRedoSurfaceDependencies();
            }, $"Apply {effect.GetType().Name}");
        }

        private void AddBorderToolStripMenuItemClick(object sender, EventArgs e) => ShowEffect(EffectKind.Border);

        /// <summary>
        /// Added for FEATURE-919, increasing the canvas by 25 pixels in every direction.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void EnlargeCanvasToolStripMenuItemClick(object sender, EventArgs e)
        {
            ApplyEffect(new ResizeCanvasEffect(25, 25, 25, 25));
        }

        /// <summary>
        /// Added for FEATURE-919, to make the capture as small as possible again.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ShrinkCanvasToolStripMenuItemClick(object sender, EventArgs e)
        {
            NativeRect cropRectangle;
            using (Image tmpImage = _surface.GetImageForExport())
            {
                cropRectangle = ImageHelper.FindAutoCropRectangle(tmpImage, coreConfiguration.AutoCropDifference);
            }

            if (_surface.IsCropPossible(ref cropRectangle, CropContainer.CropModes.AutoCrop))
            {
                _surface.ApplyCrop(cropRectangle);
                UpdateUndoRedoSurfaceDependencies();
            }
        }

        private void AddDropshadowToolStripMenuItemClick(object sender, EventArgs e) => ShowEffect(EffectKind.DropShadow);

        private void BtnResizeClick(object sender, EventArgs e) => ShowEffect(EffectKind.Resize);

        /// <summary>
        /// Tear the edges with the last settings, as an element: the sides and the shadow are changed in the Selection panel,
        /// the teeth, the color and the line in the properties of the tool
        /// </summary>
        private void TornEdgesToolStripMenuItemClick(object sender, EventArgs e)
        {
            // When there are torn edges already, these are selected
            _surface.AddTornEdges(EditorConfiguration.TornEdgeEffectSettings);
            UpdateUndoRedoSurfaceDependencies();
            RefreshFieldControls();
            _panelHost?.Show(SelectionPanel.PanelId, activate: false);
        }

        private void GrayscaleToolStripMenuItemClick(object sender, EventArgs e)
        {
            ApplyEffect(new GrayscaleEffect());
        }

        private void ClearToolStripMenuItemClick(object sender, EventArgs e)
        {
            _surface.Clear(Color.Transparent);
            UpdateUndoRedoSurfaceDependencies();
        }

        private void RotateCwToolstripButtonClick(object sender, EventArgs e)
        {
            ApplyEffect(new RotateEffect(90));
        }

        private void RotateCcwToolstripButtonClick(object sender, EventArgs e)
        {
            ApplyEffect(new RotateEffect(270));
        }

        private void InvertToolStripMenuItemClick(object sender, EventArgs e)
        {
            ApplyEffect(new InvertEffect());
        }

        private void RemoveTransparencyToolStripMenuItemClick(object sender, EventArgs e) => ShowEffect(EffectKind.RemoveTransparency);

        private void ImageEditorFormResize(object sender, EventArgs e)
        {
            AlignCanvasPositionAfterResize();
        }

        private void AlignCanvasPositionAfterResize()
        {
            if (_surface?.Image == null || panel1 == null)
            {
                return;
            }

            Control canvas = _surface;
            Size canvasSize = canvas.Size;
            Size currentClientSize = panel1.ClientSize;
            Panel panel = (Panel)canvas?.Parent;
            if (panel == null)
            {
                return;
            }

            int offsetX = -panel.HorizontalScroll.Value;
            int offsetY = -panel.VerticalScroll.Value;
            if (currentClientSize.Width > canvasSize.Width)
            {
                canvas.Left = offsetX + (currentClientSize.Width - canvasSize.Width) / 2;
            }
            else
            {
                canvas.Left = offsetX + 0;
            }

            if (currentClientSize.Height > canvasSize.Height)
            {
                canvas.Top = offsetY + (currentClientSize.Height - canvasSize.Height) / 2;
            }
            else
            {
                canvas.Top = offsetY + 0;
            }
        }

        /// <summary>
        /// Compute a size as a sum of surface size and chrome.
        /// Upper bound is working area of the screen. Lower bound is fixed value.
        /// </summary>
        private Size GetOptimalWindowSize()
        {
            var surfaceSize = _surface.Size;
            var chromeSize = GetChromeSize();
            var newWidth = chromeSize.Width + surfaceSize.Width;
            var newHeight = chromeSize.Height + surfaceSize.Height;

            // Upper bound. Don't make it bigger than the available working area.
            var maxWindowSize = GetAvailableScreenSpace();
            newWidth = Math.Min(newWidth, maxWindowSize.Width);
            newHeight = Math.Min(newHeight, maxWindowSize.Height);

            // Lower bound. Don't make it smaller than a fixed value.
            int minimumFormWidth = 650;
            int minimumFormHeight = 530;
            newWidth = Math.Max(minimumFormWidth, newWidth);
            newHeight = Math.Max(minimumFormHeight, newHeight);

            return new Size(newWidth, newHeight);
        }

        private Size GetChromeSize()
            => Size - panel1.ClientSize;

        /// <summary>
        /// Compute a size that the form can take without getting out of working area of the screen.
        /// </summary>
        private Size GetAvailableScreenSpace()
        {
            var screen = Screen.FromControl(this);
            var screenBounds = screen.Bounds;
            var workingArea = screen.WorkingArea;
            if (Left > screenBounds.Left && Top > screenBounds.Top)
            {
                return new Size(workingArea.Right - Left, workingArea.Bottom - Top);
            }
            else
            {
                return workingArea.Size;
            }
        }

        private void ZoomInMenuItemClick(object sender, EventArgs e)
        {
            var zoomValue = _surface.ZoomFactor;
            var nextIndex = Array.FindIndex(ZOOM_VALUES, v => v > zoomValue);
            var nextValue = nextIndex < 0 ? ZOOM_VALUES[ZOOM_VALUES.Length - 1] : ZOOM_VALUES[nextIndex];

            ZoomSetValue(nextValue);
        }

        private void ZoomOutMenuItemClick(object sender, EventArgs e)
        {
            var zoomValue = _surface.ZoomFactor;
            var nextIndex = Array.FindLastIndex(ZOOM_VALUES, v => v < zoomValue);
            var nextValue = nextIndex < 0 ? ZOOM_VALUES[0] : ZOOM_VALUES[nextIndex];

            ZoomSetValue(nextValue);
        }

        private void ZoomSetValueMenuItemClick(object sender, EventArgs e)
        {
            var senderMenuItem = (ToolStripMenuItem)sender;
            var nextValue = Fraction.Parse((string)senderMenuItem.Tag);

            ZoomSetValue(nextValue);
        }

        /// <summary>
        /// True when an image of the size fits on the screen of the window at 100%, next to the tool bars and the panels
        /// </summary>
        private bool FitsOnScreen(Size imageSize)
        {
            var maxImageSize = GetAvailableScreenSpace() - GetChromeSize();
            return imageSize.Width <= maxImageSize.Width && imageSize.Height <= maxImageSize.Height;
        }

        private void ZoomBestFitMenuItemClick(object sender, EventArgs e)
        {
            var maxWindowSize = GetAvailableScreenSpace();
            var chromeSize = GetChromeSize();
            var maxImageSize = maxWindowSize - chromeSize;
            var imageSize = _surface.Image.Size;

            static bool isFit(Fraction scale, int source, int boundary)
                => (int)(source * scale) <= boundary;

            var nextIndex = Array.FindLastIndex(
                ZOOM_VALUES,
                zoom => isFit(zoom, imageSize.Width, maxImageSize.Width)
                        && isFit(zoom, imageSize.Height, maxImageSize.Height)
            );
            var nextValue = nextIndex < 0 ? ZOOM_VALUES[0] : ZOOM_VALUES[nextIndex];

            ZoomSetValue(nextValue);
        }

        private void ZoomSetValue(Fraction value)
        {
            var surface = _surface;
            if (surface?.Parent is not Panel panel)
            {
                return;
            }

            if (value == surface.ZoomFactor)
            {
                return;
            }

            // Store scroll position
            var rc = surface.GetVisibleRectangle(); // use visible rc by default
            var size = surface.Size;
            if (value > surface.ZoomFactor) // being smart on zoom-in
            {
                var selection = surface.GetSelectionRectangle().Intersect(rc);
                if (selection != NativeRect.Empty)
                {
                    rc = selection; // zoom to visible part of selection
                }
                else
                {
                    // if image fits completely to currently visible rc and there are no things to focus on
                    // - prefer top left corner to zoom-in as less disorienting for screenshots
                    if (size.Width < rc.Width)
                    {
                        rc = rc.ChangeWidth(0);
                    }

                    if (size.Height < rc.Height)
                    {
                        rc = rc.ChangeHeight(0);
                    }
                }
            }

            var horizontalCenter = 1.0 * (rc.Left + rc.Width / 2) / size.Width;
            var verticalCenter = 1.0 * (rc.Top + rc.Height / 2) / size.Height;

            // Set the new zoom value
            surface.ZoomFactor = value;
            Size = GetOptimalWindowSize();
            AlignCanvasPositionAfterResize();
            UpdateZoomControls(value);

            // Restore scroll position
            rc = surface.GetVisibleRectangle();
            size = surface.Size;
            panel.AutoScrollPosition = new Point(
                (int)(horizontalCenter * size.Width) - rc.Width / 2,
                (int)(verticalCenter * size.Height) - rc.Height / 2
            );
        }

        /// <summary>
        /// Show the zoom factor in the status bar and the zoom menu
        /// </summary>
        private void UpdateZoomControls(Fraction value)
        {
            zoomStatusDropDownBtn.Text = ((int)(100 * (double)value)).ToString() + "%";
            var valueString = value.ToString();
            foreach (var item in zoomMenuStrip.Items)
            {
                if (item is ToolStripMenuItem menuItem)
                {
                    menuItem.Checked = menuItem.Tag as string == valueString;
                }
            }
        }

        /// <summary>
        /// Sent before WM_DPICHANGED, the window can choose its own size for the new DPI
        /// </summary>
        private const int WmGetDpiScaledSize = 0x02E4;

        /// <summary>
        /// Set when the window was fitted to the capture before a DPI change, so it is fitted again afterwards
        /// </summary>
        private bool _fitToCaptureAfterDpiChange;

        /// <summary>
        /// Windows scales the whole window on a DPI change, including the canvas area.
        /// The capture keeps its size in pixels, so this would add empty space around it.
        /// Scale only the toolbars, menus and borders, and keep the canvas area the same size in pixels.
        /// </summary>
        /// <param name="m">Message WM_GETDPISCALEDSIZE, wParam has the new DPI, lParam points to a SIZE to fill</param>
        /// <returns>true if the size was set</returns>
        private bool TryHandleGetDpiScaledSize(ref Message m)
        {
            int oldDpi = DeviceDpi;
            int newDpi = (int)(m.WParam.ToInt64() & 0xFFFF);
            if (WindowState != FormWindowState.Normal || oldDpi <= 0 || newDpi <= 0 || newDpi == oldDpi || m.LParam == IntPtr.Zero)
            {
                return false;
            }

            // While a new window is placed it has no capture yet, there is nothing to fit then (AddTab fits it afterwards)
            _fitToCaptureAfterDpiChange = _surface != null && Size == GetOptimalWindowSize();
            var chromeSize = GetChromeSize();
            var canvasAreaSize = panel1.ClientSize;
            int width = (int)Math.Round(chromeSize.Width * (double)newDpi / oldDpi) + canvasAreaSize.Width;
            int height = (int)Math.Round(chromeSize.Height * (double)newDpi / oldDpi) + canvasAreaSize.Height;
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 0, width);
            System.Runtime.InteropServices.Marshal.WriteInt32(m.LParam, 4, height);
            m.Result = new IntPtr(1);
            return true;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmGetDpiScaledSize && TryHandleGetDpiScaledSize(ref m))
            {
                return;
            }

            if (!WndProcDefaults.TryHandleMessage(ref m))
            {
                base.WndProc(ref m);
            }
        }
        /// <summary>
        /// The language is already applied in the constructor, applying it again when the form loads would cost time
        /// </summary>
        protected override bool InitializeLanguageOnLoad => false;

        protected override void InitializeLanguage()
        {
            // Every changed text or image size would lay out its tool strip again, do that only once at the end
            var suspendedControls = new List<Control> { this };
            foreach (var toolStrip in new ToolStrip[] { menuStrip1, toolsToolStrip, destinationsToolStrip, propertiesToolStrip, statusStrip1 })
            {
                CollectDropDowns(toolStrip, suspendedControls);
            }

            foreach (var control in suspendedControls)
            {
                control.SuspendLayout();
            }

            try
            {
                ApplyLanguage();
            }
            finally
            {
                for (int i = suspendedControls.Count - 1; i >= 0; i--)
                {
                    suspendedControls[i].ResumeLayout(true);
                }
            }
        }

        /// <summary>
        /// Add the tool strip and all drop-downs (which are tool strips too) of its items, which already have items
        /// </summary>
        private static void CollectDropDowns(ToolStrip toolStrip, List<Control> toolStrips)
        {
            if (toolStrip == null)
            {
                return;
            }

            toolStrips.Add(toolStrip);
            foreach (ToolStripItem item in toolStrip.Items)
            {
                if (item is ToolStripDropDownItem { HasDropDownItems: true } dropDownItem)
                {
                    CollectDropDowns(dropDownItem.DropDown, toolStrips);
                }
            }
        }

        private void ApplyLanguage()
        {
            this.btnCursor.Text = Texts.Editor.Cursortool;
            this.btnRect.Text = Texts.Editor.Drawrectangle;
            this.btnEllipse.Text = Texts.Editor.Drawellipse;
            this.btnLine.Text = Texts.Editor.Drawline;
            this.btnArrow.Text = Texts.Editor.Drawarrow;
            this.btnFreehand.Text = Texts.Editor.Drawfreehand;
            this.btnText.Text = Texts.Editor.Drawtextbox;
            this.btnSpeechBubble.Text = Texts.Editor.Speechbubble;
            this.btnStepLabel.Text = Texts.Editor.Counter;
            this.btnEmoji.Text = "Emoji (M)";
            this.btnHighlight.Text = Texts.Editor.Drawhighlighter;
            this.btnObfuscate.Text = Texts.Editor.Obfuscate;
            this.toolStripSplitButton1.Text = Texts.Editor.Effects;
            this.addBorderToolStripMenuItem.Text = Texts.Editor.Border;
            this.addDropshadowToolStripMenuItem.Text = Texts.Editor.ImageShadow;
            this.tornEdgesToolStripMenuItem.Text = Texts.Editor.TornEdge;
            this.grayscaleToolStripMenuItem.Text = Texts.Editor.Grayscale;
            this.invertToolStripMenuItem.Text = Texts.Editor.Invert;
            this.removeTransparencyToolStripMenuItem.Text = Texts.Editor.RemoveTransparency;
            this.btnResize.Text = Texts.Editor.Resize;
            this.btnCrop.Text = Texts.Editor.Crop;
            this.rotateCwToolstripButton.Text = Texts.Editor.Rotatecw;
            this.rotateCcwToolstripButton.Text = Texts.Editor.Rotateccw;
            this.fileStripMenuItem.Text = Texts.Editor.File;
            this.editToolStripMenuItem.Text = Texts.Editor.Edit;
            this.cutToolStripMenuItem.Text = Texts.Editor.Cuttoclipboard;
            this.copyToolStripMenuItem.Text = Texts.Editor.Copytoclipboard;
            this.pasteToolStripMenuItem.Text = Texts.Editor.Pastefromclipboard;
            this.duplicateToolStripMenuItem.Text = Texts.Editor.Duplicate;
            this.preferencesToolStripMenuItem.Text = Texts.Core.ContextmenuSettings;
            this.insert_window_toolstripmenuitem.Text = Texts.Editor.Insertwindow;
            this.obfuscateTextToolStripMenuItem.Text = Texts.Editor.ObfuscateText;
            this.objectToolStripMenuItem.Text = Texts.Editor.Object;
            this.addRectangleToolStripMenuItem.Text = Texts.Editor.Drawrectangle;
            this.addEllipseToolStripMenuItem.Text = Texts.Editor.Drawellipse;
            this.drawLineToolStripMenuItem.Text = Texts.Editor.Drawline;
            this.drawArrowToolStripMenuItem.Text = Texts.Editor.Drawarrow;
            this.drawFreehandToolStripMenuItem.Text = Texts.Editor.Drawfreehand;
            this.addTextBoxToolStripMenuItem.Text = Texts.Editor.Drawtextbox;
            this.addSpeechBubbleToolStripMenuItem.Text = Texts.Editor.Speechbubble;
            this.addCounterToolStripMenuItem.Text = Texts.Editor.Counter;
            this.selectAllToolStripMenuItem.Text = Texts.Editor.Selectall;
            this.removeObjectToolStripMenuItem.Text = Texts.Editor.Deleteelement;
            this.arrangeToolStripMenuItem.Text = Texts.Editor.Arrange;
            this.upToTopToolStripMenuItem.Text = Texts.Editor.Uptotop;
            this.upOneLevelToolStripMenuItem.Text = Texts.Editor.Uponelevel;
            this.downOneLevelToolStripMenuItem.Text = Texts.Editor.Downonelevel;
            this.downToBottomToolStripMenuItem.Text = Texts.Editor.Downtobottom;
            this.saveElementsToolStripMenuItem.Text = Texts.Editor.SaveObjects;
            this.loadElementsToolStripMenuItem.Text = Texts.Editor.LoadObjects;
            this.recipesToolStripMenuItem.Text = Texts.Core.ContextmenuRecipes ?? "Recipes";
            this.pluginToolStripMenuItem.Text = Texts.Settings.Plugins;
            this.helpToolStripMenuItem.Text = Texts.Core.ContextmenuHelp;
            this.helpToolStripMenuItem1.Text = Texts.Core.ContextmenuHelp;
            this.aboutToolStripMenuItem.Text = Texts.Core.ContextmenuAbout;
            this.btnSave.Text = Texts.Editor.Save;
            this.btnClipboard.Text = Texts.Editor.Copyimagetoclipboard;
            this.btnPrint.Text = Texts.Editor.Print;
            this.btnDelete.Text = Texts.Editor.Deleteelement;
            this.btnCut.Text = Texts.Editor.Cuttoclipboard;
            this.btnCopy.Text = Texts.Editor.Copytoclipboard;
            this.btnPaste.Text = Texts.Editor.Pastefromclipboard;
            this.btnSettings.Text = Texts.Core.ContextmenuSettings;
            this.btnHelp.Text = Texts.Core.ContextmenuHelp;
            this.obfuscateModeButton.Text = Texts.Editor.ObfuscateMode;
            this.pixelizeToolStripMenuItem.Text = Texts.Editor.ObfuscatePixelize;
            this.blurToolStripMenuItem.Text = Texts.Editor.ObfuscateBlur;
            this.btnCropDefault.Text = Texts.Editor.CropmodeDefault;
            this.btnCropVertical.Text = Texts.Editor.CropmodeVertical;
            this.btnCropHorizontal.Text = Texts.Editor.CropmodeHorizontal;
            this.btnCropAuto.Text = Texts.Editor.CropmodeAuto;
            this.cutMarkLabel.Text = Texts.Editor.CutMark;
            // The button shows only the picture of the style, the text is its name for a screen reader
            this.cutMarkStyleButton.Text = Texts.Editor.CutMark;
            this.cutMarkStyleButton.ToolTipText = Texts.Editor.CutMark;
            this.cutMarkNoneMenuItem.Text = Texts.Editor.CutMarkNone;
            this.cutMarkLineMenuItem.Text = Texts.Editor.CutMarkLine;
            this.cutMarkZigZagMenuItem.Text = Texts.Editor.CutMarkZigzag;
            this.cutMarkWaveMenuItem.Text = Texts.Editor.CutMarkWave;
            this.cutMarkTornMenuItem.Text = Texts.Editor.CutMarkTorn;
            // The button shows the picture of the selected style
            this.cutMarkStyleButton.SelectedTag = this.cutMarkStyleButton.SelectedTag;
            this.highlightModeButton.Text = Texts.Editor.HighlightMode;
            this.textHighlightMenuItem.Text = Texts.Editor.HighlightText;
            this.areaHighlightMenuItem.Text = Texts.Editor.HighlightArea;
            this.grayscaleHighlightMenuItem.Text = Texts.Editor.HighlightGrayscale;
            this.magnifyMenuItem.Text = Texts.Editor.HighlightMagnify;
            this.btnFillColor.Text = Texts.Editor.Backcolor;
            this.btnLineColor.Text = Texts.Editor.Forecolor;
            this.counterLabel.Text = Texts.Editor.CounterStartvalue;
            this.lineThicknessLabel.Text = Texts.Editor.Thickness;
            this.toothHeightLabel.Text = Texts.Editor.TornedgeToothsize;
            this.toothRangeLabel.Text = Texts.Editor.CutMarkToothRange;
            this.fontSizeLabel.Text = Texts.Editor.Fontsize;
            this.fontBoldButton.Text = Texts.Editor.Bold;
            this.fontItalicButton.Text = Texts.Editor.Italic;
            this.textVerticalAlignmentButton.Text = Texts.Editor.AlignVertical;
            this.alignTopToolStripMenuItem.Text = Texts.Editor.AlignTop;
            this.alignMiddleToolStripMenuItem.Text = Texts.Editor.AlignMiddle;
            this.alignBottomToolStripMenuItem.Text = Texts.Editor.AlignBottom;
            this.blurRadiusLabel.Text = Texts.Editor.BlurRadius;
            this.brightnessLabel.Text = Texts.Editor.Brightness;
            this.magnificationFactorLabel.Text = Texts.Editor.MagnificationFactor;
            this.pixelSizeLabel.Text = Texts.Editor.PixelSize;
            this.arrowHeadsLabel.Text = Texts.Editor.Arrowheads;
            this.arrowHeadsDropDownButton.Text = Texts.Editor.Arrowheads;
            this.arrowHeadStartMenuItem.Text = Texts.Editor.ArrowheadsStart;
            this.arrowHeadEndMenuItem.Text = Texts.Editor.ArrowheadsEnd;
            this.arrowHeadBothMenuItem.Text = Texts.Editor.ArrowheadsBoth;
            this.arrowHeadNoneMenuItem.Text = Texts.Editor.ArrowheadsNone;
            this.shadowButton.Text = Texts.Editor.Shadow;
            this.btnConfirm.Text = Texts.Editor.Confirm;
            this.btnApplyToImage.Text = Texts.Editor.ApplyToImage;
            this.btnCancel.Text = Texts.Core.Cancel;
            this.closeAllToolStripMenuItem.Text = Texts.Editor.CloseAll;
            this.closeToolStripMenuItem.Text = Texts.Editor.Close;
            this.copyPathMenuItem.Text = Texts.Editor.Copypathtoclipboard;
            this.openDirectoryMenuItem.Text = Texts.Editor.Opendirinexplorer;
            this.textHorizontalAlignmentButton.Text = Texts.Editor.AlignHorizontal;
            this.alignLeftToolStripMenuItem.Text = Texts.Editor.AlignLeft;
            this.alignCenterToolStripMenuItem.Text = Texts.Editor.AlignCenter;
            this.alignRightToolStripMenuItem.Text = Texts.Editor.AlignRight;
            this.closeTabToolStripMenuItem.Text = Texts.Editor.CloseTab;
            tabStrip.NewTabText = Texts.Editor.NewImage;
            tabStrip.AccessibleName = Texts.Editor.TabList;
            _newImageTabMenuItem.Text = Texts.Editor.NewImage;
            _closeTabTabMenuItem.Text = Texts.Editor.CloseTab;
            _moveTabLeftMenuItem.Text = Texts.Editor.MoveTabLeft;
            _moveTabRightMenuItem.Text = Texts.Editor.MoveTabRight;
            _moveTabToNewWindowMenuItem.Text = Texts.Editor.MoveTabToNewWindow;

            // The fields of the tool bars are named by their labels, which a screen reader doesn't connect to them
            NameByLabel(counterUpDown, counterLabel);
            NameByLabel(lineThicknessUpDown, lineThicknessLabel);
            NameByLabel(toothHeightUpDown, toothHeightLabel);
            NameByLabel(toothRangeUpDown, toothRangeLabel);
            NameByLabel(fontSizeUpDown, fontSizeLabel);
            NameByLabel(blurRadiusUpDown, blurRadiusLabel);
            NameByLabel(brightnessUpDown, brightnessLabel);
            NameByLabel(magnificationFactorUpDown, magnificationFactorLabel);
            NameByLabel(pixelSizeUpDown, pixelSizeLabel);
            this.fontFamilyComboBox.Control.AccessibleName = Texts.Editor.FontFamily;
            this.btnFillColor.AccessibleDescription = ColorDescription.Describe(this.btnFillColor.SelectedColor);
            this.btnLineColor.AccessibleDescription = ColorDescription.Describe(this.btnLineColor.SelectedColor);
            if (SelectedTab != null)
            {
                ShowTabState(SelectedTab, announce: false);
            }
            else
            {
                this.Text = Texts.Editor.Title;
            }
        }

        private static void NameByLabel(ToolStripControlHost field, ToolStripLabel label)
        {
            field.Control.AccessibleName = label.Text;
        }

        /// <summary>
        /// Populates the 'Recipes' top-level menu with all registered EditorTrigger entries.
        /// </summary>
        private void UpdateRecipesMenu()
        {
            if (IsDisposed || Disposing || recipesToolStripMenuItem == null) return;

            recipesToolStripMenuItem.DropDownItems.Clear();

            var triggerManager = SimpleServiceProvider.Current.GetInstance<ITriggerManager>(isOptional: true);
            var recipeManager = SimpleServiceProvider.Current.GetInstance<IRecipeManager>(isOptional: true);

            if (triggerManager == null || recipeManager == null)
            {
                recipesToolStripMenuItem.Visible = false;
                return;
            }

            int count = 0;
            var editorTriggers = triggerManager.GetEditorTriggers();
            var menuGroups = new Dictionary<string, ToolStripMenuItem>(StringComparer.OrdinalIgnoreCase);
            if (editorTriggers != null)
            {
                var menuEntries = editorTriggers
                    .Select(trigger => new
                    {
                        Trigger = trigger,
                        Recipe = recipeManager.GetRecipeById(trigger.TargetRecipeId),
                        Group = string.IsNullOrWhiteSpace(trigger.Group) ? "Recipes" : trigger.Group.Trim()
                    })
                    .Where(entry => entry.Recipe != null && entry.Recipe.IsEnabled)
                    .OrderBy(entry => string.Equals(entry.Group, "Recipes", StringComparison.OrdinalIgnoreCase) ? 0 : 10)
                    .ThenBy(entry => entry.Group, StringComparer.CurrentCultureIgnoreCase)
                    .ThenBy(entry => entry.Trigger.Order)
                    .ThenBy(entry => entry.Recipe.Name, StringComparer.CurrentCultureIgnoreCase);

                foreach (var entry in menuEntries)
                {
                    var trigger = entry.Trigger;
                    string menuText = !string.IsNullOrWhiteSpace(trigger.MenuItemText)
                        ? trigger.MenuItemText
                        : (!string.IsNullOrWhiteSpace(trigger.Name) ? trigger.Name : entry.Recipe.Name);

                    ToolStripItemCollection parentItems = recipesToolStripMenuItem.DropDownItems;
                    string group = entry.Group;
                    if (!string.Equals(group, "Recipes", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!menuGroups.TryGetValue(group, out var groupItem))
                        {
                            groupItem = new ToolStripMenuItem(group);
                            menuGroups.Add(group, groupItem);
                            recipesToolStripMenuItem.DropDownItems.Add(groupItem);
                        }
                        parentItems = groupItem.DropDownItems;
                    }

                    var item = new ToolStripMenuItem(menuText);
                    item.Click += (s, ev) =>
                    {
                        trigger.Fire(SelectedTab);
                    };

                    parentItems.Add(item);
                    count++;
                }
            }

            var editorService = SimpleServiceProvider.Current.GetInstance<IRecipeEditorService>(isOptional: true);
            if (editorService != null)
            {
                if (count > 0)
                {
                    recipesToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
                }

                var managerItem = new ToolStripMenuItem(Texts.Core.ContextmenuManagerecipes ?? "Recipe Manager...");
                managerItem.Click += (s, ev) =>
                {
                    editorService.OpenRecipeManager();
                };
                recipesToolStripMenuItem.DropDownItems.Add(managerItem);

                var editorItem = new ToolStripMenuItem(Texts.Core.ContextmenuRecipeeditor ?? "Recipe Editor...");
                editorItem.Click += (s, ev) =>
                {
                    editorService.OpenEditor();
                };
                recipesToolStripMenuItem.DropDownItems.Add(editorItem);

                count += 2;
            }

            recipesToolStripMenuItem.Visible = count > 0;
        }
    }
}
