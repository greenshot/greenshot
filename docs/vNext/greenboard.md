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
  scroll or click. Space or the pointer (hand) button switch to the pointer, and the hotkey brings you back to drawing.

The first field of the bar shows where the mouse and the keys go: green *Input: GreenBoard* while drawing, amber *Input:
applications* in the pointer mode.

## Keys

GreenBoard has one key for each action; Shift with a key is a variant of its action (T text, Shift+T right-aligned text). These are
the keys of the Greenshot baseline; the key map below changes them or starts from ZoomIt's or PowerPoint's. F1 shows the keys in use.

| Key | |
|---|---|
| P, H | pen, highlighter |
| 1 to 8 | the colours (also for the highlighter), 7 black, 8 white; the number pad works too |
| 9 | your own colour, picked with the + after the colours |
| Hold Shift, Ctrl, Tab, Ctrl+Shift while drawing with the pen | line, rectangle, ellipse, arrow; the shapes have their own buttons too |
| T, Shift+T | text, right-aligned text (it grows to the left of the click) |
| X | blur pen: blurs the frozen picture where you paint; on the live monitor it freezes it first |
| Shift+X | redact box: a solid dark box which covers what's under it, also on the live monitor |
| . | emoji: pick one in the emoji picker of the editor, each click places it; its size follows the thickness |
| Ctrl+Shift+K | stamp (the key of the Stamps panel in the editor): pick one of the stamps of the Stamps plugin (beta), each click places it; its size follows the thickness. *Edit stamps...* at the top opens the stamps of the Stamps plugin in a window to add, name and delete them |
| S | select: drag a drawing, text or emoji to move it; the wheel sizes a selected text or emoji |
| N | numbered step: each click places the next number (1, 2, 3, ...), on a button or field at its corner |
| Mouse wheel, + and - | thicker or thinner (also the + and - of the number pad); they set the size of the text you type (the wheel) or have selected. While zoomed the wheel zooms; on a break they give a minute more or less |
| Ctrl+Z | undo the last change, again and again: a new drawing goes, a removed or cleared one comes back, a moved or resized one goes back to where and how it was |
| Delete | remove the selected drawing; without a selection the drawing made last (Ctrl+Z brings it back) |
| Ctrl+Delete | clear all |
| Ctrl+H | hide the drawings, again (or drawing) shows them |
| B | whiteboard, blackboard and the desktop in turn |
| V | a camera or capture card as the background instead of the desktop, V again for the desktop; right click on its button picks the device |
| W | mirror the window you were in as the background, W again for the desktop |
| Shift+W | pick a window from a list to mirror as the background |
| Space | pointer; not while a camera, capture card, whiteboard or blackboard covers the desktop |
| C | hide the mouse cursor while drawing, a dot in the colour and thickness shows where you draw |
| Shift+C | the mouse cursor to the middle of the monitor |
| L | laser pointer: a red dot instead of the mouse cursor, also in the pointer mode |
| F | spotlight: everything darker except a circle around the mouse, also in the pointer mode; Ctrl+mouse wheel sizes it |
| Shift+F | element spotlight: everything darker except the button, field or text under the mouse, the circle where there is none |
| A | snapping on or off (GreenBoard remembers it); hold Alt while drawing to draw without it once |
| Page up, Page down | snap to the larger or smaller part under the mouse (the window, a group, a button) |
| Z | zoom: the live monitor is enlarged twice around the mouse while the applications keep running, the wheel zooms up to 8x, the view follows the mouse; the drawings are enlarged with it and stay on what they mark. On a frozen monitor (Shift+Z) it zooms the frozen picture. Z or Esc ends it |
| Shift+Z | freeze: the monitor stands still, the drawings stay on it; also while zoomed. Shift+Z again for the live monitor |
| Ctrl+C, Ctrl+S | copy, save the monitor with the drawings; Ctrl+S saves like Greenshot's file settings, without a dialog |
| Ctrl+Shift+C, Ctrl+Shift+S | drag around a region: it goes with the drawings to the clipboard, to a file |
| Ctrl+Shift+O | the text of a region (OCR) to the clipboard |
| Ctrl+D | export: the monitor with the drawings in the destination window, to pick the editor, a file, an upload, ... The editor gets the drawings as elements |
| Ctrl+T | clock and timer: one click counts down to the next full or half hour (two buttons with the time), or for 5 to 60 minutes; also the current time, a time of day (15:15) or a duration (10, 10:30). A running countdown gets −5, +5 or +10 minutes there; drag it to move it |
| Ctrl+B | break: the monitor covered, the countdown large in the middle, until the next full or half hour or for the minutes of the settings; + and - (or the wheel) a minute more or less; Esc or a click ends it |
| I | animation: pick a Lottie animation (when the animations are on in the settings), each click places it, playing in a loop |
| Q, then 1 to 9 | quick animation: plays the animation of that number at its place (e.g. 1 fireworks in the middle, 2 cheer over the whole monitor), once or in a loop; Q and the number again stop it |
| Shift+Q | the panel of the quick animations, to play them with the mouse from another monitor |
| R, Shift+R, Alt+R | record a video of the monitor, of a region (drag around it), of the window under the mouse; the drawings are in it, the bar isn't. The same key again stops it, the video goes to Videos\Greenshot |
| M | GreenBoard to the next monitor (the bar goes along when it was on the same monitor) |
| Shift+M | the bar to the next monitor, e.g. your own screen |
| F1 | the keys, in the same panel as the capture window |
| Esc | end the region, the selection, the zoom or the freeze; else the desktop again when a camera, capture card, whiteboard or blackboard covers it; else close GreenBoard (the drawings are gone) |

