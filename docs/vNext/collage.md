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

### Open the collage window

- *Collage...* in the menu of the tray icon.
- Send a capture to the destination **Add to collage**: from the destination picker, from the export menu of the editor, or
  as one of the destinations in the settings. The window opens when it isn't shown and the capture is added to it.

There is one collage window. Closing it discards the collage: save or open it in the editor first.

### Collect the images

The images are in the row at the top. Add them with

- *Add files...*: every image format Greenshot opens,
- dropping files from Explorer or an image from a browser onto the window,
- *Paste* or **Ctrl+V**: the image of the clipboard,
- *Capture region*: the window hides, you select a region, the capture is added,
- the destination *Add to collage*, see above.

Several files are read one after another: every file shows a placeholder with a spinner at the end of the row, replaced by its image
as soon as it is read; a progress bar under the collage shows how far it is, and all of them are one undo step. A new image goes into the first empty placeholder. A dot at the top right of an image shows that it is in a placeholder.
*Remove* (**Delete**) takes the selected image out of the collage. *Empty all* takes all images out of the placeholders; they stay in
the row of images (*Fill empty placeholders* puts them back).

### Place the images

- **Drag an image into a placeholder**, or select it and press **Enter** on a placeholder. The image that was there stays in the row at the top.
- **Swap two placeholders**: drag the number in the corner of one onto another, or **Ctrl+arrow** to swap with the placeholder before or after.
- **Empty a placeholder**: drag its number back to the row of images, or **Delete**.
- *Fill empty placeholders* puts an image into every empty placeholder: first the images which aren't used yet, then the images used
  least, again (e.g. after switching to a layout with more placeholders than images). It is only enabled when a placeholder is empty.
- The right click menu of a placeholder (or **Shift+F10**) has all of this too.

### Zoom and move an image

An image fits into its placeholder, keeping its aspect ratio: the background shows at two sides when the shapes differ.

- **Mouse wheel** over the placeholder, or **+** and **-**: zoom in and out, the point under the mouse stays where it is.
- An image with space around it, or larger than its placeholder, is **moved with the mouse**, or with **Shift+arrow**. A larger image
  always covers the placeholder; a smaller one can be moved in the space around it. Drag the number in the corner to swap placeholders.
- **R** turns the image a quarter to the right, **Shift+R** to the left (also in the right click menu and under *Selected placeholder*).
- **0** fits the image again, **F** zooms it to fill the placeholder (cut at two sides).

Zoom and position move with the image when placeholders are swapped.

### Border and effect of an image

Select a placeholder with an image: *Selected placeholder* on the right gives it

- a **shape**: rectangle (with the rounded corners of *Look*), ellipse, diamond, hexagon, star or heart. The shape belongs to the
  placeholder, it stays when images are swapped; the visible part of the image is cut to it and the border follows it,
- an **effect**: *Black and white* or *Sepia*,
- a **border** on the edge of the image, with its width and color (choosing a color gives a border of 4 pixels when it had none).

*Apply to all placeholders* gives every placeholder the shape, and every image the effect and border, of the selected one. Border and effect move with the image when
placeholders are swapped; an image placed into a placeholder takes over the border and effect of the image it replaces.

### Layout, size and look

- **Layout**: *Smart* (the first one, in the accent color with sparkles) and *A placeholder for every image* grow with the images.
  *Smart* has a placeholder for every image,
  each in the shape of its image, so no image is cut and no placeholder has bars: the collage is cut again and again, side by side or
  above each other, and the cuts which fill the collage best are taken (images of similar size are preferred). What the images can't
  fill stays as background, equally on both sides. Swapping or turning images changes the arrangement. *Best order* (under the
layouts, only with *Smart*) puts the images into the order which fills the collage best; pressed again it takes the next good order
("Order 2 of 8"), and after the last one the best again. Every press can be undone. The others have a fixed
  number of placeholders.
  Switching to a layout with fewer placeholders keeps the images of the others: switching back brings them back.
