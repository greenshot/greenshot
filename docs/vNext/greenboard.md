# GreenBoard (prototype, beta)

Draw on the screen and point at it while you present: GreenBoard puts a see-through layer over one monitor. What you draw is
in a screen share and a recording, like everything else on that monitor. It is a prototype and only there for beta testers
(Settings, "beta tester"), and only in Debug builds for now.

## Start

- The Pause key (an option of the GreenBoard recipe in Settings > Recipes, also in the list of hotkeys; keyboards without Pause need another key there), or "GreenBoard" in the tray menu.
- It opens on the monitor under the mouse, in drawing mode.
- The hotkey again switches between drawing and the pointer.

## Drawing

The keys are the ones of [ZoomIt](https://learn.microsoft.com/sysinternals/downloads/zoomit), with the Ctrl keys of
PowerPoint's slide show (its keyboard shortcuts for delivering a presentation) for what ZoomIt doesn't have, so a presenter knows them already.

| Key | |
|---|---|
| R, G, B, Y, O, P | pen in red, green, blue, yellow, orange, pink (ZoomIt) |
| Shift+R, G, B, Y, O, P | highlighter in that colour (ZoomIt) |
| 1 to 8 | the colours, 7 black, 8 white |
| Ctrl+P, Ctrl+I | pen, highlighter (PowerPoint) |
| Hold Shift, Ctrl, Tab, Ctrl+Shift while drawing with the pen | line, rectangle, ellipse, arrow (ZoomIt); the shapes have their own buttons too |
| T | text (ZoomIt) |
| . | emoji: pick one in the emoji picker of the editor, each click places it; its size follows the thickness |
| Ctrl+Shift+K | stamp (the key of the Stamps panel in the editor): pick one of the stamps of the Stamps plugin (beta), each click places it; its size follows the thickness. *Edit stamps...* at the top opens the stamps of the Stamps plugin in a window to add, name and delete them |
| S | select: drag a drawing, text or emoji to move it; the wheel sizes a selected text or emoji |
| Mouse wheel, arrow up and down, + and - | thicker or thinner (ZoomIt); the wheel sets the size of the text you type or have selected |
| Ctrl+Z | undo (ZoomIt) |
| E | clear all (ZoomIt, PowerPoint) |
| Delete | remove the selection, without one clear all |
| W, K | whiteboard, blackboard (ZoomIt); the same key again shows the desktop |
| C or Ctrl+H | hide the mouse cursor while drawing (Ctrl+H in PowerPoint), a dot in the colour and thickness shows where you draw |
| Space or Ctrl+A | pointer (Ctrl+A shows the pointer in PowerPoint) |
| V | a camera or capture card as the background instead of the desktop, V again for the desktop; right click on its button picks the device |
| Ctrl+L | spotlight (PowerPoint's laser pointer key): everything darker except a circle around the mouse, also in the pointer mode; Ctrl+mouse wheel sizes it |
| Ctrl+3 | clock and timer (ZoomIt's break timer key): one click counts down to the next full or half hour (two buttons with the time), or for 5 to 60 minutes; also the current time, a time of day (15:15) or a duration (10, 10:30). A running countdown gets −5, +5 or +10 minutes there; drag it to move it |
| M | next monitor |
| F1 or ? | the keys |
| Esc | end the selection, without one close GreenBoard (the drawings are gone) (ZoomIt) |

The toolbar at the bottom has the same (its tooltips open above it, where a large mouse pointer doesn't cover them), drag it by its grip (or anywhere outside its buttons) to move it. Text: click where it goes, type, Enter or Esc finishes it (Shift+Enter for a new line).

## Pointer

The clicks and keys go to the applications below, the drawings stay. Use it to
change slides, scroll or click without closing GreenBoard. The mouse cursor stays visible here: it is over the other applications. The hotkey switches
back to drawing.

## Camera or capture card as the background

V (or the ▣ button) shows the live picture of a camera or capture card over the whole monitor, and you draw on it like on the
desktop. It starts with the device and format used last by the capture from a camera or capture card, a right click on the button
lists the devices. The picture goes from the graphics card to the screen (`CaptureDeviceSource` and `LiveCaptureImage`, see
[live-capture-for-plugins.md](live-capture-for-plugins.md)). The pointer mode still sends the clicks to the applications under
the board.

## Clock and timer

A round card in the top right corner, in every capture and screen share like the drawings. The current time with the date, the
ring runs with the seconds. A countdown shows what is left in large digits; the ring empties, green, orange in the last fifth
(at most the last two minutes), red in the last 30 seconds. At zero it pulses and counts on in red (+1:23). A countdown to a
time which has passed today counts down to that time tomorrow.

## How it works

The window is a `SeeThroughWindow` of Greenshot.Base (see [live-capture-for-plugins.md](live-capture-for-plugins.md)): drawn by
the graphics card, see-through where nothing is drawn, `IsClickThrough` for the pointer. The hotkey and the menu entry are a
built-in recipe of the plugin (`recipe_greenboard`, step `GreenBoard`).

## Not in the prototype yet

See the assessment of the presentation tools: capture of the screen with the drawings into the editor, freeze, zoom,
help on another monitor, fading ink, the settings page and the other 39 languages.