Every key also has a button on the bar, and its tooltip names the key. The keys (F1) and the hints show on the monitor with the
mouse, in a window of their own which, like the bar, is in no screen share, recording or capture: they are for you, not the
audience (a beamer still shows them when you are on its monitor). To write text, click where it goes, type, and press Enter
or Esc to finish (Shift+Enter starts a new line).

### Key map

Settings > Plugins > GreenBoard lists every action with its keys in the **Keys** section (closed until you open it, like
**Animations**), also the mouse: the keys held while drawing (the shapes, Alt
against snapping), the mouse wheel (thickness, zoom, spotlight) and a right click. At the top you pick the baseline, the keys to start from:

- **Greenshot:** the keys of the table above.
- **ZoomIt:** ZoomIt's keys wherever ZoomIt has the action: R, G, B, Y, O, P the pen colours and Shift with them the highlighter,
  T and Shift+T text, X blur, ↑ and ↓ the thickness (while typing the size of the text), Ctrl+mouse wheel too, Ctrl+Z, E clear
  all, W whiteboard, K blackboard (each again for the desktop), Space centres the mouse cursor, Ctrl+C, Ctrl+S, Ctrl+6,
  Ctrl+Shift+C, Ctrl+Shift+6, Ctrl+Shift+S, Ctrl+Alt+6 for the regions, Ctrl+1 the frozen zoom (in the live zoom it freezes it),
  Ctrl+4 live zoom, Ctrl+Shift+4 draw on the live monitor, the mouse wheel and ↑ ↓ zoom while the view follows the mouse,
  Ctrl+5, Ctrl+Shift+5, Ctrl+Alt+5 record the monitor, a region, the window under the mouse, Ctrl+3 break (↑ ↓ and Ctrl+wheel
  its time), a right click leaves like Esc. The pointer is Ctrl+A (ZoomIt has none). ZoomIt's keys work while GreenBoard is open,
  they don't open it.
- **PowerPoint:** the keys of the slide show: Ctrl+P pen, Ctrl+I highlighter, Ctrl+A pointer, E clear all, Ctrl+H hide the
  cursor, Ctrl+L laser, Ctrl+M hide the drawings, B or . the black screen, W or , the white one (each again for the desktop).

The other actions keep Greenshot's keys in both, unless ZoomIt or PowerPoint uses the key for something else.

