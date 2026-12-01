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
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Icons;
using Greenshot.Base.Core;
using Greenshot.Base.Effects;
using Greenshot.Base.Hdr;
using Greenshot.Base.ImageSharpDrawing;
using Greenshot.Base.Interfaces.Drawing;

namespace Greenshot.Base.Interfaces
{
    /// <summary>
    /// The interface to the Surface object, so Plugins can use it.
    /// </summary>
    public interface ISurface : IDisposable
    {
        event SurfaceSizeChangeEventHandler SurfaceSizeChanged;
        event SurfaceMessageEventHandler SurfaceMessage;
        event SurfaceDrawingModeEventHandler DrawingModeChanged;

        /// <summary>
        /// The tool which is picked, e.g. Emoji: the next drag on the canvas draws that element
        /// </summary>
        DrawingModes DrawingMode { get; }
        event SurfaceElementEventHandler MovingElementChanged;
        event SurfaceExpandedEventHandler SurfaceExpanded;
        event SurfaceForegroundColorEventHandler ForegroundColorChanged;
        event SurfaceBackgroundColorEventHandler BackgroundColorChanged;
        event SurfaceLineThicknessEventHandler LineThicknessChanged;
        event SurfaceShadowEventHandler ShadowChanged;

        /// <summary>
        /// Start value of the step-labels (counts)
        /// </summary>
        int CounterStart { get; set; }

        /// <summary>
        /// Unique ID of the Surface
        /// </summary>
        Guid ID { get; set; }

        IDrawableContainerList Elements { get; }

        /// <summary>
        /// Get/Set the image to the Surface
        /// get will give the image as is currently visible
        /// set will overwrite both the visible image as the underlying image
        ///
        /// important notice:
        /// The setter will clone the passed bitmap and dispose it when the Surface is disposed
        /// This means that the supplied image needs to be disposed by the calling code (if needed!)
        /// </summary>
        Image Image { get; set; }

        /// <summary>
        /// The HDR image of the surface's image, null without one; owned by the surface. The HDR image of the capture (taken over from
        /// ICapture.HdrImage) with the changes of the image which can be done on it too (crop, rotation, resize, most effects, see ImageEdits):
        /// those are done only now, when it is asked for (e.g. an HDR file is written), and once. After a change which can't be done on it
        /// (e.g. monochrome) it is the capture's, which no longer belongs to the image (HdrImage.BelongsTo). On the UI thread.
        /// </summary>
        HdrImage HdrImage { get; }

        /// <summary>
        /// The HDR content of the image without making its HDR image (see HdrImage): e.g. for the HDR badge, or whether an HDR file can be written.
        /// Available is decided by the capture's HDR content; whether a crop left a highlight is only known when the HDR image is made.
        /// </summary>
        HdrState HdrState { get; }

        /// <summary>
        /// Makes the HDR image (see HdrImage) with the edits of the editor on the thread which calls it, e.g. on the thread pool before an
        /// HDR file is written: the UI thread only gets it then. Taken on the UI thread; null when there is nothing to make.
        /// </summary>
        Action HdrImagePreparation { get; }

        /// <summary>
        /// HDR was asked for explicitly (a Source step with Hdr true, an opened HDR file, see HdrImage.IsRequested): Save as suggests JPEG XR
        /// when the HDR file can be written (HdrState Available). Without HDR content there is no HDR image, also when HDR was asked for.
        /// </summary>
        bool IsHdrRequested { get; }

        /// <summary>
        /// What the elements (the mouse cursor included) do to the capture, as ImageSharp steps in their order, e.g. to draw them on the HDR image
        /// of an HDR file (HdrImage.Compose); empty without elements. On the UI thread: the steps take all they need from the elements now.
        /// </summary>
        IReadOnlyList<ImageSharpStep> CreateImageSharpSteps();

        /// <summary>
        /// Get the current Image from the Editor for Exporting (save/upload etc)
        /// Don't forget to call image.Dispose() when finished!!!
        /// </summary>
        /// <returns>Bitmap</returns>
        Image GetImageForExport();

