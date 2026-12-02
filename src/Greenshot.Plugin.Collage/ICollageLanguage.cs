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


using System.ComponentModel;
using Dapplo.Ini.Internationalization.Attributes;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// The texts of the [Collage] section of greenshot.collage.{ietf}.ini, the English text is shown per property.
/// Add a key to the en-US file and a property here.
/// </summary>
[IniLanguageSection("Collage", ModuleName = "collage")]
public interface ICollageLanguage : INotifyPropertyChanged
{
    /// <summary>
    /// Collage...
    /// </summary>
    string Menu { get; }

    /// <summary>
    /// Label of the hotkey in Settings > Recipes
    /// </summary>
    string Hotkey { get; }

    /// <summary>
    /// Collage
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Experimental:
    /// </summary>
    string ExperimentalTitle { get; }

    /// <summary>
    /// the collage is a beta feature to try out. We don't know yet if it will be part of the final Greenshot, it may change or go away.
    /// </summary>
    string ExperimentalNotice { get; }

    /// <summary>
    /// Add to collage
    /// </summary>
    string Destination { get; }

    /// <summary>
    /// Images
    /// </summary>
    string Images { get; }

    /// <summary>
    /// Drag an image into a placeholder, or select it and press Enter on a placeholder. Drag the number of a placeholder onto another to swap them.
    /// </summary>
    string ImagesHint { get; }

    /// <summary>
    /// No images yet: add files, drop files or images here, paste an image with Ctrl+V or capture a region. A capture can also be sent here with the destination "Add to collage".
    /// </summary>
    string NoImages { get; }

    /// <summary>
    /// Add files...
    /// </summary>
    string AddFiles { get; }

    /// <summary>
    /// Add images to the collage
    /// </summary>
    string AddFilesTitle { get; }

    /// <summary>
    /// Image files
    /// </summary>
    string ImageFiles { get; }

    /// <summary>
    /// Paste
    /// </summary>
    string Paste { get; }

    /// <summary>
    /// Add the image of the clipboard (Ctrl+V)
    /// </summary>
    string PasteTooltip { get; }

    /// <summary>
    /// Capture region
    /// </summary>
    string Capture { get; }

    /// <summary>
    /// Capture a region of the screen and add it to the collage
    /// </summary>
    string CaptureTooltip { get; }

    /// <summary>
    /// Camera
    /// </summary>
    string CaptureDevice { get; }

    /// <summary>
    /// Take pictures with a camera or capture card and add them to the collage; switch off "Close after capture" to take several one after the other
    /// </summary>
    string CaptureDeviceTooltip { get; }

    /// <summary>
    /// Remove
    /// </summary>
    string RemoveImage { get; }

    /// <summary>
    /// Remove the selected image from the collage (Delete)
    /// </summary>
    string RemoveImageTooltip { get; }

    /// <summary>
    /// Empty all
    /// </summary>
    string EmptyAll { get; }

    /// <summary>
    /// Take all images out of the placeholders, they stay in the list of images
    /// </summary>
    string EmptyAllTooltip { get; }

    /// <summary>
    /// Undo
    /// </summary>
    string Undo { get; }

    /// <summary>
    /// Undo the last change (Ctrl+Z)
    /// </summary>
    string UndoTooltip { get; }

    /// <summary>
    /// Redo
    /// </summary>
    string Redo { get; }

    /// <summary>
    /// Redo the change which was undone (Ctrl+Y)
    /// </summary>
    string RedoTooltip { get; }

    /// <summary>
    /// Placeholders
    /// </summary>
    string Placeholders { get; }

    /// <summary>
    /// Drop an image here
    /// </summary>
    string PlaceholderEmpty { get; }

    /// <summary>
    /// Placeholder {0}: {1}
    /// </summary>
    string PlaceholderFilled { get; }

    /// <summary>
    /// Placeholder {0}: empty
    /// </summary>
    string PlaceholderUnfilled { get; }

    /// <summary>
    /// Place the selected image
    /// </summary>
    string Place { get; }

    /// <summary>
    /// Place the image selected above into this placeholder (Enter)
    /// </summary>
    string PlaceTooltip { get; }

    /// <summary>
    /// Empty the placeholder
    /// </summary>
    string EmptyPlaceholder { get; }

    /// <summary>
    /// The image stays in the list above (Delete)
    /// </summary>
    string EmptyPlaceholderTooltip { get; }

