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
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Dapplo.Ini;
using Dapplo.Windows.Automation;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Desktop;
using Dapplo.Windows.User32;
using Dapplo.Windows.User32.Enums;
using Greenshot.Base;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Greenshot.Base.Core.Export;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Capture;
using Greenshot.Base.Interfaces.Video;
using Greenshot.Base.Languages;
using Greenshot.Base.Video;
using Greenshot.Base.Wpf;
using Greenshot.Editor.Configuration;
using Greenshot.Editor.Controls.Emoji;
using Greenshot.Editor.Drawing.Emoji;
using Greenshot.Plugin.GreenBoard.Lottie;
using Greenshot.Plugin.GreenBoard.Recipes;

namespace Greenshot.Plugin.GreenBoard.Views;

/// <summary>
/// The overlay of GreenBoard: a see-through window over one monitor, drawn by the graphics card.
/// Drawing: the window takes the mouse and the keys. Pointer: the clicks go through it to the applications below (IsClickThrough),
/// the drawings stay. The hotkey switches between the two, Esc closes it.
/// </summary>
public sealed class GreenBoardWindow : Window
{
    private enum Tool
    {
        Pen,
        Highlighter,
        Line,
        Arrow,
        Rectangle,
        Ellipse,
        Text,
        Emoji,
        Stamp,
        Animation,
        Blur,
        Redact,
        Step,
        Select
    }

    // In the order of GreenBoardKeys.ColorIds, which gives them their keys
    private static readonly (Func<IGreenBoardLanguage, string> Name, Color Color)[] Palette =
    {
        (texts => texts.ColorRed, Color.FromRgb(0xE5, 0x1C, 0x23)),
        (texts => texts.ColorGreen, Color.FromRgb(0x2E, 0xB8, 0x4B)),
        (texts => texts.ColorBlue, Color.FromRgb(0x1E, 0x6F, 0xE6)),
        (texts => texts.ColorYellow, Color.FromRgb(0xFF, 0xD6, 0x00)),
        (texts => texts.ColorOrange, Color.FromRgb(0xFF, 0x8A, 0x00)),
        (texts => texts.ColorPink, Color.FromRgb(0xFF, 0x4F, 0xB4)),
        (texts => texts.ColorBlack, Colors.Black),
        (texts => texts.ColorWhite, Colors.White)
    };

    private const double MinThickness = 1;
    private const double MaxThickness = 40;
    private const double MinFontSize = 10;
    private const double MaxFontSize = 200;

    private static GreenBoardWindow _current;

    private readonly IDisposable _hardware;
    private readonly IGreenBoardLanguage _texts = Texts.Get<IGreenBoardLanguage>();
    private readonly Grid _surface = new Grid { Background = Brushes.Transparent };
    private readonly Canvas _ink = new Canvas { IsHitTestVisible = false };
    // The placed animations, above the other drawings: outside the cache of the ink (see UpdateInkCache), which would be made again
    // for every frame
    private readonly Canvas _animationLayer = new Canvas { IsHitTestVisible = false };
    private readonly Dictionary<Image, LottiePlayer> _players = new Dictionary<Image, LottiePlayer>();
    private string _animationKey;
    private Button _animationButton;
    private Popup _animationPopup;
    private readonly Image _breakAnimation = new Image
    {
        Stretch = Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Bottom,
        Margin = new Thickness(0, 0, 0, 60),
        Visibility = Visibility.Collapsed
    };
    private LottiePlayer _breakPlayer;
    // The quick animations which play now, by their number; at fixed places on the monitor, not drawings
    private readonly Canvas _quickLayer = new Canvas { IsHitTestVisible = false };
    private readonly Dictionary<int, (Image Picture, LottiePlayer Player)> _quickPlaying = new Dictionary<int, (Image, LottiePlayer)>();
    // Q was pressed: the next key picks the quick animation by its number
    private bool _quickPending;
    private Window _quickPanel;
    private Button _quickButton;
    // The shape which is being drawn, above the finished ones: those stay a cached picture while it changes, see UpdateInkCache
    private readonly Canvas _drawingLayer = new Canvas { IsHitTestVisible = false };
    private readonly Canvas _pointerLayer = new Canvas { IsHitTestVisible = false };