The keys which the baseline takes from the application it mimics (ZoomIt's, PowerPoint's) are locked, Greenshot's are not; GreenBoard's own keys can be changed right away, their rows have no lock. Unlock a row with its lock, then press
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

One key can do one thing for each situation: the thickness while drawing, the zoom while the view of the zoom follows the mouse,
the time of a break during a break (ZoomIt's ↑ and ↓, Greenshot's + and - for the thickness and the break). The key map only marks keys which clash in the same
situation.

### Behavior

Above the Animations and Keys sections, Settings > Plugins > GreenBoard has these options (in greenshot.ini, `[GreenBoard]`):

- **Zoom like ZoomIt** (`ZoomFollowsUntilClick`, off): the view of the zoom follows the mouse until a click, the next press draws,
  and a right click lets the view follow again (and the wheel or ↑ ↓ zoom). Off, you draw at once and the view follows the mouse
  between the strokes.
- **Live zoom of the monitor with the mouse** (`ZoomMonitorWithMouse`, on): with the mouse on another monitor, e.g. your own
  screen, the live zoom shows that monitor on GreenBoard's monitor, so the audience sees what you do there enlarged, with the mouse
  cursor. GreenBoard's drawings belong to its own monitor and are hidden meanwhile; they come back with the mouse. Off, the live
  zoom stays on GreenBoard's monitor. The key map has an action to switch it while presenting (no key by default).
- **Length of a break** (`BreakMinutes`, 0): the minutes of a break, like ZoomIt's 10; 0 is a break until the next full or half hour.
- **Hide the break when you switch to another window** (`BreakHidesWhenLeft`, off): like ZoomIt, Alt+Tab hides the break and its
  countdown goes on; the GreenBoard hotkey shows it again. Off, the break stays over the monitor, e.g. while you work on another
  monitor.
- **Sound in the videos** (`RecordingAudio`, `None`): the sound recorded with R: `None`, `SystemAudio` (what you hear),
  `Microphone` or `SystemAudioAndMicrophone`.
- **Folder for the videos** (`RecordingDirectory`, empty): where R writes its videos; empty is Videos\Greenshot.

## The bar

The bar starts on the monitor GreenBoard is on, at the place of its layout: a row at the bottom in the middle, a column at the
left edge, a block in the bottom left corner. Drag it by its grip or anywhere outside the buttons, also onto another monitor, or
press Shift+M. GreenBoard remembers where you put it, also after a restart (`BarLocation`, empty for the place of the layout).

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
| Out | record, export, next monitor (only with more than one monitor), keys, close |

**Your own colour:** the + after the colours opens the colour picker of the editor, with its pipette. The colour gets a dot
of its own (key 9), and GreenBoard remembers it.

## Laser pointer and spotlight

- **Laser pointer** (L, ● button): a glowing red dot replaces the mouse cursor, in drawing and in the pointer mode. In the
  pointer mode, Windows hides the cursor while the mouse is on the GreenBoard monitor. It comes back over the bar, on other
  monitors, and when the laser or GreenBoard is turned off.
- **Spotlight** (F, ◎ button): everything gets darker except a circle around the mouse. It also works in the pointer mode.
  Ctrl+mouse wheel sizes the circle.

## Snapping to buttons and fields

GreenBoard knows the buttons, fields, lists and texts of the application under it, the same way a screen reader does (UI
Automation). The rectangle, ellipse, redact box and numbered step show a dashed green frame around the part under the mouse:

- **A click without dragging** puts the rectangle, ellipse or redact box exactly around that part. Dragging draws as before.
- **A (⊹ button)** turns snapping off and on again, GreenBoard remembers it. Hold **Alt** to draw one shape or arrow
  without snapping.
- Shapes and steps stay on the monitor: next to its edge a shape loses its margin on that side, a step moves inside.
- **Page up / Page down** pick the larger part around it (a group, the window) or a smaller one again.
- **Arrow:** when you end an arrow on a part, its tip goes to the side of that part nearest to the mouse, so it doesn't cover
  it.