    /// <summary>
    /// Swap with the previous placeholder (Ctrl+Left)
    /// </summary>
    string SwapPrevious { get; }

    /// <summary>
    /// Swap with the next placeholder (Ctrl+Right)
    /// </summary>
    string SwapNext { get; }

    /// <summary>
    /// Zoom in (+ or mouse wheel)
    /// </summary>
    string ZoomIn { get; }

    /// <summary>
    /// Zoom out (- or mouse wheel)
    /// </summary>
    string ZoomOut { get; }

    /// <summary>
    /// Fit the image into the placeholder (0)
    /// </summary>
    string ZoomFit { get; }

    /// <summary>
    /// Fill the placeholder with the image (F)
    /// </summary>
    string ZoomFill { get; }

    /// <summary>
    /// Turn left
    /// </summary>
    string RotateLeft { get; }

    /// <summary>
    /// Turn right
    /// </summary>
    string RotateRight { get; }

    /// <summary>
    /// Zoom with the mouse wheel, + and -; move a zoomed image with the mouse or Shift and the arrow keys.
    /// </summary>
    string PlaceholderHint { get; }

    /// <summary>
    /// Drag onto another placeholder to swap them
    /// </summary>
    string DragToSwap { get; }

    /// <summary>
    /// Fill empty placeholders
    /// </summary>
    string FillEmpty { get; }

    /// <summary>
    /// Put an image into every empty placeholder: first the images which aren't used yet, then the others again
    /// </summary>
    string FillEmptyTooltip { get; }

    /// <summary>
    /// Layout
    /// </summary>
    string Layout { get; }

    /// <summary>
    /// A placeholder for every image
    /// </summary>
    string LayoutAuto { get; }

    /// <summary>
    /// Smart: every placeholder in the shape of its image
    /// </summary>
    string LayoutSmart { get; }

    /// <summary>
    /// Optimize
    /// </summary>
    string Optimize { get; }

    /// <summary>
    /// Make the collage fit its images: every image goes where its shape fits best, the columns and rows get the sizes the images need and the collage loses empty space; nothing is cut, margin and spacing stay. With the Smart layout: the next good order. Can be undone
    /// </summary>
    string OptimizeTooltip { get; }

    /// <summary>
    /// Optimized: the images cover {0}% of the collage
    /// </summary>
    string Optimized { get; }

    /// <summary>
    /// Order {0} of {1}
    /// </summary>
    string BestOrderNumber { get; }

    /// <summary>
    /// Two side by side
    /// </summary>
    string LayoutTwoColumns { get; }

    /// <summary>
    /// Two above each other
    /// </summary>
    string LayoutTwoRows { get; }

    /// <summary>
    /// Three side by side
    /// </summary>
    string LayoutThreeColumns { get; }

    /// <summary>
    /// One large on the left, two on the right
    /// </summary>
    string LayoutOneLeftTwoRight { get; }

    /// <summary>
    /// One large on top, two below
    /// </summary>
    string LayoutOneTopTwoBottom { get; }

    /// <summary>
    /// Grid of two by two
    /// </summary>
    string LayoutGrid2x2 { get; }

    /// <summary>
    /// One large on the left, three on the right
    /// </summary>
    string LayoutOneLeftThreeRight { get; }

    /// <summary>
    /// One large on top, three below
    /// </summary>
    string LayoutOneTopThreeBottom { get; }

    /// <summary>
    /// Grid of three by two
    /// </summary>
    string LayoutGrid3x2 { get; }

    /// <summary>
    /// One in the middle, six around it
    /// </summary>
    string LayoutOneCenterSixAround { get; }

    /// <summary>
    /// Grid of three by three
    /// </summary>
    string LayoutGrid3x3 { get; }

    /// <summary>
    /// Size
    /// </summary>
    string Size { get; }

    /// <summary>
    /// Size for:
    /// </summary>
    string SizeFor { get; }

    /// <summary>
    /// What the collage is for decides its size. Full resolution keeps every pixel of the images, which makes a very large collage.
    /// </summary>
    string SizeForTooltip { get; }

    /// <summary>
    /// Screen and sharing
    /// </summary>
    string SizeForScreen { get; }

    /// <summary>
    /// Social media
    /// </summary>
    string SizeForSocialMedia { get; }

    /// <summary>
    /// Large screen (4K)
    /// </summary>
    string SizeForLargeScreen { get; }

