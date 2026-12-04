# Greenshot Capture Recipes: Put Your Screen on Autopilot

Tired of the same repetitive routine? Capture ➔ crop ➔ annotate ➔ copy to clipboard ➔ upload to cloud ➔ open in browser?

Say hello to **Greenshot Recipes**!

Recipes introduce a flexible workflow engine that lets you define and automate the entire journey of a capture from trigger to destination:

- **Chain actions effortlessly:** Build custom pipelines tailored to specific tasks—such as filing bug reports, documenting steps, or pushing assets to team channels.   
- **One-touch execution:** Trigger complex, multi-destination flows without clicking through export menus every single time.
- **Custom capture logic:** Take full control of where your pixels go, turning tedious chores into seamless, automated, single-keypress workflows.

Recipes provide the flexibility, this feature has a lot of power, but as Spidermans uncle said, with great power comes great responsibility.
For the people who do not have that much experience with computers, recipes will unfortunately be overwhelmingly complex, because of this we will think about how to share recipes with friends and members of the community, who might know their way around computers. We will also look at other ways to make this easier to use, but we first need to lay a foundation which works.

Greenshot features a modular, recipe-driven capture pipeline powered by a **Directed Acyclic Graph (DAG)** workflow engine, *we didn't invent that name*! Instead of linear, hardcoded sequences, screenshot workflows are defined as graphs of configurable execution nodes with support for parallel branch splitting (fork), path merging (join), variable assignment, scoped user/computer environment expressions, and rich surface drawable placement.

Recipes can be written in code or provided as external `.json` (`.gsrecipe.json`) files. External JSON recipes can create new custom capture workflows or securely override Greenshot's built-in recipes.

> [!IMPORTANT]
> **Experimental**: recipes, the recipe editor and recipe files are for experts for now. We don't know yet in what form recipes will be available to everyone else, and the format can still change.
>
> ### Using recipes
> Recipes are on as soon as the Recipe Editor plug-in is installed. To switch them off, set `EnableRecipeFeature=False` in the `[Recipe]` section of `greenshot.ini` (`%APPDATA%\Greenshot\greenshot.ini`, or next to Greenshot.exe when portable). Greenshot Light only has the built-in recipes.
>
> Right-click the Greenshot tray icon and open **Recipes**:
> - **your recipes' menu entries**: run them with a single click.
> - **Import Recipe...**: approve a `.gsrecipe.json` file and add it to your recipes (not in Greenshot Light, which has only the built-in recipes).
> - **Reload Recipes**: read the recipe files again.
> - **Recipe Manager...** and **Recipe Editor...**: manage, create and change recipes.
>
> Greenshot doesn't scan a folder for recipe files: it only loads the files listed in `RecipeFiles` in the `[Recipe]` section, which Import and the recipe editor fill in for you.


### Approving recipe files

A recipe file only runs after you approved it. The approval window shows what the recipe does in plain words (written
by Greenshot from the recipe, with uploads, external programs and file access marked), each trigger with its own
switch and what it means, and a permission for each kind of action that needs one: uploads (network), external
commands and file access. Without those permissions the recipe isn't loaded. A changed file is shown with what was
added and removed and the changed lines, and a file that replaces a built-in recipe says so (the recipe manager's
"Reset Default" brings the built-in recipe back).