- **Numbered step (N, ① button):** each click places the next number, on a part at its top left corner. Delete and clear remove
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
share. To keep something hidden, don't scroll, or use the frozen monitor (Shift+Z).

Applications which don't tell Windows about their parts (some games, remote desktops, pictures of a screen) only have the
window to snap to. On the frozen monitor the parts are those of the live applications, so they fit as long as nothing moved.
While the whiteboard, blackboard, camera, capture card or a mirrored window covers the monitor, nothing snaps: the applications underneath
aren't visible.

## Whiteboard, blackboard, camera, window

- **B (Board button):** a white board over the desktop, to sketch on a clean surface; B again makes it black, once more shows the desktop.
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
- While a camera, capture card, mirrored window, whiteboard or blackboard covers the desktop there is no pointer (Space): your clicks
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

## Animations

GreenBoard plays Lottie animations (`.json` and `.lottie`), e.g. fireworks after a demo, a cheer over the whole screen, or a
coffee cup during a break. They are off until you turn them on in **Settings > Plugins > GreenBoard > Animations**. Turning them on
asks once to download the player (Skia, about 5 MB, from nuget.org; checked against a fixed SHA-256 and kept in a `Skia` folder
next to greenshot.ini), so Greenshot itself stays small. Without the download nothing changes.

- **I (▶ button):** pick an animation; each click on the board places it, playing in a loop. It is selected at once, so you can
  move and size it like a stamp; Delete and Ctrl+Z remove it.
- **Q and a number:** a quick animation plays at its place, without a click: in the middle, over the whole monitor, at an edge,
  in a corner or at the mouse, as large as the settings say. *Once* goes away at its end, *Loop* plays until Q and the number
  again. The hint lists the numbers after Q; any other key ends the choice. Defaults: 1 fireworks in the middle, 2 cheer over the
  whole monitor.
- **Shift+Q (✨ button):** the quick animations as buttons in a panel on another monitor (with one monitor in the bottom right
  corner). A click plays one, GreenBoard keeps the keys. Like the bar, the panel is in no screen share, recording or capture.
- **Break:** during a break (Ctrl+B) an animation plays under the countdown: a random one, one you pick, or none
  (`BreakAnimation`).
- **Your own animations:** put them in the `Animations` folder next to greenshot.ini (*Open folder* in the settings); sub folders
  are categories in the picker. You can also drop a file on the board.