    /// <summary>
    /// Print (300 dpi)
    /// </summary>
    string SizeForPrint { get; }

    /// <summary>
    /// Full resolution (images 1:1)
    /// </summary>
    string SizeForOriginal { get; }

    /// <summary>
    /// Exact pixels
    /// </summary>
    string SizeForExact { get; }

    /// <summary>
    /// Paper:
    /// </summary>
    string Paper { get; }

    /// <summary>
    /// Shape:
    /// </summary>
    string SizeShape { get; }

    /// <summary>
    /// Landscape
    /// </summary>
    string SizeShapeLandscape { get; }

    /// <summary>
    /// Portrait
    /// </summary>
    string SizeShapePortrait { get; }

    /// <summary>
    /// Square
    /// </summary>
    string SizeShapeSquare { get; }

    /// <summary>
    /// Square post (1:1)
    /// </summary>
    string SizeShapeSquarePost { get; }

    /// <summary>
    /// Portrait post (4:5)
    /// </summary>
    string SizeShapePortraitPost { get; }

    /// <summary>
    /// Story or reel (9:16)
    /// </summary>
    string SizeShapeStory { get; }

    /// <summary>
    /// Link preview (1.91:1)
    /// </summary>
    string SizeShapeLinkPreview { get; }

    /// <summary>
    /// Free (from the layout)
    /// </summary>
    string SizeShapeFree { get; }

    /// <summary>
    /// {0} × {1} pixels, about {2} as {3}
    /// </summary>
    string SizeResult { get; }

    /// <summary>
    /// {0} × {1} pixels, about {2} as {3}: copying and saving take a while
    /// </summary>
    string SizeResultLarge { get; }

    /// <summary>
    /// Width:
    /// </summary>
    string Width { get; }

    /// <summary>
    /// Height:
    /// </summary>
    string Height { get; }

    /// <summary>
    /// Swap width and height
    /// </summary>
    string SwapSize { get; }

    /// <summary>
    /// Look
    /// </summary>
    string Look { get; }

    /// <summary>
    /// Selected placeholder
    /// </summary>
    string SelectedPlaceholder { get; }

    /// <summary>
    /// Shape:
    /// </summary>
    string Shape { get; }

    /// <summary>
    /// Rectangle
    /// </summary>
    string ShapeRectangle { get; }

    /// <summary>
    /// Ellipse
    /// </summary>
    string ShapeEllipse { get; }

    /// <summary>
    /// Diamond
    /// </summary>
    string ShapeDiamond { get; }

    /// <summary>
    /// Hexagon
    /// </summary>
    string ShapeHexagon { get; }

    /// <summary>
    /// Star
    /// </summary>
    string ShapeStar { get; }

    /// <summary>
    /// Heart
    /// </summary>
    string ShapeHeart { get; }

    /// <summary>
    /// Turn:
    /// </summary>
    string Rotation { get; }

    /// <summary>
    /// Turn the image a quarter to the left (Shift+R)
    /// </summary>
    string RotateLeftTooltip { get; }

    /// <summary>
    /// Turn the image a quarter to the right (R)
    /// </summary>
    string RotateRightTooltip { get; }

    /// <summary>
    /// Select a placeholder with an image to give it a border or an effect.
    /// </summary>
    string NoSelectedImage { get; }

    /// <summary>
    /// Effect:
    /// </summary>
    string Effect { get; }

    /// <summary>
    /// None
    /// </summary>
    string EffectNone { get; }

    /// <summary>
    /// Black and white
    /// </summary>
    string EffectGrayscale { get; }

    /// <summary>
    /// Sepia
    /// </summary>
    string EffectSepia { get; }

    /// <summary>
    /// Border:
    /// </summary>
    string BorderWidth { get; }

    /// <summary>
    /// Border color:
    /// </summary>
    string BorderColor { get; }

    /// <summary>
    /// Choose the border color
    /// </summary>
    string ChooseBorderColor { get; }

    /// <summary>
    /// Apply to all placeholders
    /// </summary>
    string ApplyToAll { get; }

    /// <summary>
    /// Give all placeholders the shape, and all images the effect and border of the selected placeholder
    /// </summary>
    string ApplyToAllTooltip { get; }

    /// <summary>
    /// Spacing:
    /// </summary>
    string Spacing { get; }