The approval is pinned to the exact content of the file (SHA-256) and stored, per recipe of the file, in the
encrypted trust store (`%LOCALAPPDATA%\Greenshot\recipe_trust.dat`), not in the recipe file: which triggers are
switched on and which permissions were given. When the file is changed outside Greenshot you are asked again, right after the change. Saving in Greenshot's recipe
editor renews the approval for the saved content without asking: triggers keep their switch, and new harmless ones
(hotkey, menu entry) are on. Only a change which adds a trigger that starts the recipe on its own or from outside
(clipboard, schedule, command line, web pages, browser extension, AI tools), a new kind of permission, or the first
replacement of a built-in recipe shows the approval window when you save. To change the triggers or permissions later,
use "Permissions" in the recipe manager: "Save Changes" keeps the new switches, "Keep as Is" (or closing the window)
changes nothing, and "Revoke Approval" takes an approval back; Settings > AI tools >
"Approved recipes" offers the same (Details, Review, Revoke) without the recipe editor plug-in. "Details" shows the approval window read-only: what a recipe does, its approval and the changes against the
built-in recipe it replaces. The recipe editor works on a copy: changes reach Greenshot only when you save, the
title shows "*" while there are unsaved changes, and closing the editor, switching the recipe, New and Open ask to save
or discard them. Undo and Redo (Ctrl+Z, Ctrl+Y) go back and forth through the changes of each recipe while the editor is open, also past a
save. A bar under the toolbar says what is pending: what saving will ask for, or that the file changed outside
Greenshot or has triggers switched off by the approval. Recipes proposed by AI tools
go through the same window, see [mcp-server.md](mcp-server.md#recipes-written-by-ai-tools).

### Recipes from the catalog

The [recipe catalog](https://github.com/greenshot/greenshot-recipes) collects reviewed recipes. Its pages on
getgreenshot.org have an "Install" button, which opens the link `greenshot:install-recipe?id=<id>`; the recipe manager and
Settings > Recipes offer "Get More Recipes" (beta testers only) to open the catalog. Greenshot then:

1. downloads the catalog index from the latest catalog release and checks its signature (ECDSA P-256, the public keys
   are part of Greenshot); an index without a valid signature is refused,
2. finds the recipe in the index, checks that it runs on this Greenshot version (`minGreenshot`, compared with the full version including the build number, e.g. 1.4.123), downloads the file
   from the catalog repository and checks it against the SHA-256 of the index,
3. shows the approval window, marked "from the catalog", with the catalog version, its authors, a link to its page and
   the recipe's options (settings) to fill in right away,
4. after the approval saves the file as `Recipes\Catalog\<id>.gsrecipe.json` next to `greenshot.ini`, with the
   approval's origin `catalog:<id>@<version>`, and stores the option values in `[RecipeOptions]`.

Installing a newer version of the same recipe shows what changed, like any changed file. A recipe with the same id
that didn't come from the catalog (a built-in recipe, or one of your own files) is never replaced, and only one install
window is open at a time. Administrators switch catalog installs off with `AllowCatalogInstall=False` in the `[Recipe]`
section of `greenshot-fixed.ini`. Greenshot Light has no recipe files and no catalog: it doesn't know the link and has no "Get More Recipes".

#### A recipe which doesn't load

The window with the errors of a recipe file offers *Copy Errors*, *Edit Recipe File* and **Remove from Greenshot**: Greenshot
stops loading the file (it leaves `RecipeFiles`, the recipes of the file go), the file itself stays where it is and can be
imported again. Such windows, the approvals of changed recipe files and the other questions Greenshot asks after the start
(changed command and uploader files, plugins which aren't signed) come one at a time.

#### Updating recipes from the catalog

A Greenshot update can change what recipes may contain, so a recipe installed from the catalog can stop loading. Greenshot
recognizes such a recipe by its file (`Recipes\Catalog\<id>.gsrecipe.json` with an approval), also when the file can't be
read any more:

- the window with the errors of the recipe offers **Update from the Catalog**: it reads the signed index again and shows the
  catalog version in the approval window, with what changed. When the catalog has nothing newer than the installed
  version, Greenshot says so and shows nothing to approve.
- **Check for Updates** in the recipe manager (shown while recipes from the catalog are installed) compares them with the
  signed index. It lists the ones with another version in the catalog, and the ones Greenshot couldn't load, each with an
  **Update** button. A catalog version which needs a newer Greenshot (`minGreenshot`) is listed but can't be installed, and
  an older catalog version is never offered.

Greenshot doesn't check the catalog on its own: it only goes online when you click one of these buttons. An update is
approved like an install and replaces only the file in `Recipes\Catalog`.

---

## 1. Core Architecture: Decoupling Triggers from Recipes

In Greenshot:
- **A Trigger** defines *when and how* a capture is initiated (e.g. pressing a hotkey like `PrintScreen`, clicking an item in the context menu opened from Greenshot's system tray icon, or receiving a clipboard image).
- **A Recipe** defines *what DAG workflow of nodes* executes once triggered (e.g. acquiring pixels, showing an interactive selection rectangle, evaluating environment variables, branching to parallel feedback and watermark steps, running OCR, stamping drawables, and exporting to destinations).

Triggers and recipes are decoupled. Any trigger can run any recipe, and a single recipe can be executed by multiple triggers or invoked manually.

### Menu trigger groups

`ContextMenu` triggers add items to the **Recipes** menu in the context menu opened from Greenshot's system tray icon; 
`Editor` triggers add items to the image editor's **Recipes** menu. 
The destination window (destination "Open in destination window", Export in the viewer and the
`DynamicDestination` step) lists the same
recipes in a list between the preview and the search box (with *Show recipes* on, and only when there are some): the recipe changes the capture shown
there, like in the editor, before a destination is chosen.
With *Beta tester* in the expert settings, "Ask for destination every time" (and a recipe with the `Picker` destination) shows this window
instead of the menu.
*Settings > Destination > Destination window* sets how the window looks and behaves, for all three ways to open it; each step parameter
below overrides its setting for that step, without the parameter (or with `Default`) the setting decides:

| Setting (greenshot.ini) | Step parameter | What it does |
|---|---|---|
| `DestinationWindowAtMouse` (on) | `WindowPosition`: `Default`, `Center`, `Mouse` | Opens centered on the mouse pointer, or in the middle of the screen |
| `DestinationWindowShowPreview` (on) | `ShowPreview`: `true`, `false` | A preview of the capture; a click on it opens a viewer centered on the preview |
| `DestinationWindowPreviewPosition` (`Top`) | `PreviewPosition`: `Default`, `Top`, `Left` | The preview above the list, or left of it with the recipes below it (without a preview the recipes are always above the list) |
| `DestinationWindowShowMetadata` (off) | `ShowMetadata`: `true`, `false` | Below the preview: the window title, the address, the time and size, and whether the capture has recognized text (OCR) and HDR content (only shown) |
| `DestinationWindowCloseOnDeactivate` (on) | `CloseOnDeactivate`: `true`, `false` | A click outside of the window closes it, like a context menu, also when it opened without the focus; the window has no title bar then |
| `DestinationWindowAutoSize` (off) | `AutoSize`: `true`, `false` | The window is as high as all entries of the list need, also when the entries below a destination show; at most as high as the screen |
| `DestinationWindowShowRecipes` (off) | `ShowRecipes`: `true`, `false` | The editor recipes (the list and its button), which change the capture before a destination is chosen |

Both trigger types can set `parameters.Group` to place their menu items in a submenu. The default group, `Recipes`, keeps the item directly in that menu.
A `ContextMenu` trigger with the group `Main` puts its item in the tray menu itself, next to the captures, see
[Built-in recipes and the tray menu](#built-in-recipes-and-the-tray-menu).
The default `Recipes` items appear first and named submenus are sorted alphabetically. `parameters.Order` sorts items within each group. 
For example:

```json
"triggers": [
  { "triggerType": "Editor", "parameters": { "MenuItemText": "Add watermark", "Group": "Templates", "Order": 10 } },
  { "triggerType": "Editor", "parameters": { "MenuItemText": "Redact", "Group": "Privacy", "Order": 20 } }
]
```

### Hotkeys from the settings, and `when`

A `Hotkey` trigger's `Hotkey` can be a hotkey (`"Ctrl + Shift + B"`), the value of a `Hotkey` option (`"${option.hotkey}"`,
see Recipe Options) or a hotkey of the general settings (`"${config.Core.RegionHotkey}"`). The built-in recipes get their
hotkeys this way: region, window, full screen, last region and clipboard read the hotkeys of the general settings, so a
recipe file which replaces a built-in recipe keeps its hotkey with the same trigger.

A trigger's optional `when` is an expression; the trigger is only registered while it is true. It is checked when the
triggers are registered (at the start, and when the settings or the options change), not each time the trigger fires.
The window hotkey uses it to start either the window capture or the active window capture:

```json
"triggers": [
  { "triggerType": "Hotkey", "when": "${config.Core.CaptureWindowsInteractive}", "parameters": { "Hotkey": "${config.Core.WindowHotkey}" } }
]
```

Settings > General lists the hotkeys of all recipes which are on, made from their `Hotkey` triggers: a hotkey of the
general settings or of a `Hotkey` option is changed right there, a hotkey written in the recipe file is shown with a
button to the recipe editor. A recipe which is switched off has no hotkey in the list.

### Built-in recipes and the tray menu

The entries of the tray menu which capture or open something are built-in recipes, so you can give them a hotkey,
switch them off or change them in the recipe editor like any other recipe. The recipes without a capture also make the
targets of a click on the tray icon (see below). Their ids stay the same, a recipe file can replace any of them.

| Recipe (id) | What it does | Tray menu | Hotkey |
|---|---|---|---|
| Capture region (`recipe_region`) | The capture screen in the region mode | Yes | `${config.RegionHotkey}` |
| Capture last region (`recipe_lastregion`) | The area of the last capture again (the item is off while there is none) | Yes | `${config.LastregionHotkey}` |
| Capture window (`recipe_window`) | The capture screen in the window mode | Yes | `${config.WindowHotkey}` when *interactive window capture* is on |
| Capture full screen (`recipe_fullscreen`) | All displays; in the menu with more than one display a sub menu: all, or one of them | Yes | `${config.FullscreenHotkey}` |
| Capture active window (`recipe_active_window`) | The active window right away; in the menu "Capture window from list", a sub menu of the open windows | Yes | `${config.WindowHotkey}` when *interactive window capture* is off |
| Capture from clipboard (`recipe_clipboard`) | The image on the clipboard goes to the destinations of the settings, like a capture (the item is off while there is none) | Yes | `${config.ClipboardHotkey}` |
| Capture from camera or capture card (`recipe_capture_device`) | The live picture of a camera, an HDMI capture card or a document camera, captured with Space or a countdown, see [capture-device.md](capture-device.md) (beta: menu item and hotkey only for beta testers) | Yes | `${config.CaptureDeviceHotkey}` |
| Open file (`recipe_file`) | Asks for an image file and opens it, also used for files opened with Greenshot | Yes | |
| OCR text to clipboard (`recipe_ocr`) | Select a region, its text goes to the clipboard | | |
| Open last capture location (`recipe_open_capture_folder`) | `ShowInExplorer`: shows the last capture in the Explorer, or the folder of the screenshots | Yes | |
| Open last capture in the editor (`recipe_last_capture_in_editor`) | Opens the file of the last capture in the editor | | |
| Show the tray menu (`recipe_tray_menu`) | `OpenWindow` `TrayMenu`: the tray menu at the mouse | | |
| Open the settings (`recipe_open_settings`) | `OpenWindow` `Settings` | | |
| Open an empty image in the editor (`recipe_empty_editor`) | `OpenWindow` `EmptyEditor` | | |
| Quick preferences (`recipe_quick_settings`) | `OpenWindow` `QuickSettings`: the quick settings of the tray menu in a window | | |
| Handle the capture of a notification (`recipe_notification`) | A click on a Greenshot notification hands it the capture, it shows the destination window | | |

The browser extension and the AI tools add their own built-in recipes; they get their capture from the browser or the AI
tool, so they are never in the tray menu or the click list. A `Notification` trigger makes a recipe of your own handle a
clicked Greenshot notification instead of `recipe_notification` (the first recipe which is on and has one).

**The `Main` group.** A `ContextMenu` trigger with `"Group": "Main"` puts its item in the tray menu itself instead of the
Recipes menu. Its `Order` places it: the built-in recipes use 10 to 40 for the captures, 110 for the window list, 210
and 220 for the clipboard and Open file and 310 for Open last capture location; the Recipes menu itself is at 200. A
separator goes between items whose order is in another hundred, so an order of 50 adds an item to the captures and 400
a block of its own. Two more parameters only work there:

- `Icon`: the image of the item, the name of an image of Greenshot's resources (e.g. `contextmenu_capturearea.Image`), or an icon key such as a Windows stock icon (e.g. `stock:DeviceVideoCamera`) or a plugin's own icon.
- `Expand`: the item gets a sub menu. `Displays` (only with more than one display) lists "all" and each display, the
  chosen display is given to the recipe as `PreSuppliedRegion`. `Windows` lists the open windows, the chosen one is
  given as `TargetWindow`.

```json
"triggers": [
  { "triggerType": "ContextMenu", "parameters": { "MenuItemText": "Capture region to Jira", "Group": "Main", "Order": 15 } }
]
```

A recipe file which replaces a built-in recipe keeps its own triggers: a file written before these entries were
recipes has no `Main` trigger, so the entry is missing from the tray menu until you add one (or use "Reset Default" in the
recipe manager).

**Steps without a capture.** Three steps don't use an image. A recipe which only has steps like these gets no source and
no destination added when a trigger starts it:

- `ShowInExplorer` shows a file (selected in its folder) or a folder in the Windows Explorer. `Path` (supports `${...}`)
  is the file or folder; when the file is gone its folder is shown. Without `Path` it shows the last capture, or the folder
  of the screenshots when that file is gone. It only opens the Explorer, it never runs a file. It sets `ShownPath`.
- `OpenWindow` opens a window of Greenshot: `Window` is `TrayMenu`, `Settings`, `QuickSettings`, `About`, `Help` or
  `EmptyEditor`. `QuickSettings` shows the quick settings of the tray menu (mouse pointer, destinations, print options,
  the wait before capturing, sound and notifications, the options of recipes marked for the quick settings) in a window: the groups which are
  sub menus in the tray menu (destinations, print options, ...) start closed, every change is stored at once, *Preferences...* opens all settings. With `DisableQuickSettings=true` in `greenshot.ini` the step stops the
  recipe instead. The built-in recipe "Quick preferences" (`recipe_quick_settings`) does just this, so a hotkey or a
  click on the tray icon can open the quick settings.
- `Delay` waits, see [Waiting before the capture](#waiting-before-the-capture-delay-step).

A `Source` with `SourceType` `File` and no `Filename` asks for the file when the recipe was started by hand (tray menu,
hotkey, a click on the tray icon); started unattended it fails as before.

A `Source` with `SourceType` `CaptureDevice` takes the picture of a camera, an HDMI capture card or a document camera
(see [capture-device.md](capture-device.md)). `Device` is its name or device id (not set: the one chosen last in the
preview, else the first), `DeviceFormat` the format like `1920x1080@60` (not set: the largest picture with at least 25
frames per second). With `Preview` `true` and the recipe started by hand, a window shows the live picture and the user
captures at the right moment; otherwise, also unattended, the first picture which isn't black is taken, and the recipe
fails after 10 seconds without one. Pictures in the first `WarmUpMs` milliseconds after the start (default 500) are skipped:
the exposure of a camera, or the logo some capture cards show while they lock onto the signal.

### Waiting before the capture (`Delay` step)

A `Delay` step before the `Source` gives you time to open a menu, a tooltip or a popup before Greenshot captures the
screen. While it waits it shows a small countdown at the bottom right of the display with the mouse, with a *Cancel*
button. The countdown never takes the focus, so the menu you opened stays open, and it closes a moment before the end, so
it is not in the capture.

| Parameter | Default | What it does |
|---|---|---|
| `Seconds` | `5` | The seconds to wait, 0 to 600. Supports `${...}`, e.g. `${option.delay}` of a recipe option, which can then be changed in the quick settings |
| `AskUser` | `false` | First asks how long to wait: 3, 5, 10, 30 seconds or `Seconds` (the default button). *Cancel* or closing the prompt stops the recipe |
| `ShowCountdown` | `true` | Show the countdown; without it the step only waits |

The step sets `DelaySeconds` to the seconds it waited. Started unattended (from the command line, a schedule or a test)
nothing is shown or asked: it waits `Seconds`, so a recipe with `AskUser` never fails for want of a user. *Cancel* in the
countdown stops the recipe, like Esc in the capture window. The countdown can't get the keyboard focus (that would close
the menu you want to capture); without a mouse let it run out and press Esc in the capture window.

The wait of the `Source` step (below, or its `DelayMs`) is still applied after the `Delay` step.

**For every capture.** No recipe step is needed to wait before every capture. By default Greenshot doesn't wait at
all, so a hotkey captures at once. When the capture is started from the tray menu, the menu first waits until it is
gone from the screen (that is not a setting). To wait before every capture of the screen (region, window, active
window, full screen, last region, OCR), whatever started it:

| Setting (`[Core]`) | Default | |
|---|---|---|
| `CaptureWait` | `false` | Wait before every capture of the screen. The quick settings switch it on and off with *Wait before capturing* |
| `CaptureWaitMilliseconds` | `3000` | How long, 0 to 600000; *Milliseconds to wait before capture* in the settings, *Wait time* (1, 3, 5, 10 or 30 s) in the quick settings, which also switches the wait on |
| `CaptureWaitCountdown` | `true` | Show the countdown (with *Cancel*) during a wait of a second or more |

Started unattended (command line, schedule) it waits without the countdown. Clipboard, Open file and the current
editor don't wait, they don't capture the screen. The `DelayMs` of a `Source` step replaces the setting for that step.
`CaptureDelay` of earlier versions is gone: a value other than its old default of 100 ms is moved once into
`CaptureWait` and `CaptureWaitMilliseconds`.

[`examples/region_after_delay.gsrecipe.json`](examples/region_after_delay.gsrecipe.json) asks how long to wait, counts
down and then lets you select the region; it is in the Recipes menu of the tray menu. The part which matters:

```json
"nodes": [
  { "id": "wait", "stepType": "Delay", "parameters": { "Seconds": 5, "AskUser": true } },
  { "id": "source", "stepType": "Source", "parameters": { "SourceType": "Region" } },
  ...
],
"flow": { "startNodes": [ "wait" ], "transitions": [ { "from": "wait", "to": "source" }, ... ] }
```

### A click on the tray icon

Settings > General > *Tray icon* chooses the recipe a click and a double-click on the Greenshot icon next to the clock
start. A right-click always opens the tray menu. The defaults are "Show the tray menu" for a click and "Open last capture
location" for a double-click. "Do nothing" leaves a click without action; with nothing on a double-click, a click starts
its recipe right away instead of waiting whether a second click follows.

**What is in the list.** Every recipe which can run without being given anything:

- it is switched on,
- its triggers are not only ones which hand something to the recipe: `Editor` (an image in the editor), `OpenFile` (a
  file), `Extension` (a capture of the browser), `Notification` (the capture of a clicked Greenshot notification),
  `Commandline` and `AiTool` (arguments). A recipe with one of these and
  also a hotkey or a menu entry, or with no triggers at all, is in the list,
- none of its steps needs a variable which no step before it sets (only a caller could give it).

A recipe made only for a click needs no trigger at all. The list shows the text of the recipe's tray menu entry where it
has one (translated for the built-in recipes), else its name, sorted by that. When the chosen recipe is deleted,
switched off or no longer fits, the list shows it as "(not available)", so the setting stays visible; a deleted or
switched-off recipe doesn't run, the log says why.

In `greenshot.ini` the choice is `TrayClickRecipe` and `TrayDoubleClickRecipe` in `[Core]`, the id of the recipe (empty
for nothing); `greenshot-fixed.ini` can fix them. They replace `LeftClickAction` and `DoubleClickAction`, which were
only in the ini file: their value is moved once to the recipe which does the same (e.g. `OPEN_LAST_IN_EXPLORER` becomes
`recipe_open_capture_folder`, `CAPTURE_REGION` becomes `recipe_region`).

---

## 2. Directed Acyclic Graph (DAG) Workflow Engine

Every recipe defines:
1. **`nodes`**: A list of execution nodes, each having a unique flow-local `id`, a `stepType`, an optional `name`, and step-specific `parameters`.
2. **`flow`**: A graph configuration defining entry point(s) (`startNodes`) and one list of `transitions`: plain ones, the branches of `Conditional` nodes and error routes.

A recipe file is read strictly, so a mistake is reported instead of silently ignored: property names and parameter names are
written exactly as documented (`stepType`, `SourceType`), an unknown or repeated property is an error, and a value has the
type the property or the step's parameter declares (`true`, not `"true"`; `2`, not `"2"`). An expression (`${...}`) can
stand for any value. A parameter which holds a list of objects, like the `Branches` of a `Conditional` node or the `Choices`
of a `UserPrompt` node, is read the same way: `{ "Key": "A", "Expression": "else" }`, not `"key"` or `"expresion"`.
Comments and trailing commas are allowed. Recipes of an earlier Greenshot beta (`"version": "1.x"`) are
not read; the error says what changed.


```
                    ┌─────────────────┐
                    │  capture_node   │
                    └────────┬────────┘
                             │
                    ┌────────▼────────┐
                    │   select_node   │
                    └────────┬────────┘
                             │ (Fork / Split)
                ┌────────────┴────────────┐
                │                         │
       ┌────────▼────────┐       ┌────────▼────────┐
       │ feedback_branch │       │  set_vars_node  │
       └────────┬────────┘       └────────┬────────┘
                │                         │
                │                ┌────────▼────────┐
                │                │  watermark_node │
                │                └────────┬────────┘
                │                         │
                └────────────┬────────────┘
                             │ (Join / Merge)
                    ┌────────▼────────┐
                    │   export_join   │
                    └─────────────────┘
```

### Fork, Join & Conditional Branch Execution Semantics
- **Parallel Branching (Fork)**: When an unconditional transition maps one node to multiple targets (e.g. `{ "from": "select_node", "to": "feedback_branch" }` and `{ "from": "select_node", "to": "set_vars_node" }`), all downstream branches execute concurrently as async tasks.
- **Barrier Synchronization (Join)**: When multiple branches converge into a single downstream node (e.g. `export_join`), the engine pauses execution of that node until **all** parent dependency branches have fully completed.
- **Conditional Decision Routing**: A `Conditional` node defines ordered decision `Branches` (e.g. `[ { "Key": "A", "Expression": "${payload.width > 800}" }, { "Key": "B", "Expression": "else" } ]`). Downstream routing from branch pins is a transition with a `branch` (e.g. `{ "from": "decide", "branch": "A", "to": "full_editor" }`).
- **Acyclic Enforcement**: The workflow engine performs cycle detection during recipe load. If any cycle/loop is detected, the recipe is rejected with a validation error.

### Flow Definition Syntax
Each transition goes from a node to the next one; a node with several transitions forks:

```json
"flow": {
  "startNodes": [ "source" ],
  "transitions": [
    { "from": "source", "to": "select" },
    { "from": "select", "to": "feedback" },
    { "from": "select", "to": "watermark" },
    { "from": "watermark", "to": "export" },
    { "from": "feedback", "to": "export" }
  ]
}
```

A transition with a `branch` leaves a `Conditional` node by that branch, one with `onError` is taken when the node fails
(`"*"` for any error; `from` can be `"*"` for any node) and goes `to` a node or runs another `recipe`:
```json
"flow": {
  "startNodes": [ "source" ],
  "transitions": [
    { "from": "source", "to": "decide_step" },
    { "from": "decide_step", "branch": "A", "to": "large_editor" },
    { "from": "decide_step", "branch": "B", "to": "quick_clipboard" },
    { "from": "large_editor", "onError": "*", "to": "quick_clipboard" }
  ]
}
```

### Mermaid Workflow Diagram Export
Both the WPF Recipe Editor and Web Recipe Editor include a **Mermaid** export button (`🧜 Mermaid` / `Mermaid`). This generates a clean, text-based [Mermaid.js](https://mermaid.js.org/) flowchart DSL representing the recipe's nodes, decision diamonds, unconditional transitions, branch conditions, and entry points:

```mermaid
flowchart TD
    %% Node Definitions
    source["Capture Area [source]"]
    decide_step{"Evaluate Condition [decide_step]"}
    large_editor["Image Editor [large_editor]"]
    quick_clipboard["System Clipboard [quick_clipboard]"]

    %% Unconditional Transitions
    source --> decide_step

    %% Conditional Branch Transitions
    decide_step -- "A: ${payload.width > 800}" --> large_editor
    decide_step -- "B: else" --> quick_clipboard

    %% Start Nodes Styling
    classDef startNode fill:#238636,stroke:#2ea043,stroke-width:2px,color:#ffffff;
    class source startNode;
```

You can copy and paste this text directly into Markdown files, GitHub READMEs, or pull request descriptions.

### Declaring Extension Requirements (`requires`)
When recipes rely on functionality provided by external plugins or extensions (such as `Greenshot.Plugin.Zxing` for QR codes or `Greenshot.Plugin.ExternalCommand` for scripts), they can explicitly declare their requirements in the top-level `"requires"` array:

```json
"requires": [
  {
    "id": "Greenshot.Plugin.Zxing",
    "name": "ZXing Barcode & QR Code Extension",
    "minVersion": "1.3.0",
    "url": "https://getgreenshot.org/plugins/zxing"
  }
]
```

- **`id`** *(required)*: Unique identifier of the required extension or plugin.
- **`name`** *(optional)*: Human-readable display name.
- **`minVersion`** *(optional)*: Minimum compatible version required.
- **`url`** *(optional)*: Download or help URL where the extension can be obtained.

When Greenshot loads or validates recipes (or when opened in the Visual Recipe Editor), `RecipeValidator` checks if every declared requirement is installed and enabled. If a required extension is missing, Greenshot prevents execution and presents the user with a clear, actionable diagnostic message specifying what is missing and where to acquire it.

### Author and license (`authors`, `copyright`, `license`)
A recipe or an automatic step can say who wrote it and under which license it may be shared. These keys are in the file
itself, so the credit and the license notice stay with every copy:

```json
"authors": [ { "name": "Jane Doe", "github": "janedoe" } ],
"copyright": "Copyright (c) 2026 Jane Doe",
"license": "MIT"
```

- **`authors`** *(optional)*: each with a `name` *(required)* and the GitHub login `github` *(optional)*.
- **`copyright`** *(optional)*: the copyright notice, which licenses like MIT require to stay with every copy.
- **`license`** *(optional)*: an SPDX identifier, e.g. `MIT`.

The approval window shows the authors with the license ("Jane Doe (MIT)") and the copyright notice as its tooltip. They
are part of the approved content, so a change of author shows up in the changes of an update.

What Greenshot knows about a loaded recipe (built in, replaced, switched off, its file) is never written into the file.

### Translations (`translations`)
The texts of a recipe or an automatic step are written in one language, usually English. `translations` adds them in
other languages, in the file itself, so they travel with it:

```json
"name": "Capture to my folder",
"description": "Saves the capture into one folder",
"options": [ { "key": "folder", "type": "DirectoryPath", "label": "Folder" } ],
"translations": {
  "de-DE": { "name": "In meinen Ordner aufnehmen", "description": "Speichert die Aufnahme in einem Ordner", "options.folder.label": "Ordner" },
  "fr": { "name": "Capturer dans mon dossier" }
}
```

- The keys are languages: `de` for every German, `de-DE` for one. Greenshot takes the text of its own language
  (`de-DE`), else of the language alone (`de`), else the text of the file.
- The texts are named by their place: `name`, `description`, `options.{key}.label`, `options.{key}.description`,
  `options.{key}.choices.{value}` for the label of a choice of an `Enum` option, and `triggers.{index}.menuItemText` for
  the `MenuItemText` of a `ContextMenu` or `Editor` trigger (its place in `triggers`, counted from 0). A language needs
  only the texts it has.
- The texts a step shows are named by their node: `nodes.{nodeId}.Title` and `nodes.{nodeId}.Message` of a
  `UserPrompt`, `nodes.{nodeId}.Choices.{key}` for the label of one of its choices, and `nodes.{nodeId}.Title` of a
  `DynamicDestination`. A translation may hold expressions (`${...}`) like the text of the file.
- A language which isn't one, a text the file doesn't have, or an empty text is an error, so a typo shows right away.
- A menu entry without its own `MenuItemText` shows the translated name.
- The recipe editor has a *Translations* box on the Recipe tab: choose a language of Greenshot in *Add a language*,
  then type the translation under each text of the file; an empty box keeps the text of the file. Removing a trigger
  there moves the translations of the menu texts of the triggers after it. Renaming a node keeps the translations of
  its texts; the translations of a removed node or choice are removed when the recipe is saved.
- The translations are part of the file, so changing them changes the approved content, like any other change.

---

### Text and codes on the capture

The `Ocr` step reads the text of the capture with the OCR engine of the settings (see [text-recognition.md](text-recognition.md)) into the variable `OcrText` (also `Payload.ExtractedText`);
the text lines stay with the capture. A text selection (`InteractiveSelection` with `SelectionMode` `Text`) extracts the text
itself and needs no `Ocr` step. The selection step sets the variable `SelectedMode` to the mode the user selected in (`Region`,
`Window` or `Text`; the user can switch, e.g. `T` for text). The built-in region and window capture recipes branch on it after the
selection: a `Conditional` step *Text or image* sends `${var.SelectedMode == 'Text'}` to a `Clipboard` step with `ClipboardMode` `TextOnly`,
everything else to the destinations. Barcodes and QR codes are read by the `BarcodeScan` step of the ZXing plugin.
The `Language` parameter of the `Ocr` step (e.g. `de-DE`) chooses the Windows OCR language when OCR runs in the step; without it the OCR
language of the settings is used.

A `Source` step which looks for a window (`ProcessName`, `WindowTitlePattern`) captures the active window, else the screen, when
no window matches. `WhenNoWindow` `Stop` ends the recipe instead, with a message, so a recipe meant for one window never works on
something else. The `Message` parameter of the `Notification` step shows a text of the recipe (e.g. `Copied ${var.Found}`), also
when the recipe exported nothing.

Every capture of the screen (not the clipboard, a file or the editor) gets the title fixes of the settings. The QR code scan
(`ScanOnCapture` of the ZXing plugin) starts in the background as soon as the screen is captured, so the codes show up while
selecting; the `BarcodeScan` step uses what it found. When the capture is cropped to the selection, only the codes and text
lines which are (partly) in the selection stay with it, also the ones the scan finds later. OCR only runs where text is needed: the text selection, the `Ocr`
step, the OCR destination and the editor's text obfuscation, each on the image it gets.

## 3. Dynamic Expressions & Variables

Recipe step parameters, `when` conditions, triggers and options use `${...}`, the same syntax and names as the file name
and folder settings: see [variables.md](variables.md) for the full list. In short:

| Namespace | Example |
|---|---|
| `var.*` (recipe variables: trigger values, `SetVariable`, step outputs) | `${var.Window}`, `${var.Barcode.Text}` |
| `option.*` (recipe options) | `${option.border}` |
| `payload.*` (the capture) | `${payload.width}`, `${payload.title}`, `${payload.ocr.text}`, `${payload.hdr == 'Available'}` |
| `time.*` | `${time.now:yyyy-MM-dd HH-mm-ss}` |
| `user.*`, `machine.*`, `env.*` | `${user.name}`, `${machine.name}`, `${user.pictures}`, `${env.TEMP}` |
| `config.<section>.<key>` | `${config.Core.RegionHotkey}` |
| `recipe.*` | `${recipe.name}` |

`payload.hdr` is `Available` (can be saved as an HDR file), `Lost` (an edit changed the image) or `None` (no HDR content),
e.g. to ask with a `UserPrompt` step how to save, or `NoHdrNote` of the `Notification` step to say so.

A value from the capture (title, OCR text, file) or a recipe variable can never choose a folder or a command. Recipes
of an earlier beta are not converted (see [variables.md](variables.md#recipes-of-an-earlier-14-beta)).

### Mathematical & Logical Expressions
Parameters such as coordinates, widths, heights, and variables can be calculated dynamically inside `${...}`:
- `"${payload.width - 200}"`
- `"${payload.height * 0.5}"`
- `"${(payload.width / 2) - 50}"`

### Setting Variables (`SetVariable` Step)
Create or transform variables in the pipeline context for downstream nodes to consume:

```json
{
  "id": "set_metadata",
  "stepType": "SetVariable",
  "parameters": {
    "Variables": {
      "captured_by": "Captured by ${user.name} on ${machine.name}",
      "watermark_box_width": "${payload.width * 0.4}",
      "timestamp_header": "[${time.now:'yyyy-MM-dd HH:mm:ss'}]"
    }
  }
}
```

### Details in saved images (`SetMetadata` Step)
Decides the details (EXIF and XMP, see [image formats](image-formats.md#details-in-saved-images)) the following steps write into
the image: which fields, and a title, description, author or copyright of the recipe. Without the step, the settings decide.

```json
{
  "id": "details",
  "stepType": "SetMetadata",
  "parameters": {
    "Fields": [ "CaptureTime", "Author", "Source" ],
    "Title": "${payload.title}",
    "Description": "Ticket ${var.ticket}",
    "Author": "Support team",
    "Copyright": "(c) ${time.now:yyyy} Example Inc."
  }
}
```

- `Fields`: a list of `CaptureTime`, `Author`, `Source`, `Text` and `Barcodes`. Without it, the fields of the settings; an empty
  list writes none (an author or copyright of the step is still written).
- `Title`, `Description`: instead of the window title and the text. They can hold what was captured, so they are private details
  like those: files on this computer get them, before the image leaves it the user is asked, and a recipe running without a
  window removes them.
- `Author`, `Copyright`: instead of those of the settings, also without the `Author` field.
- A parameter which is left out keeps what the settings write; an empty value leaves the detail out.

The step only changes the details of the capture; put it before the steps which save or send the image.

---

## 4. Surface Annotations (`Annotation` Step)

The `Annotation` step allows adding any Greenshot annotation container to the captured surface.

### Supported Annotation Types
- **Shapes & Lines**: `Rectangle`, `Ellipse`, `Line`, `Arrow`, `Freehand`
- **Text & Annotations**: `Text`, `Speechbubble`, `StepLabel`
- **Images & Icons**: `Image` (bitmaps and SVG), `Icon`, `Cursor`, `Emoji`
- **Barcodes & QR Codes** *(via ZXing Plugin)*: `QRCode`, `Barcode`
- **Filters & Effects**: `Blur`, `Pixelize`, `Highlight`, `Magnify`, `Crop`

The node's `Annotations` is a list: each annotation has a `Type` and the properties of that type, written exactly as
below (`FontSize`, not `fontSize`). Loading a recipe reports a property the type doesn't have and a value of another type
(e.g. `"Width": "wide"`); an expression (`"${payload.width / 2}"`) is always allowed.

| Type | Properties (besides the common ones) |
|------|--------------------------------------|
| All types | `Type`, `Width`, `Height`, `Size`, `LockAspectRatio`, `HorizontalAnchor`, `VerticalAnchor`, `OffsetX`, `OffsetY`, `Left`, `Right`, `Top`, `Bottom`, `Margin`, `MarginLeft`, `MarginRight`, `MarginTop`, `MarginBottom` |
| `Rectangle`, `Ellipse` | `LineThickness`, `LineColor`, `FillColor`, `Shadow` |
| `Line` | `LineThickness`, `LineColor`, `Shadow` |
| `Arrow` | `LineThickness`, `LineColor`, `Shadow`, `ArrowHeads` |
| `Freehand` | `LineThickness`, `LineColor`, `Shadow`, `Points` |
| `Text` | `Text`, `FontFamily`, `FontSize`, `Bold`, `Italic`, `TextAlign`, `FitToText`, `LineColor`, `LineThickness`, `FillColor`, `Shadow` |
| `Speechbubble` | `Text`, `FontFamily`, `FontSize`, `Bold`, `LineColor`, `LineThickness`, `FillColor`, `Shadow`, `TailDirection`, `TailOffsetX`, `TailOffsetY`, `TailX`, `TailY` |
| `StepLabel` | `Number`, `FillColor`, `LineColor`, `Shadow` |
| `Image` | `FilePath`, `ImageData`, `Shadow` |
| `Icon` | `FilePath` |
| `Cursor` | `CursorName`, `FilePath`, `ImageData`, `HotspotX`, `HotspotY` |
| `Emoji` | `Emoji` |
| `Blur` / `Pixelize` | `BlurRadius` / `PixelSize` |
| `Highlight` / `Magnify` | `FillColor` / `MagnificationFactor` |
| `Crop` | none |
| `QRCode`, `Barcode` | see below |

Sizes, positions and numbers (`LineThickness`, `Number`, ...) are whole numbers, `FontSize` is a number, `Shadow`, `Bold`,
`Italic`, `FitToText`, `LockAspectRatio` and `RoundedDots` are `true`/`false`, the rest are texts.

### Barcode & QR Code Annotations (`QRCode`, `Barcode`)
When `Greenshot.Plugin.Zxing` is active, recipes can stamp 2D QR codes and 1D barcodes directly onto the capture surface with uniform positioning, anchoring, and colors. When opened in the Greenshot Image Editor, double-clicking any stamped QR code opens the interactive editor to modify or inspect its payload.

#### 1. Specifying the QR Code Type Contract:
The QR code format is explicitly declared via the `"QrType"` parameter (`"Text"`, `"Payment"`, `"BusinessCard"`, `"WiFi"`, `"Email"`, `"CalendarEvent"`, `"Phone"`, `"Sms"`, `"Geo"`), ensuring a strict contract without guesswork:

- **Link / Plain Text (`"QrType": "Text"`, the default)**:
  - Direct URL, markdown link, or arbitrary text string.
  - `"Text"`: Content string or dynamic expression (e.g. `"https://getgreenshot.org"`).

- **Payments (`"QrType": "Payment"`)**:
  - European Payments Council (EPC) SEPA QR Code / GiroCode for instant mobile banking app transfers:
  - `"EpcIban"`: Recipient IBAN (e.g. `"DE89370400440532013000"`).
  - `"EpcName"`: Recipient account holder name (e.g. `"Greenshot Community e.V."`).
  - `"EpcBic"`: Recipient BIC/SWIFT code (optional).
  - `"EpcAmount"`: Payment transfer amount in EUR (a text, e.g. `"15.00"` or `"15,00"`).
  - `"EpcReference"`: Structured remittance reference / invoice number (e.g. `"INV-2026-0042"`).
  - `"EpcMessage"`: Unstructured payment note or purpose (e.g. `"Support Greenshot"`).

- **Business Cards (`"QrType": "BusinessCard"`)**:
  - Standardized vCard 3.0 contact card:
  - `"VcardFirstName"`: First name (e.g. `"Robin"`).
  - `"VcardLastName"`: Last name (e.g. `"Krom"`).
  - `"VcardCompany"`: Organization / Company (e.g. `"Greenshot Project"`).
  - `"VcardEmail"`: Email address (e.g. `"robin@getgreenshot.org"`).
  - `"VcardPhone"`: Phone number (e.g. `"+49-123-456789"`).
  - `"VcardUrl"`: Website URL (e.g. `"https://getgreenshot.org"`).

- **WiFi Network Configuration (`"QrType": "WiFi"`)**:
  - Automatic WiFi connection credentials:
  - `"WifiSsid"`: Network SSID name.
  - `"WifiPassword"`: Network password / pre-shared key.
  - `"WifiEncryption"`: `"WPA"` (default), `"WEP"`, or `"nopass"`.

- **Email (`"QrType": "Email"`)**:
  - Pre-composed email triggering default email client (`mailto:`):
  - `"EmailTo"`: Recipient email address (e.g. `"support@getgreenshot.org"`).
  - `"EmailSubject"`: Pre-filled email subject line.
  - `"EmailBody"`: Pre-filled email message body.

- **Calendar Events (`"QrType": "CalendarEvent"`)**:
  - Standardized iCalendar (`VEVENT`) meeting or event invitation:
  - `"EventTitle"`: Summary / title of the event (e.g. `"Sprint Planning"`).
  - `"EventDescription"`: Detailed event description or meeting notes.
  - `"EventLocation"`: Physical address or virtual meeting URL.
  - `"EventStart"`: Event start date/time (ISO 8601 string, e.g. `"2026-10-01T09:00:00Z"`).
  - `"EventEnd"`: Event end date/time (ISO 8601 string, e.g. `"2026-10-01T10:00:00Z"`).

- **Phone Call (`"QrType": "Phone"`)**:
  - Direct telephone dialer trigger (`tel:`):
  - `"PhoneNumber"`: Phone number to dial (e.g. `"+49-123-456789"`).

- **SMS Message (`"QrType": "Sms"`)**:
  - Direct SMS composer trigger (`smsto:`):
  - `"SmsNumber"`: Recipient mobile number.
  - `"SmsMessage"`: Pre-filled SMS text message.

- **Geographic Location (`"QrType": "Geo"`)**:
  - Map location coordinates or query (`geo:`):
  - `"Latitude"`: Latitude in decimal degrees (a text, e.g. `"52.5200"`).
  - `"Longitude"`: Longitude in decimal degrees (a text, e.g. `"13.4050"`).

#### Visual Recipe Editor Integration:
In the visual Recipe Editor:
- Selecting any `QRCode` drawable displays a dedicated **QR Code Configuration** section with a category dropdown. Selecting a category automatically reveals the exact input fields needed for that specific category.
- Clicking the **"⚙ Configure QR..."** button opens the interactive `ZxingEditorForm` dialog directly from the Recipe Editor, allowing you to test, format, and preview payloads with live validation.

#### 2. Visual Styling Parameters:
- **`Size`**: Shorthand pixel size for square QR codes (e.g. `160`).
- **`Width` / `Height`**: Dimensions for 1D barcodes or rectangular barcodes.
- **`ForeColor`**: Barcode foreground/module color (e.g. `"#003366"` or `"Black"`).
- **`BackColor`**: Background quiet-zone color (e.g. `"#FFFFFF"` or `"White"`).
- **`QuietZone`**: The empty border around the code, in modules (default `1`). `Margin` is the distance to the edge of the capture, as for every annotation.
- **`RoundedDots`**: Boolean (`true`/`false`). Renders modern rounded circular dots for 2D matrix modules while preserving standard finder patterns.
- **`Format`**: Barcode format string for `Barcode` type (e.g. `"QR_CODE"`, `"CODE_128"`, `"EAN_13"`, `"DATA_MATRIX"`, `"AZTEC"`, `"PDF_417"`). Defaults to `"QR_CODE"`.

### Image, Cursor & SVG Annotations

Greenshot supports images (`Image`: bitmaps, and SVG which stays a vector) and Windows mouse cursors (`Cursor`).

#### 1. Embedded (Base64) vs Linked (File Path) Storage:
An image or cursor comes from exactly one place: `ImageData`, `FilePath` or (for a cursor) `CursorName`. Setting more
than one is an error. Whether the file is a bitmap or an SVG is read from its contents.
- **Embedded (`ImageData`)**: The file contents (PNG, JPEG, SVG, cursor, ...) encoded as Base64. This makes recipe files self-contained and portable across environments with no external file dependencies:
  ```json
  {
    "Type": "Cursor",
    "HorizontalAnchor": "Center",
    "VerticalAnchor": "Center",
    "ImageData": "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0...",
    "Width": 32,
    "Height": 32
  }
  ```
- **Linked (`FilePath`)**: Stored as a reference path to an external image (`.png`, `.jpg`, `.bmp`, `.ico`), cursor (`.cur`, `.ico`), or SVG (`.svg`) file on disk.

#### 2. Standard Windows Cursor Presets:
`Cursor` annotations can directly use any standard Windows system cursor via `"CursorName"` without requiring any image file:
- **Available Presets**: `"Arrow"` (default), `"AppStarting"`, `"Cross"`, `"Hand"`, `"Help"`, `"IBeam"`, `"No"`, `"SizeAll"`, `"SizeNESW"`, `"SizeNS"`, `"SizeNWSE"`, `"SizeWE"`, `"UpArrow"`, `"Wait"`.
```json
{
  "Type": "Cursor",
  "HorizontalAnchor": "Right",
  "VerticalAnchor": "Bottom",
  "OffsetX": -50,
  "OffsetY": -50,
  "CursorName": "Hand",
  "Width": 32,
  "Height": 32
}
```

#### 3. Aspect Ratio Locking:
Annotations with scalable visual proportions (`Image`, `Emoji`, `StepLabel`, `Cursor`) support `"LockAspectRatio": true` to preserve original dimensions and prevent distortion when resizing in the editor.

---

### Starting a new recipe in the Recipe Editor

**New** (Ctrl+N) asks what the recipe starts with:

| Choice | Trigger | Steps |
|---|---|---|
| Empty recipe | none | none: the first step you add is the start step |
| Hotkey opens a window | Hotkey | `OpenWindow` (QuickSettings) |
| Capture a region to a file | Hotkey | `Source` (Region) → `InteractiveSelection` → `SaveFile` |
| Copy of an existing recipe (picked from a drop-down) | as the recipe | as the recipe |

The Hotkey triggers have no key yet (`"None"`): the recipe does nothing on its own until you record one. A copy gets its
own id and the name "Copy of …", and its Hotkey triggers lose their key so they don't clash with the original's. Copy a
built-in capture recipe to start with the steps and slots the built-in recipes have.

---

### Visual Recipe Editor — Creating Templates from Editors & Files

The visual Recipe Editor includes a built-in workflow to convert open screenshot editor surfaces into recipe annotation steps:

1. **Import from Editor / File**:
   - In the Recipe Editor, select an `Annotation` step and click **"📥 Import from Editor..."** or **"📂 Import from .greenshot..."**.
   - If multiple image editors are currently open, the **Select Image Editor** window appears:
     - **Side-by-Side Master-Detail View**: Left column lists open editors with titles, canvas dimensions, and annotation counts; right column displays a live full canvas preview of the selected editor.
     - **Always Accessible**: Designed with custom `WindowChrome`, taskbar integration (`ShowInTaskbar="True"`), and topmost layering (`Topmost="True"`) so the dialog never gets obscured or lost behind external editor windows.
2. **Interactive Import Annotations Dialog**:
   - **Target Step Mode**: Choose whether to **Append** imported annotations to existing step elements or **Replace** existing annotations.
   - **Interactive Elements List**: Toggle and inspect individual elements sorted alphabetically (A-Z).
   - **Asset Storage Selection**: For every bitmap, cursor, and SVG graphic, choose whether to:
     - **Embed (Base64)** directly into the recipe JSON (preferred for portability).
     - **Save to File** with a designated destination folder and recipe filename prefix (e.g. `<Folder>\{prefix}_{type}_{index}.png`).

---

### Flexible Positioning: Absolute, Calculated & Anchored
Annotations can be positioned using:
1. **Absolute Coordinates**: Fixed integers (`Left: 50, Top: 100, Width: 200, Height: 40`).
2. **Calculated Expressions**: Dynamic formulas using `${payload.width}` and `${payload.height}` (e.g. `Top: "${payload.height - 60}"`, `Width: "${payload.width / 2}"`).
3. **Anchor Alignments**:
   - `HorizontalAnchor`: `"Left"`, `"Center"`, `"Right"`
   - `VerticalAnchor`: `"Top"`, `"Center"`, `"Bottom"`
   - Optional `OffsetX` and `OffsetY` pixel adjustments.
   - `Margin`: Margin distance from screen/capture borders when anchored.

#### Example Annotation Node Configuration
```json
{
  "id": "stamp_watermark",
  "stepType": "Annotation",
  "parameters": {
    "Annotations": [
      {
        "Type": "Rectangle",
        "HorizontalAnchor": "Right",
        "VerticalAnchor": "Bottom",
        "Width": 380,
        "Height": 40,
        "OffsetX": -15,
        "OffsetY": -15,
        "FillColor": "rgba(0, 0, 0, 180)",
        "LineColor": "#0078D7",
        "LineThickness": 2,
        "Shadow": true
      },
      {
        "Type": "Text",
        "HorizontalAnchor": "Right",
        "VerticalAnchor": "Bottom",
        "Width": 370,
        "Height": 30,
        "OffsetX": -20,
        "OffsetY": -20,
        "Text": "User: ${user.name} | Host: ${machine.name} | ${time.now:yyyy-MM-dd}",
        "LineColor": "#FFFFFF",
        "FontSize": 9.5,
        "Bold": true
      },
      {
        "Type": "Emoji",
        "HorizontalAnchor": "Left",
        "VerticalAnchor": "Bottom",
        "Left": 20,
        "Top": "${payload.height - 45}",
        "Emoji": "🛡️",
        "Size": 32
      },
      {
        "Type": "QRCode",
        "QrType": "BusinessCard",
        "HorizontalAnchor": "Right",
        "VerticalAnchor": "Top",
        "Margin": 15,
        "Size": 120,
        "RoundedDots": true,
        "ForeColor": "#003366",
        "BackColor": "#FFFFFF",
        "VcardFirstName": "Jane",
        "VcardLastName": "Doe",
        "VcardCompany": "Greenshot Team",
        "VcardEmail": "jane@getgreenshot.org",
        "VcardPhone": "+1-555-0199",
        "VcardUrl": "https://getgreenshot.org"
      }
    ]
  }
}
```

---

## 5. Configuration Precedence Explained

Greenshot resolves every parameter using a strict **three-tier precedence model**:

```
┌─────────────────────────────────────────────────────────────┐
│ Priority 1: Runtime Context Override                        │
│   (Forced for this single run by CLI, Trigger, or API)      │
├─────────────────────────────────────────────────────────────┤
│ Priority 2: Node Parameter Pre-definition                   │
│   (Explicitly defined in the recipe JSON or C# code)        │
├─────────────────────────────────────────────────────────────┤
│ Priority 3: Dynamic User Configuration Evaluation           │
│   (Omitted/null in JSON → evaluated live from greenshot.ini)│
└─────────────────────────────────────────────────────────────┘
```

1. **Priority 1 (Runtime Context Override)**: Explicit parameters supplied for this specific run in `context.Properties` (e.g. from CLI switch `--no-mouse`).
2. **Priority 2 (Node Parameter Pre-definition)**: Hardcoded parameter or expression defined on the node in the recipe JSON.
3. **Priority 3 (Dynamic Evaluation)**: Parameter omitted or `null` in JSON → dynamically evaluates live setting from `greenshot.ini` (`CoreConfig`).

### Recipe Options (`options`)
A recipe can offer settings the user sets once, for example whether a border is added and how wide it is. They are
declared in the recipe and shown by Greenshot in Settings > Recipes, one group per recipe; switches and choices can
also go to the quick settings of the tray menu. The recipe file only holds the definition: the values the user picks are
stored in `greenshot.ini` (section `[RecipeOptions]`, as `<recipe id>.<option key>`, only when they differ from the
default). Changing a value therefore doesn't change the file and doesn't ask for a new approval.

```json
"options": [
  { "key": "border", "type": "Boolean", "default": false, "label": "Add a border", "quickSettings": true },
  { "key": "width", "type": "Integer", "default": 2, "min": 1, "max": 50, "label": "Width (px)", "enabledWhen": "border" },
  { "key": "color", "type": "Color", "default": "#000000", "label": "Color", "enabledWhen": "border" }
],
"nodes": [
  { "id": "frame", "stepType": "Effect", "when": "${option.border}",
    "parameters": { "Effect": "Border", "Width": "${option.width}", "Color": "${option.color}" } }
]
```

- **Types**: `Boolean`, `Integer` and `Decimal` (with `min` and `max`), `String`, `Enum` (with `choices`, each a `value`
  and an optional `label`), `Color` (`#RRGGBB` or `#AARRGGBB`), `Hotkey` and `DirectoryPath` (see below). Only `Boolean` and `Enum` can be in the quick settings:
  they appear in the tray menu's quick settings under "Automatic steps", a switch as a checked item and a choice as a
  submenu, at most six of them; "More…" opens Settings > Recipes.
- **`enabledWhen`**: the key of a `Boolean` option; this option can only be changed while that one is on.
- **Reading a value**: `${option.key}` in any parameter. Only the user sets these values: a value for one run (trigger,
  command line, AI tools) can't replace them.
- **Switching a step**: a node's `enabled` can be an expression, e.g. `"${option.border}"`. A node which doesn't run
  passes the flow on to its next nodes.
- **Checks**: options are checked when the recipe loads (valid keys and types, defaults which fit, no undeclared
  `${option...}`). A `String` option can't be used by a step which needs an approval (external commands, uploads, files),
  so a typed text never ends up in a command line, an upload address or a file path.
- **Hotkey**: a hotkey like `"Ctrl + Shift + D"`, empty for none. A `Hotkey` trigger takes it with
  `"parameters": { "Hotkey": "${option.hotkey}" }`, so each user picks their own hotkey in Settings > General, in the list
  of the recipe hotkeys and changing it needs no new approval. The approval window shows the hotkey
  set at that moment.
- **DirectoryPath**: a folder, a full local or network path. It may use `${user.*}`, `${machine.*}` and `${env.*}` values, e.g.
  `"${user.pictures}\\Greenshot"`: `${user.pictures}`, `${user.documents}` and `${user.desktop}` find these folders also
  when they were moved (e.g. to OneDrive); an environment variable is `${env.OneDrive}`. Values of the capture, recipe
  variables and `%VARIABLES%` can't be used, so neither a capture nor a typed text chooses a folder; the `template` format
  is only for `String` options. Settings >
  Recipes has a button to choose it. Unlike a `String` option it can be used by a step which needs an approval, e.g.
  `"SaveDirectory": "${option.folder}"` of a `File` step: the approval window names the folder set at that moment, and the
  folder the user chooses later is their own choice, so it needs no new approval. Empty means not set; a `File` step
  with an empty `SaveDirectory` uses Greenshot's output folder.
- **Greenshot Light** has no recipe files; it shows only the options of its built-in recipes.
- **Templates**: a `String` option with `"format": "template"` holds a text with `${...}` in it, e.g. a caption
  `"Captured on ${time.now:yyyy-MM-dd}"`; it is evaluated where the option is used (options can't be used inside it).

### Automatic Steps (recipe extensions, `"kind": "extension"`)
An automatic step is a small flow which Greenshot puts into other recipes, the built-in ones included, without copying or
replacing them: for example a border on every capture. Greenshot's windows call them automatic steps; in the recipe file
and the code they are extensions. Recipes and extensions share one file type
(`.gsrecipe.json`), told apart by `"kind": "recipe"` (the default) or `"kind": "extension"`. Both have `nodes`,
`flow`, `options` and `requires`; a recipe adds `triggers` and `concurrency`, an extension adds `extends` and `when`.

```json
{
  "kind": "extension",
  "id": "ext_border",
  "name": "Border",
  "extends": { "recipes": [ "*capture" ], "slot": "BeforeExport", "order": 200 },
  "options": [
    { "key": "enabled", "type": "Boolean", "default": false, "label": "Add a border", "quickSettings": true },
    { "key": "width", "type": "Integer", "default": 2, "min": 1, "max": 50, "label": "Width (px)", "enabledWhen": "enabled" },
    { "key": "color", "type": "Color", "default": "#000000", "label": "Color", "enabledWhen": "enabled" }
  ],
  "nodes": [
    { "id": "border", "stepType": "Effect", "parameters": { "Effect": "Border", "Width": "${option.width}", "Color": "${option.color}" } }
  ],
  "flow": { "startNodes": [ "border" ] }
}
```

**Slots.** Extensions go into named slots, never next to node ids: a slot is a `Slot` node a recipe places in its flow,
it does nothing itself. No slot, no extension; nothing is inferred.

| Slot | Where |
|---|---|
| `AfterCapture` | After the capture and the selection |
| `BeforeExport` | Before the destinations: the image is final |
| `AfterExport` | After the destinations |
| `BeforeDestination` | Run by the export steps (Destinations and the pickers) once per destination, on its own copy of the capture |

The built-in capture recipes (region, window, active window, full screen, last region, clipboard and the browser
extension) have all four slots, and so does a copy of one of them made with New in the recipe editor; their `BeforeDestination` slot sits right
before the export, where it does nothing itself. Opening a file, OCR and the AI tools have no slots.

```json
{ "id": "before_export", "stepType": "Slot", "parameters": { "Name": "BeforeExport", "Accept": [ "border", "caption" ] } }
```

`Accept` is the list of the extension ids the slot takes. Without it the slot takes all extensions, an empty list (`[]`) takes none.

**Where an extension goes.** `extends.recipes` takes recipe ids, `"*"` (every recipe with the slot) or `"*capture"`
(recipes with a Source step and a destination). AI tool recipes are only extended when named by id. Several extensions
on one slot run by `order`, then by id. In Settings > Recipes the user narrows it down to some recipes and, for an
extension on `BeforeDestination`, to some destinations (see below).

**The flow of an extension** runs between In (its `startNodes`) and Out: a transition to `"Out"` ends the extension and
the recipe goes on, as does a node without a next node. It can use any steps, decisions and forks included, with these
limits: no triggers, no Source step, destinations only at `AfterExport`, no slots (an extension can't extend another
extension), and every branch of a decision leads to a node or to `"Out"`, with an `"else"` branch. It can't change,
remove or reorder the nodes of the recipe.

**`when`** is an optional expression evaluated at the slot, e.g. `"${payload.width > 800}"`; when it is false the
extension is skipped for that run.

**Switching.** An extension with a Boolean option `enabled` is switched with it (Settings > Recipes, or the quick
settings when the option has `"quickSettings": true`); without one it is always on. Its options are stored like recipe
options (`[RecipeOptions]`, as `<extension id>.<option key>`). The keys `applyTo`, `onlyRecipes`, `exceptRecipes` and
`onlyDestinations` are taken by the settings every extension has.

**How it runs.** When the recipes load and when an option changes, Greenshot composes each recipe with the extensions
which are switched on for it: the slot node is replaced by the extensions' nodes, which get prefixed ids
(`ext_border/border`) and a tag naming the extension (shown in the log). In their nodes `${option.width}` reads the
extension's own options. The recipe file and its approval don't change. Settings > Recipes shows which extensions
change which recipe.

**Built-in extensions**, all off until switched on, at `BeforeDestination` of the capture recipes, so they can be limited to some destinations (e.g. a border only for email):

| Extension | Options | Steps | Order |
|---|---|---|---|
| Caption | on/off, text (template, default `${time.now:'yyyy-MM-dd HH:mm:ss'}`), above or below, font size, text and bar color | Effect ResizeCanvas + Text annotation | 100 |
| Border | on/off, width 1–50 px (default 2), color (default black) | Effect Border | 200 |
| Drop shadow | on/off, size, darkness, offset | Effect DropShadow | 300 |

So the border goes around the caption bar and the shadow falls outside the border. Greenshot Light has them too.

**Per destination, but only as often as needed.** The export steps (Destinations, the pickers and the Clipboard step) group
the destinations by the extensions which run for them: each combination gets one copy of the capture, changed once;
destinations without an extension get the capture itself.

**Settings > Recipes** shows each extension with its on/off checkbox in front of its name; its options only while it is
on. "Used for" sums up where it is used ("6 of 7 captures → Email"), "Change…" opens a dialog with the captures (recipes)
and the destinations side by side. New recipes get an extension too, unless it is limited to some destinations.

**Recipe editor.** The toolbox has "Slot for Automatic Steps"; a slot node shows the extensions which plug into it, greyed out
("(off)" when switched off or not used for this recipe), and the inspector sets the slot and what it accepts. A step is
inserted into an arrow (select it, or "Insert step here" on it) or right after the selected step. "New Automatic Step"
(and Edit in the recipe manager) edits an automatic step: its steps sit between In (its start) and Out (where the recipe
goes on), and the recipe tab sets which recipes, the slot, the order and the condition. The Options panel declares the
options of a recipe or an automatic step.

**Automatic step files** (`"kind": "extension"`) are imported and approved like recipe files ("Recipes → Import Recipe...",
the recipe manager's "Load Recipe..."). The approval window shows what the automatic step adds and "Changes other recipes":
which recipes it changes now, whether recipes added later get it too, where it runs and when. Its permissions (uploads,
programs, files) are its own: approving a recipe never allows what an automatic step brings in, and the reverse. Switching
an automatic step on in Settings is not approving it: only an approved file is used, and one written by an AI tool starts
switched off. When its file is changed outside Greenshot, it no longer changes any recipe until the change is approved.
Settings > AI tools > "Approved recipes" lists automatic step files too, and per recipe which automatic steps change it;
the recipe manager lists automatic steps as a group of their own. Greenshot Light doesn't load automatic step files.
---

## 6. Complete Recipe Examples

### Example 1: Region Capture with Blue Border
Interactive region capture that adds a 2px blue border and opens the editor. A `Source` step with `SourceType` `Region`
only captures the screen; the user selects the region in the `InteractiveSelection` step after it. Without that step the
whole screen goes on, so the validator (and the recipe editor's status line) warns about it.

```json
{
  "$schema": "./recipe.schema.json",
  "id": "recipe_region_blue_border",
  "name": "Region with Blue Border",
  "description": "Interactive region capture that adds a 2px blue border and opens the editor",
  "triggers": [
    {
      "triggerType": "ContextMenu",
      "name": "Region with Border Menu Item",
      "parameters": {
        "MenuItemText": "Region with Blue Border",
        "Group": "Recipes"
      }
    },
    {
      "triggerType": "Hotkey",
      "parameters": {
        "Hotkey": "Ctrl + Shift + B"
      }
    }
  ],
  "nodes": [
    {
      "id": "source",
      "stepType": "Source",
      "parameters": { "SourceType": "Region" }
    },
    {
      "id": "select",
      "stepType": "InteractiveSelection",
      "parameters": { "SelectionMode": "Region" }
    },
    {
      "id": "border",
      "stepType": "Effect",
      "parameters": { "Effect": "Border", "Width": 2, "Color": "#0000FF" }
    },
    {
      "id": "feedback",
      "stepType": "ImmediateFeedback",
      "parameters": { "PlaySound": true }
    },
    {
      "id": "destination",
      "stepType": "Destinations",
      "parameters": { "DestinationDesignations": [ "Editor" ] }
    }
  ],
  "flow": {
    "startNodes": [ "source" ],
    "transitions": [
      { "from": "source", "to": "select" },
      { "from": "select", "to": "border" },
      { "from": "border", "to": "feedback" },
      { "from": "feedback", "to": "destination" }
    ]
  }
}
```

### Example 2: Branching DAG Workflow with Environment Watermark
Demonstrating parallel fork/join execution, variable evaluation, user & machine environment scopes, and drawable surface stamping:

```json
{
  "$schema": "./recipe.schema.json",
  "id": "recipe_dag_watermark_branching",
  "name": "DAG Workflow with Environment Watermark and Parallel Feedback",
  "description": "Demonstrates DAG branching, variable assignment, scoped user/machine environment variables, mathematical positioning expressions, and multi-drawable surface stamping.",
  "triggers": [
    {
      "triggerType": "Hotkey",
      "parameters": { "Hotkey": "Ctrl + Shift + W" }
    }
  ],
  "nodes": [
    {
      "id": "capture_node",
      "stepType": "Source",
      "parameters": { "SourceType": "Region" }
    },
    {
      "id": "select_node",
      "stepType": "InteractiveSelection",
      "parameters": { "SelectionMode": "Region", "AllowWindowSnapping": true }
    },
    {
      "id": "feedback_branch",
      "stepType": "ImmediateFeedback",
      "parameters": { "PlaySound": true }
    },
    {
      "id": "set_vars_node",
      "stepType": "SetVariable",
      "parameters": {
        "Variables": {
          "department": "Engineering QA",
          "watermark_text": "Captured by ${user.name} on ${machine.name} [${time.now:'yyyy-MM-dd HH:mm'}]"
        }
      }
    },
    {
      "id": "watermark_node",
      "stepType": "Annotation",
      "parameters": {
        "Annotations": [
          {
            "Type": "Rectangle",
            "HorizontalAnchor": "Right",
            "VerticalAnchor": "Bottom",
            "Width": 380,
            "Height": 40,
            "OffsetX": -15,
            "OffsetY": -15,
            "FillColor": "rgba(0, 0, 0, 180)",
            "LineColor": "#0078D7",
            "LineThickness": 2,
            "Shadow": true
          },
          {
            "Type": "Text",
            "HorizontalAnchor": "Right",
            "VerticalAnchor": "Bottom",
            "Width": 370,
            "Height": 30,
            "OffsetX": -20,
            "OffsetY": -20,
            "Text": "${var.watermark_text}",
            "LineColor": "#FFFFFF",
            "FontSize": 9.5,
            "FontFamily": "Segoe UI",
            "Bold": true
          }
        ]
      }
    },
    {
      "id": "export_join",
      "stepType": "Destinations",
      "parameters": {
        "DestinationDesignations": [ "Editor", "Clipboard" ]
      }
    }
  ],
  "flow": {
    "startNodes": [ "capture_node" ],
    "transitions": [
      { "from": "capture_node", "to": "select_node" },
      { "from": "select_node", "to": "feedback_branch" },
      { "from": "select_node", "to": "set_vars_node" },
      { "from": "set_vars_node", "to": "watermark_node" },
      { "from": "feedback_branch", "to": "export_join" },
      { "from": "watermark_node", "to": "export_join" }
    ]
  }
}
```

### Example 3: Targeted Window Capture with Regex DLP Redaction
Captures a specific window, applies a drop shadow, scans OCR text for sensitive patterns, redacts them with black bounding boxes, and opens the editor:

```json
{
  "$schema": "./recipe.schema.json",
  "id": "recipe_window_regex_redact",
  "name": "Target Window with DLP Redaction",
  "description": "Captures a targeted window, adds drop shadow, runs OCR to find sensitive patterns, redacts them, and opens the editor",
  "triggers": [
    {
      "triggerType": "Hotkey",
      "parameters": { "Hotkey": "Ctrl + Shift + D" }
    }
  ],
  "nodes": [
    {
      "id": "capture_window",
      "stepType": "Source",
      "parameters": {
        "SourceType": "ActiveWindow",
        "WindowTitlePattern": ".*(Notepad|Editor|Greenshot|Chrome|Edge).*",
        "MatchCase": false
      }
    },
    {
      "id": "shadow",
      "stepType": "Effect",
      "parameters": { "Effect": "DropShadow", "ShadowSize": 10, "Darkness": 0.65 }
    },
    {
      "id": "redact",
      "stepType": "TextEffect",
      "parameters": {
        "Effect": "Redact",
        "FillColor": "#000000",
        "Scope": "Auto",
        "Patterns": [
          "\\b\\d{4}[ -]?\\d{4}[ -]?\\d{4}[ -]?\\d{4}\\b",
          "[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\\.[a-zA-Z]{2,}",
          "\\b(AKIA|AIza|ghp_|glpat-)[A-Za-z0-9_\\-]{16,}\\b"
        ],
        "PaddingHorizontal": 12,
        "PaddingVertical": 25
      }
    },
    {
      "id": "feedback",
      "stepType": "ImmediateFeedback",
      "parameters": { "PlaySound": true }
    },
    {
      "id": "destination",
      "stepType": "Destinations",
      "parameters": { "DestinationDesignations": [ "Editor" ] }
    }
  ],
  "flow": {
    "startNodes": [ "capture_window" ],
    "transitions": [
      { "from": "capture_window", "to": "shadow" },
      { "from": "shadow", "to": "redact" },
      { "from": "redact", "to": "feedback" },
      { "from": "feedback", "to": "destination" }
    ]
  }
}
```

### Example 4: Conditional Decision Routing by Screen Dimensions
Evaluates captured screenshot dimensions to route large screen captures through border decoration and image editing, while routing smaller region snips directly to the clipboard:

```json
{
  "$schema": "./recipe.schema.json",
  "id": "recipe_conditional_size_route",
  "name": "Conditional Capture Routing",
  "description": "Demonstrates Conditional decision node evaluation and branch-routed transitions",
  "triggers": [
    {
      "triggerType": "Hotkey",
      "parameters": { "Hotkey": "Ctrl + Shift + C" }
    }
  ],
  "nodes": [
    {
      "id": "source",
      "stepType": "Source",
      "parameters": { "SourceType": "Region" }
    },
    {
      "id": "select",
      "stepType": "InteractiveSelection",
      "parameters": { "SelectionMode": "Region" }
    },
    {
      "id": "decide_size",
      "stepType": "Conditional",
      "parameters": {
        "Branches": [
          { "Key": "Large", "Expression": "${payload.width > 800}" },
          { "Key": "Small", "Expression": "else" }
        ]
      }
    },
    {
      "id": "large_editor",
      "stepType": "Destinations",
      "parameters": { "DestinationDesignations": [ "Editor" ] }
    },
    {
      "id": "quick_clipboard",
      "stepType": "Destinations",
      "parameters": { "DestinationDesignations": [ "Clipboard" ] }
    }
  ],
  "flow": {
    "startNodes": [ "source" ],
    "transitions": [
      { "from": "source", "to": "select" },
      { "from": "select", "to": "decide_size" },
      { "from": "decide_size", "branch": "Large", "to": "large_editor" },
      { "from": "decide_size", "branch": "Small", "to": "quick_clipboard" }
    ]
  }
}
```

---

## 7. Extension & Plugin Step Providers

Greenshot plugins can dynamically register custom recipe step factories by implementing `IRecipeStepProvider`. Plugin step registration is completed before recipes are loaded, ensuring that all available steps are known when recipes are parsed and validated.

### Missing Extension Validation
If a recipe references a step type provided by a plugin that is **not installed or disabled**, the recipe fails validation during loading and is not made available in Greenshot. An informative error message indicates the exact missing step type and explains that the corresponding plugin/extension is required.

### Available Plugin Step Types

| Step Type | Plugin | Description | Parameters |
|---|---|---|---|
| `ExternalCommand` | `Greenshot.Plugin.ExternalCommand` | Runs a program with the capture (as a file, on standard input, or not at all); exit code, output and errors are its results. `Command` uses a command of the settings ([external-commands.md](external-commands.md)). | `Command`, `Program`, `Arguments`, `WorkingDirectory`, `File`, `Format`, `JpegQuality`, `StandardInput`, `StandardInputText`, `Output`, `ResultName`, `CopyToClipboard`, `SuccessExitCodes`, `Timeout`, `Encoding`, `RunInBackground` |
| `Box` | `Greenshot.Plugin.Box` | Uploads the capture to Box; sets `Box.UploadUrl`. | (account settings) |
| `Dropbox` | `Greenshot.Plugin.Dropbox` | Uploads the capture to Dropbox; sets `Dropbox.UploadUrl`. | (account settings) |
| `Jira` | `Greenshot.Plugin.Atlassian` | Attaches the capture to a Jira issue; sets `Jira.UploadUrl`, `Jira.IssueKey`. A used file name adds another attachment with that name (Jira has no versions). | `IssueKey` (default: variable `Jira.IssueKey`), `Format`, `JpegQuality`, `ReduceColors` |
| `Confluence` | `Greenshot.Plugin.Atlassian` | Attaches the capture to a Confluence page; sets `Confluence.PageId`, `Confluence.UploadUrl`. When the page has a file with the name, the capture becomes a new version of it. | `PageId`, `Format`, `JpegQuality`, `ReduceColors` |
| `Office` | `Greenshot.Plugin.Office` | Sends the capture to an Office application. | `Application`: `Word` (default), `Excel`, `PowerPoint`, `OneNote`, `Outlook` |
| `BarcodeScan` | `Greenshot.Plugin.Zxing` | Scans the capture for barcodes/QR codes; sets `Barcode.Text`, `Barcode.Format` and `Payload.ExtractedText` when something was found. | `OutputVariable`, `CopyToClipboard` |

The complete, current description of every step type (parameters, variables it reads and sets, payload) is its contract: `greenshot --info <recipe>` shows it for the steps of a recipe. See section 8.

### External Command Step In Depth

The `ExternalCommand` step runs a program: an image editor, a converter (`magick`), a script or an uploader. PNG files don't need an external optimizer: Greenshot writes them optimized itself. Every way into and out of the program has one parameter that says what it carries.

#### What the command gets

| Channel | Parameter | Values | What may be in it |
|---|---|---|---|
| Program | `Program`, or `Command` (a command of the settings) | a path, e.g. `${user.localappdata}\Programs\tool.exe` | trusted values only |
| Arguments | `Arguments` | default `"${export.file}"` | trusted values and `${export.file}`; nothing is quoted for you |
| Working folder | `WorkingDirectory` | default the folder of the file | trusted values only |
| File | `File` | `New` (default): a new file in `Format`; `LastExport`: the file of the export before this step; `None`: no file | it is `${export.file}` |
| Standard input | `StandardInput` | `None` (default), `Image` (the image in `Format`, no file needed), `Text` (`StandardInputText`) | the text may use every value, e.g. `${payload.ocr.text}` |

Standard input is the place for values of the capture (title, OCR text, a URL): no command line parser reads it, so they can't change what runs. A program which runs its input (`powershell -Command -`, `cmd`) runs that text, which is why the approval of the recipe shows the program together with the text.

#### What the command gives back

| Channel | Parameter | Values | Where it lands |
|---|---|---|---|
| Exit code | `SuccessExitCodes` | default `0`, e.g. `0,1` for a tool which returns 1 for a warning | `${var.command.exitCode}`; any other code fails the export, the notification shows the standard error |
| Standard output | `Output` | `Text` (default), `Image`, `File`, `None` | Text: `${var.command.output}`, the first URL in it is `${var.command.url}` and the link of the export; Image: the bytes are the new image; File: the image is read again from the file the command changed; None: not read |
| Standard error | | always read | `${var.command.error}`, logged as a warning |

`command` is the default of `ResultName`: with two commands in a recipe give each its own name. `CopyToClipboard` (`None`, `Output`, `Url`) copies the output or the URL found in it. `Timeout` (seconds, `0`: no limit) stops the command, so does cancelling the recipe; the processes the command started itself keep running. `Encoding` is the encoding of the texts: `utf-8` (default), `oem` (the console code page of Windows, for older console programs) or an encoding name. `RunInBackground` starts the command without waiting for it: `Output` must be `None` then, there are no results.

With `Command` the step uses that command of the settings ([external-commands.md](external-commands.md)): its fields are the defaults, each parameter the step sets wins. A command of the settings reads no output unless it says `Text`; without `Command` the default of `Output` is `Text`. A command converted from Greenshot 1.3 has `File` `LastExport`: in a recipe that needs an export before the step, or `"File": "New"` in the step.

#### Results

| Name | Type | Available | Trusted | Description |
|---|---|---|---|---|
| `export.file` | file path | while the step renders its arguments | yes | the file handed to the command |
| `var.<ResultName>.file` | file path | after the step, `File` not `None` | no | the same file, for later steps |
| `var.<ResultName>.exitCode` | number | after the step, not in the background | no | exit code of the command |
| `var.<ResultName>.output` | text | after the step, `Output` `Text` | no | standard output, at most 1 MB |
| `var.<ResultName>.url` | text | after the step, `Output` `Text` and a URL was found | no | first URL in the output |
| `var.<ResultName>.error` | text | after the step, not in the background | no | standard error, at most 1 MB |

#### Examples

The OCR text to a translator on standard input, its answer to the clipboard:

```json
{
  "id": "translate",
  "stepType": "ExternalCommand",
  "parameters": {
    "Program": "${user.localappdata}\\Programs\\translate\\translate.exe",
    "Arguments": "--to en",
    "File": "None",
    "StandardInput": "Text",
    "StandardInputText": "${payload.ocr.text}",
    "ResultName": "translation",
    "CopyToClipboard": "Output",
    "Timeout": 30
  }
}
```

A tool which changes the file the File destination just saved, here ImageMagick adding a border:

```json
{
  "id": "border",
  "stepType": "ExternalCommand",
  "parameters": {
    "Program": "${machine.programfiles}\\ImageMagick\\magick.exe",
    "Arguments": "mogrify -bordercolor white -border 20 \"${export.file}\"",
    "File": "LastExport",
    "Output": "File"
  }
}
```

A converter which reads the image on standard input and writes the new one to its output: `"Program": "magick.exe"`, `"Arguments": "png:- -resize 50% png:-"`, `"StandardInput": "Image"`, `"File": "None"`, `"Output": "Image"`.

---

## 8. Step Contracts

Every step type has a contract: its parameters (with their allowed values), the variables it reads and sets, and what it needs from and does to the image. The contract is registered together with the step's factory (plugins included), so a step type cannot exist without one.

When a recipe is loaded, Greenshot checks it against the contracts along the flow (see `recipe-contracts-cli-query-plan.md`, section 3). The warnings appear in the log, the recipe editor and `greenshot --info <recipe>`:

* `${var.X}` is used, but `X` is only set in some branches before this node, or only by nodes that do not run before it.
* A step needs an image, but on some path none was acquired.
* A required parameter is missing, a value is not allowed, or a parameter is not read by the step (often a typo, or a parameter from an older version).
* A node is never executed.

Outputs marked *not always set* (e.g. `Barcode.Text` when no code was found) are empty when the step found nothing; using them after their step is fine.

At run time, a missing required parameter fails the node with a clear message, so error transitions apply.