        /// <summary>
        /// Add a TextContainer, at the given location, to the Surface.
        /// The TextContainer will be "re"sized to the text size.
        /// </summary>
        /// <param name="text">String to show</param>
        /// <param name="x">Where to put the container, X coordinate in the Image coordinate space</param>
        /// <param name="y">Where to put the container, Y coordinate in the Image coordinate space</param>
        /// <param name="family">FontFamily</param>
        /// <param name="size">Font Size in float</param>
        /// <param name="italic">bool true if italic</param>
        /// <param name="bold">bool true if bold</param>
        /// <param name="shadow">bool true if shadow</param>
        /// <param name="borderSize">size of border (0 for none)</param>
        /// <param name="color">Color of string</param>
        /// <param name="fillColor">Color of background (e.g. Color.Transparent)</param>
        ITextContainer AddTextContainer(string text, int x, int y, FontFamily family, float size, bool italic, bool bold, bool shadow, int borderSize, Color color,
            Color fillColor);

        IImageContainer AddImageContainer(Image image, int x, int y);

        /// <summary>
        /// Adds the image as image container where it was on the screen relative to the capture of this surface, when both have a screen
        /// position and the image fits on the surface there (see ScreenPosition.LocationIn). Else at the next place: 20 px after the last
        /// image container, kept at least 30% on the surface in width and height, else at 10/10 on the surface.
        /// </summary>
        /// <param name="image">Image</param>
        /// <param name="screenPosition">Where the image was on the screen, null when it doesn't come from the screen</param>
        IImageContainer AddNextImageContainer(Image image, ScreenPosition screenPosition = null);

        ICursorContainer AddCursorContainer(CapturedCursor cursor, int x, int y);
        IIconContainer AddIconContainer(Icon icon, int x, int y);
        IImageContainer AddImageContainer(string filename, int x, int y);
        ICursorContainer AddCursorContainer(string filename, int x, int y);
        IIconContainer AddIconContainer(string filename, int x, int y);
        long SaveElementsToStream(Stream stream);
        void LoadElementsFromStream(Stream stream);

        /// <summary>
        /// Provides the selected elements
        /// </summary>
        IDrawableContainerList SelectedElements { get; }

        /// <summary>
        /// Is there an element selected on the surface?
        /// </summary>
        bool HasSelectedElements { get; }

        /// <summary>
        /// Remove all selected elements
        /// </summary>
        void RemoveSelectedElements();

        /// <summary>
        /// Cut the selected elements to the clipboard
        /// </summary>
        void CutSelectedElements();

        /// <summary>
        /// Copy the selected elements to the clipboard
        /// </summary>
        void CopySelectedElements();

        /// <summary>
        /// Paste the elements from the clipboard
        /// </summary>
        void PasteElementFromClipboard();

        /// <summary>
        /// Duplicate the selected elements
        /// </summary>
        void DuplicateSelectedElements();

        /// <summary>
        /// Deselected the specified element
        /// </summary>
        void DeselectElement(IDrawableContainer container, bool generateEvents = true);

        /// <summary>
        /// Deselected all elements
        /// </summary>
        void DeselectAllElements();

        /// <summary>
        /// Add an element to the surface
        /// </summary>
        /// <param name="elements">IDrawableContainerList</param>
        /// <param name="makeUndoable">Should it be placed on the undo stack?</param>
        void AddElements(IDrawableContainerList elements, bool makeUndoable = true);

        void RemoveElements(IDrawableContainerList elements, bool makeUndoable = true);
        void SelectElements(IDrawableContainerList elements);

        /// <summary>
        /// Add elements, e.g. from a plugin: in the middle of the visible part of the canvas, made smaller when they don't fit there,
        /// as one undo step, and select them instead of the selection before
        /// </summary>
        /// <param name="elements">the elements, created with this surface as parent</param>
        void InsertElements(IEnumerable<IDrawableContainer> elements);

        /// <summary>
        /// Add an element to the surface
        /// </summary>
        /// <param name="element">IDrawableContainer</param>
        /// <param name="makeUndoable">Should it be placed on the undo stack?</param>
        /// <param name="invalidate">Should it be invalidated (draw)</param>
        void AddElement(IDrawableContainer element, bool makeUndoable = true, bool invalidate = true);

        /// <summary>
        /// Select the supplied container
        /// </summary>
        /// <param name="container">IDrawableContainer</param>
        /// <param name="invalidate">false to skip invalidation</param>
        /// <param name="generateEvents">false to skip event generation</param>
        void SelectElement(IDrawableContainer container, bool invalidate = true, bool generateEvents = true);