    /// <summary>
    /// Margin:
    /// </summary>
    string Margin { get; }

    /// <summary>
    /// Rounded corners:
    /// </summary>
    string CornerRadius { get; }

    /// <summary>
    /// Background:
    /// </summary>
    string Background { get; }

    /// <summary>
    /// Choose the background color
    /// </summary>
    string ChooseBackground { get; }

    /// <summary>
    /// Background image:
    /// </summary>
    string BackgroundImage { get; }

    /// <summary>
    /// Choose...
    /// </summary>
    string ChooseBackgroundImage { get; }

    /// <summary>
    /// Choose an image file which covers the collage behind the images, it is added to the images; or right click an image in the list
    /// </summary>
    string ChooseBackgroundImageTooltip { get; }

    /// <summary>
    /// No background image
    /// </summary>
    string NoBackgroundImage { get; }

    /// <summary>
    /// The background image is a normal image of the list again, the background color shows
    /// </summary>
    string NoBackgroundImageTooltip { get; }

    /// <summary>
    /// {0} px
    /// </summary>
    string Pixels { get; }

    /// <summary>
    /// Open in editor
    /// </summary>
    string OpenInEditor { get; }

    /// <summary>
    /// Open the collage in the editor, every image is an element of its own there
    /// </summary>
    string OpenInEditorTooltip { get; }

    /// <summary>
    /// Export to...
    /// </summary>
    string Export { get; }

    /// <summary>
    /// Choose a destination for the collage in a window with a preview, a search and all destinations
    /// </summary>
    string ExportTooltip { get; }

    /// <summary>
    /// Save as...
    /// </summary>
    string Save { get; }

    /// <summary>
    /// Copy
    /// </summary>
    string Copy { get; }

    /// <summary>
    /// Adding image {0} of {1}: {2}
    /// </summary>
    string Loading { get; }

    /// <summary>
    /// Loading {0}
    /// </summary>
    string LoadingImage { get; }

    /// <summary>
    /// Added {0} image(s) to the collage.
    /// </summary>
    string Added { get; }

    /// <summary>
    /// Copied the collage ({0} × {1} pixels) to the clipboard.
    /// </summary>
    string Copied { get; }

    /// <summary>
    /// Making the collage ({0} × {1} pixels)...
    /// </summary>
    string Making { get; }

    /// <summary>
    /// Could not add "{0}": {1}
    /// </summary>
    string AddFailed { get; }

    /// <summary>
    /// The clipboard has no image.
    /// </summary>
    string NoClipboardImage { get; }

    /// <summary>
    /// Place at least one image into a placeholder first.
    /// </summary>
    string NothingPlaced { get; }

    /// <summary>
    /// The collage could not be made: {0}
    /// </summary>
    string ExportFailed { get; }

    /// <summary>
    /// Background
    /// </summary>
    string BackgroundBadge { get; }

    /// <summary>
    /// Use as background
    /// </summary>
    string UseAsBackground { get; }

    /// <summary>
    /// Not saved
    /// </summary>
    string NotSaved { get; }

    /// <summary>
    /// Only in this window (a capture, a pasted or dropped image): save it so it isn't lost when the window is closed
    /// </summary>
    string NotSavedTooltip { get; }

    /// <summary>
    /// Remove this image
    /// </summary>
    string RemoveThisImage { get; }

    /// <summary>
    /// Save image as...
    /// </summary>
    string SaveImageAs { get; }

    /// <summary>
    /// Save images...
    /// </summary>
    string SaveImages { get; }

    /// <summary>
    /// Save the images which are only in this window (captures, pasted or dropped images) into a folder
    /// </summary>
    string SaveImagesTooltip { get; }

    /// <summary>
    /// Choose the folder for the images
    /// </summary>
    string SaveImagesTitle { get; }

    /// <summary>
    /// Saved {0} image(s) to {1}.
    /// </summary>
    string SavedImages { get; }

    /// <summary>
    /// Save the collage as an image, as a template (.gsct: layout and look without images), or the whole collage with its images (.gscz) which can be opened again
    /// </summary>
    string SaveTooltip { get; }

    /// <summary>
    /// Collage with images
    /// </summary>
    string CollageFile { get; }

    /// <summary>
    /// Saved {0}.
    /// </summary>
    string Saved { get; }

    /// <summary>
    /// Could not save "{0}": {1}
    /// </summary>
    string SaveFailed { get; }