    // The frozen zoom (Ctrl+1, like ZoomIt): a capture of the monitor under the drawings, both enlarged together, so the drawings
    // stay on what they mark. The view follows the mouse, the point under the mouse is where it is on the monitor.
    private const double MaxZoom = 8;
    private readonly Grid _stage = new Grid();
    private readonly Image _frozen = new Image { Stretch = Stretch.Fill, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly MatrixTransform _zoomTransform = new MatrixTransform();
    private double _zoom = 1;
    private bool _zoomed;
    private bool _freezing;
    // The live zoom (ZoomIt's LiveZoom): the magnifier below GreenBoard shows the running monitor enlarged, null without
    private LiveMagnifier _magnifier;
    private bool _magnifierStarting;
    private Task _magnifierStopping = Task.CompletedTask;
    private Point? _followedAt;
    // ZoomIt's zoom (setting ZoomFollowsUntilClick): the view stands still from the click which starts drawing until a right click
    private bool _zoomHeld;
    // A video of the monitor, a region or a window, with the drawings (ZoomIt's Ctrl+5)
    private IVideoRecordingSession _recording;
    private bool _recordingStarting;
    private Button _recordButton;
    private const string RecordDesignation = "GreenBoard.Record";
    // The break hid when another window was activated (setting BreakHidesWhenLeft), the hotkey shows it again
    private bool _breakHidden;
    // Snapping to the buttons, fields and parts of the applications below (UI Automation)
    private readonly ElementSnapper _snapper;
    private readonly Canvas _snapLayer = new Canvas { IsHitTestVisible = false };
    private readonly Rectangle _snapFrame = new Rectangle { IsHitTestVisible = false, Visibility = Visibility.Collapsed, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 } };
    // 0 the smallest part under the mouse, every level up the part around it (PageUp, PageDown)
    private int _snapLevel;
    private bool _snapOn = IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.Snapping ?? true;
    private Button _snapButton;
    // The bar: its groups of buttons, laid out as a row, a column or a block
    private readonly List<List<UIElement>> _barGroups = new List<List<UIElement>>();
    private UIElement _grip;
    private GreenBoardBarLayout _barLayout = IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.BarLayout ?? GreenBoardBarLayout.Row;
    private Button _boardButton;
    // The application window which was active before GreenBoard took the keys (when it opened, or when drawing went on after the
    // pointer mode): W mirrors it
    private IntPtr _activeWindow;
    // Your own colour: after the palette (9), picked with the colour picker of the editor
    private Color? _customColor = ParseColor(IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.CustomColor);
    private Button _customColorButton;
    private readonly IReadOnlyList<IInsertProvider> _insertProviders = SimpleServiceProvider.Current.GetAllInstances<IInsertProvider>().ToList();
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(GreenBoardWindow));
    private Rect? _snapRect;
    private Rect? _snapAtDown;
    // Drawings snapped to a part follow it while it moves (the content scrolls, the window moves)
    private readonly Dictionary<UIElement, Following> _followers = new Dictionary<UIElement, Following>();
    // The element spotlight (Shift+F): a rectangle around the part under the mouse instead of the circle
    private readonly Path _spotElement = new Path { Fill = new SolidColorBrush(Color.FromArgb(0xB4, 0, 0, 0)), IsHitTestVisible = false, Visibility = Visibility.Collapsed };
    private bool _spotElementOn;
    private DateTime _spotElementChecked;
    // The frozen picture blurred, for the blur pen; made once for each frozen picture
    private ImageSource _blurredFor;
    private ImageBrush _blurred;
    private const double BlurRadius = 20;
    private static readonly Brush RedactBrush = CreateFrozenBrush(Color.FromRgb(0x20, 0x20, 0x20));
    private static readonly Brush RecordingBrush = CreateFrozenBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
    // Frozen: the picture of the monitor is shown (L, or for the zoom); by L it stays when the zoom ends
    private bool _frozenOn;
    private bool _frozenByKey;
    private bool _exporting;
    private readonly Border _toolbar;
    // The keys, like the capture window: registered with what they do, F1 shows them with the same panel
    private readonly CaptureKeyRegistry _keys = new CaptureKeyRegistry();
    private readonly IGreenBoardConfiguration _keyConfiguration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
    private IReadOnlyList<KeyMapAction> _keyActions;
    // T or Shift+T: the next text is left or right aligned to the click
    private bool _textRight;
    // A region is being picked for this destination (ZoomIt's Ctrl+6, Ctrl+Shift+C), else null
    private string _regionDesignation;
    // Ctrl+M (PowerPoint): the drawings are hidden, not gone
    private bool _drawingsHidden;
    private Rectangle _regionBox;
    private Point _regionStart;
    // The designation of Greenshot's OCR destination, the text goes to the clipboard
    private const string OcrDesignation = "Windows10OCR";
    private readonly KeyHelpView _help;
    // The keys (F1) and the hints are for the presenter: a window of their own on the monitor with the mouse, in no screen share,
    // recording or capture
    private Window _presenterWindow;
    private SeeThroughWindow _presenterSeeThrough;
    // The live zoom shows another monitor (the one with the mouse, setting ZoomMonitorWithMouse): the drawings belong to this one
    private bool _zoomingElsewhere;
    // The first time: GreenBoard is a beta feature, gone with the first click or key
    private Border _notice;
    private readonly TextBlock _hint;
    private readonly DispatcherTimer _hintTimer;
    private readonly Dictionary<Tool, Button> _toolButtons = new Dictionary<Tool, Button>();
    private readonly List<Button> _colorButtons = new List<Button>();
    // The buttons with a symbol, and their short names for the bar with names
    private readonly List<(Button Button, string Symbol, string Label)> _labelled = new List<(Button, string, string)>();
    private bool _barNames = IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.BarNames ?? true;
    private Button _pointerButton;
    // Where the mouse and the keys go: GreenBoard (green) or the applications below (amber)
    private Border _inputIndicator;
    private TextBlock _inputText;
    private readonly List<UIElement> _drawn = new List<UIElement>();
    private readonly Stack<UndoStep> _undo = new Stack<UndoStep>();
    private readonly Rectangle _selectionBox;
    private readonly Ellipse _tip;
    private Button _cursorButton;
    private Button _cardButton;
    private Button _windowButton;
    private Button _monitorButton;

    // The emoji tool: the emoji which a click places, picked in the emoji picker of the editor (colour emoji with Twemoji)
    private const int EmojiRenderSize = 256;
    // For this window only: the sizes grow with the zoom, up to 4096 pixels (64 MB) each
    private readonly Dictionary<string, ImageSource> _emojiImages = new Dictionary<string, ImageSource>();
    private string _emoji = EmojiRenderer.EmojiButtonEmoji;
    private Button _emojiButton;
    private Popup _emojiPopup;

    // The stamp tool: the stamps of the Stamps plugin, when it is there
    private const int StampImageSize = 512;
    // The buttons of the stamp picker are 56 pixels, sharp up to 200 percent DPI
    private const int StampPickerImageSize = 128;
    private readonly IStampProvider _stamps = SimpleServiceProvider.Current.GetAllInstances<IStampProvider>().FirstOrDefault();
    private readonly Dictionary<string, ImageSource> _stampImages = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
    private string _stampKey;
    private Button _stampButton;
    private Popup _stampPopup;

    // The spotlight: everything darker except a circle around the mouse
    private const double MinSpotRadius = 60;
    private const double MaxSpotRadius = 600;
    private readonly Rectangle _spotlight;
    private readonly RadialGradientBrush _spotBrush;
    private bool _spotlightOn;
    private double _spotRadius = 180;
    private bool _following;

    // The clock and timer, moved with the mouse while drawing
    private readonly ClockWidget _clock = new ClockWidget();
    private readonly TranslateTransform _clockOffset = new TranslateTransform();
    private bool _movingClock;
    private Point _clockLast;
    private Popup _clockPopup;
    // The break (like ZoomIt's break timer): the monitor covered, the clock large in the middle
    private readonly Border _breakCover = new Border { Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x10, 0x14, 0x18)), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly TextBlock _breakTitle = new TextBlock
    {
        Foreground = Brushes.White,
        FontFamily = new FontFamily("Segoe UI Light"),
        FontSize = 64,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        Margin = new Thickness(0, 80, 0, 0)
    };
    private readonly ScaleTransform _clockScale = new ScaleTransform(1, 1);
    private bool _breakMode;
    private bool _onBreak;
    private Button _spotlightButton;
    private Button _laserButton;
    private Button _zoomButton;
    private Button _freezeButton;
    private Button _clockButton;

    // The board: a camera or capture card as the background instead of the desktop
    private readonly LiveCaptureImage _cardImage = new LiveCaptureImage();
    private readonly Border _cardBackground;
    private CaptureDeviceSource _cardSource;
    // A window mirrored as the background (Windows Graphics Capture), instead of a camera or capture card
    private LiveCaptureSource _windowSource;
    private IntPtr _mirroredWindow;
    private string _mirroredTitle;
    private CaptureDeviceSound _cardSound;
    private bool _cardStarting;

    // A whiteboard or blackboard instead of the desktop (W and K, like ZoomIt)
    private readonly Border _board = new Border { Visibility = Visibility.Collapsed, IsHitTestVisible = false };

    private SeeThroughWindow _seeThrough;
    private NativeRect _monitorBounds;
    private bool _pointer;
    private Tool _tool = Tool.Pen;
    private int _colorIndex;
    private double _thickness = 4;

    // The shape which is drawn while the mouse button is down
    private readonly Point[] _mousePoints = new Point[64];
    // The stroke being drawn, in pieces, see StartStroke
    private const int StrokePiecePoints = 64;
    private Canvas _strokeLayer;
    private Canvas _strokePieces;
    private RenderTargetBitmap _strokeBitmap;
    // The picture of the finished stroke pieces, kept for the next stroke: a new one for each stroke was a monitor-sized allocation
    // (33 MB at 4K) when the pen touches down
    private RenderTargetBitmap _strokeBitmapKept;
    private Polyline _strokePiece;
    private Brush _strokeBrush;
    // The shortest distance between two points of a stroke (device independent pixels), see AddStrokePoint
    private const double MinStrokeStep = 1.5;
    private Point _start;
    private Shape _drawing;
    private Tool _drawingTool;
    private TextBox _editing;

    // The select tool: the drawing which is selected, and where the mouse was while it is moved
    private UIElement _selected;
    private bool _moving;
    private Point _moveLast;
    private Point _moveFrom;

    // The bar is a window of its own: it can be on another monitor (the presenter's screen) and it is in no capture or screen share
    private Window _barWindow;
    // Where the bar is now (pixels), kept when it moves or changes its size: the mouse is checked against it every frame
    private NativeRect _barRect = NativeRect.Empty;
    private SeeThroughWindow _barSeeThrough;
    // Where the bar was (top left in pixels), also for the next time GreenBoard opens
    // Where the bar is, from the setting BarLocation when it was moved there
    private static NativePoint? _barLocation = ParseBarLocation(IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.BarLocation);

    // The laser pointer: a red dot instead of the mouse cursor, while drawing and in the pointer mode
    private readonly Ellipse _laser;
    private bool _laserOn;

    // While drawing, a dot in the colour and thickness replaces the mouse cursor
    private bool _hideCursor;

    // A key which closes GreenBoard or switches to the pointer acts on its release, see OnKeyUp
    private Key _pendingKey = Key.None;
    private Action _pendingAction;

    private GreenBoardWindow(NativeRect monitorBounds)
    {
        _monitorBounds = monitorBounds;
        // Before the window is created: WPF draws it with the graphics card, nothing goes through the CPU
        _hardware = HardwareRendering.Use();

        Title = _texts.Title;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = false;
        ShowInTaskbar = false;
        Topmost = true;
        Background = Brushes.Transparent;
        WindowStartupLocation = WindowStartupLocation.Manual;
        // The real place is set in pixels when the window has its handle, see PlaceWindow
        Left = monitorBounds.X;
        Top = monitorBounds.Y;
        Width = 100;
        Height = 100;

        _selectionBox = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromRgb(0x60, 0x90, 0xFF)),
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            Visibility = Visibility.Collapsed
        };
        _pointerLayer.Children.Add(_selectionBox);
        _tip = new Ellipse { Visibility = Visibility.Collapsed };
        _pointerLayer.Children.Add(_tip);
        _laser = new Ellipse
        {
            Width = 26,
            Height = 26,
            Visibility = Visibility.Collapsed,
            Fill = new RadialGradientBrush
            {
                GradientStops =
                {
                    new GradientStop(Color.FromRgb(0xFF, 0xF0, 0xF0), 0),
                    new GradientStop(Color.FromRgb(0xFF, 0x30, 0x30), 0.25),
                    new GradientStop(Color.FromArgb(0xC0, 0xE5, 0x1C, 0x23), 0.5),
                    new GradientStop(Color.FromArgb(0x00, 0xE5, 0x1C, 0x23), 1)
                }
            }
        };
        _pointerLayer.Children.Add(_laser);

        _toolbar = CreateToolbar();
        _help = new KeyHelpView
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed
        };
        RegisterKeys();
        _hint = new TextBlock
        {
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromArgb(0xC0, 0x20, 0x20, 0x20)),
            Padding = new Thickness(12, 6, 12, 6),
            FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 40, 0, 0),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        AutomationProperties.SetLiveSetting(_hint, AutomationLiveSetting.Polite);
        _hintTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _hintTimer.Tick += (_, _) =>
        {
            _hintTimer.Stop();
            _hint.Visibility = Visibility.Collapsed;
        };

        _cardBackground = new Border { Background = Brushes.Black, Child = _cardImage, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        AutomationProperties.SetName(_cardImage, WithKeys(_texts.CaptureCardKeys, GreenBoardKeys.Camera));
        _surface.Children.Add(_cardBackground);
        _surface.Children.Add(_board);
        _spotBrush = new RadialGradientBrush
        {
            MappingMode = BrushMappingMode.Absolute,
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0),
                new GradientStop(Color.FromArgb(0x00, 0, 0, 0), 0.82),
                new GradientStop(Color.FromArgb(0xB4, 0, 0, 0), 1)
            }
        };
        _spotlight = new Rectangle { Fill = _spotBrush, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        _snapper = new ElementSnapper(() => new WindowInteropHelper(this).Handle);
        _clock.HorizontalAlignment = HorizontalAlignment.Right;
        _clock.VerticalAlignment = VerticalAlignment.Top;
        _clock.Margin = new Thickness(0, 24, 24, 0);
        _clock.Visibility = Visibility.Collapsed;
        _clock.RenderTransform = _clockOffset;
        _clock.Cursor = Cursors.SizeAll;
        AutomationProperties.SetName(_clock, WithKeys(_texts.ClockKeys, GreenBoardKeys.Clock));
        AutomationProperties.SetLiveSetting(_clock, AutomationLiveSetting.Off);
        _clock.MouseLeftButtonDown += (_, e) =>
        {
            _movingClock = true;
            _clockLast = e.GetPosition(_surface);
            _clock.CaptureMouse();
            e.Handled = true;
        };
        _clock.MouseMove += (_, e) =>
        {
            if (!_movingClock)
            {
                return;
            }
            var position = e.GetPosition(_surface);
            _clockOffset.X += position.X - _clockLast.X;
            _clockOffset.Y += position.Y - _clockLast.Y;
            _clockLast = position;
            e.Handled = true;
        };
        _clock.MouseLeftButtonUp += (_, e) =>
        {
            if (_movingClock)
            {
                _movingClock = false;
                _clock.ReleaseMouseCapture();
                e.Handled = true;
            }
        };
        _stage.Children.Add(_frozen);
        _stage.Children.Add(_ink);
        _stage.Children.Add(_animationLayer);
        _stage.Children.Add(_drawingLayer);
        _snapFrame.Stroke = new SolidColorBrush(Color.FromRgb(0x2E, 0xA0, 0x43));
        _snapLayer.Children.Add(_snapFrame);
        _stage.Children.Add(_snapLayer);
        _stage.RenderTransform = _zoomTransform;
        _surface.Children.Add(_stage);
        _surface.Children.Add(_spotlight);
        _surface.Children.Add(_spotElement);
        _surface.Children.Add(_pointerLayer);
        _clock.LayoutTransform = _clockScale;
        _breakCover.Child = new Grid { Children = { _breakTitle, _breakAnimation } };
        _surface.Children.Add(_breakCover);
        // Above the break cover: fireworks at the end of a break
        _surface.Children.Add(_quickLayer);
        _surface.Children.Add(_clock);
        CreatePresenterWindow();
        ShowNoticeTheFirstTime();
        Content = _surface;

        _surface.MouseLeftButtonDown += OnMouseDown;
        _surface.MouseMove += OnMouseMove;
        _surface.StylusMove += OnStylusMove;
        _surface.MouseLeftButtonUp += OnMouseUp;
        _surface.MouseRightButtonUp += OnRightClick;
        _surface.MouseWheel += (_, e) => OnWheel(e.Delta > 0 ? 1 : -1);
        _surface.MouseLeave += (_, _) =>
        {
            _tip.Visibility = Visibility.Collapsed;
            HideSnap();
        };
        PreviewKeyDown += OnKey;
        // A .json or .lottie file dropped onto the board is placed where it was dropped
        AllowDrop = true;
        Drop += OnDropAnimation;
        PreviewKeyUp += OnKeyUp;
        Loaded += (_, _) => ShowBar();
        // The release goes elsewhere now, no reason to wait for it
        Deactivated += (_, _) =>
        {
            RunPendingKey(_pendingKey);
            HideBreakWhenLeft();
        };
        // The DPI of the monitor is known once the window is there
        Loaded += (_, _) => UpdateInkCache();
        UpdateToolbar();
    }

    /// <summary>
    /// The hotkey: open GreenBoard on the monitor under the mouse, or switch between drawing and the pointer when it is open.
    /// On the UI thread.
    /// </summary>
    public static void OpenOrSwitchMode()
    {
        if (_current != null)
        {
            if (_current._breakHidden)
            {
                _current.ShowHiddenBreak();
                return;
            }
            _current.SetPointer(!_current._pointer);
            return;
        }

        var cursor = User32Api.GetCursorLocation();
        var displays = DisplayInfo.AllDisplayInfos;
        var display = displays.FirstOrDefault(d => d.Bounds.Contains(cursor)) ?? displays.FirstOrDefault();
        if (display == null)
        {
            return;
        }
        var active = WindowHelper.GetActiveWindow();
        _current = new GreenBoardWindow(display.Bounds);
        _current._activeWindow = active?.Handle ?? IntPtr.Zero;
        _current.Show();
        _current.Activate();
        _current.ShowHint(_current.WithKeys(_current._texts.DrawHintKeys, GreenBoardKeys.Pointer));
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        // In every capture and screen share: the audience has to see the drawings
        _seeThrough = SeeThroughWindow.Apply(this, excludeFromCapture: false);
        // Chromium based browsers treat a window as hidden while an opaque window covers it, and then stop showing their video.
        // GreenBoard covers the whole monitor and takes the focus, so the video under it went black. Chromium doesn't count
        // tool windows as covering (gfx::IsWindowVisibleAndFullyOpaque in ui/gfx/win/hwnd_util.cc), the capture window does the same.
        var handle = new WindowInteropHelper(this).Handle;
        var exStyle = (ExtendedWindowStyleFlags)User32Api.GetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE);
        User32Api.SetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE, new IntPtr((uint)(exStyle | ExtendedWindowStyleFlags.WS_EX_TOOLWINDOW)));
        HwndSource.FromHwnd(handle)?.AddHook(OnDisplayChange);
        PlaceWindow();
    }

    /// <summary>
    /// A monitor was connected or removed (WM_DISPLAYCHANGE)
    /// </summary>
    private IntPtr OnDisplayChange(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x007E)
        {
            _ = Dispatcher.BeginInvoke(new Action(UpdateMonitorButton));
        }
        return IntPtr.Zero;
    }

    /// <summary>
    /// The button for the next monitor only shows when there is one
    /// </summary>
    private void UpdateMonitorButton()
    {
        if (_monitorButton != null)
        {
            // Read now, not from the cached display list which may not have heard of the change yet
            _monitorButton.Visibility = User32Api.GetSystemMetrics(SystemMetric.SM_CMONITORS) > 1 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        // WPF resized the window for the new DPI, it has to cover the monitor again
        PlaceWindow();
        UpdateInkCache();
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        foreach (var player in _players.Values)
        {
            player.Dispose();
        }
        _players.Clear();
        foreach (var quick in _quickPlaying.Values)
        {
            quick.Player.Dispose();
        }
        _quickPlaying.Clear();
        _quickPanel?.Close();
        _breakPlayer?.Dispose();
        _breakPlayer = null;
        AnimationLibrary.Forget();
        CompositionTarget.Rendering -= FollowMouse;
        SystemCursor.Show();
        StopMagnifier();
        _presenterWindow?.Close();
        if (_recording != null)
        {
            // The video is kept, the window can't say where it went anymore
            var recording = _recording;
            _recording = null;
            _ = FinishRecordingAsync(recording, showResult: false);
        }
        foreach (var element in _followers.Keys.ToList())
        {
            StopFollowing(element);
        }
        _snapper.Dispose();
        _hintTimer.Stop();
        _clock.Stop();
        StopCard();
        _cardImage.Dispose();
        _seeThrough?.Dispose();
        _hardware.Dispose();
        if (_current == this)
        {
            _current = null;
        }
    }

    /// <summary>
    /// Cover the monitor, in pixels: the window has the DPI of that monitor (PerMonitorV2)
    /// </summary>
    private void PlaceWindow()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }
        User32Api.SetWindowPos(handle, IntPtr.Zero, _monitorBounds.X, _monitorBounds.Y, _monitorBounds.Width, _monitorBounds.Height,
            WindowPos.SWP_NOZORDER | WindowPos.SWP_NOACTIVATE);
    }

    private void MoveToNextMonitor()
    {
        var displays = DisplayInfo.AllDisplayInfos;
        if (displays.Length < 2)
        {
            return;
        }
        if (_magnifier != null)
        {
            // The magnifier belongs to the monitor
            EndZoom();
        }
        int index = Array.FindIndex(displays, d => d.Bounds.Equals(_monitorBounds));
        bool barAlong = IsBarOnMonitor(_monitorBounds);
        _monitorBounds = displays[(index + 1) % displays.Length].Bounds;
        PlaceWindow();
        if (barAlong)
        {
            PlaceBarOn(_monitorBounds);
        }
    }

    private void ShowNoticeTheFirstTime()
    {
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration == null || configuration.BetaNoticeShown)
        {
            return;
        }
        var text = new TextBlock { Foreground = Brushes.White, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        text.Inlines.Add(new Run(_texts.ExperimentalTitle + " ") { FontWeight = FontWeights.SemiBold });
        text.Inlines.Add(new Run(_texts.ExperimentalNotice));
        _notice = new Border
        {
            Child = text,
            MaxWidth = 560,
            Background = new SolidColorBrush(Color.FromArgb(0xE8, 0x20, 0x20, 0x20)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0x20)),
            BorderThickness = new Thickness(0, 0, 0, 3),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(16, 10, 16, 10),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 90, 0, 0),
            IsHitTestVisible = false
        };
        AutomationProperties.SetName(_notice, _texts.ExperimentalTitle + " " + _texts.ExperimentalNotice);
        AutomationProperties.SetLiveSetting(_notice, AutomationLiveSetting.Polite);
        _surface.Children.Add(_notice);
    }

    /// <summary>
    /// The first click, key or button: the beta notice goes, and doesn't come again
    /// </summary>
    private void DismissNotice()
    {
        if (_notice == null)
        {
            return;
        }
        _surface.Children.Remove(_notice);
        _notice = null;
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.BetaNoticeShown = true;
            IniConfigRegistry.Get()?.Save();
        }
    }

    private void ShowBar()
    {
        _barWindow = new Window
        {
            Owner = this,
            Title = _texts.Title,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = false,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            Background = Brushes.Transparent,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.Manual,
            // Out of sight until it has its size, see ContentRendered
            Left = -32000,
            Top = -32000,
            Content = _toolbar
        };
        _barWindow.SourceInitialized += (_, _) =>
        {
            // Only for the presenter: Windows leaves it out of screen shares, recordings and captures
            _barSeeThrough = SeeThroughWindow.Apply(_barWindow, excludeFromCapture: true);
            var handle = new WindowInteropHelper(_barWindow).Handle;
            var exStyle = (ExtendedWindowStyleFlags)User32Api.GetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE);
            User32Api.SetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE, new IntPtr((uint)(exStyle | ExtendedWindowStyleFlags.WS_EX_TOOLWINDOW)));
        };
        _barWindow.ContentRendered += (_, _) =>
        {
            var location = _barLocation;
            if (location.HasValue && DisplayInfo.AllDisplayInfos.Any(display => Contains(display.Bounds, location.Value)))
            {
                MoveBarTo(location.Value);
            }
            else
            {
                PlaceBarOn(_monitorBounds);
            }
        };
        // A click on the bar makes it the active window, the keys still do the same
        _barWindow.PreviewKeyDown += OnKey;
        _barWindow.PreviewKeyUp += OnKeyUp;
        _barWindow.LocationChanged += (_, _) => _barRect = BarBounds();
        _barWindow.SizeChanged += (_, _) => _barRect = BarBounds();
        _barWindow.Closed += (_, _) => _barSeeThrough?.Dispose();
        _barWindow.Show();
    }

    private static bool Contains(NativeRect bounds, NativePoint point) =>
        point.X >= bounds.X && point.X < bounds.X + bounds.Width && point.Y >= bounds.Y && point.Y < bounds.Y + bounds.Height;

    private NativeRect BarBounds()
    {
        var handle = _barWindow == null ? IntPtr.Zero : new WindowInteropHelper(_barWindow).Handle;
        return handle == IntPtr.Zero ? NativeRect.Empty : InteropWindowFactory.CreateFor(handle).GetInfo(true).Bounds;
    }

    private bool IsBarOnMonitor(NativeRect monitor)
    {
        var bar = BarBounds();
        return !bar.IsEmpty && Contains(monitor, new NativePoint(bar.X + bar.Width / 2, bar.Y + bar.Height / 2));
    }

    private void MoveBarTo(NativePoint location)
    {
        var handle = _barWindow == null ? IntPtr.Zero : new WindowInteropHelper(_barWindow).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }
        User32Api.SetWindowPos(handle, IntPtr.Zero, location.X, location.Y, 0, 0, WindowPos.SWP_NOSIZE | WindowPos.SWP_NOZORDER | WindowPos.SWP_NOACTIVATE);
        var bar = BarBounds();
        _barLocation = new NativePoint(bar.X, bar.Y);
    }

    /// <summary>
    /// The bar at the place of its layout on the monitor: a row at the bottom in the middle, a column at the left edge in the
    /// middle, a block in the bottom left corner. Remembered when you moved it there (Shift+M), like a drag.
    /// </summary>
    private void PlaceBarOn(NativeRect monitor, bool remember = false)
    {
        void Place()
        {
            var bar = BarBounds();
            if (bar.IsEmpty)
            {
                return;
            }
            MoveBarTo(BarPlace(_barLayout, monitor, bar.Width, bar.Height));
            if (remember)
            {
                RememberBarLocation();
            }
        }
        Place();
        // On a monitor with another DPI the bar gets another size, place it again with that
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Place));
    }

    /// <summary>
    /// The top left corner of a bar of the size in its layout's place on the monitor, a margin from the edges
    /// </summary>
    internal static NativePoint BarPlace(GreenBoardBarLayout layout, NativeRect monitor, int width, int height)
    {
        const int margin = 12;
        int left = monitor.X + margin;
        int bottom = monitor.Y + Math.Max(0, monitor.Height - height - margin);
        return layout switch
        {
            GreenBoardBarLayout.Column => new NativePoint(left, monitor.Y + Math.Max(0, (monitor.Height - height) / 2)),
            GreenBoardBarLayout.Block => new NativePoint(left, bottom),
            _ => new NativePoint(monitor.X + Math.Max(0, (monitor.Width - width) / 2), bottom)
        };
    }

    /// <summary>
    /// The place you moved the bar to stays, also for the next time (setting BarLocation)
    /// </summary>
    private void RememberBarLocation()
    {
        var bar = BarBounds();
        if (bar.IsEmpty)
        {
            return;
        }
        _barLocation = new NativePoint(bar.X, bar.Y);
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.BarLocation = FormattableString.Invariant($"{bar.X},{bar.Y}");
        }
    }

    internal static NativePoint? ParseBarLocation(string value)
    {
        var parts = (value ?? string.Empty).Split(',');
        return parts.Length == 2
               && int.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int x)
               && int.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int y)
            ? new NativePoint(x, y)
            : null;
    }

    /// <summary>
    /// After a change of the layout the bar has another size: all of it stays on the monitor it is on
    /// </summary>
    private void KeepBarOnItsMonitor()
    {
        var bar = BarBounds();
        if (bar.IsEmpty)
        {
            return;
        }
        var corner = new NativePoint(bar.X, bar.Y);
        var monitor = DisplayInfo.AllDisplayInfos.Select(display => display.Bounds).FirstOrDefault(bounds => Contains(bounds, corner));
        if (monitor.IsEmpty)
        {
            return;
        }
        int x = Math.Max(monitor.X, Math.Min(bar.X, monitor.X + monitor.Width - bar.Width));
        int y = Math.Max(monitor.Y, Math.Min(bar.Y, monitor.Y + monitor.Height - bar.Height));
        MoveBarTo(new NativePoint(x, y));
    }

    /// <summary>
    /// The bar to the next monitor, e.g. the presenter's screen where the audience doesn't see it
    /// </summary>
    private void MoveBarToNextMonitor()
    {
        var displays = DisplayInfo.AllDisplayInfos;
        if (displays.Length < 2 || _barWindow == null)
        {
            return;
        }
        int index = Array.FindIndex(displays, display => IsBarOnMonitor(display.Bounds));
        PlaceBarOn(displays[(index + 1) % displays.Length].Bounds, remember: true);
    }

    /// <summary>
    /// In the pointer mode the bar would cover the applications on the monitor, on another monitor it stays
    /// </summary>
    private void UpdateBarVisibility()
    {
        if (_barWindow == null)
        {
            return;
        }
        if (!_pointer || !IsBarOnMonitor(_monitorBounds))
        {
            _barWindow.Show();
        }
        else
        {
            _barWindow.Hide();
        }
    }

    /// <summary>
    /// Pointer: the clicks go to the applications below, the keys too (the window doesn't take the focus).
    /// Drawing: the window takes the mouse and the keys again.
    /// </summary>
    private void SetPointer(bool pointer)
    {
        DismissNotice();
        if (_pointer == pointer || _seeThrough == null)
        {
            return;
        }
        if (pointer && HasBackground)
        {
            ShowHint(_texts.BackgroundNoPointer);
            return;
        }
        if (pointer)
        {
            // The clicks would go to the applications under a picture of them
            Unfreeze();
        }
        else
        {
            // Drawing again: the application used in the pointer mode is the one W mirrors
            RememberActiveWindow();
        }
        CommitText();
        Select(null);
        _pointer = pointer;
        _tip.Visibility = Visibility.Collapsed;
        // The frame shows what a click would snap to, the clicks go to the application now
        HideSnap();
        UpdateCursor();
        _seeThrough.TakesNoFocus = pointer;
        _seeThrough.IsClickThrough = pointer;
        UpdateToolbar();
        UpdateBarVisibility();
        _help.Visibility = Visibility.Collapsed;
        UpdateFollowing();
        if (pointer)
        {
            string hotkey = GreenBoardRecipes.GetHotkey();
            ShowHint(string.Format(_texts.PointerHint, hotkey));
        }
        else
        {
            // The applications got clicks meanwhile: their elements are read again
            _snapper.Forget();
            Activate();
            ShowHint(WithKeys(_texts.DrawHintKeys, GreenBoardKeys.Pointer));
        }
    }

    /// <summary>
    /// The spotlight follows the mouse every frame, also over the applications below (pointer mode)
    /// </summary>
    private void UpdateFollowing()
    {
        bool follow = _spotlightOn || _spotElementOn || _laserOn || _magnifier != null;
        if (follow == _following)
        {
            return;
        }
        _following = follow;
        if (follow)
        {
            CompositionTarget.Rendering += FollowMouse;
        }
        else
        {
            CompositionTarget.Rendering -= FollowMouse;
        }
    }

    private void FollowMouse(object sender, EventArgs e)
    {
        var cursor = User32Api.GetCursorLocation();
        bool onMonitor = _monitorBounds.Contains(cursor) && PresentationSource.FromVisual(this) != null;
        // The laser replaces the cursor: over the applications below (pointer mode) only Windows can hide it, on the bar it shows
        bool overBar = _barWindow?.IsVisible == true && Contains(_barRect, cursor);
        if (_laserOn && _pointer && onMonitor && !overBar)
        {
            SystemCursor.Hide();
        }
        else
        {
            SystemCursor.Show();
        }
        _laser.Visibility = _laserOn && onMonitor && !overBar ? Visibility.Visible : Visibility.Collapsed;
        if (!onMonitor)
        {
            if (_magnifier != null && !_zoomHeld && _keyConfiguration?.ZoomMonitorWithMouse != false)
            {
                ZoomElsewhere(cursor);
            }
            return;
        }
        var position = PointFromScreen(new Point(cursor.X, cursor.Y));
        ZoomHere();
        if (_magnifier != null)
        {
            // The live zoom follows the mouse also over the applications (pointer mode), not while a stroke is drawn
            // It paints on its own thread, one picture per frame of the screen
            if (!_zoomHeld && position != _followedAt && Mouse.LeftButton != MouseButtonState.Pressed)
            {
                FollowZoom(position);
            }
        }
        if (_laserOn)
        {
            Canvas.SetLeft(_laser, position.X - _laser.Width / 2);
            Canvas.SetTop(_laser, position.Y - _laser.Height / 2);
        }
        if (_spotlightOn)
        {
            _spotBrush.Center = position;
            _spotBrush.GradientOrigin = position;
        }
        if (_spotElementOn)
        {
            FollowElement(cursor);
        }
    }

    /// <summary>
    /// The element spotlight darkens everything but the button, field or text under the mouse, without it the circle
    /// </summary>
    private void FollowElement(NativePoint cursor)
    {
        // The UIA tree is read in the background, the hole is moved at most every 80 ms
        var now = DateTime.UtcNow;
        if (now - _spotElementChecked < TimeSpan.FromMilliseconds(80))
        {
            return;
        }
        _spotElementChecked = now;
        // While zoomed the elements aren't where the applications are: the circle
        var bounds = _zoom > 1 || HasBackground ? null : _snapper.BoundsAt(cursor, 0);
        if (bounds is not { } element)
        {
            _spotElement.Visibility = Visibility.Collapsed;
            _spotlight.Visibility = Visibility.Visible;
            var position = PointFromScreen(new Point(cursor.X, cursor.Y));
            _spotBrush.Center = position;
            _spotBrush.GradientOrigin = position;
            return;
        }
        var topLeft = _surface.PointFromScreen(new Point(element.Left, element.Top));
        var bottomRight = _surface.PointFromScreen(new Point(element.Right, element.Bottom));
        var hole = new Rect(topLeft, bottomRight);
        hole.Inflate(8, 8);
        var all = new Rect(0, 0, _surface.ActualWidth, _surface.ActualHeight);
        _spotElement.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(hole, 6, 6));
        _spotElement.Visibility = Visibility.Visible;
        _spotlight.Visibility = Visibility.Collapsed;
    }

    private void ToggleElementSpotlight()
    {
        _spotElementOn = !_spotElementOn;
        if (_spotElementOn)
        {
            // One spotlight at a time: the element spotlight falls back to the circle where there is no element
            _spotlightOn = false;
            UpdateSpotlightSize();
            _spotElementChecked = DateTime.MinValue;
        }
        else
        {
            _spotElement.Visibility = Visibility.Collapsed;
            _spotlight.Visibility = Visibility.Collapsed;
        }
        UpdateFollowing();
        UpdateToolbar();
        if (_spotElementOn)
        {
            ShowHint(WithKeys(_texts.SpotlightElementHintKeys, GreenBoardKeys.SpotlightElement));
        }
    }

    private void ToggleLaser()
    {
        _laserOn = !_laserOn;
        if (!_laserOn)
        {
            _laser.Visibility = Visibility.Collapsed;
            SystemCursor.Show();
        }
        UpdateFollowing();
        UpdateCursor();
        UpdateToolbar();
        ShowHint(_laserOn ? WithKeys(_texts.LaserHintKeys, GreenBoardKeys.Laser) : _texts.LaserOffHint);
    }

    private void ToggleSpotlight()
    {
        _spotlightOn = !_spotlightOn;
        if (_spotElementOn)
        {
            _spotElementOn = false;
            _spotElement.Visibility = Visibility.Collapsed;
        }
        UpdateSpotlightSize();
        _spotlight.Visibility = _spotlightOn ? Visibility.Visible : Visibility.Collapsed;
        UpdateFollowing();
        UpdateToolbar();
        if (_spotlightOn)
        {
            ShowHint(WithKeys(_texts.SpotlightHintKeys, GreenBoardKeys.Spotlight, GreenBoardKeys.WheelSpotlight));
        }
    }

    /// <summary>
    /// The soft edge is the last part of the gradient: clear to 82 percent of its radius, then darker
    /// </summary>
    private void UpdateSpotlightSize()
    {
        _spotBrush.RadiusX = _spotRadius / 0.82;
        _spotBrush.RadiusY = _spotRadius / 0.82;
    }

    /// <summary>
    /// Show the clock after a choice in its settings, which close
    /// </summary>
    private void StartClock(Action start)
    {
        start?.Invoke();
        SetBreak(_breakMode);
        _clock.Visibility = Visibility.Visible;
        _clockPopup.IsOpen = false;
        UpdateToolbar();
        Activate();
    }

    /// <summary>
    /// The break: the monitor covered and the clock three times as large in the middle, Esc ends it. Without: the clock in its corner.
    /// </summary>
    private void SetBreak(bool onBreak)
    {
        _onBreak = onBreak;
        _breakTitle.Text = _texts.ClockBreakTitle;
        _breakCover.Visibility = onBreak ? Visibility.Visible : Visibility.Collapsed;
        _clockScale.ScaleX = _clockScale.ScaleY = onBreak ? 3 : 1;
        _clock.HorizontalAlignment = onBreak ? HorizontalAlignment.Center : HorizontalAlignment.Right;
        _clock.VerticalAlignment = onBreak ? VerticalAlignment.Center : VerticalAlignment.Top;
        _clock.Margin = onBreak ? new Thickness(0) : new Thickness(0, 24, 24, 0);
        _clockOffset.X = 0;
        _clockOffset.Y = 0;
        UpdateBreakAnimation(onBreak);
    }

    /// <summary>
    /// The animation of the break (setting BreakAnimation) below the clock, at a third of the monitor's height
    /// </summary>
    private void UpdateBreakAnimation(bool onBreak)
    {
        _breakPlayer?.Dispose();
        _breakPlayer = null;
        _breakAnimation.Visibility = Visibility.Collapsed;
        if (!onBreak || _keyConfiguration?.Animations != true || !LottieRuntime.IsDownloaded)
        {
            return;
        }
        var animation = AnimationLibrary.ForBreak(_keyConfiguration.BreakAnimation, _texts.AnimationsOwnCategory);
        if (animation == null)
        {
            return;
        }
        double height = Math.Max(120, _surface.ActualHeight / 3);
        _breakAnimation.Height = height;
        _breakAnimation.Width = height * animation.Size.Width / animation.Size.Height;
        _breakPlayer = new LottiePlayer(animation, _breakAnimation);
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        _breakAnimation.Source = _breakPlayer.Resize((int)Math.Round(Math.Max(_breakAnimation.Width, height) * scale));
        _breakAnimation.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// A break until the next full or half hour, in one key
    /// </summary>
    /// <summary>
    /// A break: for the minutes of the settings (like ZoomIt), without them until the next full or half hour
    /// </summary>
    private void StartBreak()
    {
        CommitText();
        int minutes = _keyConfiguration?.BreakMinutes ?? 0;
        if (minutes > 0)
        {
            _clock.CountDownFor(TimeSpan.FromMinutes(minutes), _texts.ClockForCaption);
        }
        else
        {
            var mark = ClockWidget.NextHalfHours(DateTime.Now, 1).First();
            string time = mark.ToString("t", System.Globalization.CultureInfo.CurrentCulture);
            _clock.CountDownTo(mark, string.Format(_texts.ClockUntilCaption, time));
        }
        SetBreak(true);
        _clock.Visibility = Visibility.Visible;
        _clockPopup?.SetCurrentValue(Popup.IsOpenProperty, false);
        UpdateToolbar();
    }

    /// <summary>
    /// A minute more (1) or less (-1) for the break, like ZoomIt's arrows and Ctrl+wheel
    /// </summary>
    private void ChangeBreak(int step)
    {
        if (_onBreak)
        {
            _clock.AddTime(TimeSpan.FromMinutes(step));
        }
    }

    /// <summary>
    /// ZoomIt's Alt+Tab on a break (setting BreakHidesWhenLeft): the break hides and goes on, the hotkey shows it again
    /// </summary>
    private void HideBreakWhenLeft()
    {
        if (!_onBreak || _pointer || _breakHidden || _keyConfiguration?.BreakHidesWhenLeft != true || !IsVisible)
        {
            return;
        }
        _breakHidden = true;
        _barWindow?.Hide();
        Hide();
    }

    private void ShowHiddenBreak()
    {
        _breakHidden = false;
        Show();
        Activate();
        UpdateBarVisibility();
    }

    private void EndBreak()
    {
        SetBreak(false);
        _clock.Visibility = Visibility.Collapsed;
        UpdateToolbar();
    }

    /// <summary>
    /// The clock and timer settings above their button
    /// </summary>
    private void OpenClockSettings()
    {
        CommitText();
        if (_clockPopup == null)
        {
            _clockPopup = new Popup
            {
                PlacementTarget = _clockButton ?? (UIElement)_toolbar,
                Placement = PlacementMode.Top,
                StaysOpen = false,
                AllowsTransparency = true
            };
        }
        // The radio buttons have a foreground of their own (their style), the one of the popup doesn't reach them
        var clock = new RadioButton { Content = _texts.ClockCurrentTime, IsChecked = true, Margin = new Thickness(0, 2, 0, 2), Foreground = ThemeManager.Instance.ForegroundBrush };
        var until = new RadioButton { Content = _texts.ClockUntil, Margin = new Thickness(0, 2, 0, 2), Foreground = ThemeManager.Instance.ForegroundBrush };
        var duration = new RadioButton { Content = _texts.ClockFor, Margin = new Thickness(0, 2, 0, 2), Foreground = ThemeManager.Instance.ForegroundBrush };
        var input = new TextBox { Margin = new Thickness(0, 6, 0, 2), IsEnabled = false, MinWidth = 120 };
        var example = new TextBlock { Opacity = 0.7, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
        AutomationProperties.SetName(input, _texts.ClockTitle);
        void UpdateInput()
        {
            input.IsEnabled = clock.IsChecked != true;
            example.Text = until.IsChecked == true ? _texts.ClockUntilExample : duration.IsChecked == true ? _texts.ClockForExample : string.Empty;
            if (input.IsEnabled)
            {
                input.Focus();
                input.SelectAll();
            }
        }
        clock.Checked += (_, _) => UpdateInput();
        until.Checked += (_, _) => UpdateInput();
        duration.Checked += (_, _) => UpdateInput();
        // The usual: until the next full or half hour
        var marks = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        foreach (var mark in ClockWidget.NextHalfHours(DateTime.Now, 2))
        {
            string time = mark.ToString("t", System.Globalization.CultureInfo.CurrentCulture);
            var button = new Button { Content = "→ " + time, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(10, 2, 10, 2), MinWidth = 0, FontSize = 14 };
            AutomationProperties.SetName(button, string.Format(_texts.ClockUntilCaption, time));
            button.Click += (_, _) => StartClock(() => _clock.CountDownTo(mark, string.Format(_texts.ClockUntilCaption, time)));
            marks.Children.Add(button);
        }
        // One click starts a countdown of that many minutes
        var presets = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        foreach (int minutes in new[] { 5, 10, 15, 20, 30, 45, 60 })
        {
            var preset = new Button { Content = string.Format(_texts.ClockMinutes, minutes), Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(6, 1, 6, 1), MinWidth = 0 };
            preset.Click += (_, _) => StartClock(() => _clock.CountDownFor(TimeSpan.FromMinutes(minutes), _texts.ClockForCaption));
            presets.Children.Add(preset);
        }
        // A running countdown gets more time
        var add = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        foreach (int minutes in new[] { -5, 5, 10 })
        {
            var more = new Button { Content = (minutes > 0 ? "+" : "−") + string.Format(_texts.ClockMinutes, Math.Abs(minutes)), Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(6, 1, 6, 1), MinWidth = 0 };
            more.Click += (_, _) => StartClock(() => _clock.AddTime(TimeSpan.FromMinutes(minutes)));
            add.Children.Add(more);
        }
        var breakMode = new CheckBox { Content = _texts.ClockBreak, IsChecked = _breakMode, Margin = new Thickness(0, 2, 0, 8), Foreground = ThemeManager.Instance.ForegroundBrush };
        breakMode.Checked += (_, _) => _breakMode = true;
        breakMode.Unchecked += (_, _) => _breakMode = false;
        var show = new Button { Content = _texts.ClockShow, IsDefault = true, Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(12, 2, 12, 2) };
        var hide = new Button { Content = _texts.ClockHide, Padding = new Thickness(12, 2, 12, 2), IsEnabled = _clock.Visibility == Visibility.Visible };
        void Apply()
        {
            if (until.IsChecked == true)
            {
                if (!ClockWidget.TryParseTimeOfDay(input.Text, DateTime.Now, out var end))
                {
                    example.Text = _texts.ClockUntilExample;
                    input.Focus();
                    return;
                }
                _clock.CountDownTo(end, string.Format(_texts.ClockUntilCaption, end.ToString("t", System.Globalization.CultureInfo.CurrentCulture)));
            }
            else if (duration.IsChecked == true)
            {
                if (!ClockWidget.TryParseDuration(input.Text, out var time))
                {
                    example.Text = _texts.ClockForExample;
                    input.Focus();
                    return;
                }
                _clock.CountDownFor(time, _texts.ClockForCaption);
            }
            else
            {
                _clock.ShowClock();
            }
            StartClock(null);
        }
        show.Click += (_, _) => Apply();
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                Apply();
                e.Handled = true;
            }
        };
        hide.Click += (_, _) =>
        {
            SetBreak(false);
            _clock.Visibility = Visibility.Collapsed;
            _clockPopup.IsOpen = false;
            UpdateToolbar();
            Activate();
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        buttons.Children.Add(show);
        buttons.Children.Add(hide);
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = _texts.ClockTitle, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 0, 0, 6) });
        content.Children.Add(breakMode);
        if (_clock.IsCountingDown && _clock.Visibility == Visibility.Visible)
        {
            content.Children.Add(new TextBlock { Text = _texts.ClockAdd, Margin = new Thickness(0, 0, 0, 2) });
            content.Children.Add(add);
        }
        content.Children.Add(new TextBlock { Text = _texts.ClockUntilNext, Margin = new Thickness(0, 0, 0, 2) });
        content.Children.Add(marks);
        content.Children.Add(new TextBlock { Text = _texts.ClockPresets, Margin = new Thickness(0, 0, 0, 2) });
        content.Children.Add(presets);
        content.Children.Add(clock);
        content.Children.Add(until);
        content.Children.Add(duration);
        content.Children.Add(input);
        content.Children.Add(example);
        content.Children.Add(buttons);
        _clockPopup.Child = new Border
        {
            Width = 260,
            CornerRadius = new CornerRadius(6),
            // Popups keep Greenshot's theme (ThemeScope), their background too
            Background = ThemeManager.Instance.BackgroundBrush,
            BorderBrush = ThemeManager.Instance.BorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12),
            Child = content
        };
        // The texts in the colour of the theme too, not black on a dark background
        TextElement.SetForeground(_clockPopup.Child, ThemeManager.Instance.ForegroundBrush);
        _clockPopup.IsOpen = true;
        show.Focus();
    }

    private void ShowHint(string text)
    {
        _hint.Text = text;
        _hint.Visibility = Visibility.Visible;
        PlacePresenterWindow();
        _hintTimer.Stop();
        _hintTimer.Start();
    }

    private Color CurrentColor => _colorIndex < Palette.Length ? Palette[_colorIndex].Color : _customColor ?? Palette[0].Color;

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        DismissNotice();
        if (_pointer)
        {
            return;
        }
        if (_onBreak)
        {
            EndBreak();
            e.Handled = true;
            return;
        }
        if (_regionDesignation != null)
        {
            _regionStart = e.GetPosition(_pointerLayer);
            _regionBox = new Rectangle { Stroke = Brushes.White, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, Fill = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)) };
            UpdateRegionBox(_regionStart);
            _pointerLayer.Children.Add(_regionBox);
            _surface.CaptureMouse();
            e.Handled = true;
            return;
        }
        if (_zoomed && !_zoomHeld && _keyConfiguration?.ZoomFollowsUntilClick == true)
        {
            // ZoomIt: the click stops the view, the next one draws; a right click lets it follow again
            _zoomHeld = true;
            e.Handled = true;
            return;
        }
        if (_drawingsHidden)
        {
            // Drawing shows the drawings again
            ToggleDrawings();
        }
        CommitText();
        _help.Visibility = Visibility.Collapsed;
        _start = e.GetPosition(_ink);
        if (_tool == Tool.Select)
        {
            Select(FindDrawnAt(_start));
            if (_selected != null)
            {
                _moving = true;
                _moveLast = _start;
                var offset = Offset(_selected);
                _moveFrom = new Point(offset.X, offset.Y);
                _surface.CaptureMouse();
            }
            e.Handled = true;
            return;
        }
        var brush = new SolidColorBrush(CurrentColor);
        _drawingTool = ShapeOfPen();
        _snapAtDown = SnapsToElements(_drawingTool) && SnapAllowed ? _snapRect : null;
        switch (_drawingTool)
        {
            case Tool.Step:
                PlaceStep(_snapAtDown, _start);
                e.Handled = true;
                return;
            case Tool.Blur:
                var blurred = BlurredFrozen();
                if (blurred == null)
                {
                    // Live: the blur needs the frozen picture, the next stroke blurs
                    _ = FreezeForBlurAsync();
                    e.Handled = true;
                    return;
                }
                var blurStroke = new Polyline
                {
                    Stroke = blurred,
                    StrokeThickness = BlurThickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                blurStroke.Points.Add(_start);
                blurStroke.Points.Add(_start);
                _drawing = blurStroke;
                break;
            case Tool.Redact:
                _drawing = new Rectangle { Fill = RedactBrush };
                break;
            case Tool.Pen:
            case Tool.Highlighter:
                bool highlighter = _drawingTool == Tool.Highlighter;
                var polyline = new Polyline
                {
                    Stroke = highlighter ? new SolidColorBrush(Color.FromArgb(0x70, CurrentColor.R, CurrentColor.G, CurrentColor.B)) : brush,
                    StrokeThickness = highlighter ? _thickness * 4 : _thickness,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                };
                polyline.Points.Add(_start);
                polyline.Points.Add(_start);
                _drawing = polyline;
                break;
            case Tool.Line:
                _drawing = new Line { X1 = _start.X, Y1 = _start.Y, X2 = _start.X, Y2 = _start.Y, Stroke = brush, StrokeThickness = _thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                break;
            case Tool.Arrow:
                _drawing = new Path { Stroke = brush, Fill = brush, StrokeThickness = _thickness, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round };
                break;
            case Tool.Rectangle:
                _drawing = new Rectangle { Stroke = brush, StrokeThickness = _thickness };
                break;
            case Tool.Ellipse:
                _drawing = new Ellipse { Stroke = brush, StrokeThickness = _thickness };
                break;
            case Tool.Text:
                StartText(_start);
                e.Handled = true;
                return;
            case Tool.Emoji:
                PlaceEmoji(_start);
                e.Handled = true;
                return;
            case Tool.Stamp:
                PlaceStamp(_start);
                e.Handled = true;
                return;
            case Tool.Animation:
                PlaceAnimation(_animationKey, _start);
                e.Handled = true;
                return;
        }
        if (_drawing is Polyline stroke)
        {
            StartStroke(stroke);
        }
        else
        {
            _drawingLayer.Children.Add(_drawing);
        }
        UpdateDrawing(_start);
        _surface.CaptureMouse();
        e.Handled = true;
    }

    private double BlurThickness => Math.Max(16, _thickness * 6);

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// The blur pen paints with the frozen picture, blurred: a brush which lays it over the stage, so a stroke shows the part
    /// under it. GreenBoard only sees its own pixels, so the blur works on the frozen picture (L, zoom), not on the live monitor.
    /// </summary>
    /// <returns>null while the monitor is live</returns>
    private Brush BlurredFrozen()
    {
        if (!_frozenOn || _frozen.Source is not BitmapSource source)
        {
            return null;
        }
        if (!ReferenceEquals(_blurredFor, source))
        {
            int width = source.PixelWidth;
            int height = source.PixelHeight;
            var image = new Image
            {
                Source = source,
                Stretch = Stretch.Fill,
                Width = width,
                Height = height,
                Effect = new BlurEffect { Radius = BlurRadius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality }
            };
            image.Measure(new Size(width, height));
            image.Arrange(new Rect(0, 0, width, height));
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(image);
            bitmap.Freeze();
            _blurred = new ImageBrush(bitmap) { ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
            _blurredFor = source;
        }
        // In the coordinates of the drawings, which are those of the stage
        _blurred.Viewport = new Rect(0, 0, _stage.ActualWidth, _stage.ActualHeight);
        return _blurred;
    }

    /// <summary>
    /// The blur pen on the live monitor: freeze it first, like L
    /// </summary>
    private async Task FreezeForBlurAsync()
    {
        if (await FreezeScreenAsync())
        {
            _frozenByKey = true;
            ShowHint(WithKeys(_texts.BlurFrozenHintKeys, GreenBoardKeys.Freeze));
        }
    }

    /// <summary>
    /// Like ZoomIt: with the pen (or highlighter) a held key draws a shape, Shift a line, Ctrl a rectangle, Tab an ellipse
    /// and Ctrl+Shift an arrow. The shapes keep their own buttons too.
    /// </summary>
    private Tool ShapeOfPen()
    {
        if (_tool != Tool.Pen && _tool != Tool.Highlighter)
        {
            return _tool;
        }
        // The keys held which say the most win: Ctrl+Shift (arrow) before Ctrl (rectangle)
        var shapes = new (string Id, Tool Tool)[]
        {
            (GreenBoardKeys.HoldArrow, Tool.Arrow), (GreenBoardKeys.HoldRectangle, Tool.Rectangle),
            (GreenBoardKeys.HoldLine, Tool.Line), (GreenBoardKeys.HoldEllipse, Tool.Ellipse)
        };
        var best = shapes
            .SelectMany(shape => Chords(shape.Id).Where(IsHeld).Select(chord => (shape.Tool, Weight: HeldWeight(chord))))
            .OrderByDescending(match => match.Weight)
            .FirstOrDefault();
        return best.Weight > 0 ? best.Tool : _tool;
    }

    /// <summary>
    /// The keys of the action now (key map)
    /// </summary>
    private IReadOnlyList<KeyMapChord> Chords(string actionId) => GreenBoardKeys.KeysOf(KeyActions, _keyConfiguration, actionId);

    /// <summary>
    /// Keys held while drawing (KeyMouse.Drag): its modifiers are held (others may be too, e.g. Alt against snapping) and its key
    /// </summary>
    private static bool IsHeld(KeyMapChord chord) =>
        chord.Mouse == KeyMouse.Drag && (chord.Key != Key.None || chord.Modifiers != ModifierKeys.None) &&
        (Keyboard.Modifiers & chord.Modifiers) == chord.Modifiers && (chord.Key == Key.None || Keyboard.IsKeyDown(chord.Key));

    private static int HeldWeight(KeyMapChord chord)
    {
        int weight = chord.Key == Key.None ? 0 : 1;
        for (int bits = (int)chord.Modifiers; bits != 0; bits &= bits - 1)
        {
            weight++;
        }
        return weight;
    }

    /// <summary>
    /// The wheel with exactly these modifiers is one of the action's keys
    /// </summary>
    private bool WheelIs(string actionId, ModifierKeys modifiers) =>
        Chords(actionId).Any(chord => chord.Mouse == KeyMouse.Wheel && chord.Modifiers == modifiers);

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (_regionBox != null)
        {
            UpdateRegionBox(e.GetPosition(_pointerLayer));
            return;
        }
        var position = e.GetPosition(_ink);
        UpdateTip(e.GetPosition(_pointerLayer));
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            // While drawing or moving the view stays, the strokes don't swim; ZoomIt's zoom stands still until a right click
            if (!_zoomHeld)
            {
                FollowZoom(e.GetPosition(_surface));
            }
            UpdateSnap(position, SnapsToElements(_tool));
            return;
        }
        if (_drawing is Polyline polyline)
        {
            // A pen (or touch) adds its points in OnStylusMove
            if (e.StylusDevice == null)
            {
                AddMousePoints(polyline, position);
            }
        }
        else if (_drawing != null)
        {
            // The tip of an arrow snaps to the part it points at
            UpdateSnap(position, _drawingTool == Tool.Arrow);
            UpdateDrawing(position);
        }
        else if (_moving && _selected != null)
        {
            var offset = Offset(_selected);
            offset.X += position.X - _moveLast.X;
            offset.Y += position.Y - _moveLast.Y;
            _moveLast = position;
            UpdateSelectionBox();
        }
    }

    /// <summary>
    /// Windows merges mouse moves while the program is busy: the points between the last two moves are added too,
    /// else a quick curve becomes a straight line
    /// </summary>
    private void AddMousePoints(Polyline polyline, Point position)
    {
        // Newest first, from this move back to the previous one, including this one
        int count = Mouse.GetIntermediatePoints(_ink, _mousePoints);
        if (count <= 0)
        {
            AddStrokePoint(polyline, position);
            return;
        }
        for (int i = count - 1; i >= 0; i--)
        {
            AddStrokePoint(polyline, _mousePoints[i]);
        }
    }

    /// <summary>
    /// A pen, highlighter or blur stroke while it is drawn: the stroke itself (with all points) only joins the drawings when it ends.
    /// Until then pieces of it are shown: each finished piece is painted once into a picture of the monitor, only the last piece (at
    /// most <see cref="StrokePiecePoints"/> points) is drawn again. Otherwise a long stroke is built and drawn completely again for
    /// every point and every frame of a live picture, and the frames stutter; a cache of all pieces would be built again from all of
    /// them for every new piece. While zoomed the pieces stay shapes, a picture would be blurred. The pieces are opaque in a layer
    /// with the transparency of the highlighter, so where they overlap it isn't darker, like in one stroke.
    /// </summary>
    private void StartStroke(Polyline stroke)
    {
        var brush = stroke.Stroke;
        double opacity = 1;
        if (brush is SolidColorBrush solid && solid.Color.A < 255)
        {
            opacity = solid.Color.A / 255.0;
            brush = new SolidColorBrush(Color.FromRgb(solid.Color.R, solid.Color.G, solid.Color.B));
        }
        _strokeBrush = brush;
        _strokeLayer = new Canvas { Opacity = opacity };
        var dpi = VisualTreeHelper.GetDpi(this);
        int width = (int)Math.Ceiling(_stage.ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Ceiling(_stage.ActualHeight * dpi.DpiScaleY);
        if (!_zoomed && width > 0 && height > 0)
        {
            if (_strokeBitmapKept != null && _strokeBitmapKept.PixelWidth == width && _strokeBitmapKept.PixelHeight == height
                && Math.Abs(_strokeBitmapKept.DpiX - dpi.PixelsPerInchX) < 0.01 && Math.Abs(_strokeBitmapKept.DpiY - dpi.PixelsPerInchY) < 0.01)
            {
                _strokeBitmapKept.Clear();
            }
            else
            {
                _strokeBitmapKept = new RenderTargetBitmap(width, height, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            }
            _strokeBitmap = _strokeBitmapKept;
            _strokeLayer.Children.Add(new Image { Source = _strokeBitmap, Width = _stage.ActualWidth, Height = _stage.ActualHeight, IsHitTestVisible = false });
        }
        else
        {
            _strokePieces = new Canvas();
            _strokeLayer.Children.Add(_strokePieces);
        }
        _strokePiece = NewStrokePiece(stroke);
        foreach (var point in stroke.Points)
        {
            _strokePiece.Points.Add(point);
        }
        _strokeLayer.Children.Add(_strokePiece);
        _drawingLayer.Children.Add(_strokeLayer);
    }

    private Polyline NewStrokePiece(Polyline stroke) => new Polyline
    {
        Stroke = _strokeBrush,
        StrokeThickness = stroke.StrokeThickness,
        StrokeLineJoin = stroke.StrokeLineJoin,
        StrokeStartLineCap = stroke.StrokeStartLineCap,
        StrokeEndLineCap = stroke.StrokeEndLineCap
    };

    private void EndStroke()
    {
        _drawingLayer.Children.Clear();
        _strokeLayer = null;
        _strokePieces = null;
        _strokeBitmap = null;
        _strokePiece = null;
        _strokeBrush = null;
    }

    /// <summary>
    /// A point of a stroke, unless it is very close to the last one: a pen sends a hundred and more points per second, most of them
    /// next to each other.
    /// </summary>
    private void AddStrokePoint(Polyline polyline, Point point)
    {
        var points = polyline.Points;
        if (points.Count > 0 && (points[points.Count - 1] - point).LengthSquared < MinStrokeStep * MinStrokeStep)
        {
            return;
        }
        points.Add(point);
        if (_strokePiece == null)
        {
            return;
        }
        _strokePiece.Points.Add(point);
        if (_strokePiece.Points.Count < StrokePiecePoints)
        {
            return;
        }
        // The piece is finished: painted into the picture (or added to the pieces), the next one starts where it ends.
        // Painted while it is still shown: out of the window WPF skips Measure and Arrange, the picture would get the piece as it
        // was at the last layout, without the points added since, and the stroke would have gaps until it ends.
        if (_strokeBitmap != null)
        {
            _strokePiece.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _strokePiece.Arrange(new Rect(new Size(_strokeBitmap.Width, _strokeBitmap.Height)));
            _strokeBitmap.Render(_strokePiece);
        }
        _strokeLayer.Children.Remove(_strokePiece);
        if (_strokeBitmap == null)
        {
            _strokePieces.Children.Add(_strokePiece);
        }
        _strokePiece = NewStrokePiece(polyline);
        _strokePiece.Points.Add(point);
        _strokeLayer.Children.Add(_strokePiece);
    }

    /// <summary>
    /// A pen or a finger: every point it sent since the last move, also those collected while the program was busy
    /// </summary>
    private void OnStylusMove(object sender, StylusEventArgs e)
    {
        if (e.InAir || _drawing is not Polyline polyline)
        {
            return;
        }
        foreach (var point in e.GetStylusPoints(_ink))
        {
            AddStrokePoint(polyline, point.ToPoint());
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_regionBox != null)
        {
            FinishRegion(e.GetPosition(_pointerLayer));
            return;
        }
        if (_moving)
        {
            _moving = false;
            _surface.ReleaseMouseCapture();
            if (_selected != null)
            {
                var offset = Offset(_selected);
                var from = _moveFrom;
                if (offset.X != from.X || offset.Y != from.Y)
                {
                    PushUndo(() =>
                    {
                        offset.X = from.X;
                        offset.Y = from.Y;
                    });
                }
            }
            return;
        }
        if (_drawing == null)
        {
            return;
        }
        _surface.ReleaseMouseCapture();
        var end = e.GetPosition(_ink);
        UpdateDrawing(end);
        bool tooSmall = _drawingTool != Tool.Pen && _drawingTool != Tool.Highlighter && _drawingTool != Tool.Blur && (end - _start).Length < 3;
        // Finished: it joins the other drawings
        _drawingLayer.Children.Remove(_drawing);
        EndStroke();
        if (tooSmall && _snapAtDown is { } snapped && _drawing is Rectangle or Ellipse)
        {
            // A click without dragging: the shape around the part under the mouse
            AddDrawn(_drawing);
            FitAround(_drawing, snapped);
            Follow(_drawing, _start);
        }
        else if (!tooSmall)
        {
            AddDrawn(_drawing);
            // An arrow whose tip snapped to a part goes along with it
            if (_drawingTool == Tool.Arrow && _snapRect is { } part && part.Contains(end) && !part.Contains(_start))
            {
                Follow(_drawing, end);
            }
        }
        _drawing = null;
    }

    /// <summary>
    /// The finished drawings as one cached picture on the graphics card: a live picture (camera, capture card) redraws the window for
    /// every frame, without the cache every stroke would be drawn again each time, a long highlighter stroke costs a lot. The cache
    /// is only made again when a drawing changes. Not while zoomed: the cache would have to be up to 8 times larger, and the frozen
    /// picture doesn't redraw anything.
    /// </summary>
    private void UpdateInkCache()
    {
        if (_zoomed)
        {
            _ink.CacheMode = null;
            return;
        }
        // In pixels of the monitor, else the cache is blurred on a monitor with more than 96 DPI
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (_ink.CacheMode is BitmapCache cache && Math.Abs(cache.RenderAtScale - scale) < 0.001)
        {
            return;
        }
        _ink.CacheMode = new BitmapCache(scale) { SnapsToDevicePixels = false };
    }

    /// <summary>
    /// After a drawing left the ink: a drawing added to the ink is drawn into its cache at once, one removed stayed on the screen
    /// until the next drawing (Delete, undo). A new cache draws the ink again.
    /// </summary>
    private void RedrawInkCache()
    {
        if (_ink.CacheMode == null)
        {
            return;
        }
        _ink.CacheMode = null;
        UpdateInkCache();
    }

    private void UpdateDrawing(Point point)
    {
        switch (_drawing)
        {
            case Polyline polyline:
                AddStrokePoint(polyline, point);
                break;
            case Line line:
                line.X2 = point.X;
                line.Y2 = point.Y;
                break;
            case Path path:
                path.Data = ArrowGeometry(_start, SnapArrowTip(_start, point), _thickness);
                break;
            case Rectangle or Ellipse:
                Canvas.SetLeft(_drawing, Math.Min(_start.X, point.X));
                Canvas.SetTop(_drawing, Math.Min(_start.Y, point.Y));
                _drawing.Width = Math.Abs(point.X - _start.X);
                _drawing.Height = Math.Abs(point.Y - _start.Y);
                break;
        }
    }

    /// <summary>
    /// A line with a filled head at the end, the head grows with the thickness
    /// </summary>
    internal static Geometry ArrowGeometry(Point from, Point to, double thickness)
    {
        var direction = to - from;
        double length = direction.Length;
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            if (length < 0.5)
            {
                context.BeginFigure(from, false, false);
                context.LineTo(to, true, false);
            }
            else
            {
                direction /= length;
                double headLength = Math.Min(length, 4 * thickness + 10);
                var normal = new Vector(-direction.Y, direction.X);
                var headBase = to - direction * headLength;
                // The line ends inside the head, so its round cap doesn't show at the tip
                context.BeginFigure(from, false, false);
                context.LineTo(headBase + direction * (headLength / 2), true, true);
                context.BeginFigure(to, true, true);
                context.LineTo(headBase + normal * (headLength / 2), true, true);
                context.LineTo(headBase - normal * (headLength / 2), true, true);
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private void StartText(Point at)
    {
        _editing = new TextBox
        {
            Foreground = new SolidColorBrush(CurrentColor),
            CaretBrush = new SolidColorBrush(CurrentColor),
            Background = Brushes.Transparent,
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0x80, 0x80, 0x80)),
            BorderThickness = new Thickness(1),
            FontSize = 12 + _thickness * 3,
            MinWidth = 40,
            AcceptsReturn = true,
            TextAlignment = _textRight ? TextAlignment.Right : TextAlignment.Left
        };
        if (_textRight)
        {
            // The right edge stays at the click, the text grows to the left
            double right = at.X;
            _editing.SizeChanged += (sender, _) => Canvas.SetLeft((TextBox)sender, right - ((TextBox)sender).ActualWidth);
        }
        AutomationProperties.SetName(_editing, WithKeys(_texts.TextKeys, GreenBoardKeys.Text));
        Canvas.SetLeft(_editing, at.X);
        Canvas.SetTop(_editing, at.Y);
        _ink.Children.Add(_editing);
        _editing.Focus();
    }

    /// <summary>
    /// The text which is typed becomes a text on the screen
    /// </summary>
    private void CommitText()
    {
        if (_editing == null)
        {
            return;
        }
        var editing = _editing;
        _editing = null;
        int index = _ink.Children.IndexOf(editing);
        _ink.Children.Remove(editing);
        if (string.IsNullOrWhiteSpace(editing.Text) || index < 0)
        {
            return;
        }
        var text = new TextBlock
        {
            Text = editing.Text,
            Foreground = editing.Foreground,
            FontSize = editing.FontSize,
            TextAlignment = editing.TextAlignment,
            // Where the text of the TextBox was: inside its border and padding
            Margin = new Thickness(editing.BorderThickness.Left + editing.Padding.Left + 2, editing.BorderThickness.Top + editing.Padding.Top + 1, 0, 0)
        };
        Canvas.SetLeft(text, Canvas.GetLeft(editing));
        Canvas.SetTop(text, Canvas.GetTop(editing));
        AddDrawn(text, index);
        Activate();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        DismissNotice();
        if (_pointer)
        {
            return;
        }
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var openPopup = new[] { _emojiPopup, _stampPopup, _animationPopup, _clockPopup }.FirstOrDefault(popup => popup?.IsOpen == true);
        if (openPopup != null)
        {
            // The keys belong to the picker, Esc closes it
            if (key == Key.Escape)
            {
                openPopup.IsOpen = false;
                e.Handled = true;
            }
            return;
        }
        if (_editing != null)
        {
            // Enter (without Shift) or Esc finish the text, everything else is typed
            if (key == Key.Escape || (key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0))
            {
                CommitText();
                e.Handled = true;
            }
            else if (!IsTyped(key, Keyboard.Modifiers))
            {
                // ZoomIt's Up and Down (or Ctrl with a key): the size of the text while typing
                int step = KeyIs(GreenBoardKeys.Thicker, key) ? 1 : KeyIs(GreenBoardKeys.Thinner, key) ? -1 : 0;
                if (step != 0)
                {
                    ChangeSize(step);
                    e.Handled = true;
                }
            }
            return;
        }

        if (_quickPending && !IsModifier(key))
        {
            // After the key of the quick animations: a number plays one, every other key only ends the choice
            _quickPending = false;
            e.Handled = true;
            int number = key is >= Key.D1 and <= Key.D9 ? key - Key.D0 : key is >= Key.NumPad1 and <= Key.NumPad9 ? key - Key.NumPad0 : 0;
            if (number > 0 && number <= QuickAnimation.Count)
            {
                _hint.Visibility = Visibility.Collapsed;
                PlacePresenterWindow();
                ToggleQuickAnimation(number);
            }
            else
            {
                _hint.Visibility = Visibility.Collapsed;
                PlacePresenterWindow();
            }
            return;
        }

        if (key == Key.Tab)
        {
            // Held while drawing it makes an ellipse, it doesn't move the focus
            e.Handled = true;
            return;
        }
        // The + and - of the number pad are the same keys as + and -
        key = key switch
        {
            Key.Add => Key.OemPlus,
            Key.Subtract => Key.OemMinus,
            _ => key
        };
        var binding = _keys.Find(key, Keyboard.Modifiers, null);
        if (binding == null)
        {
            return;
        }
        e.Handled = true;
        binding.Execute();
    }

    /// <summary>
    /// The actions of the key map, created once with the texts
    /// </summary>
    private IReadOnlyList<KeyMapAction> KeyActions => _keyActions ??= GreenBoardKeys.Actions(_texts);

    /// <summary>
    /// The keys of the action now, as the user reads them (e.g. "C, Ctrl+H"), "–" when it has none
    /// </summary>
    private string KeysText(params string[] actionIds)
    {
        var text = KeyMap.DisplayText(actionIds.SelectMany(id => GreenBoardKeys.KeysOf(KeyActions, _keyConfiguration, id)));
        return text.Length == 0 ? "–" : text;
    }

    /// <summary>
    /// A tooltip or hint with the keys of now in its placeholders; " ({0})" is left out when the action has no key
    /// </summary>
    private string WithKeys(string text, params string[] actionIds)
    {
        if (actionIds.Length == 1 && KeysText(actionIds[0]) == "–")
        {
            text = text.Replace(" ({0})", string.Empty);
        }
        return string.Format(text, actionIds.Select(id => (object)KeysText(id)).ToArray());
    }

    /// <summary>
    /// The keys of the key map (Settings > Plugins > GreenBoard): those of the chosen baseline (Greenshot, ZoomIt or PowerPoint)
    /// and the user's own. The order is the order of the key help (F1); a key which another action has already is left out.
    /// </summary>
    private void RegisterKeys()
    {
        // What each action does, and for some a shorter line in the key help (the colours are one line each, not one per colour)
        var handlers = new Dictionary<string, (Action<Key> Execute, Func<string> Help)>();
        void On(string id, Action execute, Func<string> help = null) => handlers[id] = (_ => execute(), help);

        On(GreenBoardKeys.Pen, () => SelectTool(Tool.Pen));
        On(GreenBoardKeys.Highlighter, () => SelectTool(Tool.Highlighter));
        for (int i = 0; i < Palette.Length; i++)
        {
            int index = i;
            // The pen in that colour, Shift with the letter the highlighter (ZoomIt)
            On(GreenBoardKeys.PenColor(i), () =>
            {
                SelectColor(index);
                if (_tool == Tool.Highlighter)
                {
                    SelectTool(Tool.Pen);
                }
            }, () => _texts.KeyPenColor);
            On(GreenBoardKeys.HighlighterColor(i), () =>
            {
                SelectColor(index);
                SelectTool(Tool.Highlighter);
            }, () => _texts.KeyHighlighterColor);
            On(GreenBoardKeys.ColorNumber(i), () => SelectColor(index), () => _texts.KeyColorNumber);
        }
        On(GreenBoardKeys.CustomColor, () => SelectColor(Palette.Length));
        On(GreenBoardKeys.Text, () =>
        {
            SelectTool(Tool.Text);
            _textRight = false;
        });
        // ZoomIt's Shift+T: the text grows to the left of the click
        On(GreenBoardKeys.TextRight, () =>
        {
            SelectTool(Tool.Text);
            _textRight = true;
        });
        On(GreenBoardKeys.HideDrawings, ToggleDrawings);
        On(GreenBoardKeys.CenterCursor, CenterCursor);
        On(GreenBoardKeys.RegionCopy, () => StartRegion(nameof(WellKnownDestinations.Clipboard)));
        On(GreenBoardKeys.RegionSave, () => StartRegion(nameof(WellKnownDestinations.FileNoDialog)));
        On(GreenBoardKeys.RegionText, () => StartRegion(OcrDesignation));
        // X is ZoomIt's blur pen; Shift+X a solid box, which also covers the live monitor
        On(GreenBoardKeys.Blur, () => SelectTool(Tool.Blur));
        On(GreenBoardKeys.Redact, () => SelectTool(Tool.Redact));
        On(GreenBoardKeys.Emoji, OpenEmojiPicker);
        if (_stamps != null)
        {
            On(GreenBoardKeys.Stamp, OpenStampPicker);
        }
        On(GreenBoardKeys.Animation, OpenAnimationPicker);
        On(GreenBoardKeys.QuickAnimation, StartQuickChoice);
        On(GreenBoardKeys.QuickAnimationPanel, ToggleQuickPanel);
        On(GreenBoardKeys.Select, () => SelectTool(Tool.Select));
        On(GreenBoardKeys.Thicker, () => ChangeSize(1));
        On(GreenBoardKeys.Thinner, () => ChangeSize(-1));
        On(GreenBoardKeys.Undo, Undo);
        On(GreenBoardKeys.Clear, ClearAll);
        // The selected drawing, without a selection the last one drawn
        On(GreenBoardKeys.Delete, () =>
        {
            if (_selected != null)
            {
                RemoveSelected();
            }
            else
            {
                RemoveLast();
            }
        });
        On(GreenBoardKeys.Board, NextBoard);
        On(GreenBoardKeys.Whiteboard, () => ToggleBoard(Brushes.White));
        On(GreenBoardKeys.Blackboard, () => ToggleBoard(Brushes.Black));
        On(GreenBoardKeys.Camera, () => _ = ToggleCardAsync(null));
        On(GreenBoardKeys.MirrorActive, MirrorActiveWindow);
        On(GreenBoardKeys.MirrorList, OpenWindowList);
        // The pointer gives the keys away, so it waits for the release of its key
        handlers[GreenBoardKeys.Pointer] = (key => ActOnRelease(key, () => SetPointer(true)), null);
        On(GreenBoardKeys.Cursor, ToggleCursor);
        On(GreenBoardKeys.Laser, ToggleLaser);
        On(GreenBoardKeys.Spotlight, ToggleSpotlight);
        On(GreenBoardKeys.SpotlightElement, ToggleElementSpotlight);
        On(GreenBoardKeys.Step, () => SelectTool(Tool.Step));
        On(GreenBoardKeys.Snapping, ToggleSnapping);
        On(GreenBoardKeys.SnapLarger, () => ChangeSnapLevel(1));
        On(GreenBoardKeys.SnapSmaller, () => ChangeSnapLevel(-1));
        On(GreenBoardKeys.Freeze, () => _ = ToggleFreezeAsync());
        On(GreenBoardKeys.Zoom, () => _ = ToggleZoomAsync());
        On(GreenBoardKeys.LiveZoom, () => _ = ToggleLiveZoomAsync());
        On(GreenBoardKeys.ZoomIn, () => ChangeZoom(1));
        On(GreenBoardKeys.ZoomOut, () => ChangeZoom(-1));
        On(GreenBoardKeys.LiveDraw, DrawLive);
        On(GreenBoardKeys.ZoomMouseMonitor, ToggleZoomMouseMonitor);
        On(GreenBoardKeys.Record, () => _ = ToggleRecordingAsync(MonitorTarget));
        On(GreenBoardKeys.RecordRegion, () =>
        {
            if (_recording != null)
            {
                _ = StopRecordingAsync();
                return;
            }
            StartRegion(RecordDesignation);
        });
        On(GreenBoardKeys.RecordWindow, () => _ = ToggleRecordingAsync(WindowUnderMouseTarget));
        On(GreenBoardKeys.Copy, () => _ = ExportAsync(nameof(WellKnownDestinations.Clipboard), false));
        On(GreenBoardKeys.Save, () => _ = ExportAsync(nameof(WellKnownDestinations.FileNoDialog), false));
        On(GreenBoardKeys.Destination, () => _ = ExportAsync(nameof(WellKnownDestinations.DestinationWindow), true));
        On(GreenBoardKeys.Clock, OpenClockSettings);
        On(GreenBoardKeys.Break, StartBreak);
        On(GreenBoardKeys.BreakLonger, () => ChangeBreak(1));
        On(GreenBoardKeys.BreakShorter, () => ChangeBreak(-1));
        On(GreenBoardKeys.Monitor, MoveToNextMonitor);
        On(GreenBoardKeys.BarMonitor, MoveBarToNextMonitor);
        On(GreenBoardKeys.Help, ToggleHelp);
        On(GreenBoardKeys.Close, () => LeaveOrClose());
        var baseline = GreenBoardKeys.Current(_keyConfiguration);
        var overrides = _keyConfiguration?.KeyOverrides;
        // A key can have an action for each scope (+ the thickness, while zoomed the zoom, on a break its time)
        var byChord = new Dictionary<(Key Key, ModifierKeys Modifiers), List<(KeyMapAction Action, Action<Key> Execute, Func<string> Help)>>();
        var order = new List<(Key Key, ModifierKeys Modifiers)>();
        foreach (var action in KeyActions)
        {
            if (!handlers.TryGetValue(action.Id, out var handler))
            {
                // e.g. the stamp without the Stamps plugin
                continue;
            }
            var help = handler.Help ?? (() => action.Description);
            // The mouse (wheel, right click, keys held while drawing) is looked up where it happens
            foreach (var chord in KeyMap.KeysOf(action, baseline, overrides).Where(chord => chord.Mouse == KeyMouse.None))
            {
                var id = (chord.Key, chord.Modifiers);
                if (!byChord.TryGetValue(id, out var actions))
                {
                    byChord[id] = actions = new List<(KeyMapAction, Action<Key>, Func<string>)>();
                    order.Add(id);
                }
                var owner = actions.FirstOrDefault(other => other.Action.Scope == null || action.Scope == null || other.Action.Scope == action.Scope);
                if (owner.Action != null)
                {
                    // The key map editor marks it, the first action keeps the key
                    Log.WarnFormat("The key {0} of {1} is left out, {2} has it", chord, action.Id, owner.Action.Id);
                    continue;
                }
                actions.Add((action, handler.Execute, help));
            }
        }
        foreach (var id in order)
        {
            var actions = byChord[id];
            if (actions.Count == 0)
            {
                continue;
            }
            var key = id.Key;
            Func<string> help = actions.Count == 1 ? actions[0].Help : () => string.Join("; ", actions.Select(action => action.Help()).Distinct());
            try
            {
                _keys.Register(new CaptureKeyBinding(this, null, key, id.Modifiers, help, () => PickByScope(actions, action => action.Action.Scope).Execute?.Invoke(key)));
            }
            catch (Exception ex) when (ex is CaptureKeyConflictException || ex is ArgumentException)
            {
                Log.WarnFormat("The key {0} of {1} is left out: {2}", key, actions[0].Action.Id, ex.Message);
            }
        }
    }

    // The scopes which come first while they are active: a key or the wheel does what fits now
    private static readonly string[] ScopeOrder = { "break", "spotlight", "zoom" };

    /// <summary>
    /// The scope is active now: on a break, the spotlight is on, the view of the zoom follows the mouse; the others always
    /// </summary>
    private bool ScopeActive(string scope) => scope switch
    {
        "break" => _onBreak,
        "spotlight" => _spotlightOn || _spotElementOn,
        "zoom" => ZoomFollows,
        _ => true
    };

    /// <summary>
    /// The one of the actions (of the same key) for what is active now, else the one without a special scope; default when none fits
    /// </summary>
    private T PickByScope<T>(IList<T> actions, Func<T, string> scopeOf)
    {
        foreach (var scope in ScopeOrder)
        {
            if (!ScopeActive(scope))
            {
                continue;
            }
            foreach (var action in actions)
            {
                if (scopeOf(action) == scope)
                {
                    return action;
                }
            }
        }
        return actions.FirstOrDefault(action => !ScopeOrder.Contains(scopeOf(action)));
    }

    /// <summary>
    /// The key (without the mouse) is one of the action's, with the modifiers held now
    /// </summary>
    private bool KeyIs(string actionId, Key key) =>
        Chords(actionId).Any(chord => chord.Mouse == KeyMouse.None && chord.Key == key && chord.Modifiers == Keyboard.Modifiers);

    /// <summary>
    /// The key goes into the text while typing: everything without Ctrl or Alt, except Up, Down, PageUp, PageDown and the F keys
    /// </summary>
    private static bool IsTyped(Key key, ModifierKeys modifiers)
    {
        if ((modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) != 0)
        {
            return false;
        }
        return key is not (Key.Up or Key.Down or Key.PageUp or Key.PageDown) && (key < Key.F1 || key > Key.F24);
    }

    /// <summary>
    /// Esc (and ZoomIt's right click): end the region, the selection, the zoom, the freeze, the break or the background, without
    /// them close GreenBoard
    /// </summary>
    private void LeaveOrClose(bool byClick = false)
    {
        if (_regionDesignation != null)
        {
            EndRegion();
        }
        else if (_selected != null)
        {
            Select(null);
        }
        else if (_zoomed)
        {
            LeaveZoom();
        }
        else if (_frozenOn)
        {
            Unfreeze();
        }
        else if (_onBreak)
        {
            EndBreak();
        }
        else if (HasBackground)
        {
            // The desktop again, so you see what is there
            RemoveBackground();
        }
        else
        {
            if (byClick)
            {
                // On the release of the button, nothing goes to the window below
                Close();
            }
            else
            {
                ActOnRelease(Key.Escape, Close);
            }
        }
    }

    /// <summary>
    /// A right click (ZoomIt): leaves like Esc when it is a key of the action
    /// </summary>
    private void OnRightClick(object sender, MouseButtonEventArgs e)
    {
        if (_pointer)
        {
            return;
        }
        if (_zoomed && _zoomHeld)
        {
            // ZoomIt: the right click ends drawing, the view follows the mouse again
            e.Handled = true;
            CommitText();
            _zoomHeld = false;
            FollowZoom(e.GetPosition(_surface));
            return;
        }
        var modifiers = Keyboard.Modifiers;
        if (Chords(GreenBoardKeys.ClickClose).Any(chord => chord.Mouse == KeyMouse.RightClick && chord.Modifiers == modifiers))
        {
            e.Handled = true;
            LeaveOrClose(byClick: true);
        }
    }

    /// <summary>
    /// PowerPoint's Ctrl+M: hide the drawings or show them again; drawing shows them too
    /// </summary>
    private void ToggleDrawings()
    {
        _drawingsHidden = !_drawingsHidden;
        if (_drawingsHidden)
        {
            CommitText();
            Select(null);
        }
        _ink.Visibility = _drawingsHidden ? Visibility.Hidden : Visibility.Visible;
        _animationLayer.Visibility = _ink.Visibility;
        ShowHint(_drawingsHidden ? string.Format(_texts.DrawingsHiddenHint, KeysText(GreenBoardKeys.HideDrawings)) : _texts.DrawingsShownHint);
    }

    /// <summary>
    /// ZoomIt's Space: the mouse cursor to the middle of the monitor
    /// </summary>
    private void CenterCursor()
    {
        System.Windows.Forms.Cursor.Position = new System.Drawing.Point(_monitorBounds.X + _monitorBounds.Width / 2, _monitorBounds.Y + _monitorBounds.Height / 2);
    }

    /// <summary>
    /// ZoomIt's Ctrl+6, Ctrl+Shift+6, Ctrl+Alt+6, Ctrl+Shift+C and Ctrl+Shift+S: drag around a region, it goes with the drawings to
    /// the destination (the clipboard, a file, the text by OCR)
    /// </summary>
    private void StartRegion(string designation)
    {
        if (_exporting)
        {
            return;
        }
        if (_pointer)
        {
            SetPointer(false);
        }
        CommitText();
        Select(null);
        _help.Visibility = Visibility.Collapsed;
        _regionDesignation = designation;
        _surface.Cursor = Cursors.Cross;
        ShowHint(designation == RecordDesignation ? _texts.RecordRegionHint : _texts.RegionHint);
    }

    private void UpdateRegionBox(Point to)
    {
        Canvas.SetLeft(_regionBox, Math.Min(_regionStart.X, to.X));
        Canvas.SetTop(_regionBox, Math.Min(_regionStart.Y, to.Y));
        _regionBox.Width = Math.Abs(to.X - _regionStart.X);
        _regionBox.Height = Math.Abs(to.Y - _regionStart.Y);
    }

    private void FinishRegion(Point end)
    {
        _surface.ReleaseMouseCapture();
        string designation = _regionDesignation;
        var dpi = VisualTreeHelper.GetDpi(this);
        int x = (int)Math.Round(Math.Min(_regionStart.X, end.X) * dpi.DpiScaleX);
        int y = (int)Math.Round(Math.Min(_regionStart.Y, end.Y) * dpi.DpiScaleY);
        int width = (int)Math.Round(Math.Abs(end.X - _regionStart.X) * dpi.DpiScaleX);
        int height = (int)Math.Round(Math.Abs(end.Y - _regionStart.Y) * dpi.DpiScaleY);
        EndRegion();
        var region = System.Drawing.Rectangle.Intersect(new System.Drawing.Rectangle(x, y, width, height), new System.Drawing.Rectangle(0, 0, _monitorBounds.Width, _monitorBounds.Height));
        if (region.Width < 3 || region.Height < 3)
        {
            return;
        }
        if (designation == RecordDesignation)
        {
            var bounds = new NativeRect(_monitorBounds.X + region.X, _monitorBounds.Y + region.Y, region.Width, region.Height);
            _ = ToggleRecordingAsync(() => VideoCaptureTarget.FromRegion(bounds));
            return;
        }
        _ = ExportAsync(designation, false, region);
    }

    private void EndRegion()
    {
        if (_regionBox != null)
        {
            _pointerLayer.Children.Remove(_regionBox);
            _regionBox = null;
            _surface.ReleaseMouseCapture();
        }
        _regionDesignation = null;
        UpdateCursor();
        _hint.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Greenshot's capture of the monitor without GreenBoard (left out of the capture for that moment), HDR monitors tone mapped
    /// like for a screenshot. The bar is always left out.
    /// </summary>
    private async Task<ICapture> CaptureMonitorWithoutGreenBoardAsync()
    {
        var handle = new WindowInteropHelper(this).Handle;
        User32Api.SetWindowDisplayAffinity(handle, WindowDisplayAffinity.ExcludeFromCapture);
        try
        {
            return await WindowCapture.CaptureRectangleAsync(null, _monitorBounds);
        }
        finally
        {
            User32Api.SetWindowDisplayAffinity(handle, WindowDisplayAffinity.None);
        }
    }

    /// <summary>
    /// What is under the drawings now, in the pixels of the monitor: the camera or capture card picture, the whiteboard or
    /// blackboard, otherwise the monitor without GreenBoard
    /// </summary>
    /// <returns>null when it can't be captured, the caller owns the bitmap</returns>
    private async Task<System.Drawing.Bitmap> CaptureBackgroundAsync()
    {
        int width = _monitorBounds.Width;
        int height = _monitorBounds.Height;
        ILiveFrameSource live = (ILiveFrameSource)_cardSource ?? _windowSource;
        if (live != null)
        {
            using var frame = await live.GetFrameAsync();
            if (frame == null)
            {
                return null;
            }
            // Placed like on the screen: as large as it fits, in the middle, black around it
            var picture = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            double scale = Math.Min((double)width / frame.Width, (double)height / frame.Height);
            int fitWidth = (int)Math.Round(frame.Width * scale);
            int fitHeight = (int)Math.Round(frame.Height * scale);
            using (var graphics = System.Drawing.Graphics.FromImage(picture))
            {
                graphics.Clear(System.Drawing.Color.Black);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(frame, (width - fitWidth) / 2, (height - fitHeight) / 2, fitWidth, fitHeight);
            }
            return picture;
        }
        if (_board.Visibility == Visibility.Visible && _board.Background is SolidColorBrush board)
        {
            var picture = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using var graphics = System.Drawing.Graphics.FromImage(picture);
            graphics.Clear(System.Drawing.Color.FromArgb(board.Color.A, board.Color.R, board.Color.G, board.Color.B));
            return picture;
        }
        using var capture = await CaptureMonitorWithoutGreenBoardAsync();
        return capture?.Image == null ? null : new System.Drawing.Bitmap(capture.Image);
    }

    /// <summary>
    /// The monitor stands still: its picture under the drawings, which stay on what they mark
    /// </summary>
    /// <returns>true when it is frozen</returns>
    private async Task<bool> FreezeScreenAsync()
    {
        if (_frozenOn)
        {
            return true;
        }
        if (_freezing)
        {
            return false;
        }
        _freezing = true;
        // The live zoom becomes the frozen zoom: the monitor without the magnifier is captured, the stage keeps the zoom
        bool fromLiveZoom = StopMagnifier();
        try
        {
            if (fromLiveZoom)
            {
                await _magnifierStopping;
            }
            using var background = await CaptureBackgroundAsync();
            if (background == null || !IsLoaded)
            {
                if (fromLiveZoom)
                {
                    EndZoom();
                }
                return false;
            }
            var source = background.ToBitmapSource();
            source.Freeze();
            _frozen.Source = source;
            _frozen.Visibility = Visibility.Visible;
            _frozenOn = true;
            return true;
        }
        catch (Exception)
        {
            if (fromLiveZoom)
            {
                EndZoom();
            }
            ShowHint(_texts.ZoomFailed);
            return false;
        }
        finally
        {
            _freezing = false;
            UpdateToolbar();
        }
    }

    /// <summary>
    /// L, like in the capture window: freeze the monitor, or back to the live monitor
    /// </summary>
    private async Task ToggleFreezeAsync()
    {
        if (_frozenOn)
        {
            Unfreeze();
            return;
        }
        if (await FreezeScreenAsync())
        {
            _frozenByKey = true;
            ShowHint(WithKeys(_texts.FreezeHintKeys, GreenBoardKeys.Freeze));
        }
    }

    /// <summary>
    /// Back to the live monitor, the drawings stay where they were drawn
    /// </summary>
    private void Unfreeze()
    {
        // The live zoom stays, e.g. in the pointer mode the applications are used enlarged
        if (_magnifier == null)
        {
            EndZoom();
        }
        _frozenOn = false;
        _frozenByKey = false;
        // Back on the live monitor: the drawings go to where their parts are now
        foreach (var following in _followers.Values)
        {
            following.Apply();
        }
        _frozen.Visibility = Visibility.Collapsed;
        _frozen.Source = null;
        // The blur strokes keep their brush, the next freeze gets a new one
        _blurredFor = null;
        _blurred = null;
        UpdateToolbar();
    }

    /// <summary>
    /// Freeze the monitor and zoom in (twice) around the mouse, or end the zoom (frozen by L it stays frozen)
    /// </summary>
    private async Task ToggleZoomAsync()
    {
        if (_zoomed)
        {
            if (_magnifier != null)
            {
                // ZoomIt: the frozen zoom from the live zoom, at the same place
                await FreezeScreenAsync();
                return;
            }
            LeaveZoom();
            return;
        }
        if (!await FreezeScreenAsync())
        {
            return;
        }
        _zoomed = true;
        _zoom = 2;
        _zoomHeld = false;
        UpdateInkCache();
        FollowZoom(Mouse.GetPosition(_surface));
        UpdateResolutions();
        UpdateToolbar();
        ShowHint(WithKeys(_texts.ZoomStartHintKeys, GreenBoardKeys.Zoom));
    }

    private void LeaveZoom()
    {
        if (_frozenByKey || _magnifier != null)
        {
            EndZoom();
        }
        else
        {
            Unfreeze();
        }
    }

    /// <summary>
    /// The picture 1:1 again
    /// </summary>
    private void EndZoom()
    {
        if (!_zoomed)
        {
            return;
        }
        _zoomed = false;
        _zoom = 1;
        _zoomHeld = false;
        StopMagnifier();
        _zoomTransform.Matrix = Matrix.Identity;
        UpdateInkCache();
        UpdateResolutions();
        UpdateSelectionBox();
        UpdateToolbar();
    }

    /// <summary>
    /// The live zoom (ZoomIt's LiveZoom): the monitor enlarged around the mouse while the applications keep running, the drawings
    /// enlarged with it. On a frozen monitor (or with a board, camera or window as the background) the frozen zoom; again ends it.
    /// </summary>
    private async Task ToggleLiveZoomAsync()
    {
        if (_zoomed)
        {
            LeaveZoom();
            return;
        }
        if (_frozenOn || HasBackground)
        {
            await ToggleZoomAsync();
            return;
        }
        var own = new WindowInteropHelper(this).Handle;
        var bar = _barWindow == null ? IntPtr.Zero : new WindowInteropHelper(_barWindow).Handle;
        if (_magnifierStarting)
        {
            return;
        }
        _magnifierStarting = true;
        try
        {
            _magnifier = await LiveMagnifier.StartAsync(_monitorBounds, own, own, bar);
        }
        finally
        {
            _magnifierStarting = false;
        }
        if (_magnifier != null && (_zoomed || !IsLoaded))
        {
            // Meanwhile zoomed otherwise or closed
            _magnifier.Dispose();
            _magnifier = null;
            return;
        }
        if (_magnifier == null)
        {
            // Without the Windows magnifier the frozen zoom
            await ToggleZoomAsync();
            return;
        }
        _zoomed = true;
        _zoom = 2;
        _zoomHeld = false;
        _followedAt = null;
        UpdateInkCache();
        FollowZoom(Mouse.GetPosition(_surface));
        UpdateResolutions();
        UpdateFollowing();
        UpdateToolbar();
        ShowHint(WithKeys(_texts.LiveZoomHintKeys, GreenBoardKeys.LiveZoom));
    }

    /// <summary>
    /// The file of a new video in the folder of the settings; null is Videos\Greenshot (the default of the recording)
    /// </summary>
    private string RecordingFilePath()
    {
        var directory = _keyConfiguration?.RecordingDirectory;
        return string.IsNullOrWhiteSpace(directory) ? null : System.IO.Path.Combine(directory.Trim(), $"Greenshot_Recording_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");
    }

    /// <summary>
    /// ZoomIt's Ctrl+5: a video of the monitor, a region or a window with the drawings (the bar isn't in it), again to stop.
    /// It goes to Videos\Greenshot like the recordings of Greenshot.
    /// </summary>
    private async Task ToggleRecordingAsync(Func<VideoCaptureTarget> target)
    {
        if (_recording != null)
        {
            await StopRecordingAsync();
            return;
        }
        if (_recordingStarting)
        {
            return;
        }
        var what = target();
        if (what == null)
        {
            return;
        }
        _recordingStarting = true;
        try
        {
            var service = new WindowsGraphicsCaptureVideoService();
            if (!service.IsSupported)
            {
                ShowHint(string.Format(_texts.RecordingFailed, "Windows Graphics Capture"));
                return;
            }
            _recording = await service.StartRecordingAsync(new VideoCaptureOptions { Target = what, CaptureCursor = true, AudioSource = _keyConfiguration?.RecordingAudio ?? AudioCaptureSource.None, OutputFilePath = RecordingFilePath() });
        }
        catch (Exception ex)
        {
            Log.Warn("The recording can't start", ex);
            ShowHint(string.Format(_texts.RecordingFailed, ex.Message));
        }
        finally
        {
            _recordingStarting = false;
            UpdateToolbar();
        }
    }

    private async Task StopRecordingAsync()
    {
        var recording = _recording;
        _recording = null;
        UpdateToolbar();
        if (recording != null)
        {
            await FinishRecordingAsync(recording, showResult: true);
        }
    }

    private async Task FinishRecordingAsync(IVideoRecordingSession recording, bool showResult)
    {
        try
        {
            var result = await recording.StopAsync();
            Log.InfoFormat("GreenBoard recorded {0}", result.FilePath);
            if (showResult)
            {
                ShowHint(string.Format(_texts.RecordingSavedHint, result.FilePath));
            }
        }
        catch (Exception ex)
        {
            Log.Warn("The recording can't be saved", ex);
            if (showResult)
            {
                ShowHint(string.Format(_texts.RecordingFailed, ex.Message));
            }
        }
        finally
        {
            recording.Dispose();
        }
    }

    /// <summary>
    /// The monitor of GreenBoard
    /// </summary>
    private VideoCaptureTarget MonitorTarget()
    {
        var display = DisplayInfo.AllDisplayInfos.FirstOrDefault(d => d.Bounds.Equals(_monitorBounds));
        return display == null ? null : VideoCaptureTarget.FromMonitor(display.MonitorHandle);
    }

    /// <summary>
    /// ZoomIt's Ctrl+Alt+5: the window under the mouse, as the region it covers on the monitor, so the drawings are in the video
    /// </summary>
    private VideoCaptureTarget WindowUnderMouseTarget()
    {
        var cursor = User32Api.GetCursorLocation();
        var handle = _snapper.WindowAt(cursor);
        if (handle == IntPtr.Zero)
        {
            return MonitorTarget();
        }
        var bounds = InteropWindowFactory.CreateFor(handle).GetInfo().Bounds.Intersect(_monitorBounds);
        return bounds.Width < 3 || bounds.Height < 3 ? null : VideoCaptureTarget.FromRegion(bounds);
    }

    /// <summary>
    /// The live zoom of the monitor with the mouse, shown on GreenBoard's monitor (setting ZoomMonitorWithMouse): the presenter
    /// zooms into their own screen for the audience. The drawings belong to GreenBoard's monitor, they are hidden meanwhile; the
    /// magnifier shows the mouse cursor, so the audience sees where it is.
    /// </summary>
    private void ZoomElsewhere(NativePoint cursor)
    {
        var display = DisplayInfo.AllDisplayInfos.FirstOrDefault(d => d.Bounds.Contains(cursor));
        if (display == null)
        {
            return;
        }
        if (!_zoomingElsewhere)
        {
            _zoomingElsewhere = true;
            _stage.Visibility = Visibility.Hidden;
            _magnifier.ShowCursor(true);
        }
        var source = display.Bounds;
        int width = (int)Math.Round(_monitorBounds.Width / _zoom);
        int height = (int)Math.Round(_monitorBounds.Height / _zoom);
        // As on this monitor: the point under the mouse is where it is on its monitor, at the edge you see the edge
        int x = cursor.X - (int)Math.Round((cursor.X - source.X) * (double)width / source.Width);
        int y = cursor.Y - (int)Math.Round((cursor.Y - source.Y) * (double)height / source.Height);
        _magnifier.Show(new NativeRect(x, y, width, height), _zoom);
    }

    /// <summary>
    /// The live zoom shows this monitor again (with its drawings), after it showed another one
    /// </summary>
    private void ZoomHere()
    {
        if (!_zoomingElsewhere)
        {
            return;
        }
        _zoomingElsewhere = false;
        _stage.Visibility = Visibility.Visible;
        _magnifier?.ShowCursor(false);
        _followedAt = null;
    }

    /// <summary>
    /// Switches the setting ZoomMonitorWithMouse while presenting: off, the live zoom stays on GreenBoard's monitor
    /// </summary>
    private void ToggleZoomMouseMonitor()
    {
        if (_keyConfiguration == null)
        {
            return;
        }
        _keyConfiguration.ZoomMonitorWithMouse = !_keyConfiguration.ZoomMonitorWithMouse;
        IniConfigRegistry.Get()?.Save();
        if (!_keyConfiguration.ZoomMonitorWithMouse && _zoomingElsewhere)
        {
            // Back to this monitor, around the middle until the mouse comes back
            ZoomHere();
            FollowZoom(new Point(ActualWidth / 2, ActualHeight / 2));
        }
        ShowHint(_keyConfiguration.ZoomMonitorWithMouse ? _texts.ZoomMouseMonitorOnHint : _texts.ZoomMouseMonitorOffHint);
    }

    /// <summary>
    /// The magnifier of the live zoom is gone; true when there was one
    /// </summary>
    private bool StopMagnifier()
    {
        if (_magnifier == null)
        {
            return false;
        }
        _magnifierStopping = _magnifier.StopAsync();
        _magnifier = null;
        _followedAt = null;
        if (_zoomingElsewhere)
        {
            _zoomingElsewhere = false;
            _stage.Visibility = Visibility.Visible;
        }
        UpdateFollowing();
        return true;
    }

    /// <summary>
    /// The view of the zoom follows the mouse now: the wheel, Up and Down (ZoomIt) zoom
    /// </summary>
    private bool ZoomFollows => _zoomed && !_zoomHeld && _editing == null && _selected == null;

    /// <summary>
    /// Zoom in (1) or out (-1) around the mouse
    /// </summary>
    private void ChangeZoom(int step)
    {
        if (!_zoomed)
        {
            return;
        }
        _zoom = Math.Max(1, Math.Min(MaxZoom, _zoom * (step > 0 ? 1.25 : 1 / 1.25)));
        FollowZoom(Mouse.GetPosition(_surface));
        UpdateResolutions();
        ShowHint(string.Format(_texts.ZoomHint, Math.Round(_zoom, 1)));
    }

    /// <summary>
    /// ZoomIt's LiveDraw: drawing on the live monitor, the frozen picture goes (the live zoom stays)
    /// </summary>
    private void DrawLive()
    {
        if (_frozenOn)
        {
            Unfreeze();
        }
        if (_tool is Tool.Select or Tool.Text)
        {
            SelectTool(Tool.Pen);
        }
    }

    /// <summary>
    /// What GreenBoard shows, as an image with the monitor under it (frozen: the frozen picture), like ZoomIt's Ctrl+C and Ctrl+S.
    /// <paramref name="editable"/>: the drawings are elements of their own, so the editor (also from the destination window) can
    /// move, change or delete them.
    /// </summary>
    private async Task ExportAsync(string designation, bool editable, System.Drawing.Rectangle? region = null)
    {
        if (_exporting)
        {
            return;
        }
        _exporting = true;
        ISurface surface = null;
        bool keep = false;
        try
        {
            CommitText();
            Select(null);
            _help.Visibility = Visibility.Collapsed;
            _hint.Visibility = Visibility.Collapsed;
            var dpi = VisualTreeHelper.GetDpi(this);
            int width = _monitorBounds.Width;
            int height = _monitorBounds.Height;
            System.Drawing.Bitmap background = null;
            try
            {
                if (!_frozenOn)
                {
                    background = await CaptureBackgroundAsync();
                }
                // Without the drawings for the editor, they become elements
                var overlay = RenderSurface(width, height, dpi, editable ? _ink : null, null);
                var flat = new System.Drawing.Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var graphics = System.Drawing.Graphics.FromImage(flat))
                using (var overlayBitmap = ToGdiBitmap(overlay))
                {
                    if (background != null)
                    {
                        graphics.DrawImage(background, 0, 0, width, height);
                    }
                    graphics.DrawImage(overlayBitmap, 0, 0, width, height);
                }
                if (region is { } crop)
                {
                    // Only the region (ZoomIt's snip and crop)
                    var cropped = flat.Clone(crop, flat.PixelFormat);
                    flat.Dispose();
                    flat = cropped;
                }
                var factory = SimpleServiceProvider.Current.GetInstance<Func<ISurface>>() ?? throw new InvalidOperationException("Greenshot has no surface factory");
                surface = factory();
                surface.CaptureDetails = new CaptureDetails { Title = _texts.Title, DateTime = DateTime.Now };
                surface.Image = flat;
            }
            finally
            {
                background?.Dispose();
            }
            if (editable)
            {
                foreach (var element in _drawn.ToList())
                {
                    var picture = RenderElement(element, width, height, dpi, out var x, out var y);
                    if (picture != null)
                    {
                        // The element owns the bitmap
                        surface.AddImageContainer(picture, x, y);
                    }
                }
                // Not saved yet: closing the editor asks
                surface.Modified = true;
            }
            var destination = DestinationHelper.GetDestination(designation);
            if (destination == null || !destination.IsAvailableFor(surface.CaptureDetails))
            {
                return;
            }
            if (editable)
            {
                // The destination window and the editor open under GreenBoard: the clicks go to them, the drawings stay
                SetPointer(true);
            }
            var result = await DestinationExporter.ExportAsync(destination, surface, surface.CaptureDetails, manuallyInitiated: true);
            keep = result?.KeepsCapture == true;
            if (result != null)
            {
                string message = ExportResultHandler.GetMessage(result, result.Target ?? destination.Descriptor?.DisplayName ?? designation);
                if (!string.IsNullOrEmpty(message))
                {
                    ShowHint(message);
                }
            }
        }
        catch (Exception ex)
        {
            ShowHint(string.Format(_texts.ExportFailed, ex.Message));
        }
        finally
        {
            if (!keep)
            {
                surface?.Dispose();
            }
            _exporting = false;
        }
    }

    /// <summary>
    /// A rendered picture for Greenshot: WPF renders premultiplied (Pbgra32), Greenshot's images take straight alpha (Bgra32)
    /// </summary>
    internal static System.Drawing.Bitmap ToGdiBitmap(BitmapSource rendered)
    {
        var straight = new FormatConvertedBitmap(rendered, PixelFormats.Bgra32, null, 0);
        straight.Freeze();
        return straight.ToBitmap();
    }

    /// <summary>
    /// GreenBoard as it is shown, in the pixels of the monitor; <paramref name="without"/> is left out, <paramref name="only"/> alone
    /// (with nothing else) when it is set. <paramref name="area"/>: only that part (pixels of the monitor), e.g. one drawing.
    /// </summary>
    private RenderTargetBitmap RenderSurface(int width, int height, DpiScale dpi, UIElement without, UIElement only, Int32Rect? area = null)
    {
        var hidden = new List<(UIElement Element, Visibility Visibility)>();
        void Hide(UIElement element)
        {
            if (element != null && element.Visibility == Visibility.Visible)
            {
                hidden.Add((element, element.Visibility));
                element.Visibility = Visibility.Hidden;
            }
        }
        try
        {
            Hide(without);
            if (without == _ink)
            {
                Hide(_animationLayer);
            }
            // Never in the picture: the selection, the dot of the hidden cursor, the laser pointer
            Hide(_selectionBox);
            Hide(_tip);
            Hide(_laser);
            Hide(_snapLayer);
            // The spotlight is for the audience while presenting, not for the picture
            Hide(_spotlight);
            Hide(_spotElement);
            // The background comes as a picture of its own (the camera is a picture of the graphics card, which isn't rendered here)
            Hide(_cardBackground);
            Hide(_board);
            if (only != null)
            {
                foreach (UIElement child in _surface.Children)
                {
                    if (child != _stage)
                    {
                        Hide(child);
                    }
                }
                Hide(_frozen);
                foreach (UIElement child in _ink.Children.Cast<UIElement>().Concat(_animationLayer.Children.Cast<UIElement>()))
                {
                    if (child != only)
                    {
                        Hide(child);
                    }
                }
            }
            _surface.UpdateLayout();
            if (area is not { } part)
            {
                var bitmap = new RenderTargetBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
                bitmap.Render(_surface);
                bitmap.Freeze();
                return bitmap;
            }
            // Only the part: the surface through a brush whose view box is that part, not the whole monitor for every drawing
            var size = new Size(part.Width / dpi.DpiScaleX, part.Height / dpi.DpiScaleY);
            var brush = new VisualBrush(_surface)
            {
                Stretch = Stretch.Fill,
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = new Rect(part.X / dpi.DpiScaleX, part.Y / dpi.DpiScaleY, size.Width, size.Height)
            };
            var visual = new DrawingVisual();
            using (var context = visual.RenderOpen())
            {
                context.DrawRectangle(brush, null, new Rect(size));
            }
            var partBitmap = new RenderTargetBitmap(part.Width, part.Height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            partBitmap.Render(visual);
            partBitmap.Freeze();
            return partBitmap;
        }
        finally
        {
            foreach (var (element, visibility) in hidden)
            {
                element.Visibility = visibility;
            }
        }
    }

    /// <summary>
    /// One drawing as an image for an element of the editor: as it is shown (also zoomed), cut to its bounds
    /// </summary>
    private System.Drawing.Bitmap RenderElement(UIElement element, int width, int height, DpiScale dpi, out int x, out int y)
    {
        x = y = 0;
        var local = VisualTreeHelper.GetDescendantBounds(element);
        if (local.IsEmpty)
        {
            return null;
        }
        var bounds = element.TransformToVisual(_surface).TransformBounds(local);
        bounds.Inflate(2, 2);
        var pixels = new Int32Rect(
            (int)Math.Floor(Math.Max(0, bounds.X * dpi.DpiScaleX)),
            (int)Math.Floor(Math.Max(0, bounds.Y * dpi.DpiScaleY)),
            0, 0);
        pixels.Width = Math.Min(width, (int)Math.Ceiling(bounds.Right * dpi.DpiScaleX)) - pixels.X;
        pixels.Height = Math.Min(height, (int)Math.Ceiling(bounds.Bottom * dpi.DpiScaleY)) - pixels.Y;
        if (pixels.Width <= 0 || pixels.Height <= 0)
        {
            return null;
        }
        var rendered = RenderSurface(width, height, dpi, null, element, pixels);
        x = pixels.X;
        y = pixels.Y;
        return ToGdiBitmap(rendered);
    }

    /// <summary>
    /// The view follows the mouse: the point under it is the point of the monitor which is there, at the edge of the monitor the
    /// view is at the edge of the picture (like ZoomIt)
    /// </summary>
    private void FollowZoom(Point mouse)
    {
        if (!_zoomed)
        {
            return;
        }
        var matrix = Matrix.Identity;
        matrix.Scale(_zoom, _zoom);
        matrix.Translate(-mouse.X * (_zoom - 1), -mouse.Y * (_zoom - 1));
        _zoomTransform.Matrix = matrix;
        UpdateSelectionBox();
        if (_magnifier != null)
        {
            // The same in pixels of the screen: the point under the mouse stays where it is, around it the monitor is enlarged
            _followedAt = mouse;
            var dpi = VisualTreeHelper.GetDpi(this);
            int x = (int)Math.Round(mouse.X * dpi.DpiScaleX * (_zoom - 1) / _zoom);
            int y = (int)Math.Round(mouse.Y * dpi.DpiScaleY * (_zoom - 1) / _zoom);
            int width = (int)Math.Round(_monitorBounds.Width / _zoom);
            int height = (int)Math.Round(_monitorBounds.Height / _zoom);
            _magnifier.Show(new NativeRect(_monitorBounds.X + x, _monitorBounds.Y + y, width, height), _zoom);
        }
    }

    /// <summary>
    /// The registered keys, and what the mouse does with a key held (the shapes with the pen, the wheel), in the panel of the capture window
    /// </summary>
    private IList<KeyHelpRow> HelpRows()
    {
        var rows = CaptureKeyHelp.GetRows(_keys.Bindings, null);
        // After the colours: the keys held while drawing (ZoomIt's shapes); the wheel and the right click at the end
        int index = rows.Select((row, i) => (row, i)).Where(entry => entry.row.Description == _texts.KeyColorNumber).Select(entry => entry.i + 1).FirstOrDefault();
        foreach (var action in KeyActions.Where(action => action.Input != KeyMouse.None))
        {
            var keys = Chords(action.Id).Select(chord => chord.DisplayText).Distinct().ToList();
            if (keys.Count == 0)
            {
                continue;
            }
            var row = new KeyHelpRow(keys, action.Description);
            if (action.Input == KeyMouse.Drag)
            {
                rows.Insert(index++, row);
            }
            else
            {
                rows.Add(row);
            }
        }
        return rows;
    }

    /// <summary>
    /// A camera, capture card, mirrored window, whiteboard or blackboard covers the desktop
    /// </summary>
    private bool HasBackground => _cardSource != null || _windowSource != null || _cardStarting || _board.Visibility == Visibility.Visible;

    private void RemoveBackground()
    {
        StopCard();
        _board.Visibility = Visibility.Collapsed;
        UpdateToolbar();
    }

    /// <summary>
    /// K or the Board button: the whiteboard, then the blackboard, then the desktop again
    /// </summary>
    private void NextBoard()
    {
        bool board = _board.Visibility == Visibility.Visible;
        if (board && ReferenceEquals(_board.Background, Brushes.Black))
        {
            _board.Visibility = Visibility.Collapsed;
            UpdateToolbar();
            return;
        }
        StopCard();
        _board.Background = board ? Brushes.Black : Brushes.White;
        _board.Visibility = Visibility.Visible;
        UpdateToolbar();
    }

    /// <summary>
    /// The whiteboard or the blackboard (ZoomIt's W and K, PowerPoint's W and B), again the desktop
    /// </summary>
    private void ToggleBoard(Brush brush)
    {
        bool show = _board.Visibility != Visibility.Visible || !ReferenceEquals(_board.Background, brush);
        if (show)
        {
            StopCard();
        }
        _board.Background = brush;
        _board.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        UpdateToolbar();
    }

    /// <summary>
    /// Closing (or giving the keys away) on the key press sends its release to the window below, which never saw the press, and
    /// some applications act on it: a browser leaves full screen on the release of Esc. Like the capture window, wait for it.
    /// </summary>
    private void ActOnRelease(Key key, Action action)
    {
        _pendingKey = key;
        _pendingAction = action;
    }

    private void OnKeyUp(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == _pendingKey)
        {
            e.Handled = true;
        }
        RunPendingKey(key);
    }

    private void RunPendingKey(Key key)
    {
        if (_pendingKey == Key.None || key != _pendingKey)
        {
            return;
        }
        var action = _pendingAction;
        _pendingKey = Key.None;
        _pendingAction = null;
        action?.Invoke();
    }

    /// <summary>
    /// The drawing follows the part it was snapped to, at the point in ink coordinates, with the snap level of now
    /// </summary>
    private void Follow(UIElement element, Point point)
    {
        if (!_snapOn || HasBackground)
        {
            return;
        }
        IObservable<UiAutomationTrackedBounds> bounds;
        NativeRect snapped;
        try
        {
            bounds = _snapper.Follow(InkToScreen(point), _snapLevel, out snapped);
        }
        catch (Exception ex)
        {
            Log.Debug("Can't follow the part", ex);
            return;
        }
        if (bounds == null)
        {
            return;
        }
        var following = new Following(this, element, snapped);
        _followers[element] = following;
        // The values come on the tracker's thread
        following.Subscription = bounds.Subscribe(
            value => { _ = Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => following.Update(value))); },
            ex => Log.Debug("Following a part ended", ex),
            () => { _ = Dispatcher.BeginInvoke(new Action(() => StopFollowing(element))); });
    }

    private void StopFollowing(UIElement element)
    {
        if (element == null || !_followers.TryGetValue(element, out var following))
        {
            return;
        }
        _followers.Remove(element);
        following.Subscription?.Dispose();
        // It stays where it was last, visible
        element.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// A drawing which follows a part: it moves by as much as the part moved since it was snapped to, and hides while the part is out of view
    /// </summary>
    private sealed class Following
    {
        private readonly GreenBoardWindow _window;
        private readonly UIElement _element;
        private readonly double _left;
        private readonly double _top;
        private readonly NativeRect _first;
        private UiAutomationTrackedBounds? _latest;

        public Following(GreenBoardWindow window, UIElement element, NativeRect snapped)
        {
            _window = window;
            _first = snapped;
            _element = element;
            // A path (arrow) has its points in the geometry and no position of its own
            _left = double.IsNaN(Canvas.GetLeft(element)) ? 0 : Canvas.GetLeft(element);
            _top = double.IsNaN(Canvas.GetTop(element)) ? 0 : Canvas.GetTop(element);
        }

        public IDisposable Subscription { get; set; }

        public void Update(UiAutomationTrackedBounds value)
        {
            if (!_window._followers.ContainsKey(_element))
            {
                return;
            }
            _latest = value;
            Apply();
        }

        /// <summary>
        /// The frozen picture stands still, the drawings with it: they move when the monitor is live again
        /// </summary>
        public void Apply()
        {
            if (_window._frozenOn || _latest is not { } latest)
            {
                return;
            }
            var dpi = VisualTreeHelper.GetDpi(_window);
            Canvas.SetLeft(_element, _left + (latest.Bounds.X - _first.X) / dpi.DpiScaleX);
            Canvas.SetTop(_element, _top + (latest.Bounds.Y - _first.Y) / dpi.DpiScaleY);
            _element.Visibility = latest.IsVisible ? Visibility.Visible : Visibility.Hidden;
        }
    }

    /// <summary>
    /// The tools which snap to the parts of the applications below: a click without dragging fits them around the part
    /// </summary>
    private static bool SnapsToElements(Tool tool) => tool is Tool.Rectangle or Tool.Ellipse or Tool.Redact or Tool.Step;

    /// <summary>
    /// A point of the drawings in the pixels of the screen (the drawings are in the units of the monitor, also while zoomed)
    /// </summary>
    private NativePoint InkToScreen(Point point)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        return new NativePoint((int)Math.Round(_monitorBounds.X + point.X * dpi.DpiScaleX), (int)Math.Round(_monitorBounds.Y + point.Y * dpi.DpiScaleY));
    }

    /// <summary>
    /// A rectangle of the screen in the units of the drawings
    /// </summary>
    private Rect ScreenToInk(NativeRect bounds)
    {
        var dpi = VisualTreeHelper.GetDpi(this);
        return new Rect((bounds.X - _monitorBounds.X) / dpi.DpiScaleX, (bounds.Y - _monitorBounds.Y) / dpi.DpiScaleY,
            bounds.Width / dpi.DpiScaleX, bounds.Height / dpi.DpiScaleY);
    }

    /// <summary>
    /// The part of the application under the point, in the units of the drawings, null when UI Automation knows none (yet)
    /// or a background covers the applications
    /// </summary>
    private Rect? ElementAt(Point point, int level)
    {
        if (HasBackground)
        {
            return null;
        }
        var bounds = _snapper.BoundsAt(InkToScreen(point), level);
        return bounds is { } found ? ScreenToInk(found) : null;
    }

    /// <summary>
    /// The faint frame around the part under the mouse, which a click takes
    /// </summary>
    private void UpdateSnap(Point point, bool snaps)
    {
        _snapRect = snaps && SnapAllowed && !_pointer && !_onBreak ? ElementAt(point, _snapLevel) : null;
        if (_snapRect is not { } rect)
        {
            HideSnap();
            return;
        }
        Canvas.SetLeft(_snapFrame, rect.X);
        Canvas.SetTop(_snapFrame, rect.Y);
        _snapFrame.Width = rect.Width;
        _snapFrame.Height = rect.Height;
        // Thin also while zoomed
        _snapFrame.StrokeThickness = 1.5 / _zoom;
        _snapFrame.Visibility = Visibility.Visible;
    }

    /// <summary>
    /// Snapping is on, and Alt isn't held to draw without it this once
    /// </summary>
    private bool SnapAllowed => _snapOn && !Chords(GreenBoardKeys.HoldNoSnap).Any(IsHeld);

    private void ToggleSnapping()
    {
        _snapOn = !_snapOn;
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.Snapping = _snapOn;
        }
        if (!_snapOn)
        {
            HideSnap();
        }
        UpdateToolbar();
        ShowHint(_snapOn ? _texts.SnappingOnHint : _texts.SnappingOffHint);
    }

    private void HideSnap()
    {
        _snapRect = null;
        _snapFrame.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// PageUp: the part around the one under the mouse, PageDown: back to the smaller one (like the capture window)
    /// </summary>
    private void ChangeSnapLevel(int change)
    {
        _snapLevel = Math.Max(0, _snapLevel + change);
        UpdateSnap(Mouse.GetPosition(_ink), SnapsToElements(_tool));
    }

    /// <summary>
    /// A rectangle a bit outside the part, an ellipse through the corners of that rectangle, so it encloses the part
    /// </summary>
    private void FitAround(Shape shape, Rect part)
    {
        double padding = shape.Fill != null ? 0 : Math.Max(3, _thickness);
        var rect = Rect.Inflate(part, padding, padding);
        if (shape is Ellipse)
        {
            rect = Rect.Inflate(rect, rect.Width * (Math.Sqrt(2) - 1) / 2, rect.Height * (Math.Sqrt(2) - 1) / 2);
        }
        // Nothing outside the monitor: at its edge the shape loses the padding on that side (the stroke is drawn inside)
        rect.Intersect(StageBounds());
        if (rect.IsEmpty)
        {
            rect = part;
        }
        Canvas.SetLeft(shape, rect.X);
        Canvas.SetTop(shape, rect.Y);
        shape.Width = rect.Width;
        shape.Height = rect.Height;
    }

    /// <summary>
    /// An arrow which ends on a part of an application: the tip stops at the edge of the part, on the line to its middle
    /// </summary>
    private Point SnapArrowTip(Point start, Point end)
    {
        if (_snapRect is not { } part || !part.Contains(end) || part.Contains(start))
        {
            return end;
        }
        // The tip goes to the side of the part nearest to the mouse, where the mouse is along that side
        var target = Rect.Inflate(part, 2, 2);
        double x = Math.Min(Math.Max(end.X, target.Left), target.Right);
        double y = Math.Min(Math.Max(end.Y, target.Top), target.Bottom);
        double left = end.X - target.Left, right = target.Right - end.X, top = end.Y - target.Top, bottom = target.Bottom - end.Y;
        double nearest = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
        if (nearest == left)
        {
            x = target.Left;
        }
        else if (nearest == right)
        {
            x = target.Right;
        }
        else if (nearest == top)
        {
            y = target.Top;
        }
        else
        {
            y = target.Bottom;
        }
        return new Point(x, y);
    }

    /// <summary>
    /// The monitor in ink coordinates
    /// </summary>
    private Rect StageBounds() => new Rect(0, 0, _stage.ActualWidth, _stage.ActualHeight);

    private void PlaceStep(Rect? part, Point point)
    {
        // After the highest step: deleting a step in the middle doesn't make two steps with the same number
        int number = _drawn.OfType<Grid>().Where(grid => StepTag.Equals(grid.Tag)).Select(grid => grid.Children.OfType<TextBlock>().FirstOrDefault())
            .Select(text => int.TryParse(text?.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        double size = Math.Max(22, _thickness * 5);
        var color = CurrentColor;
        var step = new Grid { Width = size, Height = size, Tag = StepTag };
        step.Children.Add(new Ellipse { Fill = new SolidColorBrush(color), Stroke = Brushes.White, StrokeThickness = Math.Max(1.5, size / 14) });
        step.Children.Add(new TextBlock
        {
            Text = number.ToString(CultureInfo.CurrentCulture),
            Foreground = color.R * 0.299 + color.G * 0.587 + color.B * 0.114 > 160 ? Brushes.Black : Brushes.White,
            FontWeight = FontWeights.Bold,
            FontSize = size * 0.55,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        var center = part is { } found ? found.TopLeft : point;
        // The whole step on the monitor, also at the corner of a part at its edge
        var bounds = StageBounds();
        center.X = Math.Max(bounds.Left + size / 2, Math.Min(center.X, bounds.Right - size / 2));
        center.Y = Math.Max(bounds.Top + size / 2, Math.Min(center.Y, bounds.Bottom - size / 2));
        Canvas.SetLeft(step, center.X - size / 2);
        Canvas.SetTop(step, center.Y - size / 2);
        AddDrawn(step);
        if (part != null)
        {
            Follow(step, point);
        }
    }

    private const string StepTag = "step";

    private void SelectTool(Tool tool)
    {
        CommitText();
        if (tool != Tool.Select)
        {
            Select(null);
        }
        _tool = tool;
        _snapLevel = 0;
        if (!SnapsToElements(tool))
        {
            HideSnap();
        }
        UpdateToolbar();
        if (tool == Tool.Blur && !_frozenOn)
        {
            _ = FreezeForBlurAsync();
        }
    }

    /// <summary>
    /// The mouse wheel: the size of the text which is typed or selected, otherwise the thickness
    /// </summary>
    private void OnWheel(int step)
    {
        if (_pointer)
        {
            return;
        }
        var modifiers = Keyboard.Modifiers;
        if (_onBreak && WheelIs(GreenBoardKeys.WheelBreak, modifiers))
        {
            ChangeBreak(step);
            return;
        }
        if ((_spotlightOn || _spotElementOn) && WheelIs(GreenBoardKeys.WheelSpotlight, modifiers))
        {
            _spotRadius = Math.Max(MinSpotRadius, Math.Min(MaxSpotRadius, _spotRadius * (step > 0 ? 1.15 : 1 / 1.15)));
            UpdateSpotlightSize();
            return;
        }
        if (ZoomFollows && WheelIs(GreenBoardKeys.WheelZoom, modifiers))
        {
            ChangeZoom(step);
            return;
        }
        if (WheelIs(GreenBoardKeys.WheelSize, modifiers))
        {
            ChangeSize(step);
        }
    }

    /// <summary>
    /// Larger (1) or smaller (-1): the text being typed, the selected picture or text, else the thickness of the pen
    /// </summary>
    private void ChangeSize(int step)
    {
        if (_editing != null)
        {
            _editing.FontSize = NextFontSize(_editing.FontSize, step);
            ShowHint(string.Format(_texts.TextSizeHint, Math.Round(_editing.FontSize)));
            return;
        }
        if (_selected is Image picture)
        {
            // The longer side grows or shrinks, the shape stays
            double width = picture.Width;
            double height = picture.Height;
            PushUndo(() =>
            {
                picture.Width = width;
                picture.Height = height;
                UpdateResolution(picture);
            }, picture);
            double longer = Math.Max(picture.Width, picture.Height);
            double size = Math.Max(16, Math.Min(1024, longer + step * Math.Max(4, Math.Round(longer / 8))));
            picture.Width *= size / longer;
            picture.Height *= size / longer;
            UpdateResolution(picture);
            UpdateSelectionBox();
            return;
        }
        if (_selected is TextBlock text)
        {
            double fontSize = text.FontSize;
            PushUndo(() => text.FontSize = fontSize, text);
            text.FontSize = NextFontSize(text.FontSize, step);
            UpdateSelectionBox();
            ShowHint(string.Format(_texts.TextSizeHint, Math.Round(text.FontSize)));
            return;
        }
        ChangeThickness(step);
    }

    private static double NextFontSize(double size, int step) => Math.Max(MinFontSize, Math.Min(MaxFontSize, size + step * Math.Max(2, Math.Round(size / 8))));

    /// <summary>
    /// The drawing under the point, the one drawn last first. Lines are hit near their stroke, texts anywhere in their box.
    /// </summary>
    private UIElement FindDrawnAt(Point point)
    {
        for (int i = _drawn.Count - 1; i >= 0; i--)
        {
            var element = _drawn[i];
            var local = _ink.TranslatePoint(point, element);
            switch (element)
            {
                case Shape shape:
                    var geometry = shape.RenderedGeometry;
                    if (geometry.StrokeContains(new Pen(Brushes.Black, Math.Max(shape.StrokeThickness, 12)), local)
                        || (shape.Fill != null && geometry.FillContains(local)))
                    {
                        return element;
                    }
                    break;
                case FrameworkElement other when new Rect(other.RenderSize).Contains(local):
                    return element;
            }
        }
        return null;
    }

    /// <summary>
    /// A moved drawing keeps its place in its own coordinates, the move is its RenderTransform
    /// </summary>
    private static TranslateTransform Offset(UIElement element)
    {
        if (element.RenderTransform is TranslateTransform translate)
        {
            return translate;
        }
        translate = new TranslateTransform();
        element.RenderTransform = translate;
        return translate;
    }

    private void Select(UIElement element)
    {
        _selected = element;
        UpdateSelectionBox();
    }

    private void UpdateSelectionBox()
    {
        if (_selected is not FrameworkElement element)
        {
            _selectionBox.Visibility = Visibility.Collapsed;
            return;
        }
        element.UpdateLayout();
        var bounds = element is Shape shape
            ? shape.RenderedGeometry.GetRenderBounds(new Pen(Brushes.Black, shape.StrokeThickness))
            : new Rect(element.RenderSize);
        // The drawing is in the zoomed stage, the box over it is not: through their common ancestor
        bounds = element.TransformToVisual(_pointerLayer).TransformBounds(bounds);
        bounds.Inflate(4, 4);
        Canvas.SetLeft(_selectionBox, bounds.X);
        Canvas.SetTop(_selectionBox, bounds.Y);
        _selectionBox.Width = bounds.Width;
        _selectionBox.Height = bounds.Height;
        _selectionBox.Visibility = Visibility.Visible;
    }

    private void RemoveSelected()
    {
        if (_selected == null)
        {
            return;
        }
        RemoveDrawn(_selected);
    }

    /// <summary>
    /// Delete without a selection: the drawing drawn last goes
    /// </summary>
    private void RemoveLast()
    {
        CommitText();
        if (_drawn.Count > 0)
        {
            RemoveDrawn(_drawn[_drawn.Count - 1]);
        }
    }

    /// <summary>
    /// A new drawing, at the end or at the index in the ink (a text where its text box was)
    /// </summary>
    private void AddDrawn(UIElement element, int inkIndex = -1)
    {
        var layer = LayerOf(element);
        if (inkIndex < 0)
        {
            layer.Children.Add(element);
        }
        else
        {
            layer.Children.Insert(inkIndex, element);
        }
        _drawn.Add(element);
        PushUndo(() => RemoveFromBoard(element));
    }

    /// <summary>
    /// The drawing goes, undo puts it back at its place in the order
    /// </summary>
    private void RemoveDrawn(UIElement element)
    {
        int drawnIndex = _drawn.IndexOf(element);
        var layer = LayerOf(element);
        int inkIndex = layer.Children.IndexOf(element);
        if (drawnIndex < 0)
        {
            return;
        }
        RemoveFromBoard(element);
        PushUndo(() =>
        {
            _drawn.Insert(Math.Min(drawnIndex, _drawn.Count), element);
            layer.Children.Insert(Math.Max(0, Math.Min(inkIndex, layer.Children.Count)), element);
        });
    }

    /// <summary>
    /// Where a drawing is: the animations have their own layer, the others are in the ink
    /// </summary>
    private Canvas LayerOf(UIElement element) => element is Image picture && _players.ContainsKey(picture) ? _animationLayer : _ink;

    private void RemoveFromBoard(UIElement element)
    {
        _drawn.Remove(element);
        var layer = LayerOf(element);
        layer.Children.Remove(element);
        if (layer == _ink)
        {
            RedrawInkCache();
        }
        StopFollowing(element);
        if (element == _selected)
        {
            Select(null);
        }
    }

    /// <summary>
    /// What undo does to take back the last change. Resizing the same drawing again and again is one change.
    /// </summary>
    private void PushUndo(Action revert, UIElement resized = null)
    {
        if (resized != null && _undo.Count > 0 && _undo.Peek().Resized == resized)
        {
            return;
        }
        _undo.Push(new UndoStep(revert, resized));
    }

    private sealed class UndoStep
    {
        public UndoStep(Action revert, UIElement resized)
        {
            Revert = revert;
            Resized = resized;
        }

        public Action Revert { get; }

        public UIElement Resized { get; }
    }

    /// <summary>
    /// The live picture of a camera or capture card as the background, or the desktop again.
    /// The device which was used last (also by the capture from a capture card) when none is given.
    /// </summary>
    private async Task ToggleCardAsync(string device)
    {
        if (_cardStarting)
        {
            return;
        }
        if (_cardSource != null && device == null)
        {
            StopCard();
            return;
        }
        if (device == null && await OpenCardPickerAsync())
        {
            // Several devices: the pick starts one
            return;
        }
        StopCard();
        // The clicks of the pointer would go to the applications under the picture
        SetPointer(false);
        var coreConfiguration = IniConfigRegistry.GetSection<ICoreConfiguration>();
        bool sameDevice = device == null || string.Equals(device, coreConfiguration?.CaptureDevice, StringComparison.OrdinalIgnoreCase);
        device ??= coreConfiguration?.CaptureDevice;
        string format = sameDevice ? coreConfiguration?.CaptureDeviceFormat : null;
        _cardStarting = true;
        try
        {
            // No more pixels than the monitor shows: a 4K picture on a smaller monitor is only work for every frame
            var source = await CaptureDeviceSource.StartAsync(device, format, largest: new NativeSize(_monitorBounds.Width, _monitorBounds.Height));
            if (!IsLoaded)
            {
                // GreenBoard was closed while the device started
                source.Dispose();
                return;
            }
            _cardSource = source;
            _cardSource.Closed += OnCardClosed;
            _cardImage.CaptureSource = _cardSource;
            _cardBackground.Visibility = Visibility.Visible;
            _board.Visibility = Visibility.Collapsed;
            ShowHint(string.Format(_texts.CaptureCardHintKeys, _cardSource.Device.Name, KeysText(GreenBoardKeys.Camera)));
            if (IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.CaptureCardSound != false)
            {
                _ = StartCardSoundAsync(source);
            }
        }
        catch (CaptureDeviceException ex)
        {
            ShowHint(string.Format(_texts.CaptureCardFailed, ex.DeviceName ?? string.Empty));
        }
        catch (Exception)
        {
            ShowHint(string.Format(_texts.CaptureCardFailed, device ?? string.Empty));
        }
        finally
        {
            _cardStarting = false;
            UpdateToolbar();
        }
    }

    /// <summary>
    /// The camera, capture card or mirrored window is no longer the background
    /// </summary>
    private void StopCard()
    {
        StopWindow();
        var source = _cardSource;
        if (source == null)
        {
            return;
        }
        _cardSource = null;
        StopCardSound();
        source.Closed -= OnCardClosed;
        _cardImage.CaptureSource = null;
        _cardBackground.Visibility = Visibility.Collapsed;
        source.Dispose();
        UpdateToolbar();
    }

    /// <summary>
    /// A window mirrored over the whole monitor (scaled with its aspect ratio kept), with the mouse cursor so you can point in it on your own
    /// monitor. Clicks on the mirror don't reach the window.
    /// </summary>
    private async Task MirrorWindowAsync(IntPtr window, string title)
    {
        if (_cardStarting)
        {
            return;
        }
        StopCard();
        SetPointer(false);
        _cardStarting = true;
        try
        {
            bool contentOnly = IniConfigRegistry.GetSection<IGreenBoardConfiguration>()?.MirrorContentOnly != false;
            var source = await LiveCaptureSource.StartForWindowAsync(window, includeCursor: true, contentOnly: contentOnly);
            if (source == null)
            {
                ShowHint(string.Format(_texts.MirrorFailed, title));
                return;
            }
            if (!IsLoaded)
            {
                source.Dispose();
                return;
            }
            _windowSource = source;
            _mirroredWindow = window;
            _mirroredTitle = title;
            _windowSource.Closed += OnCardClosed;
            _cardImage.CaptureSource = _windowSource;
            _cardBackground.Visibility = Visibility.Visible;
            _board.Visibility = Visibility.Collapsed;
            ShowHint(string.Format(_texts.MirrorHintKeys, title, KeysText(GreenBoardKeys.MirrorActive)));
        }
        catch (Exception ex)
        {
            Log.Warn($"Mirroring window {window} failed: {ex.Message}");
            ShowHint(string.Format(_texts.MirrorFailed, title));
        }
        finally
        {
            _cardStarting = false;
            UpdateToolbar();
        }
    }

    private void StopWindow()
    {
        var source = _windowSource;
        if (source == null)
        {
            return;
        }
        _windowSource = null;
        source.Closed -= OnCardClosed;
        _cardImage.CaptureSource = null;
        _cardBackground.Visibility = Visibility.Collapsed;
        source.Dispose();
        UpdateToolbar();
    }

    /// <summary>
    /// The device was unplugged or another application took it, or the mirrored window closed
    /// </summary>
    private void OnCardClosed(object sender, EventArgs e)
    {
        _ = Dispatcher.BeginInvoke(new Action(() =>
        {
            if (ReferenceEquals(sender, _cardSource) || ReferenceEquals(sender, _windowSource))
            {
                StopCard();
            }
        }));
    }

    /// <summary>
    /// Play the sound of the device while it is the background, when it has one
    /// </summary>
    private async Task StartCardSoundAsync(CaptureDeviceSource source)
    {
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        double volume = Math.Max(0, Math.Min(100, configuration?.CaptureCardVolume ?? 100)) / 100.0;
        CaptureDeviceSound sound;
        try
        {
            // null: the device has no sound (e.g. a webcam without microphone)
            sound = await CaptureDeviceSound.StartAsync(source.Device, volume);
        }
        catch (Exception ex)
        {
            Log.Warn($"Playing the sound of '{source.Device.Name}' failed: {ex.Message}");
            if (ReferenceEquals(source, _cardSource))
            {
                ShowHint(string.Format(_texts.CaptureCardSoundFailed, source.Device.Name));
            }
            return;
        }
        if (!ReferenceEquals(source, _cardSource) || _cardSound != null)
        {
            // The card was switched off (or the sound started twice) meanwhile
            sound?.Dispose();
            return;
        }
        _cardSound = sound;
    }

    private void StopCardSound()
    {
        _cardSound?.Dispose();
        _cardSound = null;
    }

    private void OnCardMenuOpening(object sender, ContextMenuEventArgs e) => _ = FillCardMenuAsync(null);

    /// <summary>
    /// V or the button: the cameras, capture cards and windows are offered to pick one. With only one camera or capture card and no
    /// window to mirror, that one starts.
    /// </summary>
    /// <returns>true when the picker is open</returns>
    private async Task<bool> OpenCardPickerAsync()
    {
        var devices = await FindCardsAsync();
        if (devices.Count < 2 || !IsLoaded)
        {
            return false;
        }
        await FillCardMenuAsync(devices);
        var menu = _cardButton.ContextMenu;
        // Over its button, or in the middle of the monitor when the bar isn't shown
        bool onButton = _cardButton.IsVisible;
        menu.PlacementTarget = onButton ? _cardButton : _surface;
        menu.Placement = onButton ? PlacementMode.Top : PlacementMode.Center;
        void Reset(object sender, RoutedEventArgs e)
        {
            // A right click opens it at the mouse again
            menu.Closed -= Reset;
            menu.ClearValue(ContextMenu.PlacementTargetProperty);
            menu.ClearValue(ContextMenu.PlacementProperty);
        }
        menu.Closed += Reset;
        menu.IsOpen = true;
        return true;
    }

    private static async Task<IReadOnlyList<CaptureDeviceInfo>> FindCardsAsync()
    {
        try
        {
            return await CaptureDeviceInfo.FindAllAsync();
        }
        catch (Exception)
        {
            return Array.Empty<CaptureDeviceInfo>();
        }
    }

    /// <summary>
    /// The devices to pick from, then the sound: on or off, and its volume
    /// </summary>
    /// <param name="devices">The devices, null to look for them</param>
    private async Task FillCardMenuAsync(IReadOnlyList<CaptureDeviceInfo> devices)
    {
        var menu = _cardButton.ContextMenu;
        if (devices == null)
        {
            menu.Items.Clear();
            menu.Items.Add(new MenuItem { Header = _texts.CaptureCardSearching, IsEnabled = false });
            devices = await FindCardsAsync();
        }
        menu.Items.Clear();
        if (devices.Count == 0)
        {
            menu.Items.Add(new MenuItem { Header = _texts.CaptureCardNone, IsEnabled = false });
            return;
        }
        // The one shown, else the one used last
        string current = _cardSource?.Device.Id ?? IniConfigRegistry.GetSection<ICoreConfiguration>()?.CaptureDevice;
        foreach (var info in devices)
        {
            var item = new MenuItem { Header = info.Name, IsChecked = string.Equals(current, info.Id, StringComparison.OrdinalIgnoreCase) };
            string id = info.Id;
            item.Click += (_, _) => _ = ToggleCardAsync(id);
            menu.Items.Add(item);
        }
        menu.Items.Add(new System.Windows.Controls.Separator());
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        var soundItem = new MenuItem { Header = _texts.CaptureCardSound, IsCheckable = true, IsChecked = configuration?.CaptureCardSound != false, StaysOpenOnClick = true };
        soundItem.Click += (_, _) =>
        {
            if (configuration != null)
            {
                configuration.CaptureCardSound = soundItem.IsChecked;
            }
            if (!soundItem.IsChecked)
            {
                StopCardSound();
            }
            else if (_cardSource != null && _cardSound == null)
            {
                _ = StartCardSoundAsync(_cardSource);
            }
        };
        menu.Items.Add(soundItem);
        var volume = new Slider
        {
            Minimum = 0,
            Maximum = 100,
            Width = 140,
            SmallChange = 5,
            LargeChange = 10,
            IsMoveToPointEnabled = true,
            Value = Math.Max(0, Math.Min(100, configuration?.CaptureCardVolume ?? 100)),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(volume, _texts.CaptureCardVolume);
        volume.ValueChanged += (_, e) =>
        {
            int value = (int)Math.Round(e.NewValue);
            if (configuration != null)
            {
                configuration.CaptureCardVolume = value;
            }
            if (_cardSound != null)
            {
                _cardSound.Volume = value / 100.0;
            }
        };
        var volumeRow = new StackPanel { Orientation = Orientation.Horizontal };
        volumeRow.Children.Add(new TextBlock { Text = _texts.CaptureCardVolume, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
        volumeRow.Children.Add(volume);
        menu.Items.Add(new MenuItem { Header = volumeRow, StaysOpenOnClick = true });
    }

    /// <summary>
    /// The windows which can be mirrored: the application windows which aren't minimized (those send no pictures), not GreenBoard's own
    /// </summary>
    private IEnumerable<IInteropWindow> MirrorableWindows()
    {
        if (!LiveCaptureSource.IsSupported)
        {
            return Enumerable.Empty<IInteropWindow>();
        }
        var own = new WindowInteropHelper(this).Handle;
        var bar = _barWindow == null ? IntPtr.Zero : new WindowInteropHelper(_barWindow).Handle;
        return WindowHelper.GetTopLevelWindows()
            .Where(window => window.Handle != own && window.Handle != bar && !window.IsMinimized() && !string.IsNullOrEmpty(window.GetCaption()));
    }

    /// <summary>
    /// The application window which is in front now, unless it is GreenBoard itself
    /// </summary>
    private void RememberActiveWindow()
    {
        var active = WindowHelper.GetActiveWindow();
        if (active == null)
        {
            return;
        }
        var own = IsLoaded ? new WindowInteropHelper(this).Handle : IntPtr.Zero;
        var bar = _barWindow == null ? IntPtr.Zero : new WindowInteropHelper(_barWindow).Handle;
        if (active.Handle != own && active.Handle != bar)
        {
            _activeWindow = active.Handle;
        }
    }

    /// <summary>
    /// W: the window which was active before GreenBoard is mirrored, W again shows the desktop. Without such a window, the list.
    /// </summary>
    private void MirrorActiveWindow()
    {
        if (_windowSource != null)
        {
            StopCard();
            return;
        }
        var window = _activeWindow == IntPtr.Zero ? null : MirrorableWindows().FirstOrDefault(w => w.Handle == _activeWindow);
        if (window == null)
        {
            OpenWindowList();
            return;
        }
        _ = MirrorWindowAsync(window.Handle, window.GetCaption());
    }

    /// <summary>
    /// Shift+W or the Window button: the windows are offered to pick one
    /// </summary>
    private void OpenWindowList()
    {
        var menu = _windowButton.ContextMenu;
        FillWindowMenu(menu);
        // Over its button, or in the middle of the monitor when the bar isn't shown
        bool onButton = _windowButton.IsVisible;
        menu.PlacementTarget = onButton ? _windowButton : _surface;
        menu.Placement = onButton ? PlacementMode.Top : PlacementMode.Center;
        void Reset(object sender, RoutedEventArgs e)
        {
            menu.Closed -= Reset;
            menu.ClearValue(ContextMenu.PlacementTargetProperty);
            menu.ClearValue(ContextMenu.PlacementProperty);
        }
        menu.Closed += Reset;
        menu.IsOpen = true;
    }

    /// <summary>
    /// The windows to mirror, and whether title bar and frame are left out
    /// </summary>
    private void FillWindowMenu(ContextMenu windowMenu)
    {
        windowMenu.Items.Clear();
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        var contentOnly = new MenuItem { Header = _texts.MirrorContentOnly, IsCheckable = true, IsChecked = configuration?.MirrorContentOnly != false, StaysOpenOnClick = true };
        contentOnly.Click += (_, _) =>
        {
            if (configuration != null)
            {
                configuration.MirrorContentOnly = contentOnly.IsChecked;
            }
            if (_windowSource != null)
            {
                // Shown again with or without title bar and frame
                _ = MirrorWindowAsync(_mirroredWindow, _mirroredTitle);
            }
        };
        windowMenu.Items.Add(contentOnly);
        windowMenu.Items.Add(new System.Windows.Controls.Separator());
        var mirrored = _windowSource == null ? IntPtr.Zero : _mirroredWindow;
        foreach (var window in MirrorableWindows())
        {
            string title = window.GetCaption();
            var handle = window.Handle;
            var item = new MenuItem
            {
                Header = new TextBlock { Text = title, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis },
                IsChecked = handle == mirrored
            };
            AutomationProperties.SetName(item, title);
            try
            {
                using var icon = window.GetDisplayIcon(false);
                if (icon != null)
                {
                    item.Icon = new Image { Source = icon.ToBitmapSource(), Width = 16, Height = 16 };
                }
            }
            catch (Exception ex)
            {
                Log.Debug($"No icon for window {handle}: {ex.Message}");
            }
            item.Click += (_, _) =>
            {
                _ = MirrorWindowAsync(handle, title);
            };
            windowMenu.Items.Add(item);
        }
        if (windowMenu.Items.Count == 2)
        {
            windowMenu.Items.Add(new MenuItem { Header = _texts.MirrorNone, IsEnabled = false });
        }
    }

    /// <summary>
    /// The emoji picker of the editor above its button, a pick selects the emoji tool
    /// </summary>
    private void OpenEmojiPicker()
    {
        CommitText();
        if (_emojiPopup == null)
        {
            var viewModel = new EmojiPickerViewModel(IniConfigRegistry.GetSection<IEditorConfiguration>());
            viewModel.Picked += (_, args) =>
            {
                _emoji = args.Emoji;
                _emojiPopup.IsOpen = false;
                SelectTool(Tool.Emoji);
                Activate();
            };
            _emojiPopup = new Popup
            {
                PlacementTarget = _emojiButton,
                Placement = PlacementMode.Top,
                StaysOpen = false,
                AllowsTransparency = true,
                Child = new Border
                {
                    Width = 380,
                    Height = 360,
                    CornerRadius = new CornerRadius(6),
                    Background = ThemeManager.Instance.BackgroundBrush,
                    BorderBrush = ThemeManager.Instance.BorderBrush,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(4),
                    Child = new EmojiPicker { DataContext = viewModel }
                }
            };
        }
        _emojiPopup.IsOpen = true;
    }

    private void PlaceEmoji(Point at)
    {
        string emoji = _emoji;
        double size = 32 + _thickness * 6;
        var picture = new Image { Source = EmojiImage(emoji), Width = size, Height = size, Stretch = Stretch.Uniform, Tag = new Func<int, ImageSource>(pixels => EmojiImage(emoji, pixels)) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        UpdateResolution(picture);
        AutomationProperties.SetName(picture, _emoji);
        Canvas.SetLeft(picture, at.X - size / 2);
        Canvas.SetTop(picture, at.Y - size / 2);
        AddDrawn(picture);
        // Like the editor: the placed emoji or stamp is selected, to move or size it right away
        SelectTool(Tool.Select);
        Select(picture);
    }

    /// <summary>
    /// The stamps of the stamps library above their button, by category, a pick selects the stamp tool
    /// </summary>
    private void OpenStampPicker()
    {
        CommitText();
        if (_stamps == null)
        {
            ShowHint(_texts.StampsNone);
            return;
        }
        var stamps = _stamps.GetStamps();
        var groups = new StackPanel();
        // Add, name, tag and delete stamps in the window of the Stamps plugin; its stamps are read again at the next opening
        var edit = new Button
        {
            Content = _texts.EditStamps,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(4),
            Padding = new Thickness(8, 2, 8, 2)
        };
        edit.Click += (_, _) =>
        {
            _stampPopup.IsOpen = false;
            _stampImages.Clear();
            _stamps.ShowManager(this);
        };
        groups.Children.Add(edit);
        foreach (var category in stamps.GroupBy(stamp => stamp.Category).OrderBy(group => group.Key, StringComparer.CurrentCultureIgnoreCase))
        {
            if (!string.IsNullOrEmpty(category.Key))
            {
                groups.Children.Add(new TextBlock { Text = category.Key, FontWeight = FontWeights.SemiBold, Foreground = ThemeManager.Instance.ForegroundBrush, Margin = new Thickness(4, 6, 4, 2) });
            }
            var wrap = new WrapPanel();
            foreach (var stamp in category)
            {
                var button = new Button
                {
                    Width = 56,
                    Height = 56,
                    Margin = new Thickness(2),
                    Padding = new Thickness(4),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    ToolTip = stamp.Name,
                    Content = new Image { Source = StampImage(stamp.Key, StampPickerImageSize), Stretch = Stretch.Uniform }
                };
                AutomationProperties.SetName(button, stamp.Name);
                string key = stamp.Key;
                button.Click += (_, _) =>
                {
                    _stampKey = key;
                    _stampPopup.IsOpen = false;
                    SelectTool(Tool.Stamp);
                    Activate();
                };
                wrap.Children.Add(button);
            }
            groups.Children.Add(wrap);
        }
        _stampPopup ??= new Popup
        {
            PlacementTarget = _stampButton ?? (UIElement)_toolbar,
            Placement = PlacementMode.Top,
            StaysOpen = false,
            AllowsTransparency = true
        };
        _stampPopup.Child = new Border
        {
            Width = 380,
            MaxHeight = 400,
            CornerRadius = new CornerRadius(6),
            // Like the emoji and clock popups: in the colours of Greenshot's theme
            Background = ThemeManager.Instance.BackgroundBrush,
            BorderBrush = ThemeManager.Instance.BorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = groups }
        };
        _stampPopup.IsOpen = true;
    }

    private ImageSource StampImage(string key, int size = StampImageSize)
    {
        string cacheKey = key + "|" + size;
        if (!_stampImages.TryGetValue(cacheKey, out var image))
        {
            image = _stamps?.CreateImage(key, size);
            _stampImages[cacheKey] = image;
        }
        return image;
    }

    private ImageSource EmojiImage(string emoji, int size = EmojiRenderSize)
    {
        string cacheKey = emoji + "|" + size;
        if (!_emojiImages.TryGetValue(cacheKey, out var source))
        {
            source = EmojiRenderer.GetBitmapSource(emoji, size);
            _emojiImages[cacheKey] = source;
        }
        return source;
    }

    /// <summary>
    /// Stamps and emoji are drawn for the size they have on the screen (also zoomed, and with the DPI), not stretched: a stamp which
    /// was made for 512 pixels is blurred when it is larger and has jagged edges when it is much smaller. The picture knows how to
    /// draw itself again (its Tag), the sizes are powers of two, so only a few are made.
    /// </summary>
    private void UpdateResolution(Image picture)
    {
        if (picture?.Tag is not Func<int, ImageSource> render)
        {
            return;
        }
        var dpi = VisualTreeHelper.GetDpi(this);
        double needed = Math.Max(picture.Width, picture.Height) * Math.Max(dpi.DpiScaleX, dpi.DpiScaleY) * _zoom;
        if (_players.ContainsKey(picture))
        {
            // An animation draws every frame: about the size it has (in steps of 32 pixels, not the next power of two, so sizing it
            // doesn't make a new picture for every pixel), at most the monitor, more is never seen
            double monitor = Math.Max(_monitorBounds.Width, _monitorBounds.Height);
            int pixels = Math.Max(32, (int)Math.Min(monitor, Math.Ceiling(needed / 32) * 32));
            picture.Source = render(pixels);
            return;
        }
        int size = 64;
        while (size < needed && size < 4096)
        {
            size *= 2;
        }
        if (picture.Source is BitmapSource current && Math.Max(current.PixelWidth, current.PixelHeight) == size)
        {
            return;
        }
        var source = render(size);
        if (source != null)
        {
            picture.Source = source;
        }
    }

    private void UpdateResolutions()
    {
        foreach (var picture in _drawn.OfType<Image>())
        {
            UpdateResolution(picture);
        }
    }

    private void PlaceStamp(Point at)
    {
        if (_stampKey == null || StampImage(_stampKey) is not BitmapSource image || image.PixelWidth == 0 || image.PixelHeight == 0)
        {
            return;
        }
        // The longer side follows the thickness, the shape stays
        double longer = 64 + _thickness * 12;
        double factor = longer / Math.Max(image.PixelWidth, image.PixelHeight);
        string key = _stampKey;
        var picture = new Image { Source = image, Width = image.PixelWidth * factor, Height = image.PixelHeight * factor, Stretch = Stretch.Uniform, Tag = new Func<int, ImageSource>(pixels => StampImage(key, pixels)) };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        UpdateResolution(picture);
        Canvas.SetLeft(picture, at.X - picture.Width / 2);
        Canvas.SetTop(picture, at.Y - picture.Height / 2);
        AddDrawn(picture);
        // Like the editor: the placed emoji or stamp is selected, to move or size it right away
        SelectTool(Tool.Select);
        Select(picture);
    }

    /// <summary>
    /// The animations (Greenshot's own and those of the Animations folder) above their button, by category; a preview plays while
    /// the mouse is over it, a pick selects the animation tool. Without the animations turned on a hint says where to turn them on.
    /// </summary>
    private void OpenAnimationPicker()
    {
        CommitText();
        if (_keyConfiguration?.Animations != true || !LottieRuntime.IsDownloaded || !LottieRuntime.EnsureLoaded())
        {
            ShowHint(_texts.AnimationsOff);
            return;
        }
        var groups = new StackPanel();
        var open = new Button
        {
            Content = _texts.OpenAnimationsFolder,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(4),
            Padding = new Thickness(8, 2, 8, 2)
        };
        open.Click += (_, _) =>
        {
            _animationPopup.IsOpen = false;
            GreenBoardSettingsView.OpenAnimationsFolder();
        };
        groups.Children.Add(open);
        var entries = AnimationLibrary.List(_texts.AnimationsOwnCategory);
        int previewSize = (int)Math.Round(48 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        foreach (var category in entries.GroupBy(entry => entry.Category))
        {
            if (!string.IsNullOrEmpty(category.Key))
            {
                groups.Children.Add(new TextBlock { Text = category.Key, FontWeight = FontWeights.SemiBold, Foreground = ThemeManager.Instance.ForegroundBrush, Margin = new Thickness(4, 6, 4, 2) });
            }
            var wrap = new WrapPanel();
            foreach (var entry in category)
            {
                var animation = AnimationLibrary.Get(entry.Key);
                if (animation == null)
                {
                    continue;
                }
                // A frame from the middle: many animations start empty
                var still = LottiePlayer.Still(animation, previewSize, 0.5);
                var preview = new Image { Source = still, Stretch = Stretch.Uniform };
                var button = new Button
                {
                    Width = 56,
                    Height = 56,
                    Margin = new Thickness(2),
                    Padding = new Thickness(4),
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    ToolTip = entry.Name,
                    Content = preview
                };
                AutomationProperties.SetName(button, entry.Name);
                LottiePlayer hover = null;
                button.MouseEnter += (_, _) =>
                {
                    hover ??= new LottiePlayer(animation, preview);
                    preview.Source = hover.Resize(previewSize);
                };
                button.MouseLeave += (_, _) =>
                {
                    hover?.Dispose();
                    hover = null;
                    preview.Source = still;
                };
                button.Unloaded += (_, _) =>
                {
                    hover?.Dispose();
                    hover = null;
                };
                string key = entry.Key;
                button.Click += (_, _) =>
                {
                    _animationKey = key;
                    _animationPopup.IsOpen = false;
                    SelectTool(Tool.Animation);
                    Activate();
                };
                wrap.Children.Add(button);
            }
            groups.Children.Add(wrap);
        }
        if (entries.Count == 0)
        {
            groups.Children.Add(new TextBlock { Text = string.Format(_texts.AnimationsNone, AnimationLibrary.Directory), TextWrapping = TextWrapping.Wrap, Foreground = ThemeManager.Instance.ForegroundBrush, Margin = new Thickness(4) });
        }
        _animationPopup ??= new Popup
        {
            PlacementTarget = _animationButton ?? (UIElement)_toolbar,
            Placement = PlacementMode.Top,
            StaysOpen = false,
            AllowsTransparency = true
        };
        _animationPopup.Child = new Border
        {
            Width = 380,
            MaxHeight = 400,
            CornerRadius = new CornerRadius(6),
            // Like the stamp picker: in the colours of Greenshot's theme
            Background = ThemeManager.Instance.BackgroundBrush,
            BorderBrush = ThemeManager.Instance.BorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4),
            Child = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = groups }
        };
        _animationPopup.IsOpen = true;
    }

    /// <summary>
    /// The animation at the point, playing in a loop; selected at once to move or size it, like a stamp. Its longer side follows the
    /// thickness, as for the stamps. Delete, undo and the pictures (Ctrl+C, S, D) treat it like every drawing (a picture takes the
    /// frame of the moment).
    /// </summary>
    private void PlaceAnimation(string key, Point at)
    {
        var animation = AnimationLibrary.Get(key);
        if (animation == null)
        {
            if (key != null)
            {
                ShowHint(string.Format(_texts.AnimationFailed, System.IO.Path.GetFileName(key)));
            }
            return;
        }
        double longer = 128 + _thickness * 16;
        double factor = longer / Math.Max(animation.Size.Width, animation.Size.Height);
        var picture = new Image { Width = animation.Size.Width * factor, Height = animation.Size.Height * factor, Stretch = Stretch.Uniform };
        var player = new LottiePlayer(animation, picture);
        _players[picture] = player;
        // Drawn again for the size it has on the screen (zoom, DPI), see UpdateResolution
        picture.Tag = new Func<int, ImageSource>(player.Resize);
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        UpdateResolution(picture);
        AutomationProperties.SetName(picture, animation.Name);
        Canvas.SetLeft(picture, at.X - picture.Width / 2);
        Canvas.SetTop(picture, at.Y - picture.Height / 2);
        AddDrawn(picture);
        SelectTool(Tool.Select);
        Select(picture);
    }

    /// <summary>
    /// The quick animation with the number (setting QuickAnimations) at its place: once, it goes away at its end; in a loop until the
    /// key again. The key while it plays stops it (and a once one starts again with the next press).
    /// </summary>
    private void ToggleQuickAnimation(int number)
    {
        if (_quickPlaying.TryGetValue(number, out var playing))
        {
            StopQuickAnimation(number, playing.Picture, playing.Player);
            return;
        }
        if (_keyConfiguration?.Animations != true || !LottieRuntime.IsDownloaded || !LottieRuntime.EnsureLoaded())
        {
            ShowHint(_texts.AnimationsOff);
            return;
        }
        var quick = QuickAnimation.Of(_keyConfiguration.QuickAnimations, number);
        if (string.IsNullOrEmpty(quick.Animation))
        {
            ShowHint(string.Format(_texts.QuickAnimationNone, number));
            return;
        }
        var animation = AnimationLibrary.Get(quick.Animation);
        if (animation == null)
        {
            ShowHint(string.Format(_texts.AnimationFailed, quick.Animation));
            return;
        }
        var monitor = new Size(_surface.ActualWidth, _surface.ActualHeight);
        var size = QuickAnimation.SizeOn(quick, monitor, animation.Size);
        var picture = new Image { Width = size.Width, Height = size.Height, Stretch = Stretch.Uniform };
        var player = new LottiePlayer(animation, picture) { Loop = quick.Loop };
        player.Finished += (_, _) => StopQuickAnimation(number, picture, player);
        var at = QuickAnimation.TopLeft(quick.Place, monitor, size, Mouse.GetPosition(_surface));
        Canvas.SetLeft(picture, at.X);
        Canvas.SetTop(picture, at.Y);
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        // Over the whole monitor it is drawn at most at full HD and enlarged by the graphics card: at 4K a quarter of the pixels to
        // draw and hand over each frame, confetti and the like look the same
        picture.Source = player.Resize((int)Math.Round(Math.Min(MaxQuickPixels, Math.Max(size.Width, size.Height) * scale)));
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.Linear);
        _quickLayer.Children.Add(picture);
        _quickPlaying[number] = (picture, player);
    }

    private const double MaxQuickPixels = 1920;

    private void StopQuickAnimation(int number, Image picture, LottiePlayer player)
    {
        if (_quickPlaying.TryGetValue(number, out var playing) && playing.Picture == picture)
        {
            _quickPlaying.Remove(number);
        }
        _quickLayer.Children.Remove(picture);
        player.Dispose();
    }

    private static bool IsModifier(Key key) => key is Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    /// <summary>
    /// Q: the next key is the number of the quick animation; the hint lists them
    /// </summary>
    private void StartQuickChoice()
    {
        if (_keyConfiguration?.Animations != true)
        {
            ShowHint(_texts.AnimationsOff);
            return;
        }
        var names = new List<string>();
        for (int number = 1; number <= QuickAnimation.Count; number++)
        {
            var quick = QuickAnimation.Of(_keyConfiguration.QuickAnimations, number);
            if (!string.IsNullOrEmpty(quick.Animation))
            {
                names.Add($"{number} {QuickAnimationName(quick)}");
            }
        }
        _quickPending = true;
        ShowHint(string.Format(_texts.QuickAnimationChoose, string.Join(" · ", names)));
    }

    private static string QuickAnimationName(QuickAnimation quick)
    {
        string key = quick.Animation.StartsWith(AnimationLibrary.OwnPrefix, StringComparison.Ordinal) ? quick.Animation.Substring(AnimationLibrary.OwnPrefix.Length) : quick.Animation;
        return AnimationLibrary.Readable(System.IO.Path.GetFileNameWithoutExtension(key));
    }

    /// <summary>
    /// Shift+Q and its button: the quick animations as buttons in an own window on another monitor (the presenter's), to play them with
    /// the mouse. It is left out of screen shares, recordings and captures and never takes the focus from GreenBoard.
    /// </summary>
    private void ToggleQuickPanel()
    {
        if (_quickPanel != null)
        {
            _quickPanel.Close();
            return;
        }
        if (_keyConfiguration?.Animations != true || !LottieRuntime.IsDownloaded || !LottieRuntime.EnsureLoaded())
        {
            ShowHint(_texts.AnimationsOff);
            return;
        }
        var buttons = new WrapPanel { Orientation = Orientation.Horizontal, MaxWidth = 3 * 150 };
        for (int number = 1; number <= QuickAnimation.Count; number++)
        {
            var quick = QuickAnimation.Of(_keyConfiguration.QuickAnimations, number);
            if (string.IsNullOrEmpty(quick.Animation))
            {
                continue;
            }
            var animation = AnimationLibrary.Get(quick.Animation);
            var preview = new Image { Width = 96, Height = 72, Stretch = Stretch.Uniform };
            if (animation != null)
            {
                preview.Source = LottiePlayer.Still(animation, 96, 0.5);
            }
            string name = $"{number}  {QuickAnimationName(quick)}";
            var button = new Button
            {
                Width = 140,
                Margin = new Thickness(3),
                Padding = new Thickness(4),
                Focusable = false,
                ToolTip = name,
                Content = new StackPanel
                {
                    Children =
                    {
                        preview,
                        new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }
                    }
                }
            };
            AutomationProperties.SetName(button, name);
            int chosen = number;
            button.Click += (_, _) => ToggleQuickAnimation(chosen);
            buttons.Children.Add(button);
        }
        if (buttons.Children.Count == 0)
        {
            buttons.Children.Add(new TextBlock { Text = string.Format(_texts.QuickAnimationNone, 1), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(6), Foreground = ThemeManager.Instance.ForegroundBrush });
        }
        SeeThroughWindow seeThrough = null;
        _quickPanel = new Window
        {
            Title = _texts.LabelQuickAnimations,
            ResizeMode = ResizeMode.NoResize,
            WindowStyle = WindowStyle.ToolWindow,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            Background = ThemeManager.Instance.BackgroundBrush,
            Content = new Border { Padding = new Thickness(4), Child = buttons }
        };
        _quickPanel.SourceInitialized += (_, _) =>
        {
            seeThrough = SeeThroughWindow.Apply(_quickPanel, excludeFromCapture: true);
            seeThrough.TakesNoFocus = true;
        };
        _quickPanel.ContentRendered += (_, _) => PlaceQuickPanel();
        _quickPanel.Closed += (_, _) =>
        {
            seeThrough?.Dispose();
            _quickPanel = null;
        };
        _quickPanel.Owner = this;
        _quickPanel.Show();
    }

    /// <summary>
    /// The panel in the middle of another monitor than GreenBoard's; with one monitor in the bottom right corner
    /// </summary>
    private void PlaceQuickPanel()
    {
        var handle = _quickPanel == null ? IntPtr.Zero : new WindowInteropHelper(_quickPanel).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }
        var bounds = InteropWindowFactory.CreateFor(handle).GetInfo().Bounds;
        var other = DisplayInfo.AllDisplayInfos.Select(display => display.Bounds).FirstOrDefault(display => !display.Equals(_monitorBounds));
        int x;
        int y;
        if (other.Width > 0)
        {
            x = other.X + (other.Width - bounds.Width) / 2;
            y = other.Y + (other.Height - bounds.Height) / 2;
        }
        else
        {
            x = _monitorBounds.X + _monitorBounds.Width - bounds.Width - 16;
            y = _monitorBounds.Y + _monitorBounds.Height - bounds.Height - 64;
        }
        User32Api.SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, WindowPos.SWP_NOSIZE | WindowPos.SWP_NOZORDER | WindowPos.SWP_NOACTIVATE);
    }

    /// <summary>
    /// .json and .lottie files dropped onto the board, while the animations are on
    /// </summary>
    private void OnDropAnimation(object sender, DragEventArgs e)
    {
        if (_keyConfiguration?.Animations != true || !e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return;
        }
        var at = e.GetPosition(_ink);
        foreach (string file in files.Where(AnimationLibrary.IsAnimationFile))
        {
            PlaceAnimation(file, at);
            at.Offset(24, 24);
        }
        e.Handled = true;
    }

    private void ToggleCursor()
    {
        _hideCursor = !_hideCursor;
        UpdateCursor();
        UpdateToolbar();
        ShowHint(_hideCursor ? WithKeys(_texts.CursorHiddenHintKeys, GreenBoardKeys.Cursor) : _texts.CursorShownHint);
    }

    /// <summary>
    /// Only over GreenBoard while drawing: in the pointer mode the mouse is over the applications below, their cursor shows
    /// </summary>
    private void UpdateCursor()
    {
        _surface.Cursor = (_hideCursor || _laserOn) && !_pointer ? Cursors.None : null;
        if (!_hideCursor || _pointer || _laserOn)
        {
            _tip.Visibility = Visibility.Collapsed;
        }
    }

    private void UpdateTip(Point position)
    {
        if (!_hideCursor || _pointer || _laserOn)
        {
            _tip.Visibility = Visibility.Collapsed;
            return;
        }
        double size = Math.Max(8, (_tool switch { Tool.Highlighter => _thickness * 4, Tool.Blur => BlurThickness, _ => _thickness }) * _zoom);
        _tip.Width = size;
        _tip.Height = size;
        _tip.Fill = new SolidColorBrush(CurrentColor);
        _tip.Stroke = CurrentColor == Colors.White ? Brushes.Black : Brushes.White;
        _tip.StrokeThickness = 1;
        Canvas.SetLeft(_tip, position.X - size / 2);
        Canvas.SetTop(_tip, position.Y - size / 2);
        _tip.Visibility = Visibility.Visible;
    }

    private void SelectColor(int index)
    {
        if (index < 0 || index > Palette.Length || (index == Palette.Length && _customColor == null))
        {
            return;
        }
        _colorIndex = index;
        UpdateToolbar();
    }

    private void ChangeThickness(int step)
    {
        if (_pointer)
        {
            return;
        }
        _thickness = Math.Max(MinThickness, Math.Min(MaxThickness, _thickness + step * (_thickness < 6 ? 1 : 2)));
        ShowHint(string.Format(_texts.ThicknessHint, _thickness));
    }

    /// <summary>
    /// Takes back the last change: a new drawing goes, a removed or cleared one comes back, a moved or resized one goes back to how it was
    /// </summary>
    private void Undo()
    {
        CommitText();
        if (_undo.Count == 0)
        {
            return;
        }
        _undo.Pop().Revert();
        if (_selected != null && !_drawn.Contains(_selected))
        {
            Select(null);
        }
        else
        {
            UpdateSelectionBox();
        }
    }

    private void ClearAll()
    {
        CommitText();
        Select(null);
        if (_drawn.Count > 0)
        {
            var drawn = _drawn.ToList();
            var ink = _ink.Children.Cast<UIElement>().ToList();
            var animations = _animationLayer.Children.Cast<UIElement>().ToList();
            PushUndo(() =>
            {
                foreach (var element in ink)
                {
                    _ink.Children.Add(element);
                }
                foreach (var element in animations)
                {
                    _animationLayer.Children.Add(element);
                }
                _drawn.AddRange(drawn);
            });
        }
        _drawn.Clear();
        _ink.Children.Clear();
        _animationLayer.Children.Clear();
        RedrawInkCache();
        foreach (var element in _followers.Keys.ToList())
        {
            StopFollowing(element);
        }
    }

    private void ToggleHelp()
    {
        if (_help.Visibility != Visibility.Visible)
        {
            // Read now: in the current language, with the current hotkey
            _help.Show(_texts.Title, HelpRows(), 16);
        }
        _help.Visibility = _help.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        PlacePresenterWindow();
    }

    /// <summary>
    /// The window of the keys and the hints: click-through, never active, left out of screen shares, recordings and captures
    /// </summary>
    private void CreatePresenterWindow()
    {
        _hint.Margin = new Thickness(0, 0, 0, 8);
        _help.VerticalAlignment = VerticalAlignment.Top;
        var content = new StackPanel { Children = { _hint, _help } };
        _presenterWindow = new Window
        {
            Title = _texts.Title,
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = false,
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = true,
            Background = Brushes.Transparent,
            SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -32000,
            Top = -32000,
            Content = content
        };
        _presenterWindow.SourceInitialized += (_, _) =>
        {
            _presenterSeeThrough = SeeThroughWindow.Apply(_presenterWindow, excludeFromCapture: true);
            _presenterSeeThrough.IsClickThrough = true;
            _presenterSeeThrough.TakesNoFocus = true;
            var handle = new WindowInteropHelper(_presenterWindow).Handle;
            var exStyle = (ExtendedWindowStyleFlags)User32Api.GetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE);
            User32Api.SetWindowLongWrapper(handle, WindowLongIndex.GWL_EXSTYLE, new IntPtr((uint)(exStyle | ExtendedWindowStyleFlags.WS_EX_TOOLWINDOW)));
        };
        // Its size changes with the text: it stays in the middle
        _presenterWindow.SizeChanged += (_, _) => PlacePresenterWindow();
        _presenterWindow.Closed += (_, _) => _presenterSeeThrough?.Dispose();
        Loaded += (_, _) =>
        {
            // A window can only own others once it has been shown
            _presenterWindow.Owner = this;
            _presenterWindow.Show();
        };
    }

    /// <summary>
    /// The keys and hints on the monitor with the mouse, in the middle (only a hint: near the top)
    /// </summary>
    private void PlacePresenterWindow()
    {
        var handle = _presenterWindow == null ? IntPtr.Zero : new WindowInteropHelper(_presenterWindow).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }
        var cursor = User32Api.GetCursorLocation();
        var monitor = DisplayInfo.AllDisplayInfos.FirstOrDefault(display => display.Bounds.Contains(cursor))?.Bounds ?? _monitorBounds;
        // The size it gets with the new text: when the size changes, the window itself is resized only after this
        _presenterWindow.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(_presenterWindow);
        var content = (FrameworkElement)_presenterWindow.Content;
        int width = (int)Math.Ceiling(content.ActualWidth * dpi.DpiScaleX);
        int height = (int)Math.Ceiling(content.ActualHeight * dpi.DpiScaleY);
        var bounds = InteropWindowFactory.CreateFor(handle).GetInfo().Bounds;
        int x = monitor.X + (monitor.Width - width) / 2;
        int y = _help.Visibility == Visibility.Visible ? monitor.Y + (monitor.Height - height) / 2 : monitor.Y + monitor.Height / 25;
        if (bounds.X != x || bounds.Y != y)
        {
            User32Api.SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, WindowPos.SWP_NOSIZE | WindowPos.SWP_NOZORDER | WindowPos.SWP_NOACTIVATE);
        }
    }

    private Border CreateToolbar()
    {
        // The grip: the bar is moved by dragging it anywhere outside its buttons, a right click picks the layout
        var grip = new TextBlock
        {
            Text = "⠿",
            ToolTip = WithKeys(_texts.MoveBarLayoutKeys, GreenBoardKeys.BarMonitor),
            FontSize = 18,
            Foreground = Brushes.Gray,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(4, 0, 4, 0),
            Cursor = Cursors.SizeAll
        };
        AutomationProperties.SetName(grip, WithKeys(_texts.MoveBarLayoutKeys, GreenBoardKeys.BarMonitor));
        _grip = grip;
        List<UIElement> group = null;
        void Group()
        {
            group = new List<UIElement>();
            _barGroups.Add(group);
        }
        void AddButton(UIElement element) => group.Add(element);
        void AddTool(Tool tool, string symbol, string name, string label)
        {
            var button = ToolbarButton(symbol, name, label, () => SelectTool(tool));
            _toolButtons[tool] = button;
            AddButton(button);
        }

        // Mode: who gets the mouse and the keys (GreenBoard or the applications below), and moving what is drawn
        _inputText = new TextBlock { Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 84, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _inputIndicator = new Border { Child = _inputText, CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(2, 4, 3, 4), MinHeight = 28, VerticalAlignment = VerticalAlignment.Center };
        // Screen readers announce the change
        AutomationProperties.SetLiveSetting(_inputText, AutomationLiveSetting.Polite);
        Group();
        AddButton(_inputIndicator);
        _pointerButton = ToolbarButton(BarIcon.TouchPointer, WithKeys(_texts.PointerKeys, GreenBoardKeys.Pointer), _texts.LabelPointer, () => SetPointer(!_pointer), drawsFirst: false);
        AddButton(_pointerButton);
        AddTool(Tool.Select, "✥", WithKeys(_texts.SelectKeys, GreenBoardKeys.Select), _texts.LabelSelect);

        // Draw
        Group();
        AddTool(Tool.Pen, BarIcon.InkingTool, WithKeys(_texts.PenKeys, GreenBoardKeys.Pen), _texts.LabelPen);
        AddTool(Tool.Highlighter, BarIcon.Highlight, WithKeys(_texts.HighlighterKeys, GreenBoardKeys.Highlighter), _texts.LabelHighlighter);
        AddTool(Tool.Line, "╱", _texts.Line, _texts.LabelLine);
        AddTool(Tool.Arrow, "➔", _texts.Arrow, _texts.LabelArrow);
        AddTool(Tool.Rectangle, "▭", _texts.Rectangle, _texts.LabelRectangle);
        AddTool(Tool.Ellipse, "◯", _texts.Ellipse, _texts.LabelEllipse);
        AddTool(Tool.Text, BarIcon.Font, WithKeys(_texts.TextKeys, GreenBoardKeys.Text), _texts.LabelText);
        AddTool(Tool.Step, "①", WithKeys(_texts.StepKeys, GreenBoardKeys.Step), _texts.LabelStep);

        // Cover
        Group();
        AddTool(Tool.Blur, "░", WithKeys(_texts.BlurKeys, GreenBoardKeys.Blur), _texts.LabelBlur);
        AddTool(Tool.Redact, "■", WithKeys(_texts.RedactKeys, GreenBoardKeys.Redact), _texts.LabelRedact);

        // Insert: emoji, stamps and what the plugins offer (e.g. a QR code)
        Group();
        _emojiButton = ToolbarButton(BarIcon.Emoji2, WithKeys(_texts.EmojiKeys, GreenBoardKeys.Emoji), _texts.LabelEmoji, OpenEmojiPicker);
        _toolButtons[Tool.Emoji] = _emojiButton;
        AddButton(_emojiButton);
        if (_stamps != null)
        {
            _stampButton = ToolbarButton("❖", WithKeys(_texts.StampKeys, GreenBoardKeys.Stamp), _texts.LabelStamp, OpenStampPicker);
            _toolButtons[Tool.Stamp] = _stampButton;
            AddButton(_stampButton);
        }
        // Only when the animations are turned on in the settings (which downloads their player)
        if (_keyConfiguration?.Animations == true)
        {
            _animationButton = ToolbarButton("▶", WithKeys(_texts.AnimationKeys, GreenBoardKeys.Animation), _texts.LabelAnimation, OpenAnimationPicker);
            _toolButtons[Tool.Animation] = _animationButton;
            AddButton(_animationButton);
            _quickButton = ToolbarButton("✨", WithKeys(_texts.QuickAnimationPanelKeys, GreenBoardKeys.QuickAnimationPanel), _texts.LabelQuickAnimations, ToggleQuickPanel);
            AddButton(_quickButton);
        }
        foreach (var provider in _insertProviders)
        {
            AddButton(ToolbarButton(provider.Symbol, provider.Name, provider.Name, () => _ = InsertAsync(provider)));
        }

        // Colours
        Group();
        for (int i = 0; i < Palette.Length; i++)
        {
            int index = i;
            var swatch = ToolbarButton(string.Empty, string.Format(_texts.Color, Palette[i].Name(_texts), KeysText(GreenBoardKeys.PenColor(i), GreenBoardKeys.ColorNumber(i))), null, () => SelectColor(index));
            swatch.Width = 28;
            swatch.Content = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Palette[i].Color), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
            _colorButtons.Add(swatch);
            AddButton(swatch);
        }
        _customColorButton = ToolbarButton(string.Empty, WithKeys(_texts.CustomColorKeys, GreenBoardKeys.CustomColor), null, () => SelectColor(Palette.Length));
        _customColorButton.Width = 28;
        _colorButtons.Add(_customColorButton);
        AddButton(_customColorButton);
        UpdateCustomColorButton();
        AddButton(ToolbarButton(BarIcon.Color, _texts.PickColor, _texts.LabelColor, PickCustomColor));

        // Options and corrections
        Group();
        _snapButton = ToolbarButton("⊹", WithKeys(_texts.SnappingKeys, GreenBoardKeys.Snapping, GreenBoardKeys.HoldNoSnap), _texts.LabelSnap, ToggleSnapping, drawsFirst: false);
        AddButton(_snapButton);
        _cursorButton = ToolbarButton("⌖", WithKeys(_texts.HideCursorKeys, GreenBoardKeys.Cursor), _texts.LabelCursor, ToggleCursor);
        AddButton(_cursorButton);
        AddButton(ToolbarButton(BarIcon.Undo, WithKeys(_texts.UndoKeys, GreenBoardKeys.Undo), _texts.LabelUndo, Undo));
        AddButton(ToolbarButton(BarIcon.ClearAllInk, WithKeys(_texts.ClearKeys, GreenBoardKeys.Clear), _texts.LabelClear, ClearAll));

        // Present
        Group();
        _laserButton = ToolbarButton("●", WithKeys(_texts.LaserKeys, GreenBoardKeys.Laser), _texts.LabelLaser, ToggleLaser, drawsFirst: false);
        AddButton(_laserButton);
        _spotlightButton = ToolbarButton("◎", WithKeys(_texts.SpotlightKeys, GreenBoardKeys.Spotlight, GreenBoardKeys.WheelSpotlight), _texts.LabelSpotlight, ToggleSpotlight, drawsFirst: false);
        AddButton(_spotlightButton);
        _zoomButton = ToolbarButton(BarIcon.ZoomIn, WithKeys(_texts.ZoomButtonKeys, GreenBoardKeys.LiveZoom), _texts.LabelZoom, () => _ = ToggleLiveZoomAsync());
        AddButton(_zoomButton);
        _freezeButton = ToolbarButton(BarIcon.Pause, WithKeys(_texts.FreezeKeys, GreenBoardKeys.Freeze), _texts.LabelFreeze, () => _ = ToggleFreezeAsync());
        AddButton(_freezeButton);
        _clockButton = ToolbarButton(BarIcon.Stopwatch, WithKeys(_texts.ClockKeys, GreenBoardKeys.Clock), _texts.LabelClock, OpenClockSettings);
        AddButton(_clockButton);

        // Background
        Group();
        _boardButton = ToolbarButton("◩", WithKeys(_texts.BoardKeys, GreenBoardKeys.Board), _texts.LabelBoard, NextBoard);
        AddButton(_boardButton);
        _cardButton = ToolbarButton(BarIcon.Video, WithKeys(_texts.CaptureCardKeys, GreenBoardKeys.Camera), _texts.LabelCamera, () => _ = ToggleCardAsync(null));
        // Right click: pick the camera or capture card
        _cardButton.ContextMenuOpening += OnCardMenuOpening;
        _cardButton.ContextMenu = new ContextMenu();
        AddButton(_cardButton);
        _windowButton = ToolbarButton(BarIcon.TaskView, WithKeys(_texts.MirrorWindowKeys, GreenBoardKeys.MirrorActive, GreenBoardKeys.MirrorList), _texts.LabelWindow, OpenWindowList);
        _windowButton.ContextMenu = new ContextMenu();
        _windowButton.ContextMenuOpening += (_, _) => FillWindowMenu(_windowButton.ContextMenu);
        AddButton(_windowButton);

        // Out and away
        Group();
        _recordButton = ToolbarButton(BarIcon.Record, WithKeys(_texts.RecordKeys, GreenBoardKeys.Record), _texts.LabelRecord, () => _ = ToggleRecordingAsync(MonitorTarget), drawsFirst: false);
        AddButton(_recordButton);
        AddButton(ToolbarButton(BarIcon.Share, WithKeys(_texts.ExportDestinationKeys, GreenBoardKeys.Destination), _texts.LabelShare, () => _ = ExportAsync(nameof(WellKnownDestinations.DestinationWindow), true)));
        _monitorButton = ToolbarButton(BarIcon.TVMonitor, WithKeys(_texts.NextMonitorKeys, GreenBoardKeys.Monitor), _texts.LabelMonitor, MoveToNextMonitor, drawsFirst: false);
        AddButton(_monitorButton);
        UpdateMonitorButton();
        AddButton(ToolbarButton(BarIcon.KeyboardClassic, _texts.Help, _texts.LabelKeys, ToggleHelp));
        AddButton(ToolbarButton(BarIcon.ChromeClose, _texts.Close, _texts.LabelClose, Close, drawsFirst: false));

        var toolbar = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xE0, 0x20, 0x20, 0x20)),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(4),
            // The normal cursor over the bar, also when it is hidden while drawing
            Cursor = Cursors.Arrow
        };
        // The buttons handle their own clicks, every other press on the bar moves it, also to another monitor
        toolbar.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            _barWindow?.DragMove();
            RememberBarLocation();
            UpdateBarVisibility();
        };
        toolbar.ContextMenu = CreateLayoutMenu();
        _surface.SizeChanged += (_, _) => LimitBar(toolbar.Child as WrapPanel);
        toolbar.Child = LayOutBar();
        return toolbar;
    }

    /// <summary>
    /// The right click menu of the bar: its layouts
    /// </summary>
    private ContextMenu CreateLayoutMenu()
    {
        var menu = new ContextMenu();
        var names = new MenuItem { Header = _texts.BarNames, IsCheckable = true };
        names.Click += (_, _) => SetBarNames(names.IsChecked);
        menu.Items.Add(names);
        menu.Items.Add(new System.Windows.Controls.Separator());
        menu.Opened += (_, _) => names.IsChecked = _barNames;
        foreach (var (layout, text) in new[] { (GreenBoardBarLayout.Row, _texts.BarRow), (GreenBoardBarLayout.Column, _texts.BarColumn), (GreenBoardBarLayout.Block, _texts.BarBlock) })
        {
            var item = new MenuItem { Header = text, IsCheckable = true };
            item.Click += (_, _) => SetBarLayout(layout);
            menu.Items.Add(item);
        }
        menu.Opened += (_, _) =>
        {
            foreach (var item in menu.Items.OfType<MenuItem>().Where(i => !ReferenceEquals(i, names)))
            {
                item.IsChecked = Equals(item.Header, _barLayout switch
                {
                    GreenBoardBarLayout.Column => _texts.BarColumn,
                    GreenBoardBarLayout.Block => _texts.BarBlock,
                    _ => _texts.BarRow
                });
            }
        };
        return menu;
    }

    private void SetBarLayout(GreenBoardBarLayout layout)
    {
        _barLayout = layout;
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.BarLayout = layout;
        }
        _toolbar.Child = LayOutBar();
        // The bar window sizes to its content: on the place of the new layout, or where you put it (kept on its monitor)
        bool moved = !string.IsNullOrEmpty(configuration?.BarLocation);
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (moved)
            {
                KeepBarOnItsMonitor();
                RememberBarLocation();
                return;
            }
            var bar = BarBounds();
            var center = new NativePoint(bar.X + bar.Width / 2, bar.Y + bar.Height / 2);
            var monitor = DisplayInfo.AllDisplayInfos.Select(display => display.Bounds).FirstOrDefault(bounds => Contains(bounds, center));
            PlaceBarOn(monitor.IsEmpty ? _monitorBounds : monitor);
        }));
    }

    /// <summary>
    /// The groups of buttons in the layout of the bar: a group isn't split when the bar wraps
    /// </summary>
    private WrapPanel LayOutBar()
    {
        bool column = _barLayout == GreenBoardBarLayout.Column;
        bool block = _barLayout == GreenBoardBarLayout.Block;
        var panel = new WrapPanel { Orientation = column ? Orientation.Vertical : Orientation.Horizontal };
        Detach(_grip);
        panel.Children.Add(_grip);
        for (int i = 0; i < _barGroups.Count; i++)
        {
            // In a block a group wraps too: with the names under the buttons the drawing tools are wider than the block
            Panel group = block
                ? new WrapPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 8, 1) }
                : new StackPanel { Orientation = column ? Orientation.Vertical : Orientation.Horizontal };
            if (!block)
            {
                group.Children.Add(column
                    ? new Border { Height = 1, Width = 26, Margin = new Thickness(5, 4, 5, 4), Background = Brushes.Gray }
                    : Separator());
            }
            foreach (var element in _barGroups[i])
            {
                Detach(element);
                group.Children.Add(element);
            }
            panel.Children.Add(group);
        }
        LimitBar(panel);
        return panel;
    }

    /// <summary>
    /// A row wraps at the width of the monitor, a column at its height, a block is about as wide as the drawing tools
    /// </summary>
    private void LimitBar(WrapPanel panel)
    {
        if (panel == null)
        {
            return;
        }
        double width = _surface.ActualWidth > 0 ? Math.Max(100, _surface.ActualWidth - 32) : double.PositiveInfinity;
        double height = _surface.ActualHeight > 0 ? Math.Max(100, _surface.ActualHeight - 32) : double.PositiveInfinity;
        panel.MaxWidth = _barLayout switch
        {
            GreenBoardBarLayout.Column => double.PositiveInfinity,
            GreenBoardBarLayout.Block => Math.Min(width, 360),
            _ => width
        };
        panel.MaxHeight = _barLayout == GreenBoardBarLayout.Column ? height : double.PositiveInfinity;
        if (_barLayout == GreenBoardBarLayout.Block)
        {
            foreach (var group in panel.Children.OfType<WrapPanel>())
            {
                // The margin of the group stays inside the block
                group.MaxWidth = panel.MaxWidth - 8;
            }
        }
    }

    private static void Detach(UIElement element)
    {
        if (VisualTreeHelper.GetParent(element) is Panel parent)
        {
            parent.Children.Remove(element);
        }
    }

    private static Color? ParseColor(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        try
        {
            return ColorConverter.ConvertFromString(text) is Color color ? color : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private void UpdateCustomColorButton()
    {
        if (_customColorButton == null)
        {
            return;
        }
        _customColorButton.Visibility = _customColor == null ? Visibility.Collapsed : Visibility.Visible;
        if (_customColor is { } color)
        {
            _customColorButton.Content = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(color), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) };
        }
    }

    /// <summary>
    /// Your own colour with the colour picker of the editor (with its pipette), remembered for the next time
    /// </summary>
    private void PickCustomColor()
    {
        var current = CurrentColor;
        var picker = new Greenshot.Editor.Views.ColorPickerWindow
        {
            SelectedColor = System.Drawing.Color.FromArgb(current.A, current.R, current.G, current.B),
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (picker.ShowDialog() != true)
        {
            return;
        }
        var picked = picker.SelectedColor;
        // A see-through colour would draw nothing
        _customColor = Color.FromArgb(picked.A == 0 ? (byte)255 : picked.A, picked.R, picked.G, picked.B);
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.CustomColor = _customColor.Value.ToString(CultureInfo.InvariantCulture);
        }
        UpdateCustomColorButton();
        SelectColor(Palette.Length);
        Activate();
    }

    /// <summary>
    /// What a plugin offers (e.g. a QR code): it asks in its own window, the result goes in the middle of the monitor, selected to move it
    /// </summary>
    private async Task InsertAsync(IInsertProvider provider)
    {
        CommitText();
        InsertContent content;
        try
        {
            content = await provider.CreateAsync(this);
        }
        catch (Exception ex)
        {
            Log.Error($"Insert of {provider.Name} failed", ex);
            return;
        }
        Activate();
        if (content == null)
        {
            return;
        }
        // Large enough to scan a code from a screen share, the longer side follows the thickness
        double longer = 160 + _thickness * 16;
        double width = content.AspectRatio >= 1 ? longer : longer * content.AspectRatio;
        double height = width / content.AspectRatio;
        var picture = new Image
        {
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
            // The resolution follows the longer side in pixels
            Tag = new Func<int, ImageSource>(pixels => content.Render(content.AspectRatio >= 1 ? pixels : Math.Max(1, (int)Math.Round(pixels * content.AspectRatio))))
        };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        UpdateResolution(picture);
        AutomationProperties.SetName(picture, content.Name);
        var bounds = StageBounds();
        Canvas.SetLeft(picture, bounds.Width / 2 - width / 2);
        Canvas.SetTop(picture, bounds.Height / 2 - height / 2);
        AddDrawn(picture);
        SelectTool(Tool.Select);
        Select(picture);
    }

    private static UIElement Separator() => new Border { Width = 1, Height = 26, Margin = new Thickness(4, 4, 4, 4), Background = Brushes.Gray };

    /// <summary>
    /// Icons of Windows' own icon font (Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10, same code points),
    /// for the buttons which have a fitting one; the others keep a symbol of Segoe UI Symbol
    /// </summary>
    private static class BarIcon
    {
        internal const string TouchPointer = "\uE7C9";
        internal const string InkingTool = "\uE76D";
        internal const string Highlight = "\uE7E6";
        internal const string Font = "\uE8D2";
        internal const string Emoji2 = "\uE76E";
        internal const string Color = "\uE790";
        internal const string Undo = "\uE7A7";
        internal const string ClearAllInk = "\uED62";
        internal const string ZoomIn = "\uE8A3";
        internal const string Record = "\uE7C8";
        internal const string Pause = "\uE769";
        internal const string Stopwatch = "\uE916";
        internal const string Video = "\uE714";
        internal const string TaskView = "\uE7C4";
        internal const string Share = "\uE72D";
        internal const string TVMonitor = "\uE7F4";
        internal const string KeyboardClassic = "\uE765";
        internal const string ChromeClose = "\uE8BB";

        private static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        private static readonly FontFamily SymbolFont = new FontFamily("Segoe UI Symbol");

        /// <summary>
        /// The icons are in the private use area of Unicode, every other symbol is a normal character
        /// </summary>
        internal static bool IsIcon(string symbol) => symbol?.Length == 1 && symbol[0] >= '\uE000' && symbol[0] <= '\uF8FF';

        internal static TextBlock Create(string symbol) => new TextBlock
        {
            Text = symbol,
            FontFamily = IsIcon(symbol) ? IconFont : SymbolFont,
            FontSize = IsIcon(symbol) ? 17 : 19,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            TextAlignment = TextAlignment.Center
        };
    }

    /// <param name="symbol">An <see cref="BarIcon"/> or a symbol, empty when the caller sets the content</param>
    /// <param name="name">Tooltip and name for screen readers</param>
    /// <param name="label">Short name under the button when the bar shows names, null for none</param>
    /// <param name="action">What the button does</param>
    /// <param name="drawsFirst">true: in the pointer mode (the bar on another monitor) the button switches to drawing first</param>
    private Button ToolbarButton(string symbol, string name, string label, Action action, bool drawsFirst = true)
    {
        var button = new Button
        {
            ToolTip = name,
            // The shared button style is for dialog buttons (MinWidth 88, padding 14,6), a minimum beats the width
            MinWidth = 0,
            MinHeight = 0,
            Margin = new Thickness(1, 0, 1, 0),
            Padding = new Thickness(0),
            Foreground = Brushes.White,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            // The keys stay with the window
            Focusable = false
        };
        if (!string.IsNullOrEmpty(symbol))
        {
            _labelled.Add((button, symbol, label));
        }
        ShowName(button, symbol, label);
        AutomationProperties.SetName(button, name ?? string.Empty);
        button.Click += (_, _) =>
        {
            DismissNotice();
            if (drawsFirst && _pointer)
            {
                SetPointer(false);
            }
            action();
        };
        return button;
    }

    /// <summary>
    /// The symbol of a button, with its short name under it when the bar shows names. Compact without: the bar holds many buttons,
    /// it stays in one row on a normal monitor.
    /// </summary>
    private void ShowName(Button button, string symbol, string label)
    {
        bool names = _barNames && !string.IsNullOrEmpty(label);
        button.Height = _barNames ? 50 : 36;
        button.Width = names ? double.NaN : 36;
        button.MinWidth = names ? 50 : 0;
        if (string.IsNullOrEmpty(symbol))
        {
            return;
        }
        var icon = BarIcon.Create(symbol);
        if (!names)
        {
            button.Content = icon;
            return;
        }
        // The icon in a box of the same height for every button: icons and symbols come from fonts with other line heights, the
        // names stay on one line
        var stack = new StackPanel { Margin = new Thickness(3, 0, 3, 0) };
        stack.Children.Add(new Border { Height = 24, Child = icon });
        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10.5,
            Margin = new Thickness(0, 2, 0, 0),
            MaxWidth = 76,
            TextTrimming = TextTrimming.CharacterEllipsis,
            HorizontalAlignment = HorizontalAlignment.Center
        });
        button.Content = stack;
    }

    /// <summary>
    /// Names under the buttons on or off (right click on the bar), remembered
    /// </summary>
    private void SetBarNames(bool names)
    {
        _barNames = names;
        var configuration = IniConfigRegistry.GetSection<IGreenBoardConfiguration>();
        if (configuration != null)
        {
            configuration.BarNames = names;
        }
        foreach (var (button, symbol, label) in _labelled)
        {
            ShowName(button, symbol, label);
        }
        foreach (var swatch in _colorButtons)
        {
            swatch.Height = names ? 50 : 36;
        }
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(KeepBarOnItsMonitor));
    }

    private void UpdateToolbar()
    {
        var selected = new SolidColorBrush(Color.FromArgb(0x80, 0x60, 0x90, 0xFF));
        if (_inputIndicator != null)
        {
            _inputText.Text = _pointer ? _texts.InputApplications : _texts.InputGreenBoard;
            _inputIndicator.Background = new SolidColorBrush(_pointer ? Color.FromRgb(0xA8, 0x6A, 0x00) : Color.FromRgb(0x2E, 0x8B, 0x43));
            _pointerButton.Background = _pointer ? selected : Brushes.Transparent;
        }
        foreach (var pair in _toolButtons)
        {
            pair.Value.Background = pair.Key == _tool ? selected : Brushes.Transparent;
        }
        for (int i = 0; i < _colorButtons.Count; i++)
        {
            _colorButtons[i].Background = i == _colorIndex ? selected : Brushes.Transparent;
        }
        if (_cursorButton != null)
        {
            _cursorButton.Background = _hideCursor ? selected : Brushes.Transparent;
        }
        if (_cardButton != null)
        {
            _cardButton.Background = _cardSource != null ? selected : Brushes.Transparent;
        }
        if (_windowButton != null)
        {
            _windowButton.Background = _windowSource != null ? selected : Brushes.Transparent;
        }
        if (_freezeButton != null)
        {
            _freezeButton.Background = _frozenOn ? selected : Brushes.Transparent;
        }
        if (_zoomButton != null)
        {
            _zoomButton.Background = _zoomed ? selected : Brushes.Transparent;
        }
        if (_recordButton != null)
        {
            _recordButton.Background = _recording != null ? RecordingBrush : Brushes.Transparent;
        }
        if (_laserButton != null)
        {
            _laserButton.Background = _laserOn ? selected : Brushes.Transparent;
        }
        if (_spotlightButton != null)
        {
            _spotlightButton.Background = _spotlightOn || _spotElementOn ? selected : Brushes.Transparent;
        }
        if (_boardButton != null)
        {
            _boardButton.Background = _board.Visibility == Visibility.Visible ? selected : Brushes.Transparent;
        }
        if (_snapButton != null)
        {
            _snapButton.Background = _snapOn ? selected : Brushes.Transparent;
        }
        if (_clockButton != null)
        {
            _clockButton.Background = _clock.Visibility == Visibility.Visible ? selected : Brushes.Transparent;
        }
    }
}