        /// <summary>
        /// Is the supplied container "on" the surface?
        /// </summary>
        /// <param name="container"></param>
        /// <returns>This returns false if the container is deleted but still in the undo stack</returns>
        bool IsOnSurface(IDrawableContainer container);

        void Invalidate();

        /// <summary>
        /// Invalidates the specified region of the Surface.
        /// Takes care of the Surface zoom level, accepts rectangle in the coordinate space of the Image.
        /// </summary>
        /// <param name="rectangleToInvalidate">NativeRect Bounding rectangle for updated elements, in the coordinate space of the Image.</param>
        void InvalidateElements(NativeRect rectangleToInvalidate);

        bool Modified { get; set; }
        string LastSaveFullPath { get; set; }
        string UploadUrl { get; set; }

        /// <summary>
        /// Remove an element of the elements list
        /// </summary>
        /// <param name="elementToRemove">Element to remove</param>
        /// <param name="makeUndoable">flag specifying if the remove needs to be undoable</param>
        /// <param name="invalidate">flag specifying if an surface invalidate needs to be called</param>
        /// <param name="generateEvents">flag specifying if the deselect needs to generate an event</param>
        void RemoveElement(IDrawableContainer elementToRemove, bool makeUndoable = true, bool invalidate = true, bool generateEvents = true);

        void SendMessageEvent(object source, SurfaceMessageTyp messageType, string message);
        void ResizeCanvas(int left, int right, int top, int bottom);
        void ResizeCanvas(Expansion expansion);
        System.Threading.Tasks.Task ApplyBitmapEffectAsync(IEffect effect, System.Threading.CancellationToken cancellationToken = default);

        /// <summary>
        /// Apply the effect on the calling thread without undo, e.g. the Effect step of a recipe: the elements move with the image, the HDR image
        /// gets the same edit (ImageEdits), like with ApplyBitmapEffectAsync. False when the effect changed nothing.
        /// </summary>
        bool ApplyEffect(IEffect effect);
        void RemoveCursor();
        bool HasCursor { get; }

        ICaptureDetails CaptureDetails { get; set; }

        /// <summary>
        /// Zoom value applied to the surface.
        /// </summary>
        Fraction ZoomFactor { get; set; }

        /// <summary>
        /// Translate a point from image coordinate space to surface coordinate space.
        /// </summary>
        /// <param name="point">A point in the coordinate space of the image.</param>
        NativePoint ToSurfaceCoordinates(NativePoint point);

        /// <summary>
        /// Translate a rectangle from image coordinate space to surface coordinate space.
        /// </summary>
        /// <param name="rc">NativeRect in the coordinate space of the image.</param>
        NativeRect ToSurfaceCoordinates(NativeRect rc);

        /// <summary>
        /// Translate a point from surface coordinate space to image coordinate space.
        /// </summary>
        /// <param name="point">NativePoint in the coordinate space of the surface.</param>
        NativePoint ToImageCoordinates(NativePoint point);

        /// <summary>
        /// Translate a NativeRect from surface coordinate space to image coordinate space.
        /// </summary>
        /// <param name="rc">NativeRect in the coordinate space of the surface.</param>
        NativeRect ToImageCoordinates(NativeRect rc);

        /// <summary>
        /// Make it possible to undo the specified IMemento 
        /// </summary>
        /// <param name="memento">IMemento</param>
        /// <param name="allowMerge">bool to specify if the action can be merged, e.g. we do not want an undo for every part of a resize</param>
        void MakeUndoable(IMemento memento, bool allowMerge);

        /// <summary>
        /// The IFieldAggregator 
        /// </summary>
        IFieldAggregator FieldAggregator { get; }

        /// <summary>
        /// This reverses a change of the background image
        /// </summary>
        /// <param name="previous">Image</param>
        /// <param name="matrix">Matrix</param>
        void UndoBackgroundChange(Image previous, Matrix matrix);

        /// <summary>
        /// The most recent DPI value that was used
        /// </summary>
        public int CurrentDpi
        {
            get;
        }

        /// <summary>
        /// Provide access to the controls, this is for the EmojiContainer and needs to go.
        /// </summary>
        public Control.ControlCollection Controls { get; }

        /// <summary>
        /// Creates a deep copy of the surface, cloning its background image, elements, and capture details.
        /// </summary>
        ISurface Clone();
    }
}