    /// <summary>
    /// Open...
    /// </summary>
    string Open { get; }

    /// <summary>
    /// Open a saved collage (.gscz) or template (.gsct)
    /// </summary>
    string OpenTooltip { get; }

    /// <summary>
    /// Open a collage or template
    /// </summary>
    string OpenTitle { get; }

    /// <summary>
    /// Opened {0}.
    /// </summary>
    string Opened { get; }

    /// <summary>
    /// Could not open "{0}": {1}
    /// </summary>
    string OpenFailed { get; }

    /// <summary>
    /// {0} image(s) of the collage could not be read.
    /// </summary>
    string OpenMissingImages { get; }

    /// <summary>
    /// {0} image(s) are only in this window (captures, pasted or dropped images) and are lost when it is closed. Save them first?
    /// </summary>
    string CloseQuestion { get; }

    /// <summary>
    /// Save images...
    /// </summary>
    string CloseSave { get; }

    /// <summary>
    /// Save collage...
    /// </summary>
    string CloseSaveCollage { get; }

    /// <summary>
    /// Close without saving
    /// </summary>
    string CloseDiscard { get; }

    /// <summary>
    /// Cancel
    /// </summary>
    string CloseCancel { get; }

    /// <summary>
    /// Title:
    /// </summary>
    string CollageTitle { get; }

    /// <summary>
    /// A title above the images, in a band of its own; only for this collage
    /// </summary>
    string CollageTitleTooltip { get; }

    /// <summary>
    /// Step numbers on the images
    /// </summary>
    string StepNumbers { get; }

    /// <summary>
    /// Every image shows its number (1, 2, 3, ... in the order of the placeholders) in its top left corner, e.g. for the steps of a task
    /// </summary>
    string StepNumbersTooltip { get; }

    /// <summary>
    /// Caption:
    /// </summary>
    string Caption { get; }

    /// <summary>
    /// A text on the bottom of the image, it moves with the image
    /// </summary>
    string CaptionTooltip { get; }

    /// <summary>
    /// Drag to make the columns or rows on both sides larger or smaller, double click to make them equal again (Alt+arrow on a placeholder)
    /// </summary>
    string DividerTooltip { get; }

    /// <summary>
    /// Shadow:
    /// </summary>
    string Shadow { get; }

    /// <summary>
    /// A soft shadow behind every image, to the bottom right
    /// </summary>
    string ShadowTooltip { get; }

    /// <summary>
    /// Blurred image around the images
    /// </summary>
    string BlurredFill { get; }

    /// <summary>
    /// The space around an image which doesn't fill its placeholder shows a blurred copy of it instead of the background
    /// </summary>
    string BlurredFillTooltip { get; }

    /// <summary>
    /// Before and after
    /// </summary>
    string LayoutBeforeAfter { get; }

    /// <summary>
    /// Before
    /// </summary>
    string LabelBefore { get; }

    /// <summary>
    /// After
    /// </summary>
    string LabelAfter { get; }

    /// <summary>
    /// Free: move, resize and tilt every image
    /// </summary>
    string LayoutFreeform { get; }

    /// <summary>
    /// Drag an image to move it, its corner to resize it and the round handle to tilt it. Images can lie over each other. To show another part of an image, zoom in with the wheel and drag it with Ctrl held down (or Shift+arrow).
    /// </summary>
    string FreeformHint { get; }

    /// <summary>
    /// Size:
    /// </summary>
    string FrameSize { get; }

    /// <summary>
    /// How large the image is, compared to the shorter side of the collage (Alt+plus, Alt+minus)
    /// </summary>
    string FrameSizeTooltip { get; }

    /// <summary>
    /// {0} %
    /// </summary>
    string Percent { get; }

    /// <summary>
    /// Tilt:
    /// </summary>
    string Tilt { get; }

    /// <summary>
    /// Tilt the image, in degrees (Alt+, and Alt+.)
    /// </summary>
    string TiltTooltip { get; }

    /// <summary>
    /// {0}°
    /// </summary>
    string Degrees { get; }

    /// <summary>
    /// Bring to front
    /// </summary>
    string BringToFront { get; }

    /// <summary>
    /// Send to back
    /// </summary>
    string SendToBack { get; }

    /// <summary>
    /// Put the image over all others (Page Up)
    /// </summary>
    string BringToFrontTooltip { get; }

