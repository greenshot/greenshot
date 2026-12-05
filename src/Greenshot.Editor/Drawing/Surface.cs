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
using System.Runtime.Serialization.Formatters.Binary;
using System.ServiceModel.Security;
using System.Windows.Forms;
using Dapplo.Windows.Clipboard;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Icons;
using Greenshot.Base.Core;
using Greenshot.Base.Effects;
using Greenshot.Base.Hdr;
using Greenshot.Base.ImageSharpDrawing;
using Dapplo.Ini;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Drawing;
using Greenshot.Base.Interfaces.Drawing.Adorners;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Editor.Configuration;
using Greenshot.Editor.Drawing.Adorners;
using Greenshot.Editor.Drawing.Emoji;
using Greenshot.Editor.Drawing.Fields;
using Greenshot.Editor.Drawing.Filters;
using Greenshot.Editor.Helpers;
using Greenshot.Editor.Memento;
using log4net;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Threading;
using Greenshot.Base.Http;
using Greenshot.ImageSharpDrawing;

namespace Greenshot.Editor.Drawing
{
    /// <summary>
    /// Description of Surface.
    /// </summary>
    public sealed partial class Surface : Control, ISurface, INotifyPropertyChanged
    {
        private static readonly ILog LOG = LogManager.GetLogger(typeof(Surface));
        private static readonly ICoreConfiguration conf = IniConfigRegistry.GetSection<ICoreConfiguration>();

        // Property to identify the Surface ID
        private Guid _uniqueId = Guid.NewGuid();

        /// <summary>
        ///     This value is used to start counting the step labels
        /// </summary>
        private int _counterStart = 1;

        /// <summary>
        /// The GUID of the surface
        /// </summary>
        public Guid ID
        {
            get => _uniqueId;
            set => _uniqueId = value;
        }

        /// <summary>
        /// Event handlers (do not serialize!)
        /// </summary>
        [NonSerialized] private PropertyChangedEventHandler _propertyChanged;

        public event PropertyChangedEventHandler PropertyChanged
        {
            add => _propertyChanged += value;
            remove => _propertyChanged -= value;
        }

        [NonSerialized] private SurfaceElementEventHandler _movingElementChanged;

        public event SurfaceElementEventHandler MovingElementChanged
        {
            add => _movingElementChanged += value;
            remove => _movingElementChanged -= value;
        }

        [NonSerialized] private SurfaceDrawingModeEventHandler _drawingModeChanged;

        public event SurfaceDrawingModeEventHandler DrawingModeChanged
        {
            add => _drawingModeChanged += value;
            remove => _drawingModeChanged -= value;
        }

        [NonSerialized] private SurfaceSizeChangeEventHandler _surfaceSizeChanged;

        public event SurfaceSizeChangeEventHandler SurfaceSizeChanged
        {
            add => _surfaceSizeChanged += value;
            remove => _surfaceSizeChanged -= value;
        }

        [NonSerialized] private SurfaceExpandedEventHandler _surfaceExpanded;

        public event SurfaceExpandedEventHandler SurfaceExpanded
        {
            add => _surfaceExpanded += value;
            remove => _surfaceExpanded -= value;
        }

        [NonSerialized] private SurfaceMessageEventHandler _surfaceMessage;

        public event SurfaceMessageEventHandler SurfaceMessage
        {
            add => _surfaceMessage += value;
            remove => _surfaceMessage -= value;
        }

        [NonSerialized] private SurfaceForegroundColorEventHandler _foregroundColorChanged;

        public event SurfaceForegroundColorEventHandler ForegroundColorChanged
        {
            add => _foregroundColorChanged += value;
            remove => _foregroundColorChanged -= value;
        }

        [NonSerialized] private SurfaceBackgroundColorEventHandler _backgroundColorChanged;

        public event SurfaceBackgroundColorEventHandler BackgroundColorChanged
        {
            add => _backgroundColorChanged += value;
            remove => _backgroundColorChanged -= value;
        }

        [NonSerialized] private SurfaceLineThicknessEventHandler _lineThicknessChanged;

        public event SurfaceLineThicknessEventHandler LineThicknessChanged
        {
            add => _lineThicknessChanged += value;
            remove => _lineThicknessChanged -= value;
        }

        [NonSerialized] private SurfaceShadowEventHandler _shadowChanged;

        public event SurfaceShadowEventHandler ShadowChanged
        {
            add => _shadowChanged += value;
            remove => _shadowChanged -= value;
        }


        [NonSerialized] private int _currentDpi = 96;
        /// <summary>
        /// The most recent DPI value that was used
        /// </summary>
        public int CurrentDpi
        {
            get => _currentDpi;
            set => _currentDpi = value;
        }

        /// <summary>
        /// inUndoRedo makes sure we don't undo/redo while in a undo/redo action
        /// </summary>
        [NonSerialized] private bool _inUndoRedo;

        /// <summary>
        /// Make only one surface move cycle undoable, see SurfaceMouseMove
        /// </summary>
        [NonSerialized] private bool _isSurfaceMoveMadeUndoable;

        /// <summary>
        /// Undo/Redo stacks, should not be serialized as the file would be way to big
        /// </summary>
        [NonSerialized] private readonly Stack<IMemento> _undoStack = new Stack<IMemento>();

        [NonSerialized] private readonly Stack<IMemento> _redoStack = new Stack<IMemento>();

        /// <summary>
        /// Last save location, do not serialize!
        /// </summary>
        [NonSerialized] private string _lastSaveFullPath;

        /// <summary>
        /// current drawing mode, do not serialize!
        /// </summary>
        [NonSerialized] private DrawingModes _drawingMode = DrawingModes.None;

        /// <summary>
        /// the keys-locked flag helps with focus issues
        /// </summary>
        [NonSerialized] private bool _keysLocked;

        /// <summary>
        /// Location of the mouse-down (it "starts" here), do not serialize
        /// </summary>
        [NonSerialized] private Point _mouseStart = Point.Empty;

        /// <summary>
        /// are we in a mouse down, do not serialize
        /// </summary>
        [NonSerialized] private bool _mouseDown;

        /// <summary>
        /// The focus frame is shown while the canvas has the focus from the keyboard (Tab, F6, a key pressed on it), not after a click
        /// </summary>
        [NonSerialized] private bool _showFocusFrame;

        /// <summary>
        /// Where the focus frame was painted last, in client coordinates, so it can be repainted when the visible part changes
        /// </summary>
        [NonSerialized] private Rectangle _focusFrame = Rectangle.Empty;

        /// <summary>
        /// The parent whose size changes the visible part of the canvas, and so the focus frame
        /// </summary>
        [NonSerialized] private Control _parentWithResize;

        /// <summary>
        /// The selected element for the mouse down, do not serialize
        /// </summary>
        [NonSerialized] private IDrawableContainer _mouseDownElement;

        /// <summary>
        /// all selected elements, do not serialize
        /// </summary>
        [NonSerialized] private readonly IDrawableContainerList selectedElements;

        /// <summary>
        /// the element we are drawing with, do not serialize
        /// </summary>
        [NonSerialized] private IDrawableContainer _drawingElement;

        /// <summary>
        /// the drawing element takes more clicks after the mouse button is released, e.g. a polyline, do not serialize
        /// </summary>
        [NonSerialized] private bool _isDrawingWithClicks;

        /// <summary>
        /// the element we want to draw with (not yet drawn), do not serialize
        /// </summary>
        [NonSerialized] private IDrawableContainer _undrawnElement;

        /// <summary>
        /// the crop container, when cropping this is set, do not serialize
        /// </summary>
        [NonSerialized] private IDrawableContainer _cropContainer;

        /// <summary>
        /// the brush which is used for transparent backgrounds, set by the editor, do not serialize
        /// </summary>
        [NonSerialized] private Brush _transparencyBackgroundBrush;

        /// <summary>
        /// The buffer is only for drawing on it when using filters (to supply access)
        /// This saves a lot of "create new bitmap" commands
        /// Should not be serialized, as it's generated.
        /// The actual bitmap is in the paintbox...
        /// TODO: Check if this buffer is still needed!
        /// </summary>
        [NonSerialized] private Bitmap _buffer;

        /// <summary>
        /// all stepLabels for the surface, needed with serialization
        /// </summary>
        private readonly List<StepLabelContainer> _stepLabels = new List<StepLabelContainer>();

        public void AddStepLabel(StepLabelContainer stepLabel)
        {
            if (!_stepLabels.Contains(stepLabel))
            {
                _stepLabels.Add(stepLabel);
            }
        }

        public void RemoveStepLabel(StepLabelContainer stepLabel)
        {
            _stepLabels.Remove(stepLabel);
        }