- **Where to find animations:** free Lottie animations are on [LottieFiles](https://lottiefiles.com/free-animations),
  [useAnimations](https://useanimations.com), [Icons8](https://icons8.com/icons/set/popular--animated) and
  [IconKing](https://www.iconking.net/all-assets?price=free&type=lottie) ([preview](https://www.iconking.net/preview) to look at a
  file first); the settings link to them too. Each site has its own license: check it before you use an animation in a talk.

Settings: `Animations` (off), `BreakAnimation` (`*` = random), `QuickAnimations` (number = `animation; place; size; Once|Loop`).

## Zoom

Z (⊕ button) enlarges the monitor twice around the mouse, like ZoomIt's LiveZoom: the applications keep running, videos play, and
in the pointer mode you use the applications enlarged. The mouse wheel zooms in and out (up to 8x), + and - stay the thickness, the view follows
the mouse: the point under the mouse is the point of the monitor which is there, at the edge of the monitor you see the edge.
While you draw or move something, the view stays. You draw on the enlarged monitor, and the drawings (also the ones from before)
are enlarged with it, so they stay on what they mark, also after the zoom. Z or Esc (after the selection) ends the zoom.
The live zoom is the Windows magnifier in a window right below GreenBoard, like in ZoomIt, so screen shares and recordings show it.

On a frozen monitor (Shift+Z), with a whiteboard, blackboard, camera or mirrored window as the background, or where Windows has no
magnifier, Z zooms a still picture instead: Greenshot's capture of the monitor without GreenBoard, where video of browsers and
protected video can be black, as in a screenshot. Shift+Z while zoomed freezes the zoom where it is (ZoomIt's Ctrl+1 in the
LiveZoom); the frozen zoom in one step has no key of its own in the Greenshot keys (ZoomIt's Ctrl+1).

With the mouse on another monitor the live zoom shows that monitor (see Behavior above).

With *Zoom like ZoomIt* in the settings the view follows the mouse until a click and a right click lets it follow again, see
Behavior above.

## Recording

R (⏺ button) records a video of the monitor GreenBoard is on, Shift+R of a region (drag around it), Alt+R of the window under the
mouse (the part of the monitor it covers), like ZoomIt's Ctrl+5. The drawings, the zoom, the laser and the spotlight are in the
video, the bar isn't. The same key (or the button) stops it, the button is red while it records. The video is an MP4 in
Videos\Greenshot (or the folder of the settings), the hint shows its name; closing GreenBoard stops and keeps it. The sound is set in the Behavior section: none (the
default), the sound of the computer, the microphone, or both.

## Blur pen and redact box

- **X (░ button):** paint over a name, an address or a password, and the picture under the stroke gets blurred, as with
  ZoomIt's blur pen. GreenBoard only sees its own pixels, not the applications under it, so the blur works on a still picture:
  on the live monitor the blur pen freezes it first (Shift+Z for the live monitor again). It also works in the zoom. The thickness
  sets the width of the stroke.
- **Shift+X (■ button):** drag a solid dark box over something. It covers it also on the live monitor, and it's the safe choice
  for passwords: blur on short text can sometimes be guessed back (see [hiding-text.md](hiding-text.md)).
- Both are drawings: undo, clear and export work with them. A blur stroke shows the picture it blurred, so after going back to
  the live monitor it stays the old, blurred part of the picture.

## Freeze and export

- **Shift+Z (❄ button):** the monitor stands still, like the frozen screen of the capture window. Videos stop, the drawings stay.
  With the camera or capture card as the background, its picture stands still; zoom, blur pen and export use it too. Shift+Z, Esc
  (after the selection and the zoom) or the pointer mode bring the live monitor back.
- **Ctrl+C / Ctrl+S:** copy or save what the audience sees, the monitor (frozen or live) with the drawings, as in ZoomIt. Ctrl+S
  uses Greenshot's file settings (folder, file name, format) and asks nothing. The laser pointer and the spotlight are left out:
  they are for pointing while you present.
- **Ctrl+D (share button):** the same picture in the destination window, where you pick where it goes, as for every capture. The
  drawings come along as elements of their own, so in the editor you can still move, change or delete them. GreenBoard switches
  to the pointer, so the window and the editor get the clicks, and the drawings stay.

The bar is never in the picture. The live monitor is captured without GreenBoard and the drawings are added on top.

## Clock and timer

Ctrl+T (◷ button) opens the clock settings:

- One click counts down to the next full or half hour (the two buttons show the time), or for 5 to 60 minutes.
- You can also show the current time, count down to a time of day (15:15), or count down for a duration (10 or 10:30). A time
  that has already passed today means that time tomorrow.
- While a countdown runs, −5, +5 and +10 minutes change it.
- **Break** (the checkbox at the top, like ZoomIt's break timer): the monitor is covered and the clock is three times as large in
  the middle under "Break", e.g. for a break in a workshop. It is in screen shares, so a remote audience sees it too.
  Ctrl+B starts a break in one key: until the next full or half hour, or for the minutes in the settings. + and - (ZoomIt: ↑ ↓)
  and the mouse wheel give it a minute more or less. Esc, a click or *Hide* ends the break.

The clock is a round card in the top right corner. Drag it to move it. The ring runs with the seconds. During a countdown it
empties, green first, then orange in the last fifth (at most the last two minutes), then red in the last 30 seconds. At zero it
pulses and counts on in red (+1:23).

## Known limits

- When ZoomIt runs at the same time, its global hotkeys (Ctrl+1 to Ctrl+8 by default) take those keys before GreenBoard gets them,
  which matters for the ZoomIt baseline.
- ZoomIt's keys work only while GreenBoard is open; they don't open GreenBoard from anywhere (its hotkey does).
- The drawings are gone when GreenBoard closes.
- Animations are always above the drawings, and they only play on 64-bit Windows.
- Popups opened from the bar (emoji, stamps, clock settings) are in screen shares. Only the bar itself is left out.

## How it works

The overlay is a `SeeThroughWindow` of Greenshot.Base (see [live-capture-for-plugins.md](live-capture-for-plugins.md)). The
graphics card draws it, it's see-through where nothing is drawn, and `IsClickThrough` gives the pointer mode. It is a tool window,
so Chromium based browsers keep playing video under it.

The bar is a window of its own, made with `SeeThroughWindow.Apply(excludeFromCapture: true)`. In the pointer mode, the laser hides
the cursor with the Magnification API (`MagShowSystemCursor`), and the cursor comes back when Greenshot exits.

The live zoom (`LiveMagnifier`) is a click-through, layered tool window right below GreenBoard with a magnifier control
(`WC_MAGNIFIER`) which leaves GreenBoard and the bar out (`MagSetWindowFilterList`), the same way ZoomIt's LiveZoom works. Every
frame it gets the source rectangle of the zoom (`MagSetWindowSource`, `MagSetWindowTransform`) and repaints. A recording is
Greenshot's `WindowsGraphicsCaptureVideoService` of the monitor or a region.

Snapping reads the UI Automation tree of the window under GreenBoard with Dapplo.Windows.Automation
(`UiAutomationAreas.FindAreasAsync`) in the background and keeps it for 3 seconds (`ElementSnapper`). Snapped drawings follow
their part with Dapplo's `UiAutomationTracker` (UIA events, polling and window move events on its own thread).

A mirrored window is a `LiveCaptureSource.StartForWindowAsync(window, includeCursor: true, contentOnly: true)` (Windows Graphics
Capture), shown by the same `LiveCaptureImage` as the camera. With `contentOnly` each frame is cut to the client area of the
window (`GetWindowInfo` against the extended frame bounds) on the graphics card.

The keys are registered in a `CaptureKeyRegistry` of Greenshot.Base, like the keys of the capture window, and F1 shows them
with the same panel (`KeyHelpView`), so the help always says what the keys do.

Animations are played by Skottie of Skia (SkiaSharp 3.119.4, the version Avalonia uses). The managed SkiaSharp DLLs come with
the plugin; the native `libSkiaSharp.dll` (x64, 11.6 MB, 4.8 MB transferred) is read out of Microsoft's
SkiaSharp.NativeAssets.Win32 package on nuget.org with range requests when the animations are turned on, together with its
license and third-party notices, into the `Skia` folder next to greenshot.ini (Greenshot.Base `DownloadFolder`, the same as
RapidOCR's). Each file has a fixed size and SHA-256. Before the first animation of a Greenshot run the DLL is checked again and
held open (no writing, renaming or deleting) until `LoadLibrary` has loaded it by its full path, so the DLL loaded is the one
checked; a changed file is never loaded. The uninstaller removes the `Skia` folder; the `Animations` folder with your own files
stays.

A player (`LottiePlayer`) draws each frame into the back buffer of a `WriteableBitmap` on a worker thread (the UI thread only
locks and unlocks the bitmap), at the size the animation has on the screen, at most 30 frames a second on one shared clock below
the input, and only while it is shown; its time stands still while it is hidden. Placed animations are a layer of their own above
the cached drawings, so a frame doesn't redraw the drawings. Animations over the whole monitor are drawn at most 1920 pixels wide
and enlarged by the graphics card.

The hotkey and the menu entry are a built-in recipe of the plugin (`recipe_greenboard`, step `GreenBoard`). The `[GreenBoard]`
section of greenshot.ini holds the settings above, the key map, the bar's layout and place, and whether the beta note was shown
(`BetaNoticeShown`).