    /// <summary>
    /// Put the image under all others (Page Down)
    /// </summary>
    string SendToBackTooltip { get; }

    /// <summary>
    /// Drag to resize the image
    /// </summary>
    string ResizeHandle { get; }

    /// <summary>
    /// Drag to tilt the image (Shift: 15°)
    /// </summary>
    string TiltHandle { get; }

    /// <summary>
    /// Scattered, as at the start
    /// </summary>
    string ArrangeGrid { get; }

    /// <summary>
    /// Grow to fit all images
    /// </summary>
    string GrowToFit { get; }

    /// <summary>
    /// The result gets as large as needed for all images, also the ones over the edge; otherwise they are cut at the edge. A background image keeps the size of the collage.
    /// </summary>
    string GrowToFitTooltip { get; }

    /// <summary>
    /// Font:
    /// </summary>
    string Font { get; }

    /// <summary>
    /// The font of the title, the captions and the step numbers
    /// </summary>
    string FontTooltip { get; }

    /// <summary>
    /// Caption size:
    /// </summary>
    string CaptionSize { get; }

    /// <summary>
    /// How large the captions are, compared to the size which fits the image
    /// </summary>
    string CaptionSizeTooltip { get; }

    /// <summary>
    /// Collage template
    /// </summary>
    string TemplateFile { get; }

    /// <summary>
    /// Arrange...
    /// </summary>
    string Arrange { get; }

    /// <summary>
    /// Put all images into a shape, e.g. a heart or a star, or scatter them as at the start; the images can be moved afterwards
    /// </summary>
    string ArrangeTooltip { get; }

    /// <summary>
    /// Zoom in (Ctrl+plus or Ctrl+mouse wheel)
    /// </summary>
    string ViewZoomIn { get; }

    /// <summary>
    /// Zoom out (Ctrl+minus or Ctrl+mouse wheel)
    /// </summary>
    string ViewZoomOut { get; }

    /// <summary>
    /// Show the whole collage (Ctrl+0)
    /// </summary>
    string ViewFit { get; }

    /// <summary>
    /// The zoom of the view. Drag with the middle mouse button, or beside the collage, to move the view.
    /// </summary>
    string ViewPanHint { get; }

    /// <summary>
    /// File name for Save as:
    /// </summary>
    string SettingsFileName { get; }

    /// <summary>
    /// A template like the file name pattern on the Output page, the title is "Collage". Empty: the file name pattern of Greenshot.
    /// </summary>
    string SettingsFileNameHint { get; }

    /// <summary>
    /// Size, layout and look are set in the collage window and kept for the next collage.
    /// </summary>
    string SettingsLookHint { get; }

    /// <summary>
    /// Save and copy
    /// </summary>
    string SettingsSave { get; }

    /// <summary>
    /// Image format for Save as:
    /// </summary>
    string SettingsSaveFormat { get; }

    /// <summary>
    /// JPG and WebP quality:
    /// </summary>
    string SettingsJpgQuality { get; }

    /// <summary>
    /// PNG compression (1 fast, 9 small):
    /// </summary>
    string SettingsPngLevel { get; }

    /// <summary>
    /// Also copy as PNG (slow for a large collage)
    /// </summary>
    string SettingsCopyPng { get; }

    /// <summary>
    /// A collage is much larger than a screenshot, so it has its own settings. Copy places a bitmap on the clipboard, which every application can paste.
    /// </summary>
    string SettingsSaveHint { get; }

    /// <summary>
    /// Start from a layout:
    /// </summary>
    string StartFromLayout { get; }

    /// <summary>
    /// Every image goes into a placeholder of the layout, as in its drawing; the images can be moved afterwards
    /// </summary>
    string StartFromLayoutTooltip { get; }

    /// <summary>
    /// Adding image {0} of {1}: {2} (downloading, the file is only in the cloud)
    /// </summary>
    string LoadingFromCloud { get; }

    /// <summary>
    /// All in one row
    /// </summary>
    string LayoutRow { get; }

    /// <summary>
    /// All in one column
    /// </summary>
    string LayoutColumn { get; }

    /// <summary>
    /// Adjacent borders don't add up
    /// </summary>
    string SharedBorders { get; }

    /// <summary>
    /// Where two placeholders meet, each draws half of its border: the line between them is as wide as the border around them
    /// </summary>
    string SharedBordersTooltip { get; }
}
