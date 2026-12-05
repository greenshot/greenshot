---
{
 "title": "Region with automatic save",
 "permalink": "/recipes/user_prompt_auto_save/",
 "excerpt_separator": "",
 "layout": "recipe",
 "sitemap": false,
 "metarobots": "noindex,nofollow",
 "metadescription": "Region capture saved automatically into a dated folder after a countdown, or Save As, or the editor.",
 "repository": "greenshot/greenshot-recipes",
 "recipe": {
  "id": "user_prompt_auto_save",
  "version": "1.0.0",
  "name": "Region with automatic save",
  "summary": "Region capture saved automatically into a dated folder after a countdown, or Save As, or the editor.",
  "kind": "recipe",
  "authors": [
   {
    "name": "Christian Schulz",
    "github": "Christian-Schulz"
   }
  ],
  "license": "MIT",
  "minGreenshot": "1.4.465",
  "requires": [],
  "tags": [
   "after-capture",
   "save",
   "prompt"
  ],
  "sha256": "9198ee146cdc5a2b712bb4b1a4456d75bc5bdfc00773a855c733234f4c6e40df",
  "url": "https://raw.githubusercontent.com/greenshot/greenshot-recipes/616cf64ffe99194b6502ad22fd2ae21331beac5a/recipes/user_prompt_auto_save/recipe.gsrecipe.json",
  "readme": "https://raw.githubusercontent.com/greenshot/greenshot-recipes/616cf64ffe99194b6502ad22fd2ae21331beac5a/recipes/user_prompt_auto_save/README.md"
 }
}
---
{% raw %}
Captures a region you select and asks what to do with it. If you don't choose within a few seconds, the capture is
saved automatically as PNG into a folder with today's date, e.g. `Pictures\Greenshot_Autosave\2026-11-14\2026-11-14-09-30-12 Title.png`.

The prompt shows a preview and three choices:

- **Save automatically (default)**: saves into the automatic folder; Enter or waiting until the countdown ends does the same
- **Save As**: opens the save dialog in the Save As folder
- **Editor (Esc)**: opens the capture in Greenshot's editor, nothing is saved

## Use it

- Hotkey: Ctrl + Alt + A, change it in Greenshot's Settings > General (hotkeys) or in the recipe editor
- Tray menu: **Region with automatic save**

## Options

| Option | Default |
|---|---|
| Hotkey | Ctrl + Alt + A |
| Folder for automatic saving | `Pictures\Greenshot_Autosave` (one subfolder per day) |
| Folder for Save As | `Pictures\Greenshot_Manualsave` |
| Seconds until automatic save | 3 |

An existing file is never overwritten: automatic saving adds a number, Save As asks.

## Allows

Writes PNG files into the two folders above (the daily subfolder is created when needed).
{% endraw %}
