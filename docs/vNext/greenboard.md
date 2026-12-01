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
| 1 to 7 | red, green, blue, yellow, orange, black, white |
| Mouse wheel, + and - | thicker or thinner |
| Ctrl+Z | undo |
| Delete | clear all |
| Space | pointer |
| M | next monitor |
| F1 or ? | the keys |
| Esc | close GreenBoard, the drawings are gone |

The toolbar at the top has the same. Text: click where it goes, type, Enter or Esc finishes it (Shift+Enter for a new line).

## Pointer

The clicks and keys go to the applications below, the drawings stay and a red dot follows the mouse. The hotkey switches
back to drawing.

## How it works

The window is a `SeeThroughWindow` of Greenshot.Base (see [live-capture-for-plugins.md](live-capture-for-plugins.md)): drawn by
the graphics card, see-through where nothing is drawn, `IsClickThrough` for the pointer. The hotkey and the menu entry are a
built-in recipe of the plugin (`recipe_greenboard`, step `GreenBoard`).

## Not in the prototype yet

See the assessment of the presentation tools: capture of the screen with the drawings into the editor, freeze, zoom, spotlight,
toolbar and help on another monitor, fading ink, a timer, the settings page and the other 39 languages.