        /// <summary>
        ///     The start value of the counter objects
        /// </summary>
        public int CounterStart
        {
            get => _counterStart;
            set
            {
                if (_counterStart == value)
                {
                    return;
                }

                _counterStart = value;
                Invalidate();
                _propertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CounterStart)));
            }
        }

        /// <summary>
        /// Count all the VISIBLE steplabels in the surface, up to the supplied one
        /// </summary>
        /// <param name="stopAtContainer">can be null, if not the counting stops here</param>
        /// <returns>number of steplabels before the supplied container</returns>
        public int CountStepLabels(IDrawableContainer stopAtContainer)
        {
            int number = CounterStart;
            foreach (var possibleThis in _stepLabels)
            {
                if (possibleThis.Equals(stopAtContainer))
                {
                    break;
                }

                if (IsOnSurface(possibleThis))
                {
                    number++;
                }
            }

            return number;
        }

        /// <summary>
        /// all elements on the surface, needed with serialization
        /// </summary>
        private readonly IDrawableContainerList _elements;

        /// <summary>
        /// all elements on the surface, needed with serialization
        /// </summary>
        private IFieldAggregator _fieldAggregator;

        /// <summary>
        /// the cursor container, needed with serialization as we need a direct access to it.
        /// </summary>
        private IDrawableContainer _cursorContainer;

        /// <summary>
        /// the modified flag specifies if the surface has had modifications after the last export.
        /// Initial state is modified, as "it's not saved"
        /// After serialization this should actually be "false" (the surface came from a stream)
        /// For now we just serialize it...
        /// </summary>
        private bool _modified = true;

        /// <summary>
        /// The image is the actual captured image, needed with serialization
        /// </summary>
        private Image _image;

        public Image Image
        {
            get => _image;
            set
            {
                _image = value;
                UpdateSize();
                ImageChanged?.Invoke(this, EventArgs.Empty);
                MeasureHdrContentInBackground();
            }
        }

        /// <summary>
        /// In the editor: the HDR image of a new image (e.g. after a crop) is made on the thread pool, so the HDR badge shows whether HDR content
        /// is left (see HdrState) without waiting for a save; ImageChanged is raised again when it is known
        /// </summary>
        private void MeasureHdrContentInBackground()
        {
            if (!IsHandleCreated)
            {
                return;
            }
            var preparation = HdrImagePreparation;
            if (preparation != null)
            {
                _ = MeasureHdrContentAsync(preparation);
            }
        }

        private async Task MeasureHdrContentAsync(Action preparation)
        {
            try
            {
                await ThreadPoolSwitch.SwitchToThreadPoolAsync();
                preparation();
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (!IsDisposed)
                        {
                            ImageChanged?.Invoke(this, EventArgs.Empty);
                        }
                    }));
                }
            }
            catch (Exception ex)
            {
                // The HDR image is made again when it is saved
                LOG.Warn("Couldn't make the HDR image of the editor's image in the background", ex);
            }
        }

        /// <summary>
        /// The image was replaced: an effect, a crop, an undo or redo of them. E.g. whether it can still be saved as HDR file changed.
        /// </summary>
        public event EventHandler ImageChanged;

        /// <summary>
        /// The HDR image taken over from the capture, owned by the surface; not serialized (the .greenshot file has no HDR)
        /// </summary>
        [NonSerialized] private HdrImage _hdrImage;

        /// <summary>
        /// The HDR versions of the images made by a crop or an effect (see DeriveHdrImage), newest last: the edits of the capture's HDR image,
        /// done only when the HDR image is asked for. Undo and redo bring back an image, its version is found again by BelongsTo. Owned by the surface.
        /// </summary>
        [NonSerialized] private readonly List<HdrVersion> _hdrVersions = new List<HdrVersion>();

        /// <inheritdoc />
        public HdrImage HdrImage
        {
            get
            {
                var version = _hdrVersions.LastOrDefault(hdrVersion => hdrVersion.BelongsTo(_image));
                return version != null ? version.Make(_hdrImage) : _hdrImage;
            }
        }

        /// <inheritdoc />
        public HdrState HdrState
        {
            get
            {
                if (_hdrImage == null || !_hdrImage.HasHdrContent)
                {
                    return HdrState.None;
                }
                // An element which can't be drawn on the HDR pixels (of another kind, e.g. a subclass): the HDR file would miss it
                if (_elements != null && _elements.OfType<DrawableContainer>().Any(element => element.Parent != null && !CanDrawOnHdr(element)))
                {
                    return HdrState.Lost;
                }
                if (_hdrImage.BelongsTo(_image))
                {
                    return HdrState.Available;
                }
                var version = _hdrVersions.LastOrDefault(hdrVersion => hdrVersion.BelongsTo(_image));
                if (version == null)
                {
                    return HdrState.Lost;
                }
                // Once it was made, it is known whether e.g. a crop left HDR content
                return version.IsMade && version.Made?.HasHdrContent != true ? HdrState.None : HdrState.Available;
            }
        }

        /// <inheritdoc />
        public bool IsHdrRequested => _hdrImage?.IsRequested == true;

        /// <inheritdoc />
        public Action HdrImagePreparation
        {
            get
            {
                var version = _hdrImage == null ? null : _hdrVersions.LastOrDefault(hdrVersion => hdrVersion.BelongsTo(_image));
                if (version == null || version.IsMade)
                {
                    return null;
                }
                // Its own share of the capture's HDR image: it stays usable when the editor is closed in the meantime
                var original = _hdrImage.Share();
                return () =>
                {
                    using (original)
                    {
                        version.Make(original);
                    }
                };
            }
        }

        /// <summary>
        /// The image is replaced by one made from it (a crop, an effect): the edits of the old image's HDR version and this one are the HDR version
        /// of the new image. Nothing is done to the HDR image now.
        /// </summary>
        /// <param name="oldImage">The image before</param>
        /// <param name="newImage">The new image</param>
        /// <param name="edit">The same change for the HDR image, null when it can't be done on it (the new image has no HDR content then)</param>
        private void DeriveHdrImage(Image oldImage, Image newImage, IImageEdit edit) => DeriveHdrImage(oldImage, newImage, () => edit);

        /// <summary>
        /// Like <see cref="DeriveHdrImage(Image, Image, IImageEdit)"/>, the edit is only made when the old image has an HDR version
        /// (e.g. the pixel mask of torn edges costs copies of the images)
        /// </summary>
        private void DeriveHdrImage(Image oldImage, Image newImage, Func<IImageEdit> createEdit)
        {
            // Without HDR content (e.g. a normal window on an HDR display) there is nothing to edit
            if (_hdrImage == null || newImage == null || !_hdrImage.HasHdrContent)
            {
                return;
            }
            IReadOnlyList<IImageEdit> edits;
            if (_hdrImage.BelongsTo(oldImage))
            {
                edits = Array.Empty<IImageEdit>();
            }
            else
            {
                var version = _hdrVersions.LastOrDefault(hdrVersion => hdrVersion.BelongsTo(oldImage));
                if (version == null)
                {
                    return;
                }
                edits = version.Edits;
            }
            var edit = createEdit();
            if (edit == null)
            {
                return;
            }
            PruneHdrVersions(false);
            // Only the newest version keeps its HDR image: an older one (e.g. after an undo) is made again when it is needed
            foreach (var older in _hdrVersions)
            {
                older.ReleaseMade();
            }
            _hdrVersions.Add(new HdrVersion(newImage, edits.Append(edit).ToList()));
        }

        /// <summary>
        /// The HDR version of an image of the surface: the edits of the capture's HDR image which make it, done once when it is asked for
        /// </summary>
        private sealed class HdrVersion : IDisposable
        {
            private readonly WeakReference<Image> _image;
            // Made on the UI thread or on a pool thread (see HdrImagePreparation), read and released on the UI thread: making takes this lock,
            // so it is done once; reading and releasing don't wait for it
            private readonly object _makeLock = new object();
            private readonly object _stateLock = new object();
            private volatile HdrImage _made;
            private volatile bool _isMade;
            private bool _disposed;

            public HdrVersion(Image image, IReadOnlyList<IImageEdit> edits)
            {
                _image = new WeakReference<Image>(image);
                Edits = edits;
                // Nothing is left to make: e.g. the image was cleared
                _isMade = edits.Contains(ImageEdits.Remove);
            }

            public IReadOnlyList<IImageEdit> Edits { get; }

            public bool IsMade => _isMade;

            /// <summary>
            /// The HDR image once it was made, null when nothing of the HDR content is left
            /// </summary>
            public HdrImage Made => _made;

            public bool BelongsTo(Image image) => image != null && _image.TryGetTarget(out var own) && ReferenceEquals(own, image);

            /// <summary>
            /// The HDR image of the version: the edits done on the capture's HDR image, the first time it is asked for (on any thread;
            /// a second caller waits for the first). Also measures its HDR content (HdrImage.HasHdrContent), which is asked for next.
            /// </summary>
            public HdrImage Make(HdrImage original)
            {
                lock (_makeLock)
                {
                    lock (_stateLock)
                    {
                        if (_isMade || _disposed)
                        {
                            return _made;
                        }
                    }
                    var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                    var current = original.Share();
                    foreach (var edit in Edits)
                    {
                        using var previous = current;
                        current = edit.Apply(previous);
                        if (current == null)
                        {
                            break;
                        }
                    }
                    if (current != null)
                    {
                        if (_image.TryGetTarget(out var image))
                        {
                            current.BelongTo(image);
                        }
                        current.IsRequested = original.IsRequested;
                        _ = current.HasHdrContent;
                    }
                    LOG.Info($"Made the HDR image of the editor's image in {stopwatch.ElapsedMilliseconds} ms: {string.Join(", ", Edits.Select(edit => edit.Name))}");
                    lock (_stateLock)
                    {
                        if (_disposed)
                        {
                            // Released while it was made
                            current?.Dispose();
                            return null;
                        }
                        _made = current;
                        _isMade = true;
                        return current;
                    }
                }
            }

            /// <summary>
            /// Release the HDR image once it was made, to save memory: it is made again when it is asked for. A version without HDR image
            /// (nothing is left of it) stays as it is.
            /// </summary>
            public void ReleaseMade()
            {
                lock (_stateLock)
                {
                    if (_made == null)
                    {
                        return;
                    }
                    _isMade = false;
                    _made.Dispose();
                    _made = null;
                }
            }

            public void Dispose()
            {
                lock (_stateLock)
                {
                    _disposed = true;
                    _made?.Dispose();
                    _made = null;
                }
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<ImageSharpStep> CreateImageSharpSteps()
        {
            if (_image == null || _elements == null || _elements.Count == 0)
            {
                return Array.Empty<ImageSharpStep>();
            }
            var bounds = new NativeRect(0, 0, _image.Width, _image.Height);

            // In the order of the elements: what they draw is drawn with ImageSharp on the HDR pixels (ElementDrawing), their filters are done on
            // the HDR pixels (ElementImageFilters: highlighter, area highlight, grayscale, magnifier, blur, pixelate; the cut of torn edges and cut
            // marks) as steps between them, so they work on what is drawn before them, like in the editor. An inverted filter changes everything
            // around it. Nothing comes from the 8-bit image: an element which can't be drawn this way makes the HDR state Lost (see CanDrawOnHdr).
            var invertedGroupsDone = new HashSet<string>();
            var steps = new List<ImageSharpStep>();
            void AddDrawn(DrawableContainer element)
            {
                var area = element.DrawingBounds.Intersect(bounds);
                var draw = area.Width > 0 && area.Height > 0 ? ElementDrawing.Of(element, area.Location) : null;
                // Null: it draws nothing (e.g. an icon without its icon)
                if (draw != null)
                {
                    steps.Add(ImageSharpStep.Of(area, draw));
                }
            }
            foreach (var element in _elements.OfType<DrawableContainer>())
            {
                if (element.Parent == null)
                {
                    continue;
                }
                if (!CanDrawOnHdr(element))
                {
                    throw new InvalidOperationException($"The element {element.GetType().Name} can't be drawn on the HDR pixels.");
                }
                if (ChangesPixels(element))
                {
                    // Never without its filters: an obfuscation left out would show what it hides (CanDrawOnHdr makes the state Lost before)
                    var elementFilters = CreateImageFilters(element, bounds, invertedGroupsDone)
                        ?? throw new InvalidOperationException($"The filters of the element {element.GetType().Name} can't be done on the HDR pixels.");
                    steps.AddRange(elementFilters.Select(ImageSharpStep.Of));
                    // What the element draws itself (a border; the fill, shadow and edge lines of torn edges) is over its filter
                    if (DrawsItself(element))
                    {
                        AddDrawn(element);
                    }
                    continue;
                }
                if (element.DrawingBounds.IntersectsWith(bounds))
                {
                    AddDrawn(element);
                }
            }
            return steps;
        }

        /// <summary>
        /// True when the element can be drawn on the HDR pixels: its filters (see ElementImageFilters.Supports) and its drawing (see
        /// ElementDrawing.Supports)
        /// </summary>
        private bool CanDrawOnHdr(DrawableContainer element)
        {
            if (element.HasFilters && !ElementImageFilters.Supports(element, _image))
            {
                return false;
            }
            return element.HasFilters && !DrawsItself(element) || ElementDrawing.Supports(element);
        }
        /// <summary>
        /// The filters of the element which can be done on the HDR pixels (see ElementImageFilters, CreateCutAway), null when it can't
        /// </summary>
        private IReadOnlyList<ImageFilter> CreateImageFilters(DrawableContainer element, NativeRect bounds, HashSet<string> invertedGroupsDone)
        {
            if (!element.HasFilters)
            {
                var cutAway = CreateCutAway(element);
                return cutAway == null ? null : new[] { cutAway };
            }
            // Inverted filters of elements with the same filters work together outside all of them, once (like DrawableContainerList.Draw)
            string groupKey = InvertedFilterKey(element);
            var group = groupKey.Length == 0
                ? new List<DrawableContainer>()
                : _elements.OfType<DrawableContainer>().Where(other => other.Parent != null && other.HasFilters && InvertedFilterKey(other) == groupKey).ToList();
            // Like the editor: outside of the bounds which have a size; without any, the editor doesn't draw the inverted filters
            var holes = group.Select(other => other.Bounds).Where(hole => hole.Width > 0 && hole.Height > 0).ToArray();
            // The settings of the group's filters are those of its selected element, else of its first (like the editor)
            var representative = group.FirstOrDefault(other => other.Selected) ?? group.FirstOrDefault(other => other.Status == EditStatus.IDLE) ?? element;
            bool drawsTheGroup = groupKey.Length == 0 || (invertedGroupsDone.Add(groupKey) && holes.Length > 0);
            return ElementImageFilters.Create(element, bounds, drawsTheGroup ? holes : null, representative, _image as Bitmap);
        }

        private static string InvertedFilterKey(DrawableContainer element) =>
            string.Join(",", element.Filters.Where(filter => filter.Invert).Select(filter => filter.GetType().FullName).OrderBy(name => name));

        /// <summary>
        /// What the element does to the HDR pixels when it is drawn into the image for good (see ApplyElementToImage), like in an HDR file (see
        /// CreateImageSharpSteps()): the cut of torn edges and cut marks, then what the element draws, with ImageSharp. Null when it can't be done
        /// on the HDR pixels (a filter which mixes pixels, an element without an ImageSharp drawing, e.g. of a plugin): the image loses its HDR
        /// content then.
        /// </summary>
        private IReadOnlyList<ImageSharpStep> CreateImageSharpSteps(DrawableContainer element)
        {
            var bounds = new NativeRect(0, 0, _image.Width, _image.Height);
            var area = element.DrawingBounds.Intersect(bounds);
            var steps = new List<ImageSharpStep>();
            if (ChangesPixels(element))
            {
                var cutAway = element.HasFilters ? null : CreateCutAway(element);
                if (cutAway == null)
                {
                    return null;
                }
                steps.Add(ImageSharpStep.Of(cutAway));
                if (!DrawsItself(element))
                {
                    return steps;
                }
            }
            if (area.Width <= 0 || area.Height <= 0)
            {
                return steps;
            }
            var draw = ElementDrawing.Of(element, area.Location);
            if (draw == null)
            {
                return null;
            }
            steps.Add(ImageSharpStep.Of(area, draw));
            return steps;
        }

        /// <summary>
        /// For torn edges and cut marks: cutting away what they cut away from the HDR pixels (ImageSharpDrawing.CutDrawing, the shape of
        /// CreateCutPath); what they draw themselves is drawn over it. Null for other elements.
        /// </summary>
        private static ImageFilter CreateCutAway(DrawableContainer element)
        {
            GraphicsPath cutPath;
            switch (element)
            {
                case TornEdgeContainer tornEdges:
                    // The torn off parts are replaced by the fill color (see TornEdgeContainer.Draw), so they are cut out first
                    cutPath = tornEdges.CreateCutPath();
                    break;
                case CutMarkContainer cutMark:
                    // A gap with a fill color is drawn over the image, only a transparent gap is cut out
                    cutPath = cutMark.HasTransparentGap ? cutMark.CreateCutPath() : null;
                    break;
                default:
                    return null;
            }
            using (cutPath)
            {
                var shape = cutPath == null ? null : GdiPaths.ToPath(cutPath);
                if (shape == null)
                {
                    // Nothing to cut out, the element only draws
                    return new ImageFilter($"Nothing to cut away ({element.GetType().Name})", (_, _) => { });
                }
                return new ImageFilter($"Cut away ({element.GetType().Name})", (image, _) => CutDrawing.CutAway(image, shape));
            }
        }

        /// <summary>
        /// The element with filters draws something itself: a filter element only its border (see FilterContainer.Draw), e.g. a highlighter
        /// usually nothing; torn edges and cut marks always
        /// </summary>
        private static bool DrawsItself(DrawableContainer element) =>
            element is not FilterContainer || (element.HasField(FieldType.LINE_THICKNESS) && element.GetFieldValueAsInt(FieldType.LINE_THICKNESS) > 0
                                              && Colors.IsVisible(element.GetFieldValueAsColor(FieldType.LINE_COLOR)));

        /// <summary>
        /// The element changes the pixels of the capture under it (a filter, a cut mark, a torn edge), it can't be drawn without them
        /// </summary>
        private static bool ChangesPixels(DrawableContainer element) =>
            element.HasFilters || element is CutMarkContainer || element is TornEdgeContainer;

        [NonSerialized] private Matrix _zoomMatrix = new Matrix(1, 0, 0, 1, 0, 0);
        [NonSerialized] private Matrix _inverseZoomMatrix = new Matrix(1, 0, 0, 1, 0, 0);
        [NonSerialized] private Fraction _zoomFactor = Fraction.Identity;

        public Fraction ZoomFactor
        {
            get => _zoomFactor;
            set
            {
                _zoomFactor = value;
                var inverse = _zoomFactor.Inverse();

                // Dispose old matrices before creating new ones to prevent GDI handle leaks
                _zoomMatrix?.Dispose();
                _inverseZoomMatrix?.Dispose();

                _zoomMatrix = new Matrix(_zoomFactor, 0, 0, _zoomFactor, 0, 0);
                _inverseZoomMatrix = new Matrix(inverse, 0, 0, inverse, 0, 0);
                UpdateSize();
                // A size change repaints, the same size (a small image) does not
                Invalidate();
            }
        }


        /// <summary>
        /// Sets the surface size as zoomed image size.
        /// </summary>
        private void UpdateSize()
        {
            var size = _image.Size;
            Size = new Size((int) (size.Width * _zoomFactor), (int) (size.Height * _zoomFactor));
        }

        /// <summary>
        /// The field aggregator is that which is used to have access to all the fields inside the currently selected elements.
        /// e.g. used to decided if and which line thickness is shown when multiple elements are selected.
        /// </summary>
        public IFieldAggregator FieldAggregator
        {
            get => _fieldAggregator;
            set => _fieldAggregator = value;
        }

        /// <summary>
        /// The cursor container has it's own accessor so we can find and remove this (when needed)
        /// </summary>
        public IDrawableContainer CursorContainer => _cursorContainer;

        /// <summary>
        /// A simple getter to ask if this surface has a cursor
        /// </summary>
        public bool HasCursor => _cursorContainer != null;

        /// <summary>
        /// A simple helper method to remove the cursor from the surface
        /// </summary>
        public void RemoveCursor()
        {
            RemoveElement(_cursorContainer);
            _cursorContainer = null;
        }

        /// <summary>
        /// The brush which is used to draw the transparent background
        /// </summary>
        public Brush TransparencyBackgroundBrush
        {
            get => _transparencyBackgroundBrush;
            set => _transparencyBackgroundBrush = value;
        }

        /// <summary>
        /// Are the keys on this surface locked?
        /// </summary>
        public bool KeysLocked
        {
            get => _keysLocked;
            set => _keysLocked = value;
        }

        /// <summary>
        /// Is this surface modified? This is only true if the surface has not been exported.
        /// </summary>
        public bool Modified
        {
            get => _modified;
            set => _modified = value;
        }

        /// <summary>
        /// The DrawingMode property specifies the mode for drawing, more or less the element type.
        /// </summary>
        public DrawingModes DrawingMode
        {
            get => _drawingMode;
            set
            {
                CancelSelectionBox();
                FinishDrawing(select: false);
                _drawingMode = value;
                if (_drawingModeChanged != null)
                {
                    SurfaceDrawingModeEventArgs eventArgs = new SurfaceDrawingModeEventArgs
                    {
                        DrawingMode = _drawingMode
                    };
                    _drawingModeChanged.Invoke(this, eventArgs);
                }

                DeselectAllElements();
                CreateUndrawnElement();
            }
        }

        /// <summary>
        /// Property for accessing the last save "full" path
        /// </summary>
        public string LastSaveFullPath
        {
            get => _lastSaveFullPath;
            set => _lastSaveFullPath = value;
        }

        /// <summary>
        /// Property for accessing the URL to which the surface was recently uploaded
        /// </summary>
        public string UploadUrl { get; set; }

        /// <summary>
        /// Property for accessing the capture details
        /// </summary>
        public ICaptureDetails CaptureDetails { get; set; }

        /// <summary>
        /// Adjust UI elements to the supplied DPI settings
        /// </summary>
        /// <param name="dpi"></param>
        public void AdjustToDpi(int dpi)
        {
            CurrentDpi = dpi;
            foreach (var element in this._elements)
            {
                element.AdjustToDpi(dpi);
            }

            // The adorners changed their size
            Invalidate();

            // The framework's automatic DPI-driven control scaling resizes this control along with
            // every other control on the form, which is wrong here: the canvas size must always be
            // exactly image-size * zoom-factor, in device pixels, regardless of monitor DPI.
            UpdateSize();
        }

        /// <summary>
        /// Base Surface constructor
        /// </summary>
        public Surface()
        {
            CaptureDetails = new CaptureDetails();
            _fieldAggregator = new FieldAggregator(this);
            _elements = new DrawableContainerList(_uniqueId);
            selectedElements = new DrawableContainerList(_uniqueId);
            LOG.Debug("Creating surface!");
            MouseDown += SurfaceMouseDown;
            MouseUp += SurfaceMouseUp;
            MouseMove += SurfaceMouseMove;
            MouseDoubleClick += SurfaceDoubleClick;
            Paint += SurfacePaint;
            AllowDrop = true;
            DragDrop += OnDragDrop;
            DragEnter += OnDragEnter;
            // bind selected & elements to this, otherwise they can't inform of modifications
            selectedElements.Parent = this;
            _elements.Parent = this;
            // Make sure we are visible
            Visible = true;
            // The canvas is reached with Tab (and F6 in the editor), it takes the keys to draw and select elements
            TabStop = true;
            // Enable double buffering
            DoubleBuffered = true;
            SetStyle(
                ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw | ControlStyles.ContainerControl | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.SupportsTransparentBackColor, true);
        }

        /// <summary>
        /// Private method, the current image is disposed the new one will stay.
        /// </summary>
        /// <param name="newImage">The new image</param>
        /// <param name="dispose">true if the old image needs to be disposed, when using undo this should not be true!!</param>
        private void SetImage(Image newImage, bool dispose)
        {
            // Dispose
            if (_image != null && dispose)
            {
                _image.Dispose();
            }

            // Set new values
            Image = newImage;

            _modified = true;
        }

        /// <summary>
        /// Surface constructor with an image
        /// </summary>
        /// <param name="newImage"></param>
        public Surface(Image newImage) : this()
        {
            LOG.DebugFormat("Got image with dimensions {0} and format {1}", newImage.Size, newImage.PixelFormat);
            SetImage(newImage, true);
        }

        /// <summary>
        /// Surface constructor with a capture
        /// </summary>
        /// <param name="capture"></param>
        public Surface(ICapture capture) : this(capture.Image)
        {
            // check if cursor is captured, and visible
            if (capture.Cursor != null && capture.CursorVisible)
            {
                var cursorRect = new NativeRect(capture.CursorLocation, capture.Cursor.Size);
                var captureRect = new NativeRect(NativePoint.Empty, capture.Image.Size);
                // check if cursor is on the capture, otherwise we leave it out.
                if (cursorRect.IntersectsWith(captureRect))
                {
                    _cursorContainer = AddCursorContainer(capture.Cursor.Clone(), capture.CursorLocation.X, capture.CursorLocation.Y);
                    SelectElement(_cursorContainer);
                }
            }

            // The HDR image comes along with the image, the surface owns both now: of all of the capture when it wasn't cropped
            capture.JoinHdrParts();
            _hdrImage = capture.HdrImage;

            // Make sure the image is NOT disposed, we took the reference directly into ourselves
            ((Capture) capture).NullImage();

            CaptureDetails = capture.CaptureDetails;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                LOG.Debug("Disposing surface!");
                if (_image != null)
                {
                    _image.Dispose();
                    _image = null;
                }

                _hdrImage?.Dispose();
                _hdrImage = null;
                foreach (var hdrVersion in _hdrVersions)
                {
                    hdrVersion.Dispose();
                }
                _hdrVersions.Clear();

                if (_buffer != null)
                {
                    _buffer.Dispose();
                    _buffer = null;
                }

                if (_transparencyBackgroundBrush != null)
                {
                    _transparencyBackgroundBrush.Dispose();
                    _transparencyBackgroundBrush = null;
                }

                // Dispose zoom matrices to release GDI handles
                if (_zoomMatrix != null)
                {
                    _zoomMatrix.Dispose();
                    _zoomMatrix = null;
                }

                if (_inverseZoomMatrix != null)
                {
                    _inverseZoomMatrix.Dispose();
                    _inverseZoomMatrix = null;
                }

                // Cleanup undo/redo stacks
                while (_undoStack != null && _undoStack.Count > 0)
                {
                    _undoStack.Pop().Dispose();
                }

                while (_redoStack != null && _redoStack.Count > 0)
                {
                    _redoStack.Pop().Dispose();
                }

                foreach (IDrawableContainer container in _elements)
                {
                    container.Dispose();
                }

                if (_undrawnElement != null)
                {
                    _undrawnElement.Dispose();
                    _undrawnElement = null;
                }

                if (_cropContainer != null)
                {
                    _cropContainer.Dispose();
                    _cropContainer = null;
                }
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// Elements were changed on the canvas: moved or resized with the mouse or the keys, undo or redo.
        /// Not raised for every step of a drag, only when it ends.
        /// </summary>
        internal event EventHandler ElementsChanged;

        /// <summary>
        /// An element asks to show its properties, e.g. a double click on an emoji: the editor shows the Selection panel
        /// </summary>
        internal event EventHandler PropertiesRequested;

        internal void OnElementsChanged() => ElementsChanged?.Invoke(this, EventArgs.Empty);

        /// <summary>
        /// Show the properties of the selected elements in the Selection panel and move the keyboard there
        /// </summary>
        internal void RequestProperties() => PropertiesRequested?.Invoke(this, EventArgs.Empty);

        /// <summary>
        /// Undo the last action
        /// </summary>
        public void Undo()
        {
            // An element drawn with clicks isn't an undo step yet, undo cancels it
            if (FinishDrawing(cancel: true))
            {
                return;
            }

            if (_undoStack.Count > 0)
            {
                _inUndoRedo = true;
                IMemento top = _undoStack.Pop();
                _redoStack.Push(top.Restore());
                _inUndoRedo = false;
                PruneHdrVersions(false);
                OnElementsChanged();
            }
        }

        /// <summary>
        /// Undo an undo (=redo)
        /// </summary>
        public void Redo()
        {
            FinishDrawing(cancel: true);
            if (_redoStack.Count > 0)
            {
                _inUndoRedo = true;
                IMemento top = _redoStack.Pop();
                _undoStack.Push(top.Restore());
                _inUndoRedo = false;
                PruneHdrVersions(false);
                OnElementsChanged();
            }
        }

        /// <summary>
        /// Returns if the surface can do a undo
        /// </summary>
        public bool CanUndo => _isDrawingWithClicks || _undoStack.Count > 0;

        /// <summary>
        /// Returns if the surface can do a redo
        /// </summary>
        public bool CanRedo => _redoStack.Count > 0;

        /// <summary>
        /// Make an action undo-able
        /// </summary>
        /// <param name="memento">The memento implementing the undo</param>
        /// <param name="allowMerge">Allow changes to be merged</param>
        public void MakeUndoable(IMemento memento, bool allowMerge)
        {
            if (_inUndoRedo)
            {
                throw new InvalidOperationException("Invoking do within an undo/redo action.");
            }

            // Another change finishes an element drawn with clicks first, its creation is the undo step before the change
            FinishDrawing(select: false);
            if (memento != null)
            {
                bool allowPush = true;
                if (_undoStack.Count > 0 && allowMerge)
                {
                    // Check if merge is possible
                    allowPush = !_undoStack.Peek().Merge(memento);
                }

                if (allowPush)
                {
                    // Clear the redo-stack and dispose
                    while (_redoStack.Count > 0)
                    {
                        _redoStack.Pop().Dispose();
                    }

                    _undoStack.Push(memento);
                    LimitUndoImages();
                    // The newest HDR version is made just before its image becomes the surface's (a crop, an effect)
                    PruneHdrVersions(true);
                }
            }
        }

        /// <summary>
        /// Release the HDR versions of the images made by a crop or an effect which can't come back: neither the surface's image nor kept by an undo
        /// or redo step (e.g. the redo steps are dropped after a new change, the oldest undo steps by LimitUndoImages).
        /// </summary>
        /// <param name="keepNewest">Keep the newest one: it was just made for the image which becomes the surface's right after</param>
        private void PruneHdrVersions(bool keepNewest)
        {
            if (_hdrVersions.Count == 0)
            {
                return;
            }
            var images = _undoStack.Concat(_redoStack).Select(MementoImage).Where(image => image != null).Append(_image).ToList();
            var newest = keepNewest ? _hdrVersions[_hdrVersions.Count - 1] : null;
            foreach (var unused in _hdrVersions.Where(version => !ReferenceEquals(version, newest) && !images.Any(version.BelongsTo)).ToList())
            {
                _hdrVersions.Remove(unused);
                unused.Dispose();
            }
        }

        /// <summary>
        /// The image an undo or redo step brings back, null when it brings back none
        /// </summary>
        private static Image MementoImage(IMemento memento) => memento switch
        {
            SurfaceBackgroundChangeMemento backgroundChangeMemento => backgroundChangeMemento.Image,
            SurfaceCutOutMemento cutOutMemento => cutOutMemento.Image,
            _ => null
        };

        /// <summary>
        /// Every effect or crop keeps the previous image for undo, drop the oldest steps when they use more than this
        /// </summary>
        private const long UndoImagesBudget = 256L * 1024 * 1024;

        private void LimitUndoImages()
        {
            // Newest first, always keep the last step
            var mementos = _undoStack.ToArray();
            long imageBytes = 0;
            for (int i = 0; i < mementos.Length; i++)
            {
                var image = mementos[i] switch
                {
                    SurfaceBackgroundChangeMemento backgroundChangeMemento => backgroundChangeMemento.Image,
                    SurfaceCutOutMemento cutOutMemento => cutOutMemento.Image,
                    _ => null
                };
                if (image != null)
                {
                    imageBytes += (long)image.Width * image.Height * System.Drawing.Image.GetPixelFormatSize(image.PixelFormat) / 8;
                }

                if (i == 0 || imageBytes <= UndoImagesBudget)
                {
                    continue;
                }

                _undoStack.Clear();
                for (int keep = i - 1; keep >= 0; keep--)
                {
                    _undoStack.Push(mementos[keep]);
                }

                for (int drop = i; drop < mementos.Length; drop++)
                {
                    mementos[drop].Dispose();
                }

                LOG.InfoFormat("Dropped {0} undo steps to limit the memory use", mementos.Length - i);
                return;
            }
        }

        /// <summary>
        /// This saves the elements of this surface to a stream.
        /// Is used to save a template of the complete surface
        /// </summary>
        /// <param name="streamWrite"></param>
        /// <returns></returns>
        public long SaveElementsToStream(Stream streamWrite)
        {
            // Only finished elements are saved
            FinishDrawing(select: false);
            long bytesWritten = 0;
            try
            {
                long lengtBefore = streamWrite.Length;
                BinaryFormatter binaryWrite = new BinaryFormatter();
                binaryWrite.Serialize(streamWrite, _elements);
                bytesWritten = streamWrite.Length - lengtBefore;
            }
            catch (Exception e)
            {
                LOG.Error("Error serializing elements to stream.", e);
            }

            return bytesWritten;
        }

        /// <summary>
        /// This loads elements from a stream, among others this is used to load a surface.
        /// </summary>
        /// <param name="streamRead"></param>
        public void LoadElementsFromStream(Stream streamRead)
        {
            try
            {
                BinaryFormatter binaryRead = new BinaryFormatter();
                binaryRead.Binder = new BinaryFormatterHelper();
                IDrawableContainerList loadedElements = (IDrawableContainerList) binaryRead.Deserialize(streamRead);
                loadedElements.Parent = this;
                // Make sure the steplabels are sorted according to their number
                _stepLabels.Sort((p1, p2) => p1.Number.CompareTo(p2.Number));
                DeselectAllElements();
                AddElements(loadedElements);
                SelectElements(loadedElements);
                FieldAggregator.BindElements(loadedElements);
            }
            catch (SecurityAccessDeniedException)
            {
                throw;
            }
            catch (Exception e)
            {
                LOG.Error("Error serializing elements from stream.", e);
            }
        }

        /// <summary>
        /// Creates a deep copy of the surface, cloning its background image, elements, and capture details.
        /// </summary>
        public ISurface Clone()
        {
            var clonedImage = _image != null ? ImageHelper.Clone(_image) : null;
            var clonedSurface = new Surface(clonedImage)
            {
                CounterStart = CounterStart,
                CaptureDetails = (CaptureDetails as CaptureDetails)?.Clone() ?? CaptureDetails,
                Modified = Modified,
                ZoomFactor = ZoomFactor,
                LastSaveFullPath = LastSaveFullPath,
                UploadUrl = UploadUrl
            };

            // The HDR image only while it still shows the image, with the edits of its version (not done yet); shared, not copied
            if (_hdrImage != null && _hdrImage.BelongsTo(_image))
            {
                clonedSurface._hdrImage = _hdrImage.Share();
                clonedSurface._hdrImage.BelongTo(clonedImage);
            }
            else if (_hdrImage != null && _hdrVersions.LastOrDefault(hdrVersion => hdrVersion.BelongsTo(_image)) is { } hdrVersion)
            {
                clonedSurface._hdrImage = _hdrImage.Share();
                clonedSurface._hdrVersions.Add(new HdrVersion(clonedImage, hdrVersion.Edits));
            }

            if (_elements != null && _elements.Count > 0)
            {
                using var ms = RecyclableMemoryStreamFactory.GetStream("Surface.Clone");
                SaveElementsToStream(ms);
                ms.Position = 0;
                clonedSurface.LoadElementsFromStream(ms);

                /* TODO: LoadElementsFromStream() selects all Elements, we don't want that in the clone.
                * It should be changed there but that would be a breaking change, e.g. for copy/paste.
                */
                clonedSurface.DeselectAllElements(); 
            }

            return clonedSurface;
        }

        /// <summary>
        /// This is called from the DrawingMode setter, which is not very correct...
        /// But here an element is created which is not yet draw, thus "undrawnElement".
        /// The element is than used while drawing on the surface.
        /// </summary>
        private void CreateUndrawnElement()
        {
            if (_undrawnElement != null)
            {
                FieldAggregator.UnbindElement(_undrawnElement);
            }

            switch (DrawingMode)
            {
                case DrawingModes.Rect:
                    _undrawnElement = new RectangleContainer(this);
                    break;
                case DrawingModes.Ellipse:
                    _undrawnElement = new EllipseContainer(this);
                    break;
                case DrawingModes.Text:
                    _undrawnElement = new TextContainer(this);
                    break;
                case DrawingModes.SpeechBubble:
                    _undrawnElement = new SpeechbubbleContainer(this);
                    break;
                case DrawingModes.StepLabel:
                    _undrawnElement = new StepLabelContainer(this);
                    break;
                case DrawingModes.Line:
                    _undrawnElement = new LineContainer(this);
                    break;
                case DrawingModes.Polyline:
                    _undrawnElement = new PolylineContainer(this);
                    break;
                case DrawingModes.Arrow:
                    _undrawnElement = new ArrowContainer(this);
                    break;
                case DrawingModes.Highlight:
                    _undrawnElement = new HighlightContainer(this);
                    break;
                case DrawingModes.Obfuscate:
                    _undrawnElement = new ObfuscateContainer(this);
                    break;
                case DrawingModes.Crop:
                    _cropContainer = new CropContainer(this);
                    _undrawnElement = _cropContainer;
                    break;
                case DrawingModes.Bitmap:
                    _undrawnElement = new ImageContainer(this);
                    break;
                case DrawingModes.Path:
                    _undrawnElement = new FreehandContainer(this);
                    break;
                case DrawingModes.None:
                    _undrawnElement = null;
                    break;
                case DrawingModes.Emoji:
                    _undrawnElement = new EmojiContainer(this);
                    break;
            }

            if (_undrawnElement != null)
            {
                FieldAggregator.BindElement(_undrawnElement);
            }
        }

        #region Plugin interface implementations

        public IImageContainer AddImageContainer(Image image, int x, int y)
        {
            ImageContainer bitmapContainer = new ImageContainer(this)
            {
                Image = image,
                Left = x,
                Top = y
            };
            bitmapContainer.ResetToDefaultSize();
            AddElement(bitmapContainer);
            return bitmapContainer;
        }

        /// <inheritdoc cref="ISurface.AddNextImageContainer"/>
        public IImageContainer AddNextImageContainer(Image image, ScreenPosition screenPosition = null)
        {
            // The whole surface, independent of where the user has scrolled to
            var canvas = new Rectangle(0, 0, Image.Width, Image.Height);
            if (screenPosition?.LocationIn(CaptureDetails?.ScreenPosition) is { } onScreen && canvas.Contains(new Rectangle(onScreen.X, onScreen.Y, image.Width, image.Height)))
            {
                return AddImageContainer(image, onScreen.X, onScreen.Y);
            }

            var last = _elements.OfType<ImageContainer>().LastOrDefault();
            Point? lastLocation = last == null ? null : new Point(last.Left, last.Top);
            var location = ImageContainerPlacement.Next(lastLocation, canvas, image.Size);
            return AddImageContainer(image, location.X, location.Y);
        }

        public IImageContainer AddImageContainer(string filename, int x, int y)
        {
            ImageContainer bitmapContainer = new ImageContainer(this);
            bitmapContainer.Load(filename);
            bitmapContainer.Left = x;
            bitmapContainer.Top = y;
            bitmapContainer.ResetToDefaultSize();
            AddElement(bitmapContainer);
            return bitmapContainer;
        }

        public IIconContainer AddIconContainer(Icon icon, int x, int y)
        {
            IconContainer iconContainer = new IconContainer(this)
            {
                Icon = icon,
                Left = x,
                Top = y
            };
            iconContainer.ResetToDefaultSize();
            AddElement(iconContainer);
            return iconContainer;
        }

        public IIconContainer AddIconContainer(string filename, int x, int y)
        {
            IconContainer iconContainer = new IconContainer(this);
            iconContainer.Load(filename);
            iconContainer.Left = x;
            iconContainer.Top = y;
            iconContainer.ResetToDefaultSize();
            AddElement(iconContainer);
            return iconContainer;
        }

        public IEmojiContainer AddEmojiContainer(string emoji, int x, int y, int size)
        {
            var iconContainer = new EmojiContainer(this, emoji, size);
            iconContainer.Left = x;
            iconContainer.Top = y;
            AddElement(iconContainer);
            return iconContainer;
        }

        public ICursorContainer AddCursorContainer(CapturedCursor cursor, int x, int y)
        {
            CursorContainer cursorContainer = new CursorContainer(this)
            {
                Cursor = cursor,
                Left = x,
                Top = y
            };
            cursorContainer.ResetToDefaultSize();
            AddElement(cursorContainer);
            return cursorContainer;
        }

        public ICursorContainer AddCursorContainer(string filename, int x, int y)
        {
            CursorContainer cursorContainer = new CursorContainer(this);
            cursorContainer.Load(filename);
            cursorContainer.Left = x;
            cursorContainer.Top = y;
            cursorContainer.ResetToDefaultSize();
            AddElement(cursorContainer);
            return cursorContainer;
        }

        public ITextContainer AddTextContainer(string text, int x, int y, FontFamily family, float size, bool italic, bool bold, bool shadow, int borderSize, Color color,
            Color fillColor)
        {
            TextContainer textContainer = new TextContainer(this)
            {
                Text = text,
                Left = x,
                Top = y
            };
            textContainer.SetFieldValue(FieldType.FONT_FAMILY, family.Name);
            textContainer.SetFieldValue(FieldType.FONT_BOLD, bold);
            textContainer.SetFieldValue(FieldType.FONT_ITALIC, italic);
            textContainer.SetFieldValue(FieldType.FONT_SIZE, size);
            textContainer.SetFieldValue(FieldType.FILL_COLOR, fillColor);
            textContainer.SetFieldValue(FieldType.LINE_COLOR, color);
            textContainer.SetFieldValue(FieldType.LINE_THICKNESS, borderSize);
            textContainer.SetFieldValue(FieldType.SHADOW, shadow);
            // Make sure the Text fits
            textContainer.FitToText();

            //AggregatedProperties.UpdateElement(textContainer);
            AddElement(textContainer);
            return textContainer;
        }

        #endregion

        #region DragDrop

        /// <summary>
        /// A reader for the dropped data, drop and paste share the IClipboardDataSource code path. Null when the data isn't an OLE data object.
        /// </summary>
        private static DataObjectReader CreateDropReader(DragEventArgs e) =>
            e.Data is System.Runtime.InteropServices.ComTypes.IDataObject comDataObject ? new DataObjectReader(comDataObject) : null;

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            if ((e.AllowedEffect & DragDropEffects.Copy) != DragDropEffects.Copy)
            {
                return;
            }

            using var reader = CreateDropReader(e);
            if (reader == null)
            {
                return;
            }

            if (LOG.IsDebugEnabled)
            {
                LOG.Debug("DragEnter got following formats: " + string.Join(", ", reader.Formats));
            }

            if (ClipboardHelper.ContainsImage(reader) || reader.HasFormat("DragImageBits"))
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        /// <summary>
        /// This will help to fit the container to the surface
        /// </summary>
        /// <param name="drawableContainer">IDrawableContainer</param>
        private void FitContainer(IDrawableContainer drawableContainer)
        {
            double factor = 1;
            if (drawableContainer.Width > this.Width)
            {
                factor = drawableContainer.Width / (double)Width;
            }
            if (drawableContainer.Height > this.Height)
            {
                var otherFactor = drawableContainer.Height / (double)Height;
                factor = Math.Max(factor, otherFactor);
            }

            drawableContainer.Width = (int)(drawableContainer.Width / factor);
            drawableContainer.Height = (int)(drawableContainer.Height / factor);
        }

        /// <summary>
        /// Handle the drag/drop
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void OnDragDrop(object sender, DragEventArgs e)
        {
            NativePoint mouse = PointToClient(new NativePoint(e.X, e.Y));
            using var reader = CreateDropReader(e);
            if (reader == null)
            {
                return;
            }

            // The data object is only valid during the drop: read everything now
            var containers = ClipboardHelper.GetDrawables(reader).ToList();
            if (ClipboardHelper.ContainsText(reader))
            {
                string possibleUrl = ClipboardHelper.GetText(reader);
                // Test if it's an url and try to download the image so we have it in the original form
                if (possibleUrl != null && possibleUrl.StartsWith("http"))
                {
                    AsyncCommand.Run(() => AddDownloadedOrFallbackAsync(new[] { possibleUrl }, containers, new NativePoint(Location.X, Location.Y), mouse, true, false),
                        "Download the dropped image");
                    return;
                }
            }

            AddDrawables(containers, mouse, true, false);
        }

        /// <summary>
        /// Add the drawables, each 10 pixels offset from the previous
        /// </summary>
        private void AddDrawables(IEnumerable<IDrawableContainer> drawableContainers, NativePoint location, bool fit, bool select)
        {
            foreach (var drawableContainer in drawableContainers)
            {
                if (drawableContainer == null) continue;
                if (select)
                {
                    DeselectAllElements();
                }

                drawableContainer.Left = location.X;
                drawableContainer.Top = location.Y;
                if (fit)
                {
                    FitContainer(drawableContainer);
                }

                AddElement(drawableContainer);
                if (select)
                {
                    SelectElement(drawableContainer);
                }

                location = location.Offset(10, 10);
            }
        }

        /// <summary>
        /// Download the first image of the urls and add it, else add the fallback drawables. Runs on the UI thread, the download doesn't block it.
        /// </summary>
        private async Task AddDownloadedOrFallbackAsync(IList<string> urls, IList<IDrawableContainer> fallbackContainers, NativePoint downloadLocation, NativePoint fallbackLocation, bool fit, bool select)
        {
            IDrawableContainer downloaded = null;
            foreach (var url in urls)
            {
                downloaded = await ImageDownloader.DownloadImageAsDrawableContainerAsync(url, CancellationToken.None);
                if (downloaded != null)
                {
                    break;
                }
            }

            if (IsDisposed)
            {
                // The editor was closed during the download
                downloaded?.Dispose();
                foreach (var fallbackContainer in fallbackContainers)
                {
                    fallbackContainer?.Dispose();
                }

                return;
            }

            if (downloaded == null)
            {
                AddDrawables(fallbackContainers, fallbackLocation, fit, select);
                return;
            }

            foreach (var fallbackContainer in fallbackContainers)
            {
                fallbackContainer?.Dispose();
            }

            AddDrawables(new[] { downloaded }, downloadLocation, fit, select);
        }

        #endregion

        /// <summary>
        /// Auto crop the image
        /// </summary>
        /// <param name="cropArea">NativeRect with optional area to find a crop region</param>
        /// <returns>true if cropped</returns>
        public bool AutoCrop(NativeRect? cropArea = null)
        {
            NativeRect cropRectangle;
            using (Image tmpImage = GetImageForExport())
            {
                cropRectangle = ImageHelper.FindAutoCropRectangle(tmpImage, conf.AutoCropDifference, cropArea);
            }

            if (!IsCropPossible(ref cropRectangle, CropContainer.CropModes.AutoCrop))
            {
                return false;
            }

            DeselectAllElements();
            // Maybe a bit obscure, but the following line creates a drop container
            // It's available as "undrawnElement"
            DrawingMode = DrawingModes.Crop;
            _undrawnElement.Left = cropRectangle.X;
            _undrawnElement.Top = cropRectangle.Y;
            _undrawnElement.Width = cropRectangle.Width;
            _undrawnElement.Height = cropRectangle.Height;
            _undrawnElement.Status = EditStatus.UNDRAWN;
            AddElement(_undrawnElement);
            SelectElement(_undrawnElement);
            _drawingElement = null;
            _undrawnElement = null;
            return true;
        }

        /// <summary>
        /// A simple clear
        /// </summary>
        /// <param name="newColor">The color for the background</param>
        public void Clear(Color newColor)
        {
            //create a blank bitmap the same size as original
            Bitmap newBitmap = ImageHelper.CreateEmptyLike(Image, newColor);
            if (newBitmap == null) return;
            // The empty image has no HDR content (undo brings it back)
            DeriveHdrImage(Image, newBitmap, ImageEdits.Remove);
            // Make undoable
            MakeUndoable(new SurfaceBackgroundChangeMemento(this, null), false);
            SetImage(newBitmap, false);
            Invalidate();
        }

        /// <summary>
        /// Set the canvas to a new size using the given bounds.
        /// Each parameter is the distance to expand in that direction.
        /// </summary>
        public void ResizeCanvas(int left, int right, int top, int bottom)
        {
            var resizeEffect = new ResizeCanvasEffect(left, right, top, bottom);
            // Fast enough for the UI thread
            ApplyEffectResult(resizeEffect, Image);
            _surfaceExpanded?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Set the canvas to a new size using the given expansion directions.
        /// </summary>
        /// <param name="expansion">The amount to expand in each direction.</param>
        public void ResizeCanvas(Expansion expansion)
        {
            var resizeEffect = new ResizeCanvasEffect(expansion.Left, expansion.Right, expansion.Top, expansion.Bottom);
            // Fast enough for the UI thread
            ApplyEffectResult(resizeEffect, Image);
            _surfaceExpanded?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Apply a bitmap effect to the surface
        /// </summary>
        /// <param name="effect"></param>
        /// <remarks>
        /// Call on the UI thread: the effect is calculated on the thread pool with a copy of the image (a progress dialog
        /// shows when it takes longer), the result is applied on the UI thread.
        /// </remarks>
        private bool _effectRunning;

        /// <inheritdoc />
        public bool ApplyEffect(IEffect effect)
        {
            if (effect == null || _image == null)
            {
                return false;
            }
            using var matrix = new Matrix();
            var oldImage = _image;
            var newImage = ImageHelper.ApplyEffect(oldImage, effect, matrix);
            if (newImage == null || ReferenceEquals(newImage, oldImage))
            {
                return false;
            }
            _elements.Transform(matrix);
            MoveScreenPosition(matrix, newImage);
            DeriveHdrImage(oldImage, newImage, () => ImageEdits.ForEffect(effect, oldImage, newImage, matrix));
            // Without undo the old image isn't needed anymore
            SetImage(newImage, true);
            return true;
        }

        public async Task ApplyBitmapEffectAsync(IEffect effect, CancellationToken cancellationToken = default)
        {
            if (_effectRunning)
            {
                // One effect at a time, the next would work on the image without the running effect
                LOG.Info("An effect is still running, ignoring " + effect?.GetType().Name);
                return;
            }

            _effectRunning = true;
            try
            {
                await ApplyBitmapEffectCoreAsync(effect, cancellationToken);
            }
            finally
            {
                _effectRunning = false;
            }
        }

        private async Task ApplyBitmapEffectCoreAsync(IEffect effect, CancellationToken cancellationToken)
        {
            var sourceImage = ImageHelper.Clone(Image);
            var matrix = new Matrix();
            Image newImage;
            try
            {
                newImage = await UserInteraction.Current.RunWithProgressAsync("Please wait",
                    (progress, token) => ApplyEffectOnPoolAsync(sourceImage, effect, matrix), cancellationToken);
            }
            catch
            {
                sourceImage.Dispose();
                matrix.Dispose();
                throw;
            }

            if (ReferenceEquals(newImage, sourceImage))
            {
                // The effect didn't change anything
                newImage = null;
            }

            sourceImage.Dispose();
            if (IsDisposed)
            {
                // The editor was closed in the meantime
                newImage?.Dispose();
                matrix.Dispose();
                return;
            }

            // Back on the UI thread
            ApplyEffectResult(newImage, matrix, effect);
        }

        private static async Task<Image> ApplyEffectOnPoolAsync(Image sourceImage, IEffect effect, Matrix matrix)
        {
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            return ImageHelper.ApplyEffect(sourceImage, effect, matrix);
        }

        /// <summary>
        /// Apply the effect to the image on the calling (UI) thread
        /// </summary>
        private void ApplyEffectResult(IEffect effect, Image sourceImage)
        {
            var matrix = new Matrix();
            var newImage = ImageHelper.ApplyEffect(sourceImage, effect, matrix);
            ApplyEffectResult(ReferenceEquals(newImage, sourceImage) ? null : newImage, matrix, effect);
        }

        /// <summary>
        /// Use the result of an effect: the new image and the matrix of the offset, both are owned by the surface afterwards.
        /// A rotation rotates the HDR image too, other effects leave it behind (the capture can't be saved as an HDR file then).
        /// </summary>
        private void ApplyEffectResult(Image newImage, Matrix matrix, IEffect effect)
        {
            if (newImage == null)
            {
                // clean up matrix, as it hasn't been used in the undo stack.
                matrix.Dispose();
                return;
            }

            var imageRectangle = new NativeRect(NativePoint.Empty, Image.Size);
            // Make sure the elements move according to the offset the effect made the bitmap move
            _elements.Transform(matrix);
            // Make undoable
            DeriveHdrImage(Image, newImage, () => ImageEdits.ForEffect(effect, Image, newImage, matrix));
            MakeUndoable(new SurfaceBackgroundChangeMemento(this, matrix), false);
            MoveScreenPosition(matrix, newImage);
            SetImage(newImage, false);
            Invalidate();
            if (_surfaceSizeChanged != null && !imageRectangle.Equals(new NativeRect(NativePoint.Empty, newImage.Size)))
            {
                _surfaceSizeChanged(this, null);
            }
        }

        /// <summary>
        /// check if a crop is possible
        /// </summary>
        /// <param name="cropRectangle">Rectangle adapted to the dimensions of the image</param>
        /// <param name="cropMode">CropModes</param>
        /// <returns>true if this is possible</returns>
        public bool IsCropPossible(ref NativeRect cropRectangle, CropContainer.CropModes cropMode)
        {
            cropRectangle = new NativeRect(cropRectangle.Left, cropRectangle.Top, cropRectangle.Width, cropRectangle.Height).Normalize();
            //Fitting the rectangle to the dimensions of the image
            if (cropRectangle.Left < 0)
            {
                cropRectangle = new NativeRect(0, cropRectangle.Top, cropRectangle.Width + cropRectangle.Left, cropRectangle.Height);
            }

            if (cropRectangle.Top < 0)
            {
                cropRectangle = new NativeRect(cropRectangle.Left, 0, cropRectangle.Width, cropRectangle.Height + cropRectangle.Top);
            }

            if (cropRectangle.Left + cropRectangle.Width > Image.Width)
            {
                cropRectangle = new NativeRect(cropRectangle.Left, cropRectangle.Top, Image.Width - cropRectangle.Left, cropRectangle.Height);
            }

            if (cropRectangle.Top + cropRectangle.Height > Image.Height)
            {
                cropRectangle = new NativeRect(cropRectangle.Left, cropRectangle.Top, cropRectangle.Width, Image.Height - cropRectangle.Top);
            }

            // special condition for vertical 
            if(cropMode == CropContainer.CropModes.Vertical && cropRectangle.Width == Image.Width)
            {
                //crop out the hole image is not allowed
                return false;
            }

            // special condition for vertical 
            if (cropMode == CropContainer.CropModes.Horizontal && cropRectangle.Height == Image.Height)
            {
                //crop out the hole image is not allowed
                return false;
            }

            //condition for all other crop modes
            if (cropRectangle.Height > 0 && cropRectangle.Width > 0)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Use to send any registered SurfaceMessageEventHandler a message, e.g. used for the notification area
        /// </summary>
        /// <param name="source">Who send</param>
        /// <param name="messageType">Type of message</param>
        /// <param name="message">Message itself</param>
        public void SendMessageEvent(object source, SurfaceMessageTyp messageType, string message)
        {
            if (_surfaceMessage == null) return;

            var eventArgs = new SurfaceMessageEventArgs
            {
                Message = message,
                MessageType = messageType,
                Surface = this
            };
            _surfaceMessage(source, eventArgs);
        }

        /// <summary>
        /// Use to update UI when pressing a key to change the foreground color
        /// </summary>
        /// <param name="source">Who send</param>
        /// <param name="color">new color</param>
        private void UpdateForegroundColorEvent(object source, Color color)
        {
            if (_foregroundColorChanged == null) return;

            var eventArgs = new SurfaceForegroundColorEventArgs
            {
                Color = color,
            };
            _foregroundColorChanged(source, eventArgs);
        }

        /// <summary>
        /// Use to update UI when pressing a key to change the background color
        /// </summary>
        /// <param name="source">Who send</param>
        /// <param name="color">new color</param>
        private void UpdateBackgroundColorEvent(object source, Color color)
        {
            if (_lineThicknessChanged == null) return;

            var eventArgs = new SurfaceBackgroundColorEventArgs
            {
                Color = color,
            };
            _backgroundColorChanged(source, eventArgs);
        }

        /// <summary>
        /// Use to update UI when pressing a key to change the line thickness
        /// </summary>
        /// <param name="source">Who send</param>
        /// <param name="thickness">new thickness</param>
        private void UpdateLineThicknessEvent(object source, int thickness)
        {
            if (_lineThicknessChanged == null) return;

            var eventArgs = new SurfaceLineThicknessEventArgs
            {
                Thickness = thickness,
            };
            _lineThicknessChanged(source, eventArgs);
        }

        /// <summary>
        /// Use to update UI when pressing the key to show/hide the shadow
        /// </summary>
        /// <param name="source">Who send</param>
        /// <param name="hasShadow">has shadow</param>
        private void UpdateShadowEvent(object source, bool hasShadow)
        {
            if (_shadowChanged == null) return;

            var eventArgs = new SurfaceShadowEventArgs
            {
                HasShadow = hasShadow,
            };
            _shadowChanged(source, eventArgs);
        }

        /// <summary>
        /// Crop the surface.
        /// Elements which are completely outside of the crop are removed, the others move with the image.
        /// With a cut mark style the sides which were cut off get edges in that style, as torn edges element.
        /// </summary>
        /// <param name="cropRectangle">NativeRect that remains</param>
        /// <param name="cutMarkStyle">CutMarkStyle for the edges of the sides which were cut off, None for straight sides</param>
        /// <param name="edgeSettings">TornEdgeEffect with the tooth and shadow settings for the edges, null for the ones of the torn edge effect</param>
        /// <returns>bool</returns>
        public bool ApplyCrop(NativeRect cropRectangle, CutMarkStyle cutMarkStyle = CutMarkStyle.None, TornEdgeEffect edgeSettings = null)
        {
            if (!IsCropPossible(ref cropRectangle, CropContainer.CropModes.Default)) return false;

            // top, right, bottom, left
            var cutSides = new[] { cropRectangle.Top > 0, cropRectangle.Right < Image.Width, cropRectangle.Bottom < Image.Height, cropRectangle.Left > 0 };
            bool withEdges = cutMarkStyle != CutMarkStyle.None && cutSides.Any(cut => cut);
            TornEdgeEffect settings = null;
            int margin = 0;
            if (withEdges)
            {
                // The shadow comes from the torn edge effect, like for the cut marks
                var source = edgeSettings ?? IniConfigRegistry.GetSection<IEditorConfiguration>()?.TornEdgeEffectSettings ?? new TornEdgeEffect();
                settings = new TornEdgeEffect
                {
                    Edges = cutSides,
                    ToothHeight = source.ToothHeight,
                    HorizontalToothRange = source.HorizontalToothRange,
                    VerticalToothRange = source.VerticalToothRange,
                    GenerateShadow = source.GenerateShadow,
                    Darkness = source.Darkness,
                    ShadowSize = source.ShadowSize,
                    ShadowOffset = source.ShadowOffset,
                    BackgroundColor = source.BackgroundColor
                };
                margin = TornEdgeContainer.GetShadowMargin(settings);
            }

            var margins = cutSides.Select(cut => withEdges && cut ? margin : 0).ToArray();
            Bitmap newImage;
            // Make sure we have information, this this fails
            try
            {
                newImage = ImageHelper.CloneArea(Image, cropRectangle, PixelFormat.DontCare);
                if (margins.Any(m => m > 0))
                {
                    var expanded = ExpandImage(newImage, settings.BackgroundColor, margins);
                    newImage.Dispose();
                    newImage = expanded;
                }
            }
            catch (Exception ex)
            {
                ex.Data.Add("CropRectangle", cropRectangle);
                ex.Data.Add("Width", Image.Width);
                ex.Data.Add("Height", Image.Height);
                ex.Data.Add("Pixelformat", Image.PixelFormat);
                throw;
            }

            var movedElements = new List<IDrawableContainer>();
            var removedElements = new DrawableContainerList(ID);
            var edgeLayouts = new List<SurfaceCutOutMemento.TornEdgeLayout>();
            foreach (var element in _elements)
            {
                if (element is TornEdgeContainer tornEdges)
                {
                    // The sides which were cut off lost their edges, the room for the shadow there belongs to the new edges
                    var edges = tornEdges.Edges;
                    var tornMargins = tornEdges.Margins;
                    for (int side = 0; side < 4; side++)
                    {
                        if (!cutSides[side]) continue;
                        edges[side] = false;
                        tornMargins[side] = margins[side];
                    }

                    if (edges.Any(edge => edge))
                    {
                        edgeLayouts.Add(new SurfaceCutOutMemento.TornEdgeLayout(tornEdges));
                        tornEdges.SetLayout(edges, tornMargins);
                        movedElements.Add(element);
                    }
                    else
                    {
                        removedElements.Add(element);
                    }

                    continue;
                }

                if (IsOutside(element.Bounds, cropRectangle))
                {
                    removedElements.Add(element);
                }
                else
                {
                    movedElements.Add(element);
                }
            }

            var addedElements = new DrawableContainerList(ID);
            TornEdgeContainer cropEdges = null;
            if (withEdges)
            {
                cropEdges = new TornEdgeContainer(this, settings, margins, cutMarkStyle);
                addedElements.Add(cropEdges);
            }

            DeselectAllElements();
            var offset = new NativePoint(margins[3] - cropRectangle.Left, margins[0] - cropRectangle.Top);
            // Make undoable, the memento takes the current image
            // The HDR image is cropped the same way, on the room for the torn edges like ExpandImage makes it
            DeriveHdrImage(Image, newImage, ImageEdits.PlaceOnBackground(cropRectangle, new NativeSize(newImage.Width, newImage.Height), new NativePoint(margins[3], margins[0]),
                settings?.BackgroundColor ?? Color.Transparent));
            MakeUndoable(new SurfaceCutOutMemento(this, Image, movedElements, new NativePoint(-offset.X, -offset.Y), removedElements, addedElements, edgeLayouts), false);

            // Do not dispose otherwise we can't undo the image!
            ApplyCutOutState(newImage, movedElements, offset, addedElements, removedElements);
            MoveScreenPosition(offset, newImage);
            // It was created for the old image size, this makes it cover the new one
            cropEdges?.MoveBy(0, 0);
            return true;
        }

        /// <summary>
        /// Is an element completely outside of the crop? Lines have no width or height, so the bounds are at least one pixel.
        /// </summary>
        private static bool IsOutside(NativeRect elementBounds, NativeRect cropRectangle)
        {
            var bounds = elementBounds.Normalize();
            var area = new NativeRect(bounds.Left, bounds.Top, Math.Max(1, bounds.Width), Math.Max(1, bounds.Height));
            return area.Right <= cropRectangle.Left || area.Left >= cropRectangle.Right || area.Bottom <= cropRectangle.Top || area.Top >= cropRectangle.Bottom;
        }

        /// <summary>
        /// Make the canvas bigger, e.g. to have room for the shadow of edges. The room is transparent or the color.
        /// Only when the color isn't opaque, or the image has an alpha channel, the new image has one.
        /// </summary>
        /// <param name="image">Image to expand</param>
        /// <param name="background">Color for the room</param>
        /// <param name="margins">int array top, right, bottom, left</param>
        /// <returns>Bitmap</returns>
        private static Bitmap ExpandImage(Image image, Color background, int[] margins)
        {
            var pixelFormat = background.A < 255 || Image.IsAlphaPixelFormat(image.PixelFormat) ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;
            Bitmap newImage = ImageHelper.CreateEmpty(image.Width + margins[1] + margins[3], image.Height + margins[0] + margins[2], pixelFormat,
                background.A < 255 ? Color.Transparent : background, image.HorizontalResolution, image.VerticalResolution);
            using var graphics = Graphics.FromImage(newImage);
            graphics.DrawImage(image, new Rectangle(margins[3], margins[0], image.Width, image.Height), new Rectangle(0, 0, image.Width, image.Height), GraphicsUnit.Pixel);
            return newImage;
        }

        /// <summary>
        /// Where an element is, compared to a strip which is cut out
        /// </summary>
        public enum CutOutPlacement
        {
            /// <summary>
            /// Above or left of the cut, it stays
            /// </summary>
            Before,
            /// <summary>
            /// Completely inside the cut, it is removed
            /// </summary>
            Inside,
            /// <summary>
            /// Below or right of the cut, it moves with the image
            /// </summary>
            After,
            /// <summary>
            /// Over an edge of the cut, it stays
            /// </summary>
            Across
        }

        /// <summary>
        /// Find out where an element is, compared to the strip which is cut out
        /// </summary>
        /// <param name="bounds">NativeRect of the element</param>
        /// <param name="cutStart">int first row / column which is cut out</param>
        /// <param name="cutSize">int number of rows / columns which are cut out</param>
        /// <param name="horizontal">true when rows are cut out (crop out horizontally), false for columns</param>
        /// <returns>CutOutPlacement</returns>
        public static CutOutPlacement GetCutOutPlacement(NativeRect bounds, int cutStart, int cutSize, bool horizontal)
        {
            bounds = bounds.Normalize();
            int start = horizontal ? bounds.Top : bounds.Left;
            int end = start + (horizontal ? bounds.Height : bounds.Width);
            int cutEnd = cutStart + cutSize;
            if (end <= cutStart)
            {
                return CutOutPlacement.Before;
            }

            if (start >= cutEnd)
            {
                return CutOutPlacement.After;
            }

            if (start >= cutStart && end <= cutEnd)
            {
                return CutOutPlacement.Inside;
            }

            return CutOutPlacement.Across;
        }

        /// <summary>
        /// Crop out the surface: cut out the middle part and join the other two.
        /// Elements after the cut move with the image, elements inside the cut are removed, all others stay where they are.
        /// With a cut mark style a few rows / columns of the strip stay for the gap of a cut mark, which is placed over the joint.
        /// </summary>
        /// <param name="cropRectangle">NativeRect of the middle part</param>
        /// <param name="cropMode">CropModes.Horizontal to cut out rows, CropModes.Vertical to cut out columns</param>
        /// <param name="cutMarkStyle">CutMarkStyle for the cut mark, None for a seamless join</param>
        /// <param name="edgeSettings">TornEdgeEffect with the tooth and shadow settings for the cut mark, null for the ones of the torn edge effect</param>
        /// <returns>bool true if the image was changed</returns>
        public bool ApplyCutOut(NativeRect cropRectangle, CropContainer.CropModes cropMode, CutMarkStyle cutMarkStyle = CutMarkStyle.None, TornEdgeEffect edgeSettings = null)
        {
            if (cropMode != CropContainer.CropModes.Horizontal && cropMode != CropContainer.CropModes.Vertical)
            {
                throw new ArgumentOutOfRangeException(nameof(cropMode), cropMode, "Only horizontal and vertical can be cut out");
            }

            if (!IsCropPossible(ref cropRectangle, cropMode)) return false;

            bool horizontal = cropMode == CropContainer.CropModes.Horizontal;
            int cutStart = horizontal ? cropRectangle.Top : cropRectangle.Left;
            int cutSize = horizontal ? cropRectangle.Height : cropRectangle.Width;
            int imageLength = horizontal ? Image.Height : Image.Width;

            // Only a cut in the middle has a joint to mark, the gap of the mark keeps a part of the strip
            CutMarkContainer cutMark = null;
            if (cutMarkStyle != CutMarkStyle.None && cutStart > 0 && cutStart + cutSize < imageLength)
            {
                // The shadow comes from the torn edge effect, the tooth sizes are the last used ones unless settings are given
                var shadowSettings = edgeSettings ?? IniConfigRegistry.GetSection<IEditorConfiguration>()?.TornEdgeEffectSettings ?? new TornEdgeEffect();
                cutMark = new CutMarkContainer(this, horizontal, shadowSettings);
                if (edgeSettings != null)
                {
                    cutMark.SetToothSize(edgeSettings.ToothHeight, horizontal ? edgeSettings.HorizontalToothRange : edgeSettings.VerticalToothRange);
                }

                cutMark.SetFieldValue(FieldType.CUT_MARK_STYLE, cutMarkStyle);
            }

            int gap = cutMark != null ? Math.Min(cutSize, Math.Max(2, cutMark.ToothHeight)) : 0;

            Bitmap newImage;
            try
            {
                newImage = CutOutHelper.CutOut(Image, cutStart + gap, cutSize - gap, horizontal);
            }
            catch (Exception ex)
            {
                cutMark?.Dispose();
                ex.Data.Add("CropRectangle", cropRectangle);
                ex.Data.Add("Width", Image.Width);
                ex.Data.Add("Height", Image.Height);
                ex.Data.Add("Pixelformat", Image.PixelFormat);
                throw;
            }

            var movedElements = new List<IDrawableContainer>();
            var removedElements = new DrawableContainerList(ID);
            foreach (var element in _elements)
            {
                switch (GetCutOutPlacement(element.Bounds, cutStart, cutSize, horizontal))
                {
                    case CutOutPlacement.After:
                        movedElements.Add(element);
                        break;
                    case CutOutPlacement.Inside:
                        removedElements.Add(element);
                        break;
                }
            }

            var addedElements = new DrawableContainerList(ID);
            if (cutMark != null)
            {
                int bandSize = CutMarkContainer.GetBandSize(cutMark.ToothHeight, gap);
                int bandStart = cutStart + gap / 2 - bandSize / 2;
                cutMark.Left = horizontal ? 0 : bandStart;
                cutMark.Top = horizontal ? bandStart : 0;
                cutMark.Width = horizontal ? newImage.Width : bandSize;
                cutMark.Height = horizontal ? bandSize : newImage.Height;
                addedElements.Add(cutMark);
            }

            int moveBy = cutSize - gap;
            var offset = horizontal ? new NativePoint(0, -moveBy) : new NativePoint(-moveBy, 0);
            // The HDR image is cut out the same way: the part before the band and the part after it, put together (the cut mark is drawn)
            int removedStart = cutStart + gap;
            var before = horizontal ? new NativeRect(0, 0, Image.Width, removedStart) : new NativeRect(0, 0, removedStart, Image.Height);
            var after = horizontal
                ? new NativeRect(0, removedStart + moveBy, Image.Width, Image.Height - removedStart - moveBy)
                : new NativeRect(removedStart + moveBy, 0, Image.Width - removedStart - moveBy, Image.Height);
            DeriveHdrImage(Image, newImage, ImageEdits.Join(new NativeSize(newImage.Width, newImage.Height), before, new NativePoint(0, 0),
                after, horizontal ? new NativePoint(0, removedStart) : new NativePoint(removedStart, 0)));
            // Make undoable, the memento takes the current image
            MakeUndoable(new SurfaceCutOutMemento(this, Image, movedElements, new NativePoint(-offset.X, -offset.Y), removedElements, addedElements), false);

            // Do not dispose otherwise we can't undo the image!
            ApplyCutOutState(newImage, movedElements, offset, addedElements, removedElements);
            // What was after the strip is no longer where it was on the screen
            CaptureDetails.ScreenPosition = null;
            return true;
        }

        /// <summary>
        /// Tear the edges of the capture, as an element which can be changed later. When there are torn edges already, these are selected.
        /// </summary>
        /// <param name="settings">TornEdgeEffect with the settings for new torn edges</param>
        /// <returns>TornEdgeContainer</returns>
        public TornEdgeContainer AddTornEdges(TornEdgeEffect settings)
        {
            // There is only one torn edge, which can be changed
            var tornEdges = _elements.OfType<TornEdgeContainer>().FirstOrDefault();
            if (tornEdges != null)
            {
                DeselectAllElements();
                SelectElement(tornEdges);
                return tornEdges;
            }

            settings ??= new TornEdgeEffect();
            int margin = TornEdgeContainer.GetShadowMargin(settings);
            tornEdges = new TornEdgeContainer(this, settings, margin);
            DeselectAllElements();
            if (margin == 0)
            {
                AddElement(tornEdges);
            }
            else
            {
                // Make room for the shadow like the torn edge effect does, the elements move with the image.
                // The room is part of the torn off area, so it is transparent or the fill color.
                Bitmap newImage = ExpandImage(Image, settings.BackgroundColor, new[] { margin, margin, margin, margin });

                var movedElements = _elements.ToList();
                var addedElements = new DrawableContainerList(ID) { tornEdges };
                var offset = new NativePoint(margin, margin);
                // The HDR image moves into the room, on the background like ExpandImage makes it. The torn edges are an element.
                DeriveHdrImage(Image, newImage, ImageEdits.PlaceOnBackground(new NativeRect(0, 0, Image.Width, Image.Height), new NativeSize(newImage.Width, newImage.Height), offset,
                    settings.BackgroundColor));
                MakeUndoable(new SurfaceCutOutMemento(this, Image, movedElements, new NativePoint(-margin, -margin), new DrawableContainerList(ID), addedElements), false);
                ApplyCutOutState(newImage, movedElements, offset, addedElements, new DrawableContainerList(ID));
                MoveScreenPosition(offset, newImage);
                // It was created for the old image size, this makes it cover the new one
                tornEdges.MoveBy(0, 0);
            }

            SelectElement(tornEdges);
            return tornEdges;
        }

        /// <summary>
        /// Change the settings of the torn edges as an undo step, e.g. from the Torn edges section. The room for the shadow stays as it is.
        /// </summary>
        /// <param name="tornEdges">TornEdgeContainer of this surface</param>
        /// <param name="settings">TornEdgeEffect with the new settings, its seed decides the edges</param>
        /// <param name="setting">what is changed, e.g. "ShadowSize": changes of the same setting one after the other (a slider which is dragged)
        /// are one undo step; null makes every change its own step</param>
        internal void ChangeTornEdges(TornEdgeContainer tornEdges, TornEdgeEffect settings, string setting = null)
        {
            if (tornEdges == null || settings == null)
            {
                return;
            }

            MakeUndoable(new TornEdgeSettingsMemento(tornEdges, setting), setting != null);
            tornEdges.ApplySettings(settings);
            tornEdges.SetSeed(settings.Seed);
            Modified = true;
            Invalidate();
            OnElementsChanged();
        }

        /// <summary>
        /// The capture as it would look after the effect, the surface stays unchanged. The effect is calculated on the thread pool.
        /// </summary>
        /// <param name="effect">IEffect, it is not changed and may be changed after the call</param>
        /// <param name="elementsOnTop">true: the effect changes only the image, the elements are drawn on top unchanged (e.g. remove
        /// transparency, like ApplyBitmapEffectAsync leaves them). false: the effect changes the image with its elements (e.g. a border or shadow, which
        /// move the elements with the image).</param>
        /// <returns>Bitmap owned by the caller</returns>
        internal async Task<Bitmap> CreateEffectPreviewAsync(IEffect effect, bool elementsOnTop)
        {
            var source = elementsOnTop ? ImageHelper.Clone(_image, PixelFormat.DontCare) : RenderWithElements(_image);
            var result = await CreateEffectPreviewOnPoolAsync(source, effect);
            if (elementsOnTop && result != null && !IsDisposed)
            {
                using var graphics = Graphics.FromImage(result);
                _elements.Draw(graphics, result, RenderMode.EXPORT, new Rectangle(Point.Empty, result.Size));
            }

            return result;
        }

        private static async Task<Bitmap> CreateEffectPreviewOnPoolAsync(Bitmap source, IEffect effect)
        {
            await ThreadPoolSwitch.SwitchToThreadPoolAsync();
            using var matrix = new Matrix();
            var result = ImageHelper.ApplyEffect(source, effect, matrix);
            if (!ReferenceEquals(result, source))
            {
                source.Dispose();
            }

            // Drawing on it needs a Bitmap which isn't indexed
            if (result is Bitmap bitmap && (bitmap.PixelFormat & PixelFormat.Indexed) == 0)
            {
                return bitmap;
            }

            using (result)
            {
                return ImageHelper.Clone(result, PixelFormat.Format32bppArgb);
            }
        }

        /// <summary>
        /// A copy of the image with the elements drawn on it, like the export
        /// </summary>
        private Bitmap RenderWithElements(Image image)
        {
            IDrawableContainerList elements = _elements;
            var pixelFormat = elements.Any(element => element is CutMarkContainer { HasTransparentGap: true } or TornEdgeContainer { HasTransparentEdge: true })
                ? PixelFormat.Format32bppArgb
                : PixelFormat.DontCare;
            Bitmap clone = ImageHelper.Clone(image, pixelFormat);
            if (elements.Count > 0)
            {
                using var graphics = Graphics.FromImage(clone);
                elements.Draw(graphics, clone, RenderMode.EXPORT, new Rectangle(Point.Empty, clone.Size));
            }

            return clone;
        }

        /// <summary>
        /// Draw an element into the image and remove it, e.g. to keep the cut edges or torn edges before drawing on.
        /// Only when the element needs transparency the image gets an alpha channel.
        /// </summary>
        /// <param name="element">IDrawableContainer on this surface</param>
        /// <returns>true when it was applied</returns>
        public bool ApplyElementToImage(IDrawableContainer element)
        {
            if (element is not DrawableContainer drawableContainer || !_elements.Contains(element))
            {
                return false;
            }

            bool needsAlpha = element is CutMarkContainer { HasTransparentGap: true } or TornEdgeContainer { HasTransparentEdge: true };
            Bitmap newImage = ImageHelper.Clone(Image, needsAlpha ? PixelFormat.Format32bppArgb : PixelFormat.DontCare);
            using (var graphics = Graphics.FromImage(newImage))
            {
                drawableContainer.Draw(graphics, RenderMode.EXPORT);
            }

            DeselectAllElements();
            var removedElements = new DrawableContainerList(ID) { element };
            var noElements = new List<IDrawableContainer>();
            // The HDR image gets the same: the element is drawn on its pixels, as it is now (it is still on the surface, its cut knows the others)
            DeriveHdrImage(Image, newImage, () => CreateImageSharpSteps(drawableContainer) is { } steps ? ImageEdits.Draw(element.GetType().Name, steps) : null);
            MakeUndoable(new SurfaceCutOutMemento(this, Image, noElements, NativePoint.Empty, removedElements, new DrawableContainerList(ID)), false);
            ApplyCutOutState(newImage, noElements, NativePoint.Empty, new DrawableContainerList(ID), removedElements);
            return true;
        }

        /// <summary>
        /// Change the image and elements for a crop out, or the undo / redo of it.
        /// This is called from the SurfaceCutOutMemento.
        /// </summary>
        /// <param name="image">Image the new image, the current one is not disposed</param>
        /// <param name="movedElements">elements to move</param>
        /// <param name="offset">NativePoint how far to move the elements</param>
        /// <param name="elementsToAdd">elements to add</param>
        /// <param name="elementsToRemove">elements to remove</param>
        public void ApplyCutOutState(Image image, IEnumerable<IDrawableContainer> movedElements, NativePoint offset, IDrawableContainerList elementsToAdd, IDrawableContainerList elementsToRemove)
        {
            var imageSize = Image?.Size ?? Size.Empty;
            SetImage(image, false);

            using (var matrix = new Matrix())
            {
                matrix.Translate(offset.X, offset.Y, MatrixOrder.Append);
                foreach (var element in movedElements)
                {
                    element.Transform(matrix);
                }
            }

            foreach (var element in elementsToRemove.ToList())
            {
                RemoveElement(element, false, false, false);
            }

            foreach (var element in elementsToAdd)
            {
                AddElement(element, false, false);
            }

            if (_surfaceSizeChanged != null && imageSize != image.Size)
            {
                _surfaceSizeChanged(this, null);
            }

            Invalidate();
        }

        /// <summary>
        /// The content of the image moved by the matrix into the new image: the capture keeps its place on the screen, see ScreenPosition.Transform
        /// </summary>
        private void MoveScreenPosition(Matrix matrix, Image newImage)
        {
            CaptureDetails.ScreenPosition = CaptureDetails.ScreenPosition?.Transform(matrix, new NativeSize(newImage.Width, newImage.Height));
        }

        /// <summary>
        /// The content of the image moved by offset into the new image (a crop, room for torn edges)
        /// </summary>
        private void MoveScreenPosition(NativePoint offset, Image newImage)
        {
            CaptureDetails.ScreenPosition = CaptureDetails.ScreenPosition?.Move(offset.X, offset.Y, new NativeSize(newImage.Width, newImage.Height));
        }

        /// <summary>
        /// The background here is the captured image.
        /// This is called from the SurfaceBackgroundChangeMemento.
        /// </summary>
        /// <param name="previous"></param>
        /// <param name="matrix"></param>
        public void UndoBackgroundChange(Image previous, Matrix matrix)
        {
            SetImage(previous, false);
            if (matrix != null)
            {
                _elements.Transform(matrix);
            }

            _surfaceSizeChanged?.Invoke(this, null);
            Invalidate();
        }

        /// <summary>
        /// Check if an adorner was "hit", and change the cursor if so
        /// </summary>
        /// <param name="surfacePoint">The mouse location in surface coordinates, the adorners have the same size at every zoom</param>
        /// <returns>IAdorner</returns>
        private IAdorner FindActiveAdorner(NativePoint surfacePoint)
        {
            // Keep the dragged handle even when the pointer crosses another handle.
            var adorners = selectedElements.SelectMany(container => container.Adorners);
            IAdorner adorner = adorners.FirstOrDefault(candidate => candidate.IsActive)
                ?? adorners.FirstOrDefault(candidate => candidate.HitTest(surfacePoint));
            if (adorner?.Cursor != null)
            {
                Cursor = adorner.Cursor;
            }

            return adorner;
        }

        /// <summary>
        /// Translate mouse coordinates as if they were applied directly to unscaled image.
        /// </summary>
        private MouseEventArgs InverseZoomMouseCoordinates(MouseEventArgs e)
            => new MouseEventArgs(e.Button, e.Clicks, (int) (e.X / _zoomFactor), (int) (e.Y / _zoomFactor), e.Delta);

        /// <summary>
        /// This event handler is called when someone presses the mouse on a surface.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceMouseDown(object sender, MouseEventArgs e)
        {
            NativePoint surfacePoint = e.Location;
            e = InverseZoomMouseCoordinates(e);

            // An element drawn with clicks takes the next click, a double click or right click finishes it
            if (_isDrawingWithClicks)
            {
                if (e.Button == MouseButtons.Left && e.Clicks == 1)
                {
                    _drawingElement.HandleMouseDown(e.X, e.Y);
                }
                else
                {
                    FinishDrawing();
                }

                return;
            }

            // check contextmenu, before the adorners: a right click must never start resizing/moving an adorner
            if (e.Button == MouseButtons.Right)
            {
                _mouseStart = e.Location;
                // The element under the mouse gets the menu, unless it is already part of the selection (then the whole selection gets it)
                IDrawableContainer rightClickedContainer = _elements.ClickableElementAt(_mouseStart.X, _mouseStart.Y);
                if (rightClickedContainer != null && !selectedElements.Contains(rightClickedContainer))
                {
                    DeselectAllElements();
                    SelectElement(rightClickedContainer);
                }

                if (selectedElements.Count > 0)
                {
                    selectedElements.ShowContextMenu(e, this);
                }

                return;
            }

            if (e.Button == MouseButtons.Left && DrawingMode == DrawingModes.None
                && _elements.ClickableElementAt(e.X, e.Y) == null && FindActiveAdorner(surfacePoint) == null)
            {
                RemoveDrawnCropContainer();
                BeginSelectionBox(e.Location, InputState.ModifierKeys);
                return;
            }

            // Handle Adorners
            var adorner = FindActiveAdorner(surfacePoint);
            if (adorner != null)
            {
                adorner.MouseDown(sender, e);
                return;
            }

            _mouseStart = e.Location;

            _mouseDown = true;
            _isSurfaceMoveMadeUndoable = false;
            // The mouse is used, the focus frame is for the keyboard
            HideFocusFrame();

            RemoveDrawnCropContainer();

            if (_drawingElement == null && DrawingMode != DrawingModes.None)
            {
                StartDrawingElement(_mouseStart);
            }
            else
            {
                // check whether an existing element was clicked
                // we save mouse down element separately from selectedElements (checked on mouse up),
                // since it could be moved around before it is actually selected
                _mouseDownElement = _elements.ClickableElementAt(_mouseStart.X, _mouseStart.Y);

                if (_mouseDownElement != null)
                {
                    _mouseDownElement.Status = EditStatus.MOVING;
                }
            }
        }

        /// <summary>
        /// This event handle is called when the mouse button is unpressed
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceMouseUp(object sender, MouseEventArgs e)
        {
            NativePoint surfacePoint = e.Location;
            e = InverseZoomMouseCoordinates(e);

            // An element drawn with clicks waits for the next click, unless the click completed it, e.g. closed a polyline
            if (_isDrawingWithClicks)
            {
                _mouseDown = false;
                if (_drawingElement is DrawableContainer { AcceptsMoreClicks: false })
                {
                    FinishDrawing();
                }

                return;
            }

            if (FinishSelectionBox(e))
            {
                return;
            }

            // Handle Adorners
            var adorner = FindActiveAdorner(surfacePoint);
            if (adorner != null)
            {
                adorner.MouseUp(sender, e);
                OnElementsChanged();
                return;
            }

            Point currentMouse = new Point(e.X, e.Y);

            _elements.Status = EditStatus.IDLE;
            if (_mouseDownElement != null)
            {
                _mouseDownElement.Status = EditStatus.IDLE;
            }

            _mouseDown = false;
            _mouseDownElement = null;
            if (DrawingMode == DrawingModes.None)
            {
                // check whether an existing element was clicked
                IDrawableContainer element = _elements.ClickableElementAt(currentMouse.X, currentMouse.Y);
                bool shiftModifier = (InputState.ModifierKeys & Keys.Shift) == Keys.Shift;
                if (element != null)
                {
                    element.Invalidate();
                    bool alreadySelected = selectedElements.Contains(element);
                    if (shiftModifier)
                    {
                        if (alreadySelected)
                        {
                            DeselectElement(element);
                        }
                        else
                        {
                            SelectElement(element);
                        }
                    }
                    else
                    {
                        if (!alreadySelected)
                        {
                            DeselectAllElements();
                            SelectElement(element);
                        }
                    }
                }
                else if (!shiftModifier)
                {
                    DeselectAllElements();
                }
            }

            if (selectedElements.Count > 0)
            {
                selectedElements.Invalidate();
                selectedElements.Selected = true;
            }

            if (_drawingElement != null)
            {
                FinishDrawingElement(currentMouse);
            }

            OnElementsChanged();
        }

        /// <summary>
        /// A crop rectangle which was drawn but not confirmed is removed when something else is drawn, or a new crop rectangle
        /// </summary>
        private void RemoveDrawnCropContainer()
        {
            if (_cropContainer == null || (_undrawnElement != null && DrawingMode == DrawingModes.Crop))
            {
                return;
            }

            RemoveElement(_cropContainer, false);
            _cropContainer = null;
            _drawingElement = null;
        }

        /// <summary>
        /// Start drawing an element of the current drawing mode at the location, with the mouse or the keyboard
        /// </summary>
        /// <param name="start">Point in image coordinates</param>
        private void StartDrawingElement(Point start)
        {
            if (_undrawnElement == null)
            {
                DeselectAllElements();
                // Deselecting can change the fields, which may create the undrawn element already
                if (_undrawnElement == null)
                {
                    CreateUndrawnElement();
                }
            }

            _drawingElement = _undrawnElement;
            // if a new element has been drawn, set location and register it
            if (_drawingElement != null)
            {
                _drawingElement.Status = _drawingElement.DefaultEditMode;

                if (!_drawingElement.HandleMouseDown(start.X, start.Y))
                {
                    _drawingElement.Left = start.X;
                    _drawingElement.Top = start.Y;
                }

                // An element drawn with clicks, e.g. a polyline, is one undo step when it is finished
                bool drawnWithClicks = _drawingElement is DrawableContainer { AcceptsMoreClicks: true };
                AddElement(_drawingElement, !drawnWithClicks);
                _drawingElement.Selected = true;
                _isDrawingWithClicks = drawnWithClicks;
            }

            _undrawnElement = null;
            if (_isDrawingWithClicks)
            {
                // Undo cancels it until then
                _movingElementChanged?.Invoke(this, new SurfaceElementEventArgs { Elements = selectedElements });
            }
        }

        /// <summary>
        /// Finish drawing the element at the location, with the mouse or the keyboard
        /// </summary>
        /// <param name="end">Point in image coordinates</param>
        private void FinishDrawingElement(Point end)
        {
            if (!_drawingElement.InitContent())
            {
                _elements.Remove(_drawingElement);
                _drawingElement.Invalidate();
            }
            else
            {
                _drawingElement.HandleMouseUp(end.X, end.Y);
                _drawingElement.Invalidate();
                if (Math.Abs(_drawingElement.Width) < 5 && Math.Abs(_drawingElement.Height) < 5)
                {
                    _drawingElement.Width = 25;
                    _drawingElement.Height = 25;
                }

                if (_drawingElement is ObfuscateContainer obfuscateContainer)
                {
                    FitObfuscationToText(obfuscateContainer);
                }

                SelectElement(_drawingElement);
                _drawingElement.Selected = true;
            }

            _drawingElement = null;
        }

        // The OCR of the image, once per image, for drawn obfuscations and the Redact Text window
        private Task<List<IOcrLineFeature>> _ocrTask;
        private Image _ocrImage;
        private TextRecognitionState _ocrState;
        private string _ocrError;

        /// <summary>
        /// The OCR provider, tests set their own; null uses the registered one
        /// </summary>
        internal IOcrProvider OcrProvider { get; set; }

        /// <summary>
        /// Whether the text of the image is known: from the capture (recipes, text capture) or from the OCR started here
        /// </summary>
        public TextRecognitionState TextRecognitionState
        {
            get
            {
                if (OcrLinesOfCapture().Count > 0)
                {
                    return TextRecognitionState.Found;
                }
                return Image != null && ReferenceEquals(_ocrImage, Image) ? _ocrState : TextRecognitionState.None;
            }
        }

        /// <summary>
        /// Why the text recognition failed, when TextRecognitionState is Failed
        /// </summary>
        public string TextRecognitionError => TextRecognitionState == TextRecognitionState.Failed ? _ocrError : null;

        /// <summary>
        /// The text recognition started, ended or failed
        /// </summary>
        public event EventHandler TextRecognitionChanged;

        /// <summary>
        /// A new obfuscation over OCR lines gets the strength for that text.
        /// When the capture has no OCR lines yet, OCR runs once in the background and the obfuscation is fitted when it is done.
        /// Without OCR lines under it, it keeps the last used value of the toolbar.
        /// </summary>
        private void FitObfuscationToText(ObfuscateContainer obfuscateContainer)
        {
            // With known lines the task is done and the obfuscation is fitted right away
            _ = FitObfuscationToTextAfterOcrAsync(obfuscateContainer, RecognizeTextAsync());
        }

        private List<IOcrLineFeature> OcrLinesOfCapture()
        {
            if (CaptureDetails?.Features == null)
            {
                return new List<IOcrLineFeature>();
            }
            lock (CaptureDetails.Features)
            {
                return CaptureDetails.Features.OfType<IOcrLineFeature>().ToList();
            }
        }

        /// <summary>
        /// The OCR lines of the capture. When it has none, OCR of the image starts, once per image: a later call gets the same result,
        /// also when it found nothing or failed.
        /// </summary>
        /// <returns>The lines, empty when there is no text, null when there is no OCR provider; it fails when the OCR failed</returns>
        internal Task<List<IOcrLineFeature>> RecognizeTextAsync()
        {
            var ocrLines = OcrLinesOfCapture();
            var image = Image;
            if (ocrLines.Count > 0 || image == null || CaptureDetails?.Features == null)
            {
                return Task.FromResult(ocrLines);
            }
            if (_ocrTask != null && ReferenceEquals(_ocrImage, image))
            {
                return _ocrTask;
            }

            var ocrProvider = OcrProvider ?? SimpleServiceProvider.Current.GetInstance<IOcrProvider>(isOptional: true);
            if (ocrProvider == null)
            {
                return Task.FromResult<List<IOcrLineFeature>>(null);
            }

            _ocrImage = image;
            SetTextRecognitionState(image, TextRecognitionState.Running, null);
            _ocrTask = RunOcrAsync(ocrProvider, image);
            return _ocrTask;
        }

        private void SetTextRecognitionState(Image image, TextRecognitionState state, string error)
        {
            if (!ReferenceEquals(_ocrImage, image))
            {
                return;
            }
            _ocrState = state;
            _ocrError = error;
            TextRecognitionChanged?.Invoke(this, EventArgs.Empty);
        }

        private async Task<List<IOcrLineFeature>> RunOcrAsync(IOcrProvider ocrProvider, Image image)
        {
            var captureDetails = CaptureDetails;
            try
            {
                try
                {
                    // The capture processing might be finding the text already
                    var processingTask = captureDetails.ProcessingTask;
                    if (processingTask != null && !processingTask.IsCompleted)
                    {
                        await processingTask;
                    }
                }
                catch (Exception ex)
                {
                    LOG.Warn("Background processing of the capture failed", ex);
                }

                if (OcrLinesOfCapture().Count == 0)
                {
                    var detectedLines = await ocrProvider.DoOcrAsync(this);
                    // When the image changed meanwhile, the lines are no longer where the text is
                    if (detectedLines != null && detectedLines.Count > 0 && ReferenceEquals(image, Image))
                    {
                        lock (captureDetails.Features)
                        {
                            // Something else might have added OCR lines meanwhile
                            if (!captureDetails.Features.OfType<IOcrLineFeature>().Any())
                            {
                                captureDetails.Features.AddRange(detectedLines);
                            }
                        }
                    }
                }

                var ocrLines = OcrLinesOfCapture();
                SetTextRecognitionState(image, ocrLines.Count > 0 ? TextRecognitionState.Found : TextRecognitionState.NoText, null);
                return ocrLines;
            }
            catch (Exception ex)
            {
                LOG.Warn("Text recognition failed", ex);
                SetTextRecognitionState(image, TextRecognitionState.Failed, ex.Message);
                throw;
            }
        }

        private async Task FitObfuscationToTextAfterOcrAsync(ObfuscateContainer obfuscateContainer, Task<List<IOcrLineFeature>> recognition)
        {
            // What the obfuscation has now, when this changed meanwhile the user chose another value
            var effect = obfuscateContainer.GetFieldValue(FieldType.PREPARED_FILTER_OBFUSCATE);
            int? strength = ObfuscationStrength.Strength(obfuscateContainer);
            try
            {
                var ocrLines = await recognition;
                if (ocrLines == null
                    || !_elements.Contains(obfuscateContainer)
                    || !Equals(effect, obfuscateContainer.GetFieldValue(FieldType.PREPARED_FILTER_OBFUSCATE))
                    || strength != ObfuscationStrength.Strength(obfuscateContainer))
                {
                    return;
                }
                FitObfuscationToText(obfuscateContainer, ocrLines);
            }
            catch (Exception ex)
            {
                // Logged by RunOcrAsync, the OCR badge of the editor shows it
                LOG.Debug("The obfuscation keeps its value, text recognition failed", ex);
            }
        }

        /// <summary>
        /// Fit the obfuscation to the OCR lines it covers, without covered lines it keeps its value
        /// </summary>
        private void FitObfuscationToText(ObfuscateContainer obfuscateContainer, List<IOcrLineFeature> ocrLines)
        {
            int? textHeight = ObfuscationStrength.CoveredTextHeight(ocrLines, obfuscateContainer.Bounds);
            if (!textHeight.HasValue)
            {
                return;
            }
            var editorConfig = IniConfigRegistry.GetSection<IEditorConfiguration>();
            ObfuscationStrength.FitToText(obfuscateContainer, textHeight.Value,
                editorConfig?.BlurRadiusTextHeightPercent ?? ObfuscationStrength.DefaultBlurRadiusPercent,
                editorConfig?.PixelSizeTextHeightPercent ?? ObfuscationStrength.DefaultPixelSizePercent);

            // The toolbar shows the new values
            FieldAggregator.UnbindElement(obfuscateContainer);
            if (selectedElements.Contains(obfuscateContainer))
            {
                FieldAggregator.BindElement(obfuscateContainer);
            }
            obfuscateContainer.Invalidate();
        }

        /// <summary>
        /// Finish the element which is drawn with clicks, e.g. a polyline, as one undo step: when a click completes it, with a double
        /// click, right click or Enter, or before something else changes the surface. Cancelled, or with too few clicks, it's removed.
        /// </summary>
        /// <param name="cancel">true to remove the element</param>
        /// <param name="select">true to select the element like after drawing it with the mouse, false leaves the selection to the other change</param>
        /// <returns>true if an element was drawn with clicks</returns>
        private bool FinishDrawing(bool cancel = false, bool select = true)
        {
            if (!_isDrawingWithClicks)
            {
                return false;
            }

            // Reset first, the undo step and the selection would finish it again
            IDrawableContainer element = _drawingElement;
            _isDrawingWithClicks = false;
            _drawingElement = null;
            _mouseDown = false;
            if (cancel || !element.InitContent())
            {
                RemoveElement(element, false);
                element.Dispose();
                return true;
            }

            // Without what is only shown while drawing, e.g. the segment to the pointer
            element.Invalidate();
            element.Status = EditStatus.IDLE;
            MakeUndoable(new AddElementMemento(this, element), false);
            if (select)
            {
                SelectElement(element);
            }
            else
            {
                DeselectElement(element);
            }

            return true;
        }

        /// <summary>
        /// This event handler is called when the mouse moves over the surface
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceMouseMove(object sender, MouseEventArgs e)
        {
            NativePoint surfacePoint = e.Location;
            e = InverseZoomMouseCoordinates(e);

            // An element drawn with clicks shows where the next click goes
            if (_isDrawingWithClicks)
            {
                Cursor = Cursors.Cross;
                _drawingElement.HandleMouseMove(e.X, e.Y);
                return;
            }

            if (MoveSelectionBox(e.Location))
            {
                return;
            }

            // Handle Adorners
            var adorner = FindActiveAdorner(surfacePoint);
            if (adorner != null)
            {
                adorner.MouseMove(sender, e);
                return;
            }

            Point currentMouse = e.Location;

            Cursor = DrawingMode != DrawingModes.None ? Cursors.Cross : Cursors.Default;

            if (!_mouseDown) return;

            if (_mouseDownElement != null)
            {
                // an element is currently dragged
                _mouseDownElement.Invalidate();
                selectedElements.Invalidate();
                // Move the element
                if (_mouseDownElement.Selected)
                {
                    if (!_isSurfaceMoveMadeUndoable)
                    {
                        // Only allow one undoable per mouse-down/move/up "cycle"
                        _isSurfaceMoveMadeUndoable = true;
                        selectedElements.MakeBoundsChangeUndoable(false);
                    }

                    // dragged element has been selected before -> move all
                    selectedElements.MoveBy(currentMouse.X - _mouseStart.X, currentMouse.Y - _mouseStart.Y);
                }
                else
                {
                    if (!_isSurfaceMoveMadeUndoable)
                    {
                        // Only allow one undoable per mouse-down/move/up "cycle"
                        _isSurfaceMoveMadeUndoable = true;
                        _mouseDownElement.MakeBoundsChangeUndoable(false);
                    }

                    // dragged element is not among selected elements -> just move dragged one
                    _mouseDownElement.MoveBy(currentMouse.X - _mouseStart.X, currentMouse.Y - _mouseStart.Y);
                }

                _mouseStart = currentMouse;
                // Repaint where they are now: all selected elements moved, not only the dragged one
                _mouseDownElement.Invalidate();
                selectedElements.Invalidate();
                _modified = true;
            }
            else if (_drawingElement != null)
            {
                _drawingElement.HandleMouseMove(currentMouse.X, currentMouse.Y);
                _modified = true;
            }
        }

        /// <summary>
        /// This event handler is called when the surface is double clicked.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void SurfaceDoubleClick(object sender, MouseEventArgs e)
        {
            selectedElements.OnDoubleClick();
            selectedElements.Invalidate();
        }

        /// <summary>
        /// Privately used to get the rendered image with all the elements on it.
        /// </summary>
        /// <param name="renderMode"></param>
        /// <returns></returns>
        private Image GetImage(RenderMode renderMode)
        {
            // Generate a copy of the original image with a dpi equal to the default...
            // A cut mark with a transparent gap or transparent torn edges need an alpha channel
            var pixelFormat = renderMode == RenderMode.EXPORT && _elements.Any(element => element is CutMarkContainer { HasTransparentGap: true } or TornEdgeContainer { HasTransparentEdge: true })
                ? PixelFormat.Format32bppArgb
                : PixelFormat.DontCare;
            Bitmap clone = ImageHelper.Clone(_image, pixelFormat);
            // otherwise we would have a problem drawing the image to the surface... :(
            using (Graphics graphics = Graphics.FromImage(clone))
            {
                // Do not set the following, the containers need to decide themselves
                //graphics.SmoothingMode = SmoothingMode.HighQuality;
                //graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                //graphics.CompositingQuality = CompositingQuality.HighQuality;
                //graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                _elements.Draw(graphics, clone, renderMode, new Rectangle(Point.Empty, clone.Size));
            }

            return clone;
        }

        /// <summary>
        /// This returns the image "result" of this surface, with all the elements rendered on it.
        /// </summary>
        /// <returns></returns>
        public Image GetImageForExport()
        {
            return GetImage(RenderMode.EXPORT);
        }

        private static NativeRect ZoomClipRectangle(NativeRect rc, double scale, int inflateAmount = 0)
        {
            rc = new NativeRect(
                (int) (rc.X * scale),
                (int) (rc.Y * scale),
                (int) (rc.Width * scale) + 1,
                (int) (rc.Height * scale) + 1
            );
            if (scale > 1)
            {
                inflateAmount = (int) (inflateAmount * scale);
            }

            return rc.Inflate(inflateAmount, inflateAmount);
        }

        /// <summary>
        /// The margin around an element for its adorners at 96 DPI, in screen pixels: half the adorner, its outline and a safety pixel
        /// </summary>
        private const int AdornerMarginAt96Dpi = AbstractAdorner.DefaultSizeAt96Dpi / 2 + 3;

        /// <summary>
        /// Repaint the area of an element, in image coordinates. The adorners around it are drawn in screen pixels, whatever the zoom,
        /// so their margin is added after zooming (in image coordinates they would leave traces at a zoom below 100%).
        /// </summary>
        /// <param name="rc">NativeRect in image coordinates</param>
        public void InvalidateElements(NativeRect rc)
        {
            int adornerMargin = AdornerMarginAt96Dpi * CurrentDpi / 96;
            Invalidate(ZoomClipRectangle(rc, _zoomFactor, 1).Inflate(adornerMargin, adornerMargin));
        }

        /// <summary>
        /// This is the event handler for the Paint Event, try to draw as little as possible!
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="paintEventArgs">PaintEventArgs</param>
        private void SurfacePaint(object sender, PaintEventArgs paintEventArgs)
        {
            Graphics targetGraphics = paintEventArgs.Graphics;
            NativeRect targetClipRectangle = paintEventArgs.ClipRectangle;
            if (targetClipRectangle.IsEmpty)
            {
                LOG.Debug("Empty cliprectangle??");
                return;
            }

            // Correction to prevent rounding errors at certain zoom levels.
            // When zooming to N/M, clip rectangle top and left coordinates should be multiples of N.
            if (_zoomFactor.Numerator > 1 && _zoomFactor.Denominator > 1)
            {
                int horizontalCorrection = targetClipRectangle.Left % (int) _zoomFactor.Numerator;
                int verticalCorrection = targetClipRectangle.Top % (int) _zoomFactor.Numerator;
                if (horizontalCorrection != 0)
                {
                    targetClipRectangle = targetClipRectangle
                        .ChangeX(targetClipRectangle.X - horizontalCorrection)
                        .ChangeWidth(targetClipRectangle.Width + horizontalCorrection);
                }

                if (verticalCorrection != 0)
                {
                    targetClipRectangle = targetClipRectangle
                        .ChangeY(targetClipRectangle.Y - verticalCorrection)
                        .ChangeHeight(targetClipRectangle.Height + verticalCorrection);
                }
            }

            NativeRect imageClipRectangle = ZoomClipRectangle(targetClipRectangle, _zoomFactor.Inverse(), 2);

            if (_elements.HasIntersectingFilters(imageClipRectangle) || _zoomFactor > Fraction.Identity)
            {
                if (_buffer != null)
                {
                    if (_buffer.Width != Image.Width || _buffer.Height != Image.Height || _buffer.PixelFormat != Image.PixelFormat)
                    {
                        _buffer.Dispose();
                        _buffer = null;
                    }
                }

                if (_buffer == null)
                {
                    _buffer = ImageHelper.CreateEmpty(Image.Width, Image.Height, Image.PixelFormat, Color.Empty, Image.HorizontalResolution, Image.VerticalResolution);
                    LOG.DebugFormat("Created buffer with size: {0}x{1}", Image.Width, Image.Height);
                }

                // Elements might need the bitmap, so we copy the part we need. The filters read more than the clip rectangle (their
                // element, the pixels around it), that is repainted too, so they don't read the result of an earlier paint.
                var bufferRectangle = _elements.FilterReadArea(imageClipRectangle, new NativeRect(0, 0, Image.Width, Image.Height));
                using (Graphics graphics = Graphics.FromImage(_buffer))
                {
                    // do not set the following, the containers need to decide this themselves!
                    //graphics.SmoothingMode = SmoothingMode.HighQuality;
                    //graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    //graphics.CompositingQuality = CompositingQuality.HighQuality;
                    //graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    // The image covers the buffer area, only a transparent image needs the background behind it
                    if (Image.IsAlphaPixelFormat(Image.PixelFormat))
                    {
                        DrawBackground(graphics, bufferRectangle);
                    }

                    graphics.DrawImage(Image, bufferRectangle, bufferRectangle, GraphicsUnit.Pixel);
                    graphics.SetClip(bufferRectangle);
                    _elements.Draw(graphics, _buffer, RenderMode.EDIT, bufferRectangle);
                }

                if (_zoomFactor == Fraction.Identity)
                {
                    targetGraphics.DrawImage(_buffer, imageClipRectangle, imageClipRectangle, GraphicsUnit.Pixel);
                }
                else
                {
                    targetGraphics.ScaleTransform(_zoomFactor, _zoomFactor);
                    if (_zoomFactor > Fraction.Identity)
                    {
                        DrawSharpImage(targetGraphics, _buffer, imageClipRectangle);
                    }
                    else
                    {
                        DrawSmoothImage(targetGraphics, _buffer, imageClipRectangle);
                    }

                    targetGraphics.ResetTransform();
                }
            }
            else
            {
                // No filter left and no zoom over 100%: the buffer isn't needed anymore (e.g. 66 MB for 7680x2160)
                if (_buffer != null && !AnyElementHasFilters())
                {
                    ReleasePaintBuffer();
                }

                DrawBackground(targetGraphics, targetClipRectangle);
                if (_zoomFactor == Fraction.Identity)
                {
                    targetGraphics.DrawImage(Image, imageClipRectangle, imageClipRectangle, GraphicsUnit.Pixel);
                    _elements.Draw(targetGraphics, null, RenderMode.EDIT, imageClipRectangle);
                }
                else
                {
                    targetGraphics.ScaleTransform(_zoomFactor, _zoomFactor);
                    DrawSmoothImage(targetGraphics, Image, imageClipRectangle);
                    _elements.Draw(targetGraphics, null, RenderMode.EDIT, imageClipRectangle);
                    targetGraphics.ResetTransform();
                }
            }

            // No clipping for the adorners
            targetGraphics.ResetClip();
            // Draw adorners last
            foreach (var drawableContainer in selectedElements)
            {
                foreach (var adorner in drawableContainer.Adorners)
                {
                    adorner.Paint(paintEventArgs);
                }
            }

            PaintSelectionBox(targetGraphics);
            PaintFocusFrame(targetGraphics);
        }

        /// <summary>
        /// Width of the focus frame in pixels
        /// </summary>
        private const int FocusFrameWidth = 2;

        /// <summary>
        /// A 2px dotted frame in the system colors (high contrast follows) around the visible part of the canvas while it has the
        /// focus from the keyboard
        /// </summary>
        private void PaintFocusFrame(Graphics graphics)
        {
            _focusFrame = Focused && _showFocusFrame ? GetVisibleArea() : Rectangle.Empty;
            if (_focusFrame.Width <= 2 * FocusFrameWidth || _focusFrame.Height <= 2 * FocusFrameWidth)
            {
                return;
            }

            var frame = _focusFrame;
            for (int i = 0; i < FocusFrameWidth; i++)
            {
                // DrawFocusRectangle includes the right and bottom line in the rectangle
                ControlPaint.DrawFocusRectangle(graphics, new Rectangle(frame.X + i, frame.Y + i, frame.Width - 2 * i, frame.Height - 2 * i), SystemColors.ControlText, SystemColors.Control);
            }
        }

        /// <summary>
        /// Repaint the focus frame where it was and where it is now, e.g. after scrolling or when the focus changed
        /// </summary>
        private void InvalidateFocusFrame()
        {
            InvalidateFrame(_focusFrame);
            if (Focused && _showFocusFrame)
            {
                InvalidateFrame(GetVisibleArea());
            }
        }

        private void InvalidateFrame(Rectangle frame)
        {
            if (frame.IsEmpty)
            {
                return;
            }

            Invalidate(new Rectangle(frame.Left, frame.Top, frame.Width, FocusFrameWidth));
            Invalidate(new Rectangle(frame.Left, frame.Bottom - FocusFrameWidth, frame.Width, FocusFrameWidth));
            Invalidate(new Rectangle(frame.Left, frame.Top, FocusFrameWidth, frame.Height));
            Invalidate(new Rectangle(frame.Right - FocusFrameWidth, frame.Top, FocusFrameWidth, frame.Height));
        }

        private void HideFocusFrame()
        {
            if (!_showFocusFrame)
            {
                return;
            }

            _showFocusFrame = false;
            InvalidateFocusFrame();
        }

        /// <summary>
        /// The part of the canvas which can be seen in the scrolled editor panel, in client coordinates
        /// </summary>
        private Rectangle GetVisibleArea()
        {
            var visible = ClientRectangle;
            if (Parent != null)
            {
                visible.Intersect(new Rectangle(-Left, -Top, Parent.ClientSize.Width, Parent.ClientSize.Height));
            }

            return visible;
        }

        /// <summary>
        /// Give the canvas the focus from the keyboard, e.g. with F6 or Esc in the tool bar: the focus frame shows at once
        /// </summary>
        public void SelectFromKeyboard()
        {
            Select();
            if (Focused && !_showFocusFrame)
            {
                _showFocusFrame = true;
                InvalidateFocusFrame();
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            // Tab shows the focus cues of the window; the focus which the canvas gets when the editor opens or after a click doesn't
            _showFocusFrame = InputState.MouseButtons == MouseButtons.None && ShowFocusCues;
            InvalidateFocusFrame();
            NotifyAccessibleFocus();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            InvalidateFocusFrame();
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            // Scrolling the panel moves the canvas, the frame follows the visible part
            InvalidateFocusFrame();
        }

        protected override void OnParentChanged(EventArgs e)
        {
            if (_parentWithResize != null)
            {
                _parentWithResize.Resize -= OnParentResize;
            }

            _parentWithResize = Parent;
            if (_parentWithResize != null)
            {
                _parentWithResize.Resize += OnParentResize;
            }
            else
            {
                // A hidden tab isn't painted, its paint buffer (a copy of the whole image) is made again when it's shown
                ReleasePaintBuffer();
            }

            base.OnParentChanged(e);
        }

        /// <summary>
        /// True while the paint keeps its buffer (a copy of the whole image), for the tests
        /// </summary>
        internal bool HasPaintBuffer => _buffer != null;

        /// <summary>
        /// Free the paint buffer, a copy of the whole image. The paint makes it again when filters or a zoom over 100% need it.
        /// </summary>
        private void ReleasePaintBuffer()
        {
            if (_buffer == null)
            {
                return;
            }

            _buffer.Dispose();
            _buffer = null;
            LOG.Debug("Released the paint buffer");
        }

        /// <summary>
        /// True when an element has a filter, the paint buffer is still needed then
        /// </summary>
        private bool AnyElementHasFilters()
        {
            foreach (var element in _elements)
            {
                if (element.HasFilters)
                {
                    return true;
                }
            }

            return false;
        }

        private void OnParentResize(object sender, EventArgs e) => InvalidateFocusFrame();

        private void DrawSmoothImage(Graphics targetGraphics, Image image, NativeRect imageClipRectangle)
        {
            var state = targetGraphics.Save();
            targetGraphics.SmoothingMode = SmoothingMode.HighQuality;
            targetGraphics.InterpolationMode = InterpolationMode.HighQualityBilinear;
            targetGraphics.CompositingQuality = CompositingQuality.HighQuality;
            targetGraphics.PixelOffsetMode = PixelOffsetMode.None;

            // The filter reads pixels outside the repainted part: without mirroring at the edge it blends in transparent pixels,
            // which shows as faint lines between repainted parts when zoomed out
            using var edgeMirrorAttributes = new ImageAttributes();
            edgeMirrorAttributes.SetWrapMode(WrapMode.TileFlipXY);
            targetGraphics.DrawImage(image, imageClipRectangle, imageClipRectangle.X, imageClipRectangle.Y, imageClipRectangle.Width, imageClipRectangle.Height,
                GraphicsUnit.Pixel, edgeMirrorAttributes);

            targetGraphics.Restore(state);
        }

        private void DrawSharpImage(Graphics targetGraphics, Image image, NativeRect imageClipRectangle)
        {
            var state = targetGraphics.Save();
            targetGraphics.SmoothingMode = SmoothingMode.None;
            targetGraphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            targetGraphics.CompositingQuality = CompositingQuality.HighQuality;
            // With None, GDI+ centers every image pixel on its zoomed position, which shifts the zoomed image by half an image pixel
            // up and left: the pixel under the mouse is then not the one the mouse coordinates point to
            targetGraphics.PixelOffsetMode = PixelOffsetMode.Half;

            targetGraphics.DrawImage(image, imageClipRectangle, imageClipRectangle, GraphicsUnit.Pixel);

            targetGraphics.Restore(state);
        }

        private void DrawBackground(Graphics targetGraphics, NativeRect clipRectangle)
        {
            // check if we need to draw the checkerboard
            if (Image.IsAlphaPixelFormat(Image.PixelFormat) && _transparencyBackgroundBrush != null)
            {
                targetGraphics.FillRectangle(_transparencyBackgroundBrush, clipRectangle);
            }
            else
            {
                // Only the clip rectangle: Graphics.Clear fills everything outside a clip, a whole image sized buffer on every paint
                using var backgroundBrush = new SolidBrush(BackColor);
                targetGraphics.FillRectangle(backgroundBrush, clipRectangle);
            }
        }

        /// <summary>
        /// Draw a checkboard when capturing with transparency
        /// </summary>
        /// <param name="e">PaintEventArgs</param>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        /// <summary>
        /// Add a new element to the surface
        /// </summary>
        /// <param name="element">the new element</param>
        /// <param name="makeUndoable">true if the adding should be undoable</param>
        /// <param name="invalidate">true if invalidate needs to be called</param>
        public void AddElement(IDrawableContainer element, bool makeUndoable = true, bool invalidate = true)
        {
            _elements.Add(element);
            if (element is DrawableContainer container)
            {
                container.FieldChanged += Element_FieldChanged;
            }

            element.Parent = this;
            // Elements which were loaded, pasted or created without the surface have adorners for 96 DPI
            element.AdjustToDpi(CurrentDpi);
            if (element.Status == EditStatus.UNDRAWN)
            {
                element.Status = EditStatus.IDLE;
            }

            if (element.Selected)
            {
                // Use false, as the element is invalidated when invalidate == true anyway
                SelectElement(element, false);
            }

            if (invalidate)
            {
                element.Invalidate();
            }

            if (makeUndoable && element.IsUndoable)
            {
                MakeUndoable(new AddElementMemento(this, element), false);
            }

            NotifyAccessibleReorder();
            _modified = true;
        }

        /// <summary>
        /// Remove the list of elements
        /// </summary>
        /// <param name="elementsToRemove">IDrawableContainerList</param>
        /// <param name="makeUndoable">flag specifying if the remove needs to be undoable</param>
        public void RemoveElements(IDrawableContainerList elementsToRemove, bool makeUndoable = true)
        {
            // fix potential issues with iterating a changing list
            DrawableContainerList cloned = new DrawableContainerList(elementsToRemove);

            if (makeUndoable)
            {
                // Take all containers to make undoable
                var undoableContainers = elementsToRemove.Where(c => c.IsUndoable).ToList();
                if (undoableContainers.Any())
                {
                    var undoableContainerList = new DrawableContainerList(undoableContainers);
                    MakeUndoable(new DeleteElementsMemento(this, undoableContainerList), false);
                }
            }

            SuspendLayout();
            foreach (var drawableContainer in cloned)
            {
                RemoveElement(drawableContainer, false, true, false);
            }

            ResumeLayout();
            if (_movingElementChanged != null)
            {
                SurfaceElementEventArgs eventArgs = new SurfaceElementEventArgs
                {
                    Elements = cloned
                };
                _movingElementChanged(this, eventArgs);
            }
        }

        /// <summary>
        /// Remove an element of the elements list
        /// </summary>
        /// <param name="elementToRemove">Element to remove</param>
        /// <param name="makeUndoable">flag specifying if the remove needs to be undoable</param>
        /// <param name="invalidate">flag specifying if an surface invalidate needs to be called</param>
        /// <param name="generateEvents">false to skip event generation</param>
        public void RemoveElement(IDrawableContainer elementToRemove, bool makeUndoable = true, bool invalidate = true, bool generateEvents = true)
        {
            DeselectElement(elementToRemove, generateEvents);
            if (_elements.Remove(elementToRemove))
            {
                NotifyAccessibleReorder();
            }

            // Invalidate only the area of the element, this needs to happen while it still has its parent
            if (invalidate)
            {
                elementToRemove?.Invalidate();
            }

            if (elementToRemove is DrawableContainer element)
            {
                element.FieldChanged -= Element_FieldChanged;
            }

            if (elementToRemove != null)
            {
                elementToRemove.Parent = null;
            }

            // Do not dispose, the memento should!! element.Dispose();
            if (makeUndoable && elementToRemove is { IsUndoable: true })
            {
                MakeUndoable(new DeleteElementMemento(this, elementToRemove), false);
            }

            _modified = true;
        }

        /// <summary>
        /// Add the supplied elements to the surface
        /// </summary>
        /// <param name="elementsToAdd">DrawableContainerList</param>
        /// <param name="makeUndoable">true if the adding should be undoable</param>
        public void AddElements(IDrawableContainerList elementsToAdd, bool makeUndoable = true)
        {
            // fix potential issues with iterating a changing list
            DrawableContainerList cloned = new DrawableContainerList(elementsToAdd);
            if (makeUndoable)
            {
                // Take all containers to make undoable
                var undoableContainers = elementsToAdd.Where(c => c.IsUndoable).ToList();
                if (undoableContainers.Any())
                {
                    var undoableContainerList = new DrawableContainerList(undoableContainers);
                    MakeUndoable(new AddElementsMemento(this, undoableContainerList), false);
                }
            }

            SuspendLayout();
            foreach (var element in cloned)
            {
                element.Selected = true;
                AddElement(element, false);
            }

            ResumeLayout();
        }

        /// <summary>
        /// Returns if this surface has selected elements
        /// </summary>
        /// <returns>bool</returns>
        public bool HasSelectedElements => selectedElements is { Count: > 0 };

        /// <summary>
        /// Provides the selected elements
        /// </summary>
        public IDrawableContainerList SelectedElements => selectedElements;

        /// <summary>
        /// Remove all the selected elements
        /// </summary>
        public void RemoveSelectedElements()
        {
            if (!HasSelectedElements) return;

            // As RemoveElement will remove the element from the selectedElements list we need to copy the element to another list.
            RemoveElements(selectedElements);
            if (_movingElementChanged != null)
            {
                SurfaceElementEventArgs eventArgs = new SurfaceElementEventArgs();
                _movingElementChanged(this, eventArgs);
            }
        }

        /// <summary>
        /// Cut the selected elements from the surface to the clipboard
        /// </summary>
        public void CutSelectedElements()
        {
            if (!HasSelectedElements) return;
            DrawableContainerClipboard.Copy(selectedElements);
            RemoveSelectedElements();
        }

        /// <summary>
        /// Copy the selected elements to the clipboard
        /// </summary>
        public void CopySelectedElements()
        {
            if (!HasSelectedElements) return;
            DrawableContainerClipboard.Copy(selectedElements);
        }

        /// <summary>
        /// This method is called to confirm/cancel.
        /// Called when pressing enter or using the "check" in the editor.
        /// redirects to the specialized confirm/cancel method
        /// </summary>
        /// <param name="confirm">bool</param>
        public void Confirm(bool confirm)
        {
            // A crop rectangle which was not confirmed stays when another tool is chosen, it can be selected
            // and confirmed or cancelled from there too (BUG-3291)
            if (DrawingMode == DrawingModes.Crop || (_cropContainer != null && selectedElements.Contains(_cropContainer)))
            {
                ConfirmCrop(confirm);
            }
            else
            {
                ConfirmSelectedConfirmableElements(confirm);
            }
        }

        /// <summary>
        /// This method is called to confirm/cancel "confirmable" elements
        /// Called when pressing enter or using the "check" in the editor.
        /// <br/>
        /// For crop-container there is a dedicated method <see cref="ConfirmCrop(bool)"/>.
        /// </summary>
        /// <param name="confirm">bool</param>
        public void ConfirmSelectedConfirmableElements(bool confirm)
        {
            // create new collection so that we can iterate safely (selectedElements might change due with confirm/cancel)
            List<IDrawableContainer> selectedDCs = new List<IDrawableContainer>(selectedElements);
            foreach (IDrawableContainer dc in selectedDCs.Where(c => c.IsConfirmable))
            {                
                throw new NotImplementedException($"No confirm/cancel defined for Container type {dc.GetType()}");               
            }

            // maybe the undo button has to be enabled
            _movingElementChanged?.Invoke(this, new SurfaceElementEventArgs());
        }

        /// <summary>
        /// This method is called to confirm/cancel the crop-container.
        /// Called when pressing enter or using the "check" in the editor.
        /// </summary>
        /// <param name="confirm">bool</param>
        public void ConfirmCrop(bool confirm)
        {
            if (_cropContainer is not CropContainer e) return;
                    
            if (confirm && selectedElements.Count > 0)
            {
                // No undo memento for the cropcontainer itself, only for the effect
                RemoveElement(_cropContainer, false);

                _ = e.GetFieldValue(FieldType.CROPMODE) switch
                {
                    CropContainer.CropModes.Horizontal => ApplyCutOut(_cropContainer.Bounds, CropContainer.CropModes.Horizontal, GetCutMarkStyle(e)),
                    CropContainer.CropModes.Vertical => ApplyCutOut(_cropContainer.Bounds, CropContainer.CropModes.Vertical, GetCutMarkStyle(e)),
                    _ => ApplyCrop(_cropContainer.Bounds, GetCutMarkStyle(e))
                };

                _cropContainer.Dispose();
                _cropContainer = null;
            }
            else
            {
                RemoveCropContainer();
            }

            DrawingMode = DrawingModes.None;

            // maybe the undo button has to be enabled
            _movingElementChanged?.Invoke(this, new SurfaceElementEventArgs());
        }

        private static CutMarkStyle GetCutMarkStyle(CropContainer cropContainer)
            => cropContainer.GetFieldValue(FieldType.CUT_MARK_STYLE) is CutMarkStyle cutMarkStyle ? cutMarkStyle : CutMarkStyle.None;

        public void RemoveCropContainer()
        {
            if (_cropContainer == null) return;

            RemoveElement(_cropContainer, false);
            _cropContainer.Dispose();
            _cropContainer = null;
        }

        /// <summary>
        /// Paste all the elements that are on the clipboard
        /// </summary>
        public void PasteElementFromClipboard()
        {
            // Copy the formats which are needed in one short clipboard session, decode afterwards
            if (DrawableContainerClipboard.IsAvailable)
            {
                var elementsSnapshot = ClipboardHelper.ReadSnapshot(new[] { DrawableContainerClipboard.Format }, DrawableContainerClipboard.MaxSize);
                IDrawableContainerList dcs = DrawableContainerClipboard.Read(elementsSnapshot);
                if (dcs != null)
                {
                    // Make element(s) only move 10,10 if the surface is the same
                    bool isSameSurface = (dcs.ParentID == _uniqueId);
                    dcs.Parent = this;
                    var moveOffset = isSameSurface ? new NativePoint(10, 10) : NativePoint.Empty;
                    // Here a fix for bug #1475, first calculate the bounds of the complete IDrawableContainerList
                    NativeRect drawableContainerListBounds = NativeRect.Empty;
                    foreach (var element in dcs)
                    {
                        drawableContainerListBounds = drawableContainerListBounds == NativeRect.Empty
                            ? element.DrawingBounds
                            : drawableContainerListBounds.Union(element.DrawingBounds);
                    }

                    // And find a location inside the target surface to paste to
                    bool containersCanFit = drawableContainerListBounds.Width < Bounds.Width && drawableContainerListBounds.Height < Bounds.Height;
                    if (!containersCanFit)
                    {
                        NativePoint containersLocation = drawableContainerListBounds.Location;
                        containersLocation.Offset(moveOffset);
                        if (!Bounds.Contains(containersLocation))
                        {
                            // Easy fix for same surface
                            moveOffset = isSameSurface
                                ? new NativePoint(-10, -10)
                                : new NativePoint(-drawableContainerListBounds.Location.X + 10, -drawableContainerListBounds.Location.Y + 10);
                        }
                    }
                    else
                    {
                        NativeRect moveContainerListBounds = drawableContainerListBounds.Offset(moveOffset);
                        // check if the element is inside
                        if (!Bounds.Contains(moveContainerListBounds))
                        {
                            // Easy fix for same surface
                            if (isSameSurface)
                            {
                                moveOffset = new Point(-10, -10);
                            }
                            else
                            {
                                // For different surface, which is most likely smaller
                                int offsetX = 0;
                                int offsetY = 0;
                                if (drawableContainerListBounds.Right > Bounds.Right)
                                {
                                    offsetX = Bounds.Right - drawableContainerListBounds.Right;
                                    // Correction for the correction
                                    if (drawableContainerListBounds.Left + offsetX < 0)
                                    {
                                        offsetX += Math.Abs(drawableContainerListBounds.Left + offsetX);
                                    }
                                }

                                if (drawableContainerListBounds.Bottom > Bounds.Bottom)
                                {
                                    offsetY = Bounds.Bottom - drawableContainerListBounds.Bottom;
                                    // Correction for the correction
                                    if (drawableContainerListBounds.Top + offsetY < 0)
                                    {
                                        offsetY += Math.Abs(drawableContainerListBounds.Top + offsetY);
                                    }
                                }

                                moveOffset = new Point(offsetX, offsetY);
                            }
                        }
                    }

                    dcs.MoveBy(moveOffset.X, moveOffset.Y);
                    AddElements(dcs);
                    FieldAggregator.BindElements(dcs);
                    DeselectAllElements();
                    SelectElements(dcs);
                    return;
                }
                LOG.Warn("The Greenshot elements on the clipboard couldn't be read, pasting the other content.");
            }

            var clipboard = ClipboardHelper.ReadSnapshot(ClipboardHelper.SelectImageReadFormats().Concat(ClipboardHelper.TextReadFormats));
            if (clipboard == null || clipboard.Formats.Count == 0)
            {
                return;
            }

            if (LOG.IsDebugEnabled)
            {
                LOG.Debug("List of clipboard formats available for pasting: " + string.Join(", ", clipboard.Formats));
            }

            // Loading tells if there is an image, a separate check would read the files and parse the HTML twice
            var drawableContainers = ClipboardHelper.GetDrawables(clipboard).Where(drawableContainer => drawableContainer != null).ToList();
            var imageUrls = drawableContainers.Count == 0 ? ClipboardHelper.GetHtmlImageUrls(clipboard) : Array.Empty<string>();
            if (imageUrls.Count > 0)
            {
                // Only HTML with images: download them without blocking the UI
                NativePoint pasteLocation = GetPasteLocation(0.1f, 0.1f);
                AsyncCommand.Run(() => AddDownloadedOrFallbackAsync(imageUrls, drawableContainers, pasteLocation, pasteLocation, false, true), "Download the pasted image");
            }
            else if (drawableContainers.Count > 0)
            {
                AddDrawables(drawableContainers, GetPasteLocation(0.1f, 0.1f), false, true);
            }
            else if (ClipboardHelper.ContainsText(clipboard))
            {
                NativePoint pasteLocation = GetPasteLocation(0.4f, 0.4f);

                string text = ClipboardHelper.GetText(clipboard);
                if (text != null)
                {
                    DeselectAllElements();
                    ITextContainer textContainer = AddTextContainer(text, pasteLocation.X, pasteLocation.Y,
                        FontFamily.GenericSansSerif, 12f, false, false, false, 2, Color.Black, Color.Transparent);
                    SelectElement(textContainer);
                }
            }
        }

        /// <summary>
        /// Find a location to paste elements.
        /// If mouse is over the surface - use it's position, otherwise use the visible area.
        /// Return a point in image coordinate space.
        /// </summary>
        /// <param name="horizontalRatio">0.0f for the left edge of visible area, 1.0f for the right edge of visible area.</param>
        /// <param name="verticalRatio">0.0f for the top edge of visible area, 1.0f for the bottom edge of visible area.</param>
        private NativePoint GetPasteLocation(float horizontalRatio = 0.5f, float verticalRatio = 0.5f)
        {
            var point = PointToClient(MousePosition);
            var rc = GetVisibleRectangle();
            if (!rc.Contains(point))
            {
                point = new NativePoint(
                    rc.Left + (int) (rc.Width * horizontalRatio),
                    rc.Top + (int) (rc.Height * verticalRatio)
                );
            }

            return ToImageCoordinates(point);
        }

        /// <summary>
        /// Get the rectangle bounding the part of this Surface currently visible in the editor (in surface coordinate space).
        /// </summary>
        public NativeRect GetVisibleRectangle()
        {
            var bounds = Bounds;
            var clientArea = Parent.ClientRectangle;
            return new NativeRect(
                Math.Max(0, -bounds.Left),
                Math.Max(0, -bounds.Top),
                clientArea.Width,
                clientArea.Height
            );
        }

        /// <summary>
        /// Get the rectangle bounding all selected elements (in surface coordinates space),
        /// or empty rectangle if nothing is selected.
        /// </summary>
        public NativeRect GetSelectionRectangle()
            => ToSurfaceCoordinates(selectedElements.DrawingBounds);

        /// <summary>
        /// Duplicate all the selected elements
        /// </summary>
        public void DuplicateSelectedElements()
        {
            LOG.DebugFormat("Duplicating {0} selected elements", selectedElements.Count);
            IDrawableContainerList dcs = selectedElements.Clone();
            dcs.Parent = this;
            dcs.MoveBy(10, 10);
            AddElements(dcs);
            DeselectAllElements();
            SelectElements(dcs);
        }

        /// <summary>
        /// Deselect the specified element
        /// </summary>
        /// <param name="container">IDrawableContainerList</param>
        /// <param name="generateEvents">false to skip event generation</param>
        public void DeselectElement(IDrawableContainer container, bool generateEvents = true)
        {
            container.Selected = false;
            if (selectedElements.Remove(container))
            {
                NotifyAccessibleClients(container, AccessibleEvents.SelectionRemove);
            }

            FieldAggregator.UnbindElement(container);
            if (generateEvents && _movingElementChanged != null)
            {
                var eventArgs = new SurfaceElementEventArgs
                {
                    Elements = selectedElements
                };
                _movingElementChanged(this, eventArgs);
            }
        }

        /// <summary>
        /// Deselect the specified elements
        /// </summary>
        /// <param name="elements">IDrawableContainerList</param>
        public void DeselectElements(IDrawableContainerList elements)
        {
            if (elements.Count == 0)
            {
                return;
            }

            while (elements.Count > 0)
            {
                var element = elements[0];
                element.Invalidate();
                DeselectElement(element, false);
            }

            if (_movingElementChanged != null)
            {
                SurfaceElementEventArgs eventArgs = new SurfaceElementEventArgs
                {
                    Elements = selectedElements
                };
                _movingElementChanged(this, eventArgs);
            }
        }

        /// <summary>
        /// Deselect all the selected elements
        /// </summary>
        public void DeselectAllElements()
        {
            DeselectElements(selectedElements);
        }

        /// <summary>
        /// Select the supplied element
        /// </summary>
        /// <param name="container"></param>
        /// <param name="invalidate">false to skip invalidation</param>
        /// <param name="generateEvents">false to skip event generation</param>
        public void SelectElement(IDrawableContainer container, bool invalidate = true, bool generateEvents = true)
        {
            // Selecting finishes an element drawn with clicks, e.g. Select all or Tab while drawing a polyline
            FinishDrawing(select: false);
            if (selectedElements.Contains(container)) return;

            selectedElements.Add(container);
            container.Selected = true;
            FieldAggregator.BindElement(container);
            if (Focused)
            {
                NotifyAccessibleClients(container, AccessibleEvents.Focus);
            }

            NotifyAccessibleClients(container, selectedElements.Count == 1 ? AccessibleEvents.Selection : AccessibleEvents.SelectionAdd);
            if (generateEvents && _movingElementChanged != null)
            {
                SurfaceElementEventArgs eventArgs = new SurfaceElementEventArgs
                {
                    Elements = selectedElements
                };
                _movingElementChanged(this, eventArgs);
            }

            if (invalidate)
            {
                container.Invalidate();
            }
        }

        /// <summary>
        /// Select all elements, this is called when Ctrl+A is pressed
        /// </summary>
        public void SelectAllElements()
        {
            SelectElements(_elements);
        }

        /// <summary>
        /// Select the supplied elements
        /// </summary>
        /// <param name="elements"></param>
        public void SelectElements(IDrawableContainerList elements)
        {
            SuspendLayout();
            foreach (var drawableContainer in elements)
            {
                var element = (DrawableContainer) drawableContainer;
                SelectElement(element, true, false);
            }

            if (_movingElementChanged != null)
            {
                SurfaceElementEventArgs eventArgs = new SurfaceElementEventArgs
                {
                    Elements = selectedElements
                };
                _movingElementChanged(this, eventArgs);
            }

            ResumeLayout();
        }

        /// <inheritdoc />
        public void InsertElements(IEnumerable<IDrawableContainer> elements)
        {
            var elementsToInsert = new DrawableContainerList(elements.Where(element => element != null));
            if (elementsToInsert.Count == 0)
            {
                return;
            }

            NativeRect area = ToImageCoordinates(GetVisibleArea());
            if (area.Width <= 0 || area.Height <= 0)
            {
                area = new NativeRect(0, 0, Image.Width, Image.Height);
            }

            // Each further element 10 pixels lower and to the right, like dropped elements
            int offset = 0;
            foreach (var element in elementsToInsert)
            {
                element.Parent = this;
                double factor = Math.Max(1d, Math.Max(element.Width / (double) area.Width, element.Height / (double) area.Height));
                element.Width = Math.Max(1, (int) (element.Width / factor));
                element.Height = Math.Max(1, (int) (element.Height / factor));
                element.Left = area.Left + (area.Width - element.Width) / 2 + offset;
                element.Top = area.Top + (area.Height - element.Height) / 2 + offset;
                offset += 10;
            }

            DeselectAllElements();
            AddElements(elementsToInsert);
            SelectElements(elementsToInsert);
            Invalidate();
        }

        /// <summary>
        /// Process key presses on the surface, this is called from the editor (and NOT an override from the Control)
        /// </summary>
        /// <param name="k">Keys</param>
        /// <returns>false if no keys were processed</returns>
        public bool ProcessCmdKey(Keys k)
        {
            if (ProcessDrawingKey(k))
            {
                return true;
            }

            if (k == Keys.Escape && CancelSelectionBox())
            {
                return true;
            }
            if (selectedElements.Count <= 0 && k != Keys.Escape) return false;

            bool shiftModifier = (k & Keys.Shift) == Keys.Shift;
            int px = shiftModifier ? 10 : 1;
            NativePoint moveBy = NativePoint.Empty;
            int resizeX = 0, resizeY = 0;
            switch (k)
            {
                // Ctrl+arrows make the selected elements narrower, wider, lower or higher, with Shift in steps of 10
                case Keys.Left | Keys.Control:
                case Keys.Left | Keys.Shift | Keys.Control:
                    resizeX = -px;
                    break;
                case Keys.Right | Keys.Control:
                case Keys.Right | Keys.Shift | Keys.Control:
                    resizeX = px;
                    break;
                case Keys.Up | Keys.Control:
                case Keys.Up | Keys.Shift | Keys.Control:
                    resizeY = -px;
                    break;
                case Keys.Down | Keys.Control:
                case Keys.Down | Keys.Shift | Keys.Control:
                    resizeY = px;
                    break;
                case Keys.Left:
                case Keys.Left | Keys.Shift:
                    moveBy = new NativePoint(-px, 0);
                    break;
                case Keys.Up:
                case Keys.Up | Keys.Shift:
                    moveBy = new NativePoint(0, -px);
                    break;
                case Keys.Right:
                case Keys.Right | Keys.Shift:
                    moveBy = new NativePoint(px, 0);
                    break;
                case Keys.Down:
                case Keys.Down | Keys.Shift:
                    moveBy = new NativePoint(0, px);
                    break;
                case Keys.PageUp:
                    PullElementsUp();
                    break;
                case Keys.PageDown:
                    PushElementsDown();
                    break;
                case Keys.Home:
                    PullElementsToTop();
                    break;
                case Keys.End:
                    PushElementsToBottom();
                    break;
                case Keys.Enter:
                    Confirm(true);
                    break;
                case Keys.Escape:
                    Confirm(false);
                    break;
                case Keys.D0 | Keys.Control:
                case Keys.D0 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(shiftModifier ? Color.Orange : Color.Transparent, false, shiftModifier);
                    break;
                case Keys.D1 | Keys.Control:
                case Keys.D1 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Red, false, shiftModifier);
                    break;
                case Keys.D2 | Keys.Control:
                case Keys.D2 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Green, false, shiftModifier);
                    break;
                case Keys.D3 | Keys.Control:
                case Keys.D3 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Blue, false, shiftModifier);
                    break;
                case Keys.D4 | Keys.Control:
                case Keys.D4 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Cyan, false, shiftModifier);
                    break;
                case Keys.D5 | Keys.Control:
                case Keys.D5 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Magenta, false, shiftModifier);
                    break;
                case Keys.D6 | Keys.Control:
                case Keys.D6 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Yellow, false, shiftModifier);
                    break;
                case Keys.D7 | Keys.Control:
                case Keys.D7 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Black, false, shiftModifier);
                    break;
                case Keys.D8 | Keys.Control:
                case Keys.D8 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.Gray, false, shiftModifier);
                    break;
                case Keys.D9 | Keys.Control:
                case Keys.D9 | Keys.Shift | Keys.Control:
                    SetSelectedElementColor(Color.White, false, shiftModifier);
                    break;
                case Keys.Add | Keys.Control:
                case Keys.Add | Keys.Shift | Keys.Control:
                    ChangeLineThickness(shiftModifier ? 5 : 1);
                    break;
                case Keys.Subtract | Keys.Control:
                case Keys.Subtract | Keys.Shift | Keys.Control:
                    ChangeLineThickness(shiftModifier ? -5 : -1);
                    break;
                case Keys.Divide | Keys.Control:
                    FlipShadow();
                    break;
                /*case Keys.Delete:
                        RemoveSelectedElements();
                        break;*/
                default:
                    return false;
            }

            if (moveBy != NativePoint.Empty)
            {
                selectedElements.MakeBoundsChangeUndoable(true);
                selectedElements.MoveBy(moveBy.X, moveBy.Y);
                NotifyAccessibleBoundsChange();
            }

            if (resizeX != 0 || resizeY != 0)
            {
                ResizeSelectedElements(resizeX, resizeY);
            }

            OnElementsChanged();
            return true;

        }

        // for laptops without numPads, also allow shift modifier
        private void SetSelectedElementColor(Color color, bool numPad, bool shift)
        {
            if (numPad || shift)
            {
                selectedElements.SetForegroundColor(color);
                UpdateForegroundColorEvent(this, color);
            }
            else
            {
                selectedElements.SetBackgroundColor(color);
                UpdateBackgroundColorEvent(this, color);
            }
            selectedElements.Invalidate();
        }

        private void ChangeLineThickness(int increaseBy)
        {
            var newThickness = selectedElements.IncreaseLineThickness(increaseBy);
            UpdateLineThicknessEvent(this, newThickness);
            selectedElements.Invalidate();
        }

        private void FlipShadow()
        {
            var shadow = selectedElements.FlipShadow();
            UpdateShadowEvent(this, shadow);
            selectedElements.Invalidate();
        }

        /// <summary>
        /// The size of an element drawn with the keyboard, in pixels of the image, at most half of the visible part
        /// </summary>
        private static readonly Size KeyboardElementSize = new Size(160, 80);

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            // Only the keys pressed on the canvas itself, the text box of a text element is a child and passes its keys here too
            if (Focused)
            {
                if (!_showFocusFrame && (keyData & Keys.KeyCode) is not (Keys.ShiftKey or Keys.ControlKey or Keys.Menu))
                {
                    _showFocusFrame = true;
                    InvalidateFocusFrame();
                }

                if (ProcessCanvasKey(keyData))
                {
                    return true;
                }
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        /// <summary>
        /// The arrow keys move or resize the selected elements, they must not move the focus to another control
        /// </summary>
        protected override bool IsInputKey(Keys keyData)
        {
            return (keyData & Keys.KeyCode) switch
            {
                Keys.Left or Keys.Right or Keys.Up or Keys.Down => true,
                _ => base.IsInputKey(keyData)
            };
        }

        /// <summary>
        /// The keys which only work while the canvas has the focus, the other keys of the surface are in <see cref="ProcessCmdKey(Keys)"/>:
        /// Tab and Shift+Tab select the next or previous element, Enter draws an element of the current tool (or edits the selected text),
        /// Esc clears the selection.
        /// </summary>
        /// <param name="keys">Keys with modifiers</param>
        /// <returns>true when the key was handled</returns>
        public bool ProcessCanvasKey(Keys keys)
        {
            if (ProcessDrawingKey(keys))
            {
                return true;
            }

            // Not while a text is typed, or while a mouse button is down: the mouse draws or moves an element, or drags a tab
            // (Esc must reach the window, which cancels the drag of the tab)
            if (KeysLocked || InputState.MouseButtons != MouseButtons.None)
            {
                return false;
            }

            switch (keys)
            {
                case Keys.Tab:
                    return SelectNextElement(true);
                case Keys.Tab | Keys.Shift:
                    return SelectNextElement(false);
                case Keys.Enter:
                    return DrawElementWithKeyboard() || EditSelectedElement();
                case Keys.Escape:
                    if (DrawingMode == DrawingModes.Crop || !HasSelectedElements)
                    {
                        // Esc cancels the crop in ProcessCmdKey(Keys)
                        return false;
                    }

                    DeselectAllElements();
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Enter finishes an element drawn with clicks and Esc cancels it, also while Shift is still held from the last click
        /// </summary>
        /// <param name="keys">Keys with modifiers</param>
        /// <returns>true when the key was handled</returns>
        private bool ProcessDrawingKey(Keys keys) => (keys & ~Keys.Shift) switch
        {
            Keys.Enter => FinishDrawing(),
            Keys.Escape => FinishDrawing(cancel: true),
            _ => false
        };

        /// <summary>
        /// Draw an element of the current tool without the mouse: in its default size in the middle of the visible part of the canvas,
        /// selected, and a text element is open for typing like after a click
        /// </summary>
        /// <returns>true if an element was drawn</returns>
        public bool DrawElementWithKeyboard()
        {
            switch (DrawingMode)
            {
                case DrawingModes.None:
                // A freehand line needs a path, an image comes from a file or the clipboard
                case DrawingModes.Path:
                case DrawingModes.Bitmap:
                case DrawingModes.Polyline:
                    return false;
                case DrawingModes.Crop when _cropContainer != null && _undrawnElement != _cropContainer:
                    // The crop rectangle is there, Enter confirms it in ProcessCmdKey(Keys)
                    return false;
            }

            if (_drawingElement != null)
            {
                // The mouse is drawing
                return false;
            }

            RemoveDrawnCropContainer();

            NativeRect area = ToImageCoordinates(GetVisibleArea());
            if (area.Width <= 0 || area.Height <= 0)
            {
                area = new NativeRect(0, 0, Image.Width, Image.Height);
            }

            var center = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
            var size = DrawingMode == DrawingModes.Crop
                ? new Size(area.Width / 2, area.Height / 2)
                : new Size(Math.Min(KeyboardElementSize.Width, area.Width / 2), Math.Min(KeyboardElementSize.Height, area.Height / 2));

            Point start, end;
            switch (DrawingMode)
            {
                case DrawingModes.StepLabel:
                case DrawingModes.Emoji:
                    // These have their size and are placed with their middle at the mouse
                    start = center;
                    end = center;
                    break;
                case DrawingModes.Line:
                case DrawingModes.Arrow:
                    start = new Point(center.X - size.Width / 2, center.Y);
                    end = new Point(start.X + size.Width, center.Y);
                    break;
                default:
                    start = new Point(center.X - size.Width / 2, center.Y - size.Height / 2);
                    end = new Point(start.X + size.Width, start.Y + size.Height);
                    break;
            }

            // The same steps as drawing with the mouse: down, move, up
            StartDrawingElement(start);
            if (_drawingElement == null)
            {
                return false;
            }

            _drawingElement.HandleMouseMove(end.X, end.Y);
            _elements.Status = EditStatus.IDLE;
            FinishDrawingElement(end);
            _modified = true;
            return true;
        }

        /// <summary>
        /// Enter on one selected element does what a double click does, e.g. edit the text or choose another emoji
        /// </summary>
        private bool EditSelectedElement()
        {
            if (DrawingMode != DrawingModes.None || selectedElements.Count != 1)
            {
                return false;
            }

            selectedElements.OnDoubleClick();
            selectedElements.Invalidate();
            return true;
        }

        /// <summary>
        /// Select the next or previous element in z-order (the order they are drawn in). After the last one nothing is selected and
        /// the key moves the focus on, so the keyboard isn't trapped on the canvas.
        /// </summary>
        /// <param name="forward">false for the previous element</param>
        /// <returns>true if an element is selected</returns>
        public bool SelectNextElement(bool forward)
        {
            if (DrawingMode == DrawingModes.Crop)
            {
                return false;
            }

            var elements = _elements.Where(element => element != _cropContainer).ToList();
            // forward continues after the last selected element, backward before the first
            int current = -1;
            for (int i = 0; i < elements.Count; i++)
            {
                if (!selectedElements.Contains(elements[i]))
                {
                    continue;
                }

                current = i;
                if (!forward)
                {
                    break;
                }
            }

            int next = current < 0 ? (forward ? 0 : elements.Count - 1) : current + (forward ? 1 : -1);
            DeselectAllElements();
            if (next < 0 || next >= elements.Count)
            {
                return false;
            }

            SelectElement(elements[next]);
            return true;
        }

        /// <summary>
        /// Make the selected elements wider or narrower, higher or lower, undoable like a move
        /// </summary>
        /// <param name="dx">pixels to add to the width</param>
        /// <param name="dy">pixels to add to the height</param>
        private void ResizeSelectedElements(int dx, int dy)
        {
            selectedElements.MakeBoundsChangeUndoable(true);
            selectedElements.Invalidate();
            foreach (var element in selectedElements)
            {
                ResizeElement(element, dx, dy);
            }

            selectedElements.Invalidate();
            _modified = true;
            NotifyAccessibleBoundsChange();
        }

        /// <summary>
        /// Resize an element in a direction it has grippers for, e.g. a horizontal cut has none for the width.
        /// An element drawn from right to left or bottom to top has a negative size: its magnitude grows or shrinks, it never flips.
        /// </summary>
        private static void ResizeElement(IDrawableContainer element, int dx, int dy)
        {
            if ((dx != 0 && !CanResize(element, true)) || (dy != 0 && !CanResize(element, false)))
            {
                return;
            }

            int width = element.Width;
            int height = element.Height;
            int newWidth = ResizeLength(width, dx);
            int newHeight = ResizeLength(height, dy);
            bool keepAspectRatio = element is IHaveScaleOptions scalable && (scalable.GetScaleOptions() & ScaleOptions.Rational) == ScaleOptions.Rational;
            if (keepAspectRatio && width != 0 && height != 0)
            {
                if (dx != 0)
                {
                    newHeight = (int) Math.Round((double) newWidth * height / width);
                }
                else
                {
                    newWidth = (int) Math.Round((double) newHeight * width / height);
                }
            }

            element.ApplyBounds(new NativeRectFloat(element.Left, element.Top, newWidth, newHeight));
        }

        private static int ResizeLength(int length, int change)
        {
            int magnitude = Math.Abs(length) + change;
            if (magnitude < 1)
            {
                // Not smaller than one pixel, a line which is level stays level
                return length == 0 ? 0 : Math.Sign(length);
            }

            return length < 0 ? -magnitude : magnitude;
        }

        /// <summary>
        /// Does the element have a gripper (or line end) to change its width (horizontal) or height
        /// </summary>
        private static bool CanResize(IDrawableContainer element, bool horizontal)
            => element.Adorners.Any(adorner => adorner switch
            {
                ResizeAdorner resizeAdorner => IsGripperFor(resizeAdorner.Position, horizontal),
                MoveAdorner moveAdorner => IsGripperFor(moveAdorner.Position, horizontal),
                _ => false
            });

        private static bool IsGripperFor(Positions position, bool horizontal)
            => horizontal ? position is not (Positions.TopCenter or Positions.BottomCenter) : position is not (Positions.MiddleLeft or Positions.MiddleRight);

        /// <summary>
        /// The element a screen reader sees as focused: the last selected one, while the canvas has the focus
        /// </summary>
        internal IDrawableContainer FocusedElement => Focused && selectedElements.Count > 0 ? selectedElements[selectedElements.Count - 1] : null;

        /// <summary>
        /// Can the element be seen in the visible part of the canvas
        /// </summary>
        internal bool IsVisibleOnCanvas(IDrawableContainer element)
            => GetVisibleArea().IntersectsWith(ToSurfaceCoordinates(element.Bounds));

        protected override AccessibleObject CreateAccessibilityInstance() => new SurfaceAccessibleObject(this);

        /// <summary>
        /// Tell a screen reader about the element, the child id is its index in z-order
        /// </summary>
        private void NotifyAccessibleClients(IDrawableContainer element, AccessibleEvents accessibleEvent)
        {
            if (!IsHandleCreated)
            {
                return;
            }

            int index = _elements.IndexOf(element);
            if (index >= 0)
            {
                AccessibilityNotifyClients(accessibleEvent, index);
            }
        }

        /// <summary>
        /// The canvas got the focus: a screen reader reads the selected element
        /// </summary>
        private void NotifyAccessibleFocus()
        {
            var focusedElement = FocusedElement;
            if (focusedElement != null)
            {
                NotifyAccessibleClients(focusedElement, AccessibleEvents.Focus);
            }
        }

        /// <summary>
        /// The selected elements moved or changed size: their description (size and position) changed
        /// </summary>
        private void NotifyAccessibleBoundsChange()
        {
            foreach (var element in selectedElements)
            {
                NotifyAccessibleClients(element, AccessibleEvents.LocationChange);
                NotifyAccessibleClients(element, AccessibleEvents.DescriptionChange);
                NotifyAccessibleClients(element, AccessibleEvents.NameChange);
            }
        }

        /// <summary>
        /// Elements were added or removed: the children of the canvas changed
        /// </summary>
        private void NotifyAccessibleReorder()
        {
            if (IsHandleCreated)
            {
                // -1 is the canvas itself (CHILDID_SELF)
                AccessibilityNotifyClients(AccessibleEvents.Reorder, -1);
            }
        }

        /// <summary>
        /// Property for accessing the elements on the surface
        /// </summary>
        public IDrawableContainerList Elements => _elements;

        /// <summary>
        /// pulls selected elements up one level in hierarchy
        /// </summary>
        public void PullElementsUp()
        {
            _elements.PullElementsUp(selectedElements);
            _elements.Invalidate();
        }

        /// <summary>
        /// pushes selected elements up to top in hierarchy
        /// </summary>
        public void PullElementsToTop()
        {
            _elements.PullElementsToTop(selectedElements);
            _elements.Invalidate();
        }

        /// <summary>
        /// pushes selected elements down one level in hierarchy
        /// </summary>
        public void PushElementsDown()
        {
            _elements.PushElementsDown(selectedElements);
            _elements.Invalidate();
        }

        /// <summary>
        /// pushes selected elements down to bottom in hierarchy
        /// </summary>
        public void PushElementsToBottom()
        {
            _elements.PushElementsToBottom(selectedElements);
            _elements.Invalidate();
        }

        /// <summary>
        /// indicates whether the selected elements could be pulled up in hierarchy
        /// </summary>
        /// <returns>true if selected elements could be pulled up, false otherwise</returns>
        public bool CanPullSelectionUp()
        {
            return _elements.CanPullUp(selectedElements);
        }

        /// <summary>
        /// indicates whether the selected elements could be pushed down in hierarchy
        /// </summary>
        /// <returns>true if selected elements could be pushed down, false otherwise</returns>
        public bool CanPushSelectionDown()
        {
            return _elements.CanPushDown(selectedElements);
        }

        private void Element_FieldChanged(object sender, FieldChangedEventArgs e)
        {
            selectedElements.HandleFieldChangedEvent(sender, e);
        }

        public bool IsOnSurface(IDrawableContainer container)
        {
            return _elements.Contains(container);
        }

        public NativePoint ToSurfaceCoordinates(NativePoint point)
        {
            Point[] points =
            {
                point
            };
            _zoomMatrix.TransformPoints(points);
            return points[0];
        }

        public NativeRect ToSurfaceCoordinates(NativeRect rc)
        {
            if (_zoomMatrix.IsIdentity)
            {
                return rc;
            }

            Point[] points =
            {
                rc.Location, rc.Location.Offset(rc.Size.Width, rc.Size.Height)
            };
            _zoomMatrix.TransformPoints(points);
            return new NativeRect(
                points[0].X,
                points[0].Y,
                points[1].X - points[0].X,
                points[1].Y - points[0].Y
            );
        }

        public NativePoint ToImageCoordinates(NativePoint point)
        {
            Point[] points =
            {
                point
            };
            _inverseZoomMatrix.TransformPoints(points);
            return points[0];
        }

        public NativeRect ToImageCoordinates(NativeRect rc)
        {
            if (_inverseZoomMatrix.IsIdentity)
            {
                return rc;
            }

            Point[] points =
            {
                rc.Location, rc.Location.Offset(rc.Size.Width, rc.Size.Height)
            };
            _inverseZoomMatrix.TransformPoints(points);
            return new NativeRect(
                points[0].X,
                points[0].Y,
                points[1].X - points[0].X,
                points[1].Y - points[0].Y
            );
        }
    }
}
