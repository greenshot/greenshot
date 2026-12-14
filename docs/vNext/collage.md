# Collage

A collage puts several images into one: screenshots of the steps of a task, a before and after, a set of product pictures.
You collect the images, choose a layout, drag the images into its placeholders, zoom and move them there, and give the
collage its size and look. The result is saved, copied, or opened in the editor, where every image is still an element of its own.
The plugin is `Greenshot.Plugin.Collage`, a **beta** feature of the full Greenshot (not in Greenshot Light).

- [For users](#for-users)
- [For developers](#for-developers)

---

## For users

### Turn it on

The collage is only there for beta testers: in the settings, *Expert*, check *Enable beta-test features*
(`BetaTester=True` in `[Core]` of greenshot.ini). The installer has it as *Collage plug-in (beta)*, in the full and the custom installation.
When the window opens (once while Greenshot runs) a message says so: the collage is experimental, and it isn't decided yet whether it will be part of the final Greenshot.

### Open the collage window

- *Collage...* in the menu of the tray icon. It comes from the built-in recipe *Collage*, which can also have a hotkey: in the settings,
  *Recipes*, *Collage* (none by default).
- Send a capture to the destination **Add to collage**: from the destination picker, from the export menu of the editor, or
  as one of the destinations in the settings. The window opens when it isn't shown and the capture is added to it.
- Open a saved collage (`.gscz`) or collage template (`.gsct`) with a double click: the installer registers both file types, the file
  opens in the collage window. This works also without the beta-test features, the window then says that the collage is experimental (like for beta testers, a message to click away, once while Greenshot runs).

There is one collage window. Closing it discards the collage: save it (see *Save as...*) or open it in the editor first. When it has
images which are only in the window (captures, pasted or dropped images), closing it asks first: *Save images...* into a folder,
*Save collage...* (`.gscz`), *Close without saving* or *Cancel*.

### Collect the images

The images are in the row at the top. The buttons above it show only an icon, their name is in the tooltip (and read by screen
readers); the icons are the ones Greenshot uses for the same action, a symbol of Windows where Greenshot has none. Add images with

- *Add files...*: every image format Greenshot opens,
- dropping files from Explorer or an image from a browser onto the window,
- *Paste* or **Ctrl+V**: the image of the clipboard,
- *Capture region*: the window hides, you select a region, the capture is added,
- *Camera*: the live picture of a camera or capture card opens; every capture from it is added. Switch off *Close after capture*
  there to take several pictures one after the other,
- the destination *Add to collage*, see above.

Several files are read one after another: every file shows a placeholder with a spinner at the end of the row, replaced by its image
as soon as it is read; a progress bar under the collage shows how far it is, and all of them are one undo step. A new image goes into the first empty placeholder.
On an image in the row:

- a dot at the top left: it is in a placeholder,
- the **x** at the top right (or *Remove*, **Delete**) takes it out of the collage,
- *Background*: it is the background image,
- *Not saved*: it is only in this window (a capture, a pasted or dropped image). Its right click menu has *Save image as...*;
  *Save images...* (next to *Add files...*, only shown then) saves all of them as PNG into a folder. Saving the collage (`.gscz`) keeps
  them too.

The right click menu of an image (or **Shift+F10**) has *Use as background*, *Save image as...* and *Remove this image*.
*Empty all* takes all images out of the placeholders; they stay in the row of images (*Fill empty placeholders* puts them back).

### Place the images

- **Drag an image into a placeholder**, or select it and press **Enter** on a placeholder. The image that was there stays in the row at the top.
- **Swap two placeholders**: drag the number at the top of one onto another, or **Ctrl+arrow** to swap with the placeholder before or after.
- **Empty a placeholder**: the **x** at its top right, drag its number back to the row of images, or **Delete**.
- *Fill empty placeholders* puts an image into every empty placeholder: first the images which aren't used yet, then the images used
  least, again (e.g. after switching to a layout with more placeholders than images). It is only enabled when a placeholder is empty.
- The right click menu of a placeholder (or **Shift+F10**) has all of this too.

### Zoom and move an image

An image fits into its placeholder, keeping its aspect ratio: the background shows at two sides when the shapes differ.

- **Mouse wheel** over the placeholder, or **+** and **-**: zoom in and out, the point under the mouse stays where it is.
- An image with space around it, or larger than its placeholder, is **moved with the mouse**, or with **Shift+arrow**. A larger image
  always covers the placeholder; a smaller one can be moved in the space around it. Drag the number at the top to swap placeholders.
- **R** turns the image a quarter to the right, **Shift+R** to the left (also in the right click menu and under *Selected placeholder*).
- **0** fits the image again, **F** zooms it to fill the placeholder (cut at two sides).

Zoom and position move with the image when placeholders are swapped.

### Border and effect of an image

Select a placeholder with an image: *Selected placeholder* on the right gives it

- a **shape**: rectangle (with the rounded corners of *Look*), ellipse, diamond, hexagon, star or heart. The shape belongs to the
  placeholder, it stays when images are swapped; the visible part of the image is cut to it and the border follows it,
- an **effect**: *Black and white* or *Sepia*,
- a **border** on the edge of the image, with its width and color (choosing a color gives a border of 4 pixels when it had none),
- a **caption**: a line of text on a dark band at the bottom of the image, inside its border and cut to its shape. It moves with the image.
  *Caption size* below it sets the size of all captions (see *Font and Caption size*).

*Apply to all placeholders* gives every placeholder the shape, and every image the effect and border, of the selected one. Border and effect move with the image when
placeholders are swapped; an image placed into a placeholder takes over the border and effect of the image it replaces.

### Layout, size and look

The sections on the right (*Layout*, *Size*, *Look*, *Selected placeholder*) fold up with a click on their heading (or **Space** on it),
while the window is open.

- **Layout**: *Smart* (the first one, in the accent color with sparkles), *A placeholder for every image*, *All in one row* and
  *All in one column* grow with the images: the row and the column get a placeholder for every image, side by side or above each other.
  *Smart* has a placeholder for every image,
  each in the shape of its image, so no image is cut and no placeholder has bars: the collage is cut again and again, side by side or
  above each other, and the cuts which fill the collage best are taken (images of similar size are preferred). What the images can't
  fill stays as background, equally on both sides. Swapping or turning images changes the arrangement. The others have a fixed
  number of placeholders.
- **Optimize** (under the layouts, not with *Free* or 1:1) makes the collage fit its images, nothing is cut and margin and spacing
  stay: with columns and rows every image goes into the placeholder whose shape fits it best, the columns and rows get the sizes in
  which the images fill them best, and the shorter side of the collage gets the length the images need (the longer side stays). The
  status line tells how much of the collage the images cover. With *Smart* it puts the images into the order which fills the collage
  best and removes the background the images can't fill; pressed again it takes the next good order ("Order 2 of 8"), and after the
  last one the best again. Every press can be undone.
  Switching to a layout with fewer placeholders keeps the images of the others: switching back brings them back.
- **Free**: every image lies where you put it, in the shape of the image, and images can lie over each other. They start on a grid,
  slightly larger than their space and slightly tilted, like photos thrown on a table. Drag an image to move it; the selected image has
  a square handle on its corner to resize it and a round one to tilt it (with **Shift** in steps of 15 degrees). *Size* and *Tilt* under
  *Selected placeholder* do the same, and so do **Alt+arrow** (move), **Alt+plus**/**Alt+minus** (size) and **Alt+comma**/**Alt+period**
  (tilt). *Bring to front* (**Page Up**) and *Send to back* (**Page Down**) put an image over or under the others. No dividers here; in
  the editor a tilted image is an element with its caption and step number on it.
  A dragged image snaps when an edge or its middle comes near (6 pixels on the screen) an edge or the middle of another image or of the
  collage: beside another image edge to edge or with the *Spacing* between them, on the same line, or so far over an image with a border that both borders are one line.
  Resizing snaps the same way, and to the width or height of another image. A line in the accent color shows what it snapped to. Hold
  **Alt** while dragging to place an image without snapping (as in GreenBoard); the keyboard keys never snap.
  The arrangement is made in the pixels of the images themselves: *Size* 100 % is an image in its own size (1:1), and the images keep
  their sizes compared to each other. The collage is the arrangement scaled evenly to fit the chosen size, centered, with the margin
  around it; with *Full resolution (images 1:1)* it isn't scaled, the collage gets as large as the arrangement (at most 16383 pixels,
  else scaled down). Nothing is ever cut: an image moved over the edge makes the arrangement larger, and the collage scales it down.
  While an image is dragged the scale stays, it fits again when the image is dropped. A background image covers the whole collage as
  in the other layouts.
  *Start from a layout* shows the drawings of all other layouts (also *Smart*), the same as in the list of layouts: a click puts every
  image into one of the placeholders of that layout, as the drawing shows, in its own shape and upright. Images the layout has no
  placeholder for stay where they are. One undo step, the images can be moved afterwards.
  *Arrange...* is another start, one undo step:
  - a shape: all images in a heart, a circle, a star, a diamond, a hexagon or tidy rows (*Rectangle*), upright and as large as the
    shape allows: a few images go along the outline of the shape (the heart starts in its dip at the top), many fill it.
  - *Scattered, as at the start* brings back the starting grid.
  To show another part of an image, zoom in with the wheel and drag it with **Ctrl** held down (or **Shift+arrow**).
- **Before and after**: two placeholders side by side, labeled *Before* and *After* (in the language of Greenshot). An own caption
  replaces the label; delete the caption to bring the label back.
- **Dividers**: drag the line between two columns or rows (it shows under the mouse, in the spacing) to make one larger and the other
  smaller; a double click makes them equal again; **Alt+arrow** on a placeholder moves the divider at its edge. Not with *Smart* (it
  follows the images) and not with 1:1 (the images decide). Another layout starts with equal columns and rows again.
- **Size for**: what the collage is for decides its size, nobody needs to know how many pixels a screen or a print needs:
  - *Screen and sharing* (the default): the longer side 1920 pixels, sharp on a Full HD screen, fine for chat, mail and the web,
  - *Social media*: the sizes the networks show without scaling: *Square post (1:1)* 1080 × 1080, *Portrait post (4:5)*
    1080 × 1350, *Story or reel (9:16)* 1080 × 1920, *Link preview (1.91:1)* 1200 × 630,
  - *Large screen (4K)*: the longer side 3840 pixels,
  - *Print (300 dpi)*: the size of a *Paper* (10 × 15 cm, 13 × 18 cm, A4, A3, US Letter) at 300 dpi, e.g. A4 is 3508 × 2480,
  - *Full resolution (images 1:1)*: see below,
  - *Exact pixels*: width and height (16 to 16383) are entered, *Swap width and height* turns them.

  The *Shape* of screen, large screen and print: *Landscape* (16:9 or the paper), *Portrait*, *Square* (fits on the screen or paper) or *Free*:
  the proportions the collage has now, only the longer side follows; in the free layout *Free* takes the proportions of the
  arrangement. *Optimize* changes the proportions, the shape becomes *Free*;
  a size the purpose can't make (e.g. from a saved collage or the compact smart layout) becomes *Exact pixels*.
  Below it the size in pixels, and about how large the file gets in the format of *Save as*; from 40 megapixels on it says, in the
  warning color, that copying and saving take a while.
- **Full resolution (images 1:1)**: the columns and rows get as large as the largest image needs, so that one is shown in its own
  size; the other placeholders follow the layout and their images are fitted into them as always. That gives the size of the collage
  (width and height can't be entered then). With *Smart* the size grows until no image is made smaller. In the free layout the
  collage is the arrangement in its own pixels, see *Free*. At most 16383 pixels.
- **Look**: the spacing between the images, the margin around them, rounded corners and the background color. A background with
  transparency gives a collage with transparency.
  Spacing, margin, corners, borders and shadow are pixels of a collage of screen size (the longer side 1920 pixels) and grow with a
  larger collage, so it looks the same in every size: in 4K (3840) a margin of 16 is 32 pixels. A smaller collage (a social media post,
  a small collage in *Full resolution*) keeps the pixels as entered, so a border of 10 is 10 pixels. With *Full resolution* the size
  the images need decides.
- **Adjacent borders don't add up**: where two images with a border touch (spacing 0), each draws only half of its border, so the
  line between them is as wide as the border around them; with a spacing of 0, a margin of 0 and a border on every image this gives
  a frame with lines of the same width everywhere. Only for rectangles, not in the free layout. Off by default.
- Every slider has a box with its value next to it: type a value and press **Enter** (or leave the box), **Escape** takes the value
  back, **Up** and **Down** change it in small steps.
- **Font** and **Caption size**: the font of the title, the captions and the step numbers (every installed font, shown in itself), and
  the size of all captions from 50 to 300 % of the size which fits the image (under *Selected placeholder*, below the caption). In
  the editor the texts get the same font.
- **Shadow**: a soft shadow behind every image, to the bottom right, in pixels (0 for none). It follows the shape of the image, an image
  over another one shadows it. In the editor the shadow is part of the image element.
- **Blurred image around the images**: the space around an image which doesn't fill its placeholder shows a blurred, slightly darker
  copy of the image instead of the background; shape, border, caption and step number then follow the whole placeholder.
- **Title**: a line of text in a band of its own above the placeholders, dark on a light background and white on a dark one or on a
  background image. It belongs to this collage only.
- **Step numbers on the images**: every image shows its number in a circle in its top left corner, 1, 2, 3, ... over the placeholders
  with an image, in their order (swapping changes the numbers). Kept in greenshot.ini (`StepNumbers`).
- **Background image**: one of the images of the row covers the whole collage behind the placeholders (keeping its aspect ratio, cut at two
  sides). *Use as background* in the right click menu of an image (or **B**) chooses it, *Choose...* adds an image file to the row as
  background; the image is marked *Background*. *Smart* and *A placeholder for every image* make no placeholder for it.
  *No background image* (or *Use as background* again) makes it a normal image again, removing the image removes the background.
  It belongs to this collage only and isn't kept in greenshot.ini.

The layout, size and look are kept in greenshot.ini for the next collage. The drawings of the layouts have the shape of the size
which is set and use the images of the collage, they don't change when another layout is chosen.

### Zoom the view

The preview fits into the window. **Ctrl+mouse wheel** zooms the view around the mouse, **Ctrl+plus** and **Ctrl+minus** around its
middle, and the buttons at the bottom right of the preview do the same; they show the zoom compared to the pixels of the collage
(100 % is its own size). Drag with the **middle mouse button**, or with the left one beside the collage, to move the view.
*Show the whole collage* (**Ctrl+0**) fits it again. The view changes
nothing of the collage and is no undo step.

### What to do with it

- **Open in editor**: the background is the capture, every image an element of its own, so you can still move, resize or annotate them;
  title, captions and step numbers are text elements.
- **Save as...**: the file dialog of Greenshot with its image formats (the Greenshot format keeps every image as an element), plus
  - *Collage template* (`.gsct`, Greenshot collage template, JSON): layout, size, look, and the shape, effect and border of every
    placeholder, without images,
  - *Collage with images* (`.gscz`, Greenshot collage zip): the same JSON with the images, which image is in which placeholder with
    its zoom, position and rotation, and the background image, plus the image files (as they were read, captures as PNG).

  The suggested file name: the file name pattern of Greenshot (*Output* page of the settings) with the title *Collage*, in the folder
  Greenshot last saved to. An own pattern for collages is on the *Plugins* page of the settings, under Collage (*File name for Save
  as*, `FileNameTemplate` in greenshot.ini): the same variables, e.g. `${payload.time:yyyy-MM-dd} ${payload.title}`; empty
  uses the pattern of Greenshot. Exports to destinations (e.g. *File*) use the pattern of Greenshot.

  A collage is much larger than a screenshot, so *Save as* has its own format and quality, also on the *Plugins* page: JPG at
  quality 90 is suggested (`OutputFileFormat`, `OutputFileJpgQuality`, also used for WebP), and PNG is written at compression
  level 3 (`OutputFilePngCompressionLevel`; 9 makes the file a bit smaller but takes much longer for a large collage).
- **Open...** (at the top), dropping a `.gscz` or `.gsct` onto the window, a double click on one, or *Open image from file* in the
  tray menu: a collage brings back everything
  as it was saved, a template keeps the images and their placeholders and takes the rest. Both can be undone. A collage is known by
  what is in the file (a zip), so a renamed file still opens.
- **Copy**: to the clipboard as a bitmap (DIB), which every application can paste and which is placed in under a second, even
  for a large collage; a transparent collage also gets a DIBV5 with its transparency. *Also copy as PNG* on the *Plugins* page adds
  a PNG (compression level 1, `ClipboardPngCompressionLevel`), which takes several seconds for a large collage. The clipboard
  settings of Greenshot aren't used, there is no HTML.
- A large collage takes a moment: the status line says that the collage is being made, with a running progress bar.
- **Export to...**: the destination window with a preview, a search and all destinations (also of plugins). Choosing the editor there
  gives the editable version, like *Open in editor*.

### Undo

**Undo** (**Ctrl+Z**) takes back the last change: adding or removing images, placing, swapping or emptying, zoom and move, border and
effect, layout, size and look. **Redo** (**Ctrl+Y** or **Ctrl+Shift+Z**) does it again. Moving a slider, turning the mouse wheel or
dragging an image is one step; the next click or key starts a new one. The last 100 changes can be undone. In a text field these keys
change the text.

### The collage file

`collage.json` in the `.gscz` zip (a `.gsct` template has the same JSON without `images`, `background` and the image of the placeholders):

```json
{
  "format": "greenshot-collage",
  "version": 2,
  "kind": "collage",
  "layout": "grid_2x2",
  "width": 1920,
  "height": 1080,
  "originalSize": false,
  "spacing": 16,
  "margin": 16,
  "cornerRadius": 0,
  "sharedBorders": false,
  "backgroundColor": "#FFFFFFFF",
  "title": "How to export",
  "stepNumbers": true,
  "placeholders": [
    { "shape": "Rectangle", "image": 0, "zoom": 1.5, "offsetX": -20, "offsetY": 0, "rotation": 90, "effect": "None", "borderWidth": 0, "borderColor": "#FFFFFFFF", "caption": "Open the menu" },
    { "shape": "Heart" }
  ],
  "images": [
    { "name": "Capture", "file": "images/01-Capture.png" },
    { "name": "photo", "file": "images/02-photo.jpg", "source": "C:\\Pictures\\photo.jpg" }
  ],
  "background": 1
}
```

In the free layout a placeholder also has `"frame": { "x": 640, "y": 360, "length": 800, "angle": -6 }`: the center of the image and
its longer side in pixels of the arrangement (`length` equal to the longer side of the image is 1:1), and the tilt in degrees; without
a frame the image is where the free layout starts it. A layout file keeps the frames too. Version 1 files had `x` and `y` from 0 to 1
in the area of the images and `size` compared to the shorter side of that area; they are turned into pixels of the collage size saved
in the file.

Images are counted from 0, `source` is only for information (the image in the zip is used). Only the files the JSON names are read,
into memory; nothing is extracted.

### greenshot.ini

```ini
[Collage]
Layout=auto
SizePurpose=Screen
Paper=A4
SizeShape=Landscape
Width=1920
Height=1080
Spacing=16
Margin=16
CornerRadius=0
BackgroundColor=White
OriginalSize=False
StepNumbers=False
Shadow=0
BlurredFill=False
SharedBorders=False
Font=Segoe UI
CaptionSize=100
FileNameTemplate=
OutputFileFormat=jpg
OutputFileJpgQuality=90
OutputFilePngCompressionLevel=3
ClipboardFormats=DIB
ClipboardPngCompressionLevel=1
```

All settings of the collage are in this section: the size, layout and look are changed in the collage window, the file name,
format and quality of *Save as* and the PNG of *Copy* on the *Plugins* page of the settings.

---

## For developers

| Part | What it does |
|---|---|
| `CollagePlugin` | Registers the texts, the `[Collage]` section, the destination (only for beta testers), the file opener for `.gscz`/`.gsct` (for everyone, the installer registers them), the `Collage` recipe step and the built-in recipe *Collage* (tray menu entry and hotkey, for beta testers); owns the one window. |
| `Layouts/CollageLayout`, `CollageCell` | A layout is a grid of equal columns and rows, a placeholder covers one or more cells (like a WPF `Grid` with spans). |
| `Layouts/CollageLayouts` | The fixed layouts and the ones which grow with the images: the automatic one (`auto`), which has a placeholder for every image, the row (`row`) and the column (`column`). Ids are stored in greenshot.ini, the names are `layout_<id>` in the language pack. |
| `Layouts/CollageSmartLayout` | The smart layout: a slicing tree over the images in their order (as in "Blocked Recursive Image Composition", HP Labs). For every part height = width × P + Q (spacing included), so a tree gives exact placeholders in the shape of the images. Dynamic programming over runs of images keeps 12 trees of different shapes per run; the best whole tree fills the most area with images of similar size. |
| `Files/CollageFile` | The template (`.gsct`, JSON) and collage (`.gscz`, zip) files: writes a `CollageState` with System.Text.Json, reads it back into one (`ToState`), applied by `CollageViewModel.ApplyFile` as an undo step. |
| `Destinations/CollageIconProvider` | The icon of the destination and the tray entry, drawn in every size (`collage:icon`). |
| `ViewModels/CollageDividerViewModel` | A divider between columns or rows in the preview; moving it changes the weights of the two columns (`CollageGeometry.MoveDivider`), which `Calculate` uses to share the width. |
| `Rendering/CollageText` | Title band, caption band and step circle in pixels of the collage (sizes follow the collage and the image), used by the preview, the renderer and the text elements for the editor. |
| `Rendering/CollageBorders` | Adjacent borders don't add up: which sides of an image touch another one, the border width on every side (half on a shared side, the left/top half rounded down and the right/bottom half rounded up) and the ring which is filled then; the caption band lies inside the border. |
| `Rendering/CollageShapes` | The outlines of the shapes; preview and result clip to the same geometry, the border is a pen of twice the width on the outline, cut by the clip. |
| `Layouts/CollageFrame` | Where an image of the free layout is: center, longer side and tilt in pixels of the arrangement (the image's own longer side is 1:1); `Default` gives the starting grid. |
| `Layouts/CollageSnapping` | Snapping of a dragged or resized image of the free layout to the edges and middles of the other images and of the collage, and onto their borders; gives the guide lines. |
| `Layouts/CollageFreeformView` | The extent of the free arrangement and the even scale and offset which fit it into the area of the collage (at most 1 with full resolution). |
| `Layouts/CollageShapeArrangement` | Images in a shape: a honeycomb grid inside the shape (tested point by point), with the largest distance that still gives every image a point; extra points are left out in the middle. |
| `Layouts/CollageSizing` | The size from *Size for* (purpose, paper at 300 dpi, shape) and the guess of the file size shown below it. |
| `Layouts/CollageGeometry` | Placeholders in whole pixels (margin and spacing exact), the image fitted into its placeholder times the zoom, moved by the offset, cut at the placeholder; with "1:1" zoom 1 is the image in its own size and `SizeForOriginal` gives the collage size. Used by the preview and the result, so both are the same. |
| `Rendering/CollageRenderer` | Draws the collage with WPF (antialiased rounded corners): the whole collage, the background, or one image as an element. Bgr24 without transparency, Bgra32 with it. |
| `Rendering/CollageEffects` | Black and white and sepia, pixel by pixel; the result keeps transparency only when the image has it. Each image keeps its results (`CollageImageData.WithEffect`). |
| `Rendering/CollageImages` | Reads files with the file format handlers of Greenshot, makes a preview of at most 640 pixels for the window. |
| `CollageExport` | Makes a surface (flat, or the background with an image element per placeholder) and exports it to a destination; the surface is disposed unless the editor keeps it. |
| `Destinations/CollageDestination` | *Add to collage*: renders the capture as PNG would (with its elements) and adds it to the window. |
| `ViewModels/CollageMemento` | Undo with the `IMemento` of Greenshot: a memento keeps a copy of everything the window can change (`CollageState`); restoring it returns the memento of the state before, which is the redo. Changes with the same key directly after each other merge (slider, wheel, drag) until the window seals the step on the next click or key. `CollageViewModel.UndoStep()` makes several changes one step. |
| `ViewModels`, `Views/CollageWindow` | The window. A drag inside the window keeps the dragged item in a field, the data object only marks it. |

Tests: `Greenshot.Tests/Collage/CollageGeometryTests` (also frames and shape arrangements), `CollageEffectsTests`, `CollageUndoTests` (undo, redo, merging, 1:1 size, rotation, shapes, free layout), `CollageSmartLayoutTests`, `CollageShapesTests`, `CollageSnappingTests`, `CollageFileTests`, `CollageLookTests`, `CollageSizingTests`, `CollageCopyTests`.

While the collage window is open Greenshot draws with the graphics card (`HardwareRendering` in Greenshot.Base.Wpf), also when the
HardwareRendering setting is off: dragging over a large background is slow when the CPU draws it. After the window closed Greenshot is
back to software, WPF frees the Direct3D device about half a minute later, and the memory of the collage is collected a few seconds after
closing.

Opening a `.gscz` or `.gsct` from Explorer: the installer registers both types (component *Collage plug-in*) with
`greenshot-proxy.exe --file`, like the other file types. The plugin registers an `IFileOpener` (Greenshot.Base.Interfaces) for the
two file types (with their names in the language of Greenshot), for everyone (the window shows that the collage is experimental); the `OPEN_FILE` command gives such a file to
it before the recipes of the "Open file" trigger see it, and *Open image from file* lists both types and gives a chosen one to it. The *Plugins* page of the settings shows `Views/CollageSettingsView` for the `[Collage]` section (`IConfigurablePlugin`).

### Next steps (not built yet)

- Own layouts, shared like the recipes in a catalog, defined in JSON with a schema.
- Moving and resizing placeholders freely: the grid layouts only swap their images; free positions come with the own layouts.
- The JSON format of own layouts will need free positions and the shapes.
- Turning images by any angle (now quarter turns).
