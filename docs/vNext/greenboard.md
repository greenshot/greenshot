# GreenBoard (beta)

GreenBoard lets you draw on your screen and point at things while you present, demo or teach. It lays a see-through sheet over
one monitor. Underneath, your slides, browser or application keep running, so you can mark something, switch to the pointer to
click on, and come back to your drawings.

Everything GreenBoard draws (ink, laser pointer, spotlight, clock) is part of the monitor's picture. The audience sees it on a
beamer, in a screen share (Teams, Zoom, ...) and in a recording. Only the bar is left out of screen shares and recordings, and you
can move it to another screen, so that only you see it.

> **Experimental:** GreenBoard is a beta feature to try out. We don't know yet if it will be part of the final Greenshot, it may
> change or go away. GreenBoard says so with a small note the first time it opens. The note goes away with the first click or key.

## Turn it on and open it

- GreenBoard is only there for beta testers (Settings, "beta tester"). It is in the installer (component "GreenBoard plug-in
  (beta)") and the portable version, not in Greenshot Light.
- To open it, press **Pause**, or pick "GreenBoard" in the tray menu. The key is an option of the GreenBoard recipe in
  Settings > Recipes, and it is in the list of hotkeys too. Keyboards without a Pause key need another key there.
- It opens on the monitor under the mouse, in drawing mode.
- Press the hotkey again to switch between drawing and the pointer. **Esc** closes GreenBoard, and the drawings are gone.

## Drawing and the pointer

GreenBoard has two modes:

- **Drawing:** the mouse and the keys belong to GreenBoard. You draw, write and place things.
- **Pointer:** the clicks and the keys go to the applications under GreenBoard, and the drawings stay. Use it to change slides,
  scroll or click. Space, Ctrl+A or the pointer (hand) button switch to the pointer, and the hotkey brings you back to drawing.

The first field of the bar shows where the mouse and the keys go: green *Input: GreenBoard* while drawing, amber *Input:
applications* in the pointer mode.

## Keys

The keys are the ones of [ZoomIt](https://learn.microsoft.com/sysinternals/downloads/zoomit). Where ZoomIt has nothing, they are
the Ctrl keys of PowerPoint's slide show, so a presenter knows them already. F1 shows them all on the screen. The table lists
the keys of the Greenshot baseline; the key map below changes them.

| Key | |
|---|---|
| R, G, B, Y, O, P | pen in red, green, blue, yellow, orange, pink (ZoomIt) |
| Shift+R, G, B, Y, O, P | highlighter in that colour (ZoomIt) |
| 1 to 8 | the colours, 7 black, 8 white |
| 9 | your own colour, picked with the + after the colours |
| Ctrl+P, Ctrl+I | pen, highlighter (PowerPoint) |
| Hold Shift, Ctrl, Tab, Ctrl+Shift while drawing with the pen | line, rectangle, ellipse, arrow (ZoomIt); the shapes have their own buttons too |
| T | text (ZoomIt) |
| Shift+T | right-aligned text: the text grows to the left of the click (ZoomIt) |
| X | blur pen (ZoomIt): blurs the frozen picture where you paint; on the live monitor it freezes it first |
| Shift+X | redact box: a solid dark box which covers what's under it, also on the live monitor |
| . | emoji: pick one in the emoji picker of the editor, each click places it; its size follows the thickness |
| Ctrl+Shift+K | stamp (the key of the Stamps panel in the editor): pick one of the stamps of the Stamps plugin (beta), each click places it; its size follows the thickness. *Edit stamps...* at the top opens the stamps of the Stamps plugin in a window to add, name and delete them |
| S | select: drag a drawing, text or emoji to move it; the wheel sizes a selected text or emoji |
| Mouse wheel, Ctrl+mouse wheel, arrow up and down, + and - | thicker or thinner (ZoomIt); the wheel sets the size of the text you type or have selected |
| Ctrl+Z | undo (ZoomIt) |
| E | clear all (ZoomIt, PowerPoint) |
| Delete | remove the selection, without one clear all |
| Ctrl+M | hide the drawings, again (or drawing) shows them (PowerPoint) |
| K | whiteboard, blackboard and the desktop in turn |
| C or Ctrl+H | hide the mouse cursor while drawing (Ctrl+H in PowerPoint), a dot in the colour and thickness shows where you draw |
| Space or Ctrl+A | pointer (Ctrl+A shows the pointer in PowerPoint); not while a camera, capture card, whiteboard or blackboard covers the desktop |
| V | a camera or capture card as the background instead of the desktop, V again for the desktop; right click on its button picks the device |
| W | mirror the window you were in as the background, W again for the desktop |
| Shift+W | pick a window from a list to mirror as the background |
| Ctrl+L | laser pointer (PowerPoint): a red dot instead of the mouse cursor, also in the pointer mode |
| F | spotlight: everything darker except a circle around the mouse, also in the pointer mode; Ctrl+mouse wheel sizes it |
| Shift+F | element spotlight: everything darker except the button, field or text under the mouse, the circle where there is none |
| N | numbered step: each click places the next number (1, 2, 3, ...), on a button or field at its corner |
| Page up, Page down | snap to the larger or smaller part under the mouse (the window, a group, a button) |
| Shift+S | snapping on or off (GreenBoard remembers it); hold Alt while drawing to draw without it once |
| L | freeze: the monitor stands still, the drawings stay on it; L again for the live monitor (L as in the capture window) |
| Ctrl+C, Ctrl+S | copy, save the monitor with the drawings (ZoomIt); Ctrl+S saves like Greenshot's file settings, without a dialog |
| Ctrl+6 or Ctrl+Shift+C | drag around a region: it goes with the drawings to the clipboard (ZoomIt) |
| Ctrl+Shift+6 or Ctrl+Shift+S | the same to a file, like Greenshot's file settings (ZoomIt) |
| Ctrl+Alt+6 | the text of a region (OCR) to the clipboard (ZoomIt) |
| Ctrl+D | export: the monitor with the drawings in the destination window, to pick the editor, a file, an upload, ... The editor gets the drawings as elements |
| Ctrl+1 | frozen zoom (ZoomIt): the monitor stands still and is enlarged twice around the mouse, the wheel zooms (up to 8x), the view follows the mouse; the drawings are enlarged with it and stay on what they mark. Ctrl+1 or Esc for the live monitor |
| Ctrl+Shift+3 | break until the next full or half hour: the monitor covered, the countdown large in the middle; Esc or a click ends it |
| Ctrl+3 | clock and timer (ZoomIt's break timer key): one click counts down to the next full or half hour (two buttons with the time), or for 5 to 60 minutes; also the current time, a time of day (15:15) or a duration (10, 10:30). A running countdown gets −5, +5 or +10 minutes there; drag it to move it |
| M | GreenBoard to the next monitor (the bar goes along when it was on the same monitor) |
| Shift+M | the bar to the next monitor, e.g. your own screen |
| F1 | the keys, in the same panel as the capture window |
| Esc | end the selection; else the desktop again when a camera, capture card, whiteboard or blackboard covers it; else close GreenBoard (the drawings are gone) (ZoomIt) |

Every key also has a button on the bar, and its tooltip names the key. To write text, click where it goes, type, and press Enter
or Esc to finish (Shift+Enter starts a new line).

### Key map

Settings > Plugins > GreenBoard lists every action with its keys, also the mouse: the keys held while drawing (the shapes, Alt
against snapping), the mouse wheel (thickness, zoom, spotlight) and a right click. At the top you pick the baseline, the keys to start from:

- **Greenshot:** the keys of the table above.
- **ZoomIt:** W is the whiteboard and K the blackboard, each again for the desktop, and Ctrl+3 starts the break at once (the clock
  and timer move to Ctrl+Shift+3); no key cycles the boards and none mirrors the window you were in (Shift+W still lists the
  windows). Space moves the mouse cursor to the middle of the monitor (the pointer is Ctrl+A), Ctrl+mouse wheel changes the
  thickness (the wheel alone only zooms), and a right click leaves like Esc.
- **PowerPoint:** like the slide show, B or . is the black screen and W or , the white one, each again for the desktop. B is no
  longer the blue pen (2 still picks blue), . no longer the emoji (the . of the number pad still is), and no key mirrors the
  window you were in.

The keys which the baseline takes from the application it mimics (ZoomIt's, PowerPoint's; for Greenshot those it shares with
them) are locked; GreenBoard's own keys can be changed right away, their rows have no lock. Unlock a row with its lock, then press
the new key (for the wheel: hold the keys and turn the
wheel over the box; for a right click: hold the keys and right click it; for keys held while drawing: press them); the row shows it in bold, as your own.
The ✕ button leaves the action without a key, the ↺ button and locking it again bring back the key of the baseline, and "Reset
all keys" all of them. F1 and Esc can't be changed, they are the way to the keys and the way out.

A key which two actions have is marked red, with the other action in its tooltip. Settings can still be saved; GreenBoard then
gives the key to the action listed first and leaves it out for the other (the log says which). F1 and the tooltips of the bar
always show the keys in use.

In greenshot.ini the baseline is `KeyBaseline` and your own keys are `KeyOverrides` of the `[GreenBoard]` section, only the
actions you changed, e.g. `KeyOverrides=pen="Ctrl+P, Q",board=` (an empty value is no key). Changes count from the next time
GreenBoard opens.

## The bar

The bar starts at the bottom of the monitor GreenBoard is on. Drag it by its grip or anywhere outside the buttons, also onto
another monitor, or press Shift+M. GreenBoard remembers where the bar was for the next time.

The bar is never in a screen share, a recording or a capture: Windows leaves it out. A beamer audience does see it, because they
look at the real monitor, so put it on your own screen for that.

When the bar is on another monitor, it stays visible in the pointer mode, and a click on a tool brings you back to drawing. On
the same monitor it hides in the pointer mode, so it doesn't cover the application.

A right click on the bar picks its layout, and GreenBoard remembers it:

- **Row:** one long row, at the bottom of the monitor (it wraps on a narrow monitor).
- **Column:** one column, for the side of a monitor.
- **Block:** a compact block, e.g. on your own screen next to the presentation.
- **Show names** (on by default): a short name under each button, in every layout. Switch it off for the smaller bar with only the icons; GreenBoard remembers it.

Most buttons use the icons of Windows (Segoe Fluent Icons on Windows 11, Segoe MDL2 Assets on Windows 10), e.g. the share icon
for the export to the destination window.

The buttons are in groups, and a group stays together when the bar wraps:

| Group | Buttons |
|---|---|
| Mode | where the input goes, pointer, select |
| Draw | pen, highlighter, line, arrow, rectangle, ellipse, text, numbered step |
| Cover | blur pen, redact box |
| Insert | emoji, stamp, and what plugins offer (QR code) |
| Colours | the eight colours, your own colour, + to pick it |
| Options | snapping, hide the cursor, undo, clear |
| Present | laser, spotlight, zoom, freeze, clock |
| Background | whiteboard, blackboard, camera, window |
| Out | export, next monitor (only with more than one monitor), keys, close |

**Your own colour:** the + after the colours opens the colour picker of the editor, with its pipette. The colour gets a dot
of its own (key 9), and GreenBoard remembers it.

## Laser pointer and spotlight

- **Laser pointer** (Ctrl+L, ● button): a glowing red dot replaces the mouse cursor, in drawing and in the pointer mode. In the
  pointer mode, Windows hides the cursor while the mouse is on the GreenBoard monitor. It comes back over the bar, on other
  monitors, and when the laser or GreenBoard is turned off.
- **Spotlight** (F, ◎ button): everything gets darker except a circle around the mouse. It also works in the pointer mode.
  Ctrl+mouse wheel sizes the circle.

## Snapping to buttons and fields

GreenBoard knows the buttons, fields, lists and texts of the application under it, the same way a screen reader does (UI
Automation). The rectangle, ellipse, redact box and numbered step show a dashed green frame around the part under the mouse:

- **A click without dragging** puts the rectangle, ellipse or redact box exactly around that part. Dragging draws as before.
- **Shift+S (⊹ button)** turns snapping off and on again, GreenBoard remembers it. Hold **Alt** to draw one shape or arrow
  without snapping.
- Shapes and steps stay on the monitor: next to its edge a shape loses its margin on that side, a step moves inside.
- **Page up / Page down** pick the larger part around it (a group, the window) or a smaller one again.
- **Arrow:** when you end an arrow on a part, its tip goes to the side of that part nearest to the mouse, so it doesn't cover
  it.
- **Numbered step (N, ① button):** each click places the next number, on a part at its top left corner. Undo and clear remove
  them, the next one counts on from the ones still there.
- **Element spotlight (Shift+F):** like the spotlight, but the clear part is the button, field or text under the mouse. Where
  GreenBoard finds none, and while zoomed, it is the circle.

**Drawings go along with their part:** a shape fitted around a part with a click, a numbered step on a part, and an arrow whose
tip snapped to a part move with it when the content of the window scrolls or the window moves, also in the pointer mode while
you scroll. While the part is scrolled out of view the drawing is hidden, and it comes back with the part. On the frozen
monitor they stand still and catch up when it is live again. When the part is gone (the window closed or minimized) the drawing
stays where it was last. Drawings you dragged yourself stay where you drew them.

Following is for pointing, not for hiding. GreenBoard only learns where a part is from what the application reports (UI
Automation), and that comes a moment after it moved: in browsers up to about a second, and some applications report nothing
at all. A **redact box** goes along too, but while the page scrolls it lags behind and shows what it covers, also in a screen
share. To keep something hidden, don't scroll, or use the frozen monitor (L).

Applications which don't tell Windows about their parts (some games, remote desktops, pictures of a screen) only have the
window to snap to. On the frozen monitor the parts are those of the live applications, so they fit as long as nothing moved.
While the whiteboard, blackboard, camera, capture card or a mirrored window covers the monitor, nothing snaps: the applications underneath
aren't visible.

## Whiteboard, blackboard, camera, window

- **K (Board button):** a white board over the desktop, to sketch on a clean surface; K again makes it black, once more shows the desktop.
- **V (Camera button):** the live picture of a camera or capture card fills the monitor, and you draw on it. It starts with the device
  and format you used last for a capture from a camera or capture card, when that format fits the monitor; otherwise with the
  best format which fits (a 4K picture on a 1080p monitor is only work). With more than one device, V and the button let you
  pick one; right-click the button to pick another device later.
- **W, Shift+W (Window button):** W mirrors the window you were in before GreenBoard took the keys (when it opened, or when you
  came back from the pointer mode); without one it shows the list. Shift+W and the button show the list of windows. The window
  fills the monitor, as large as it fits, and you draw on it; W again shows the desktop. Keep the window
  on your own monitor and work in it there: the mirror shows what you do, including the mouse cursor, while the audience sees
  only the window. **Without title bar and frame** (on by default, remembered, at the top of the list) leaves out what Windows draws around the
  content; applications which draw their own title bar (most browsers) keep it. Clicks on the mirror don't reach the window. A
  minimized window isn't offered, it sends no picture; when the window closes, the desktop shows again. Videos with copy
  protection and windows which don't allow captures stay black.
- **Sound:** the sound of the device (e.g. the HDMI audio of a capture card) plays on your speakers while it is the background.
  Right-click the Camera button to switch it off or change its volume; GreenBoard remembers both. Windows has to allow desktop apps
  to use the microphone (Settings > Privacy & security > Microphone), because the sound arrives as an audio input.
- While a camera, capture card, mirrored window, whiteboard or blackboard covers the desktop there is no pointer (Space, Ctrl+A): your clicks
  would go to applications you can't see. Esc shows the desktop again.

## Emoji, stamps and QR codes

- **. (☺ button):** pick an emoji in the editor's emoji picker. Each click places it, and its size follows the thickness.
- **Ctrl+Shift+K (❖ button):** pick a stamp of the Stamps plugin (beta). *Edit stamps...* opens the stamps window to add, name
  and delete stamps, without the editor.
- **▦ (QR / Barcode):** a QR code or barcode, from the Zxing plugin. Its window asks what to encode: a link or text (filled in
  from the clipboard), Wi-Fi, a business card, an e-mail, an event and more. The code goes in the middle of the monitor, large
  enough to scan from a screen share; the wheel sizes it, and it stays sharp at every size. Other plugins can offer more here
  (see [insert-providers.md](insert-providers.md)).
- After you place one, the select tool is on, so you can move it right away.

## Zoom

Ctrl+1 (⊕ button) freezes the monitor and enlarges it twice around the mouse, like ZoomIt's zoom. The mouse wheel zooms in and out
(up to 8x), the view follows the mouse: the point under the mouse is the point of the monitor which is there, at the edge of the
monitor you see the edge. While you draw or move something, the view stays. You draw on the enlarged picture, and the drawings
(also the ones from before) are enlarged with it, so they stay on what they mark, also back on the live monitor. Ctrl+1 or Esc
(after the selection) goes back to the live monitor, the pointer mode does too. Up and down or + and - set the thickness while
zoomed, the wheel zooms. The picture is Greenshot's capture of the monitor, without GreenBoard: video of browsers and protected
video can be black in it, as in a screenshot.

## Blur pen and redact box

- **X (░ button):** paint over a name, an address or a password, and the picture under the stroke gets blurred, as with
  ZoomIt's blur pen. GreenBoard only sees its own pixels, not the applications under it, so the blur works on a still picture:
  on the live monitor the blur pen freezes it first (L for the live monitor again). It also works in the zoom. The thickness
  sets the width of the stroke.
- **Shift+X (■ button):** drag a solid dark box over something. It covers it also on the live monitor, and it's the safe choice
  for passwords: blur on short text can sometimes be guessed back (see [hiding-text.md](hiding-text.md)).
- Both are drawings: undo, clear and export work with them. A blur stroke shows the picture it blurred, so after going back to
  the live monitor it stays the old, blurred part of the picture.

## Freeze and export

- **L (❄ button):** the monitor stands still, like the frozen screen of the capture window. Videos stop, the drawings stay.
  With the camera or capture card as the background, its picture stands still; zoom, blur pen and export use it too. L, Esc
  (after the selection and the zoom) or the pointer mode bring the live monitor back.
- **Ctrl+C / Ctrl+S:** copy or save what the audience sees, the monitor (frozen or live) with the drawings, as in ZoomIt. Ctrl+S
  uses Greenshot's file settings (folder, file name, format) and asks nothing. The laser pointer and the spotlight are left out:
  they are for pointing while you present.
- **Ctrl+D (share button):** the same picture in the destination window, where you pick where it goes, as for every capture. The
  drawings come along as elements of their own, so in the editor you can still move, change or delete them. GreenBoard switches
  to the pointer, so the window and the editor get the clicks, and the drawings stay.

The bar is never in the picture. The live monitor is captured without GreenBoard and the drawings are added on top.

## Clock and timer

Ctrl+3 (◷ button) opens the clock settings:

- One click counts down to the next full or half hour (the two buttons show the time), or for 5 to 60 minutes.
- You can also show the current time, count down to a time of day (15:15), or count down for a duration (10 or 10:30). A time
  that has already passed today means that time tomorrow.
- While a countdown runs, −5, +5 and +10 minutes change it.
- **Break** (the checkbox at the top, like ZoomIt's break timer): the monitor is covered and the clock is three times as large in
  the middle under "Break", e.g. for a break in a workshop. It is in screen shares, so a remote audience sees it too.
  Ctrl+Shift+3 starts a break until the next full or half hour in one key. Esc, a click or *Hide* ends the break.

The clock is a round card in the top right corner. Drag it to move it. The ring runs with the seconds. During a countdown it
empties, green first, then orange in the last fifth (at most the last two minutes), then red in the last 30 seconds. At zero it
pulses and counts on in red (+1:23).

## Known limits

- When ZoomIt runs at the same time, its global hotkeys (Ctrl+1 to Ctrl+4 by default) take those keys before GreenBoard gets them.
- The zoom is frozen, there's no live zoom yet.
- The drawings are gone when GreenBoard closes.
- Popups opened from the bar (emoji, stamps, clock settings) are in screen shares. Only the bar itself is left out.

## How it works

The overlay is a `SeeThroughWindow` of Greenshot.Base (see [live-capture-for-plugins.md](live-capture-for-plugins.md)). The
graphics card draws it, it's see-through where nothing is drawn, and `IsClickThrough` gives the pointer mode. It is a tool window,
so Chromium based browsers keep playing video under it.

The bar is a window of its own, made with `SeeThroughWindow.Apply(excludeFromCapture: true)`. In the pointer mode, the laser hides
the cursor with the Magnification API (`MagShowSystemCursor`), and the cursor comes back when Greenshot exits.

Snapping reads the UI Automation tree of the window under GreenBoard with Dapplo.Windows.Automation
(`UiAutomationAreas.FindAreasAsync`) in the background and keeps it for 3 seconds (`ElementSnapper`). Snapped drawings follow
their part with Dapplo's `UiAutomationTracker` (UIA events, polling and window move events on its own thread).

A mirrored window is a `LiveCaptureSource.StartForWindowAsync(window, includeCursor: true, contentOnly: true)` (Windows Graphics
Capture), shown by the same `LiveCaptureImage` as the camera. With `contentOnly` each frame is cut to the client area of the
window (`GetWindowInfo` against the extended frame bounds) on the graphics card.

The keys are registered in a `CaptureKeyRegistry` of Greenshot.Base, like the keys of the capture window, and F1 shows them
with the same panel (`KeyHelpView`), so the help always says what the keys do.

The hotkey and the menu entry are a built-in recipe of the plugin (`recipe_greenboard`, step `GreenBoard`). The `[GreenBoard]`
section of greenshot.ini only remembers that the beta note was shown (`BetaNoticeShown`).
