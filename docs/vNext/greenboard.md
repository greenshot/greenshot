# GreenBoard (prototype, beta)

Draw on the screen and point at it while you present: GreenBoard puts a see-through layer over one monitor. What you draw is
in a screen share and a recording, like everything else on that monitor. It is a prototype and only there for beta testers
(Settings, "beta tester"), and only in Debug builds for now.

## Start

- The Pause key (an option of the GreenBoard recipe in Settings > Recipes, also in the list of hotkeys; keyboards without Pause need another key there), or "GreenBoard" in the tray menu.
- It opens on the monitor under the mouse, in drawing mode.
- The hotkey again switches between drawing and the pointer.

## Drawing

| Key | |
|---|---|
| P, H, L, A, R, E, T | pen, highlighter, line, arrow, rectangle, ellipse, text |
| I | emoji: pick one in the emoji picker of the editor, each click places it; its size follows the thickness |
| K | stamp: pick one of the stamps of the Stamps plugin (beta), each click places it; its size follows the thickness. *Edit stamps...* at the top opens the stamps of the Stamps plugin in a window to add, name and delete them |
| S | select: drag a drawing, text or emoji to move it; the wheel sizes a selected text or emoji |
| 1 to 7 | red, green, blue, yellow, orange, black, white |
| Mouse wheel, + and - | thicker or thinner; the wheel sets the size of the text you type or have selected |
| Ctrl+Z | undo |
| Delete | remove the selection, without one clear all |
| C | hide the mouse cursor while drawing, a dot in the colour and thickness shows where you draw |
| Space | pointer |
| V | a camera or capture card as the background instead of the desktop, V again for the desktop; right click on its button picks the device |
| M | next monitor |
| F1 or ? | the keys |
| Esc | end the selection, without one close GreenBoard (the drawings are gone) |

The toolbar at the bottom has the same (its tooltips open above it, where a large mouse pointer doesn't cover them), drag it by its grip (or anywhere outside its buttons) to move it. Text: click where it goes, type, Enter or Esc finishes it (Shift+Enter for a new line).

## Pointer

The clicks and keys go to the applications below, the drawings stay and a red dot follows the mouse. Use it to
change slides, scroll or click without closing GreenBoard. The mouse cursor stays visible here: it is over the other applications. The hotkey switches
back to drawing.

## Camera or capture card as the background

V (or the ▣ button) shows the live picture of a camera or capture card over the whole monitor, and you draw on it like on the
desktop. It starts with the device and format used last by the capture from a camera or capture card, a right click on the button
lists the devices. The picture goes from the graphics card to the screen (`CaptureDeviceSource` and `LiveCaptureImage`, see
[live-capture-for-plugins.md](live-capture-for-plugins.md)). The pointer mode still sends the clicks to the applications under
the board.

## How it works

The window is a `SeeThroughWindow` of Greenshot.Base (see [live-capture-for-plugins.md](live-capture-for-plugins.md)): drawn by
the graphics card, see-through where nothing is drawn, `IsClickThrough` for the pointer. The hotkey and the menu entry are a
built-in recipe of the plugin (`recipe_greenboard`, step `GreenBoard`).

## Not in the prototype yet

See the assessment of the presentation tools: capture of the screen with the drawings into the editor, freeze, zoom, spotlight,
toolbar and help on another monitor, fading ink, a timer, the settings page and the other 39 languages.