- **Size**: width and height in pixels (16 to 10000), a preset, or *Swap width and height*.
- **Images in their own size (1:1)**: the columns and rows get as large as the largest image needs, so that one is shown in its own
  size; the other placeholders follow the layout and their images are fitted into them as always. That gives the size of the collage
  (width and height can't be entered then). With *Smart* the size grows until no image is made smaller. At most 10000 pixels.
- **Look**: the spacing between the images, the margin around them, rounded corners and the background color. A background with
  transparency gives a collage with transparency.
- **Background image**: *Choose...* an image which covers the whole collage behind the images (keeping its aspect ratio, cut at two
  sides), *Remove* shows the background color again. It belongs to this collage only and isn't kept in greenshot.ini.

The layout, size and look are kept in greenshot.ini for the next collage.

### What to do with it

- **Open in editor**: the background is the capture, every image an element of its own, so you can still move, resize or annotate them.
- **Save as...**: the file dialog of Greenshot with its formats.
- **Copy**: to the clipboard.
- A large collage takes a moment: the status line says that the collage is being made, with a running progress bar.
- **Export to...**: the destination window with a preview, a search and all destinations (also of plugins). Choosing the editor there
  gives the editable version, like *Open in editor*.

### Undo

**Undo** (**Ctrl+Z**) takes back the last change: adding or removing images, placing, swapping or emptying, zoom and move, border and
effect, layout, size and look. **Redo** (**Ctrl+Y** or **Ctrl+Shift+Z**) does it again. Moving a slider, turning the mouse wheel or
dragging an image is one step; the next click or key starts a new one. The last 100 changes can be undone. In a text field these keys
change the text.

### greenshot.ini

```ini
[Collage]
Layout=auto
Width=1920
Height=1080
Spacing=16
Margin=16
CornerRadius=0
BackgroundColor=White
OriginalSize=False
```

---

## For developers

| Part | What it does |
|---|---|
| `CollagePlugin` | Registers the texts, the `[Collage]` section, the destination (only for beta testers) and the tray menu entry; owns the one window. |
| `Layouts/CollageLayout`, `CollageCell` | A layout is a grid of equal columns and rows, a placeholder covers one or more cells (like a WPF `Grid` with spans). |
| `Layouts/CollageLayouts` | The fixed layouts and the automatic one (`auto`), which has a placeholder for every image. Ids are stored in greenshot.ini, the names are `layout_<id>` in the language pack. |
| `Layouts/CollageSmartLayout` | The smart layout: a slicing tree over the images in their order (as in "Blocked Recursive Image Composition", HP Labs). For every part height = width × P + Q (spacing included), so a tree gives exact placeholders in the shape of the images. Dynamic programming over runs of images keeps 12 trees of different shapes per run; the best whole tree fills the most area with images of similar size. |
| `Rendering/CollageShapes` | The outlines of the shapes; preview and result clip to the same geometry, the border is a pen of twice the width on the outline, cut by the clip. |
| `Layouts/CollageGeometry` | Placeholders in whole pixels (margin and spacing exact), the image fitted into its placeholder times the zoom, moved by the offset, cut at the placeholder; with "1:1" zoom 1 is the image in its own size and `SizeForOriginal` gives the collage size. Used by the preview and the result, so both are the same. |
| `Rendering/CollageRenderer` | Draws the collage with WPF (antialiased rounded corners): the whole collage, the background, or one image as an element. Bgr24 without transparency, Bgra32 with it. |
| `Rendering/CollageEffects` | Black and white and sepia, pixel by pixel; the result keeps transparency only when the image has it. Each image keeps its results (`CollageImageData.WithEffect`). |
| `Rendering/CollageImages` | Reads files with the file format handlers of Greenshot, makes a preview of at most 640 pixels for the window. |
| `CollageExport` | Makes a surface (flat, or the background with an image element per placeholder) and exports it to a destination; the surface is disposed unless the editor keeps it. |
| `Destinations/CollageDestination` | *Add to collage*: renders the capture as PNG would (with its elements) and adds it to the window. |
| `ViewModels/CollageMemento` | Undo with the `IMemento` of Greenshot: a memento keeps a copy of everything the window can change (`CollageState`); restoring it returns the memento of the state before, which is the redo. Changes with the same key directly after each other merge (slider, wheel, drag) until the window seals the step on the next click or key. `CollageViewModel.UndoStep()` makes several changes one step. |
| `ViewModels`, `Views/CollageWindow` | The window. A drag inside the window keeps the dragged item in a field, the data object only marks it. |

Tests: `Greenshot.Tests/Collage/CollageGeometryTests`, `CollageEffectsTests`, `CollageUndoTests` (undo, redo, merging, 1:1 size, rotation, shapes), `CollageSmartLayoutTests`, `CollageShapesTests`.

### Next steps (not built yet)

- Own layouts, shared like the recipes in a catalog, defined in JSON with a schema.
- Moving and resizing placeholders freely: the grid layouts only swap their images; free positions come with the own layouts.
- The JSON format of own layouts will need free positions and the shapes.
- Turning images by any angle (now quarter turns).
