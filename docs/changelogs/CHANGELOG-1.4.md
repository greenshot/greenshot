# Greenshot 1.4 Development Changelog

This document contains the changelog for Greenshot 1.4, which is currently in active development as continuous builds (unstable releases).

**Note**: Version 1.4 is not yet released as a stable version. All builds are continuous/development builds and are unsigned. These builds are marked as "UNSTABLE-UNSIGNED" and should be considered beta quality.

## About Greenshot 1.4

Greenshot 1.4 represents the next major version currently under active development. Development began in November 2025 after the final 1.3 stable release (1.3.312 in January 2026).

**Current Status**: Continuous Development Builds (Prereleases)
**Latest Build**: v1.4.108 (March 14, 2026)
**Release Branch**: `main`

### How to Get 1.4 Builds

Continuous builds are automatically created for every commit to the `main` branch:
- Visit the [GitHub Releases page](https://github.com/greenshot/greenshot/releases)
- Look for releases tagged with version numbers like `v1.4.X-gXXXXXXXXXX (continuous build)`
- Download the installer or portable ZIP marked as "UNSTABLE-UNSIGNED"

**⚠️ Important**: These builds are not code-signed and are intended for testing purposes. For production use, please use the latest stable 1.3 release.

---

## Major Features & Improvements in 1.4

### New Features

#### 🎨 Editor Enhancements

**Tabs in the editor**
- An editor window can show several captures as tabs, like a browser
- Drag a tab to change its place, into another editor window, or out of the window to open it in its own window
- A new capture opens as a tab in the editor you used last, the settings can turn this or the tabs off
- The "+" after the tabs adds a new image, its size and color are in the settings
- Closing a window with several changed captures asks once: save all, discard all or cancel

**Captures land where they were on the screen**
- A capture sent to an editor which shows a capture of the screen is placed where it was on the screen, e.g. a window on a capture of the whole screen

**Viewer** (#937, #1624)
- A new destination shows the capture in a small window of its own, e.g. kept on top to compare it with the screen
- Real size (1:1), zoom and pan with an overview, only the capture or a thin title bar, an optional border, keys for everything (H shows them)
- Export from the viewer with the destination window of the recipes
- Settings on the new Viewer tab
- By @Lakritzator and @daxliniere

**Ask for destination in a window**
- New destination "Ask for destination every time, in a window": instead of the menu, a window with a preview of the capture and a search
- The editor recipes can change the capture in that window before it goes to a destination, also when exporting from the viewer

**Emoji Support** (#358)
- Added a new "Emoji" object type to the editor
- Insert emojis directly into your screenshots
- A panel at the right of the editor shows the size and position of the selected element and the emoji picker, with a search for emojis
- Contributed by @jairbubbles

**Stamps** (Beta)
- Collect small images (PNG, SVG and more) in categories, with names and tags, search them and insert them into the editor with Ctrl+Shift+K
- Add stamps by dropping images from a web page
- An SVG stamp stays sharp when it is resized
- Copy or drag a stamp into other programs

**Text Redaction with OCR** (Beta) (#947)
- Automatically detect and redact text in screenshots using OCR technology
- Useful for privacy protection and sensitive information removal
- Beta feature by @Lakritzator

**Stronger blur and pixelate**
- A new blur or pixelate area over text gets a strength that fits that text, so large text is hidden as well as small text. When the text wasn't recognized yet, OCR runs once in the background
- An OCR badge in the editor's status bar shows whether the text of the capture is recognized

**Remove Transparency Feature** (#945)
- New option to remove transparency from images in the editor
- Helpful for certain export formats and use cases
- Added by @Lakritzator

**Grayscale**
- Grayscale keeps the brightness of colors

#### ⚙️ Command Line Interface

**Redesigned CLI with System.CommandLine**
- Migrated from hand-written parser to the industry-standard System.CommandLine library
- Changed argument style from Windows-style `/` to standard `--` prefixes
- Command line help is now automatically generated with comprehensive option descriptions
- Old format (`/help`, `/exit`, `/reload`, `/norun`, `/language`, `/inidirectory`) replaced with modern alternatives (`--help`, `--exit`, `--reload`, `--no-run`, `--language <code>`, `--ini-directory <path>`)
- Added hidden `--restore` option for Windows Restart Manager integration
- Run `Greenshot --help` to see all available options

#### 🔄 Windows Restart Manager Integration

**Automatic State Recovery During Updates**
- Greenshot now integrates with Windows Restart Manager to seamlessly handle system updates and maintenance
- Automatically registers for restart with Windows, allowing it to participate in graceful shutdown scenarios
- When Windows Update or other installers request a shutdown, Greenshot saves all open image editors to temporary `.greenshot` files
- Upon restart by the Windows Restart Manager, Greenshot automatically reopens all previously open editors
- Enhances reliability during Windows Updates, preventing loss of unsaved work
- Uses the `--restore` command line argument internally to detect restart scenarios

#### 📸 Capture Improvements

**Capture from clipboard**
- The image from the clipboard goes to your destinations of the settings, like any other capture; 1.3 always opened it in the editor

**Capture from a camera or capture card** (beta)
- Take a picture from a webcam, an HDMI capture card or a document camera: a window shows the live picture, press Space at the right moment, or use a countdown; keep the window open to take several pictures
- Pick the device and its format; when another program uses the camera, Greenshot shows the same picture
- Recipes can capture from a camera too, also without the window
- Recipes can record a camera or capture card as video with its sound, and a screen recording can take the sound of a capture card

**GreenBoard** (beta, experimental)
- Draw on the live screen and point at things while you present: pen, highlighter, shapes, arrows, text, numbered steps, emoji and stamps, with the keys of ZoomIt and PowerPoint
- Laser pointer, spotlight, zoom, freeze, whiteboard or blackboard, a clock and break timer, a camera as the background
- Shapes and arrows snap to the buttons and fields below and follow them when they move
- The bar can go to another screen and is never in a screen share; copy, save or send what the audience sees

**Collage** (beta, experimental)
- Put several captures, photos or camera pictures together into one image: pick a layout or let Greenshot arrange them, drag the images into place, zoom and move each one
- Captions, a title, step numbers, shadows, rounded corners, a free layout with tilted images, or images arranged in a shape like a heart
- Choose the size by what it is for: screen, social media, 4K or print; Optimize fits the layout to your images
- Save it as an image, copy it, open it in the editor with every image as its own element, or keep the collage with its images to change it later

**Capture a fixed size** (#152, #1525)
- Press F while selecting a region to capture an area of a fixed size, e.g. 1280 × 720 or 32 × 32
- The area follows the mouse and lines up with the edges of windows and the screen; hold Alt to place it freely
- The mouse holds the area at its top left corner, so the magnifier shows exactly where it starts; press C for another corner or the middle
- The magnifier shows the edges of the area (and of a region you drag), so even a 16 × 16 area can be placed to the pixel
- A list shows the sizes: pick one with 1 to 9 and 0 (also on the number pad), or go through them with Page Up and Page Down
- Press S to type a width and height for the area
- The sizes of your last region and window captures are in the list too, with where they were: picking one puts the area at the same place again, on the screen or in the window of the same program, wherever that window is now
- Your own sizes can have a place too, on a screen or in the window of a program; the Capture tab sets what your captures remember and whether the mouse moves there, and keeps a recent capture as one of your own sizes
- Add and remove your own sizes in the settings, on the Capture tab
- A preview in a corner shows what will be captured, enlarged when it is small and reduced when it is large; this works for regions and windows too. Press P to move it next to the mouse in place of the magnifier, and again to turn it off

**Capture without freezing the screen**
- Turn off *Freeze the screen while selecting* on the Capture tab to select on the live screen: videos keep playing and HDR content keeps its brightness
- The selection appears at once and only the selected area is captured, when you finish the selection
- Press L while selecting to switch between the frozen and the live screen

**New Capture Technology** (#932)
- Implemented new capture technology for better screenshot quality
- Improved compatibility with modern Windows applications
- By @Lakritzator

**Windows Graphics Capture** (#542)
- Screenshots use the modern Windows Graphics Capture, one monitor at a time, which works better with modern Windows applications
- HDR screens are supported: bright parts of HDR games and videos keep their color and detail, like with the Xbox Game Bar
- Screenshots without HDR content keep their colors exactly as on the screen, also on HDR screens
- HDR captures: on an HDR display Greenshot can save the bright highlights as a JPEG XR file, also after editing. Switch it on in Settings > Capture.
- By @Lakritzator

**Improved Cursor Capture** (#863)
- Enhanced cursor capture logic to reflect real cursor size
- More accurate cursor representation in screenshots
- The captured cursor is only as big as the visible pointer, without the empty space around it
- An enlarged mouse pointer is captured with smooth edges, like Windows shows it
- By @Lakritzator

**Windows 11 Capture Behavior** (#771)
- Reverted the change that made Greenshot prefer PrintWindow on Windows 11
- Improved capture compatibility
- By @Lakritzator

**Chromium Browser Title Detection** (#757, #767)
- Fixed window title detection for Chromium-based browsers
- Better integration with modern web browsers
- By @danrhodes

#### 🔌 Plugin Improvements

**Text from applications**
- Capturing text (T), the OCR destination and the recipes use the exact text the applications show (through UI Automation, e.g. browsers and Explorer); OCR only reads the rest, e.g. text in images
- Expert settings to turn off reading the application text and to list programs Greenshot never asks through UI Automation, for programs which stop reacting when asked

**RapidOCR text recognition**
- A second OCR engine next to Windows OCR, chosen in the settings: reads small and underlined text (links, e-mail addresses) much better
- Its files (about 35 MB) are downloaded only when you choose it, after asking

**Windows 10/11 Integration** (#802)
- Integrated Windows 10 plugin into main codebase
- Better native Windows integration
- By @Lakritzator

**Confluence Plugin** (#869)
- Replaced deprecated SOAP API with REST API
- Modern API integration for Confluence
- Works with Confluence Cloud and Data Center
- By @Copilot

**Dropbox Plugin** (#885)
- Fixed OAuth2 flow by migrating from deprecated implicit flow to code flow
- Ensures continued Dropbox integration
- By @Copilot

**JIRA Plugin** (#871)
- Various fixes to improve JIRA plugin functionality
- The issues of a favourite filter show again on Jira Cloud (Atlassian removed the old search)
- Jira and Confluence: a new sign-in, on Cloud with your e-mail address and an API token, on Data Center also with a personal access token; the plugin settings show the account, test the connection and sign out
- Jira and Confluence are one plug-in now, signing in to one also signs in to the other on the same Atlassian site
- By @Lakritzator

**OneNote Plugin** (#883)
- Fixed COM instantiation failure on modern Windows versions
- By @Copilot

**Word Plugin** (#870)
- Handle COM interface casting failures gracefully in Word version detection
- By @Copilot

**Outlook Plugin** (#920)
- Remove the Outlook Share button when using New Outlook
- Better compatibility with modern Outlook versions
- By @danrhodes

**Windows Share & OCR** (#919)
- Fixed Windows Share functionality to work with Windows 10 & 11
- Renamed OCR feature for clarity
- By @danrhodes

**Smart text** (beta)
- Pick web addresses, e-mail addresses, phone numbers, IBANs, dates and your own patterns from the text of a capture, instead of copying all of it
- Open a web address, write an e-mail or call a number from the window; own patterns can be shared as files
- Recipes can use the found value, e.g. copy a customer number from a window with one hotkey

**Plugin Start**
- The tray icon is there before the plugins start, they no longer hold up the start of Greenshot
- A plugin which fails to start is switched off completely, it no longer leaves destinations behind which don't work
- The "Configure ..." entries of the plugins are no longer in the tray menu, the plugin settings are under Settings > Plugins

#### 🖼️ Image Format Support

**ImageSharp Integration** (#921)
- Added support for ImageSharp decoders and encoders
- Extended file format support
- By @Lakritzator

**PNG Quality Fix** (#744)
- Avoid quality parameter for PNG in file format handler
- Ensures lossless PNG exports
- By @danrhodes

**Smaller PNG files**
- PNG files, uploads, attachments and the clipboard are written as small as possible without losing anything, like optipng does
- Images with few colors get much smaller
- Greenshot now writes PNG, JPEG, BMP, GIF and WebP files with ImageSharp for everyone, not only for beta testers
- For problems, greenshot.ini has OutputFilePngCompressionLevel (default 9) and ClipboardPngCompressionLevel (default 8) to save faster, and OutputFilePngPalette to turn off PNG files with a palette
- The unused settings OptimizePNGCommand and OptimizePNGCommandArguments were removed, the External Command recipe step can still run any tool

**Open image from file lists every format**
- The dialog now also offers JPEG XR (.jxr, .hdp, .wdp, .wmp), DDS, EMF and WMF, the formats of the Windows image decoders on the PC (like HEIF, Camera RAW or JPEG XL), and "All files"
- Images open faster and use less memory, Windows reads them; photos are turned upright by their EXIF orientation again
- Codecs installed in Windows (e.g. HEIF, RAW or JPEG XL from the Microsoft Store) are used automatically, see [image formats](../vNext/image-formats.md)
- JPEG, BMP, GIF and TIFF files are saved by Windows: JPEG much faster, TIFF compressed (LZW)

**DIB Format** (#813)
- Fixed GCHandle memory leak in DibFileFormatHandler
- By @tsiakoulias

#### 🌍 Internationalization

**Translation Updates**
- Turkish: New installer language file (#639), updates (#689, #827)
- Swedish: Updated translation (#406)
- Polish: Updated translation (#585)
- Japanese: Language files update (#586)
- Persian/Farsi: Improved language file (#522)

**Custom Translation Agent** (#908)
- Added custom agent for translations to improve localization workflow
- By @jklingen

#### 🔔 Notifications

**Better notifications** (#1516)
- After a capture you get one notification that shows a small preview and lists where the capture went
- Click the notification to send the capture somewhere else, even after Greenshot was closed
- Buttons on the notification let you edit the capture, open its folder or copy the link of an upload
- If an export fails, the notification says which one and why
- QR codes found in a capture are shown on the notification, and their links can be copied
- Greenshot appears only once in the Windows notification settings
- Choose in the settings which notifications you want to see (all, warnings and errors, errors only, or none) and whether they show a preview

#### 🩺 Help with problems

**Log viewer in Self-Service**
- Read Greenshot's log in its own window and copy it, for example for an issue report
- Search the log: only the entries with your text are shown, including the details of an error
- New entries appear while the log viewer is open, also in a search
- Choose how much Greenshot writes to the log, until Greenshot restarts
- Links like `greenshot://log?search=HDR` open the log viewer with that search
- Links like `greenshot:config?Core.ReadApplicationText=False` change settings, for example from a support answer: only when you allow it in the Expert settings, and each link shows every setting with its current and new value before anything changes

#### 🖼️ Imgur

**Imgur uploads removed, delete your old ones in Self-Service**
- Greenshot no longer uploads to Imgur: Imgur would only allow it with paid or capped access for all Greenshot users
- If you uploaded images anonymously with an earlier Greenshot, it still has their delete keys: Self-Service lists those images so you can delete them from Imgur
- Save the delete links as a web page to keep them

#### 🩺 Self-Service

**Screenshots no longer end up on the Desktop unnoticed**
- When the screenshot folder couldn't be found, Greenshot switched it to the Desktop for good, without a message: e.g. a network drive without VPN, a renamed folder, or a folder with variables like ${YYYY}
- Now a missing folder is created, variables are filled in first, and only when the folder really can't be used (e.g. the network drive isn't there), Greenshot saves that one screenshot to the Desktop and says so: the setting stays

**Check where screenshots are saved**
- Self-Service shows whether the screenshot folder exists, whether Greenshot can write to it, and whether it's a network or OneDrive folder
- It also tells if the drive of the folder is missing, or the filename pattern gives no valid name
- The folder and the filename pattern can be reset to the default with one click

#### ♿ Accessibility

**Screen readers, keyboard, high contrast and text size** (settings, Self-Service, welcome, dialogs, plugins, recipe editor, capture)
- Narrator and other screen readers can name the buttons, lists and fields, and hear status changes
- The keyboard focus is always visible, also in dark mode
- Greenshot follows the Windows "Text size" setting and the "Animation effects" switch
- In the capture window, Tab and Shift+Tab select the next or previous window, and a screen reader hears the mode, window and size

### Bug Fixes & Improvements

#### 🐛 Critical Fixes

**Memory Leaks**
- Fixed GDI handle leaks in zoom matrices (#875)
- Fixed memory leak in Surface.Dispose method (#874)
- Fixed GCHandle memory leak in DibFileFormatHandler (#813)
- Dispose GDI resources on application exit (#865)
- Use 'using' statements for GDI+ resources in CaptureForm (#887)
- Dispose unused file streams in ClipboardHelper (#876)
- By @danrhodes and @tsiakoulias

**Drawing & Rendering Issues**
- Fixed black boxes/artifacts when using zoom levels like 75% (#944)
- Fixed blank objects when drawing at 66% or 75% zoom (#592)
- Fixed UI drawing glitches (zoomer and annotation drawing) (#948)
- Fixed TrackBar clipping in TornEdgeSettingsForm (#950)
- By @Lakritzator, @FF-Brown, and @Copilot

**File Handling**
- Fixed opening .greenshot files with emojis (#843)
- Fixed opening older .greenshot files with StepLabels (#844)
- By @Christian-Schulz

**Printing, PowerPoint and file names, bugs from the old bug tracker** (#1765)
- "Force grayscale printing" prints in gray also when the printer driver ignores it
- A capture shrunk to fit the page prints with sharper text
- With the PowerPoint slide layout ppLayoutBlank the capture goes on one slide, before an extra empty slide was added
- Invisible marks in window titles (e.g. of Microsoft Edge) are left out of file names
- File names from window titles and web pages can no longer hide text or fake their extension with invisible or right-to-left characters; emoji and scripts that need joining characters still work
- A name like CON or NUL, which Windows can't save, gets a _ in front

**Installer** (#1766)
- The installer shows the GPL without asking to accept it, the GPL doesn't need to be accepted to use Greenshot

**Editor bugs from the old bug tracker** (#1764)
- Closing an opened .greenshot file without changes no longer asks to save it, and its elements are no longer all selected after opening
- While a crop waits for Confirm or Cancel, the tool keys (R, E, T, ...) and shortcuts are blocked like the disabled buttons; before, they could leave the crop rectangle behind, and confirming it later gave an error
- A counter with a transparent fill can be selected, the counter button keeps its icon when the counter starts at 0 and shows the right number after undo, counters can start at up to 9999
- Ctrl+Backspace in a text box removes one word, also after a line break
- Invert keeps transparent areas transparent

**COM & Windows Integration**
- Handle unsupported COM event subscription gracefully (#867)
- Fixed null reference in cursor setter (#873)
- Fixed pointer conversion for bitmap data (#864)
- Restore bitmap lock state after drawing (#878)
- By @danrhodes

**Remote Desktop / RemoteApp (RAIL)** (#1324)
- Fixed the system tray icon permanently disappearing after taking a capture when using Greenshot over a RemoteApp/RAIL session (e.g. Azure Virtual Desktop)
- Greenshot no longer hides and re-shows the tray icon to dismiss a stale balloon tip when running in a Terminal Server/RDP session, since the RAIL shell could fail to resynchronize the icon recreation back to the local taskbar
- By @Copilot

#### ⚙️ Configuration & Settings

**One way to write variables** (#1693)
- The screenshot folder, file name, print footer, Outlook subject, external commands and recipes all use the same `${...}` values, e.g. `${payload.time:yyyy-MM-dd}`, `${payload.title}`, `${user.pictures}`; see [variables](../vNext/variables.md)
- The settings show what a file name or folder gives and what is wrong with it while you type
- Microsoft Edge window titles lose " - Microsoft Edge", the profile name and "and 12 more pages" (in all languages of Edge) in file names, like Firefox and Chrome already did
- New counters: per folder (`${counter.folder}`), per name and per key; a counter only goes up when a file was saved
- A window title or other text of a capture can no longer choose the folder or the program of an external command
- The settings of 1.3 are converted once and kept, so going back to 1.3 still works

**Clicking the tray icon** (#1708)
- Settings > General has a new "Tray icon" group: choose what a click and a double-click on the Greenshot icon next to the clock do
- Both start a recipe, e.g. a region capture, opening the folder of the last capture, the settings or the tray menu; the list has every recipe which needs nothing given to it
- A double-click opens the folder of the last capture again, as in 1.3 (it showed the tray menu in earlier 1.4 builds)
- The entries of the tray menu (captures, open file, open last capture location) are recipes now, so they can get a hotkey or be changed in the recipe editor

**Quick settings window and capture after a delay**
- The quick settings of the tray menu can open in a window of their own, e.g. from a hotkey or a click on the tray icon (recipe "Quick preferences")
- Captures start at once, also from a hotkey: the old 100 ms "capture delay" is gone, the tray menu itself waits until it has disappeared
- "Wait before every capture" (Settings and quick settings, off by default) waits a chosen time before every capture of the screen, with a countdown which doesn't close an open menu; an old capture delay you set is taken over
- A recipe can wait before the capture in the same way, and can ask how long to wait

**When the file already exists**
- greenshot.ini has OutputFileIfExists: Overwrite (the default), Ask (the save dialog, which now suggests the next free name) or AddNumber ("name (2).png", "name (3).png", ...). It replaces OutputFileAllowOverwrite; False there becomes Ask.

**Switching plugins and destinations on or off**
- Plugins and destinations can be switched on or off in the settings, without typing their names into greenshot.ini
- Administrators can block plugins and destinations, or allow only some and block everything else, with greenshot-fixed.ini, and decide if users may switch off more; the settings show the lines to copy
- A destination of a plugin which isn't loaded is no longer removed from the settings
- A plugin in a folder you can change (e.g. the portable version) which isn't signed by the makers of Greenshot isn't loaded until you allow it
- The plugin list in the settings shows who signed each plugin

**Update check**
- Settings > General: switch the update check on or off, choose the days between the checks, and "Check now" shows your version and a newer one with its download
- A released version only offers the next release, unless "Check for unstable updates" is on; an unstable (beta) version offers newer unstable versions and releases, whichever is newest

**Fewer settings**
- The window menus always show a preview of the window under the mouse, the setting "Show window thumbnails in context menu" is gone
- The magnifier is switched on and off with Z while capturing, the setting "Show magnifier" is gone

**Hotkeys in the settings**
- A hotkey which two recipes use is shown in red with the name of the other one, OK only closes the window once each hotkey is used once
- Changing a setting no longer registers all hotkeys again, only the ones which changed

**MAPI Client Detection** (#861)
- Fixed MAPI Client detection on HKCU registry
- By @htcfreek

**Destination Picker** (#911)
- Fixed destination picker functionality
- Updated label in settings for improved clarity (#909)
- By @Christian-Schulz and @jklingen

**Settings Dialog Folder Browser**
- Fixed crash when clicking Browse button in Settings dialog with inaccessible or invalid storage path
- Folder browser now gracefully falls back to My Documents when the configured path is unavailable, too long, or doesn't exist
- Prevents `System.InvalidOperationException: Unable to retrieve the root folder` error
- By @Copilot

**File and folder dialogs** (#988)
- All open, save and folder dialogs (settings, recipes, recipe editor, editor templates, stamps, imports and exports) are the current Windows dialogs, also for long paths; the old folder browser is gone
- The Save as dialog for a capture says in its title which capture it saves, e.g. "Save as: Inbox - Outlook (08:41:12)"
- Opening an image file offers each format on its own (e.g. only PNG), next to all formats Greenshot can open

**External Commands**
- An external command whose program isn't found when Greenshot starts (e.g. on a USB stick or a network drive) is no longer deleted from the settings, it is only left out of the menu until Greenshot starts with the program available again
- New settings page for the commands: add, change, remove, and share a command as a file (.gscommand.json) with export and import. The commands of Greenshot 1.3 are taken over once, MS Paint and Paint.NET come with Greenshot when they are installed
- A command can get the image or a text on standard input, its output can go to the clipboard, and it can have a timeout and exit codes which mean success
- A capture whose file name has characters like ( ) & or ' can be handed to a command, only " % and line breaks are refused
- A command which can't be started is reported as failed, Greenshot no longer tries again with administrator rights

**Plugin Configuration** (#733)
- Improved plugin configuration handling
- By @xqtp

**INI Configuration** (#595)
- Added thread-safe lock for IniConfig.SectionMap
- By @Christian-Schulz

#### 🎨 UI/UX Improvements

**Editor opens faster** (#1792)
- A new editor window opens about three times faster, on slower PCs this saves seconds

**Less memory after captures** (#1796)
- Greenshot's windows are drawn without the graphics card by default: the graphics driver no longer keeps up to several hundred MB after a region capture, and the capture window needs less CPU. The setting Hardware rendering brings the old behaviour back
- A few seconds after a capture or when a window closes, Greenshot gives the memory of the closed captures back
- A closed editor window no longer stays in memory until Greenshot exits
- The QR code scan of a capture needs much less memory
- The icons of the destination picker are loaded once, not every time it opens

**Large captures fit in the editor** (#1791)
- A capture which is bigger than the screen the editor opens on is zoomed to fit, so it is shown completely

**Editor keeps its size when restored**
- An editor which is minimized and brought back with the task bar keeps its window size

**Context Menu** (#670)
- Fixed delay in context menu
- By @Christian-Schulz

**Balloon Notifications** (#752)
- Fixed click on balloon tip to open Explorer
- By @Christian-Schulz

**Zoomer Improvements**
- Refactored zoomer opacity ImageAttributes handling (#866)
- By @danrhodes

**Clipboard Handling** (#877)
- Refactored clipboard retry logic in ClipboardHelper
- By @danrhodes

**Expert Tab** (#782)
- Amended spacing on Expert Tab
- By @danrhodes

**Group Box/Label** (#915)
- Simple group box/label extend
- By @danrhodes

**Portable App** (#890)
- Fixed missing emoji files in portable app
- By @Christian-Schulz

**Print Footer** (#820, #804)
- Use Greenshot's UI language for date formatting in print footer
- By @tsiakoulias

**Language**
- The first start uses the language of Windows instead of asking, the settings change it
- `--reload` also applies a language set in greenshot-fixed.ini

#### 🔒 Security Improvements

**TLS Protocol** (#814)
- Removed deprecated TLS 1.0/1.1 protocols
- Modern security standards
- By @tsiakoulias

**Clipboard data is treated as untrusted**
- Fixed an out-of-bounds read when pasting a crafted CF_DIBV5 (DIB) image: DIB data is now decoded by Dapplo.Windows.Clipboard's `DibImage`, from managed arrays with validated headers, also for `.dib` files
- Pasting editor elements no longer deserializes .NET objects from the clipboard with an unrestricted BinaryFormatter: elements are placed in Greenshot's own `Greenshot.DrawableContainerList` format, and on paste only the types a `.greenshot` file may contain are created, with a size limit
- Names of dropped or pasted virtual files (e.g. Outlook attachments) are sanitized

#### 🏗️ Development & Infrastructure

**Clipboard on Dapplo.Windows.Clipboard 3.2**
- All clipboard reads and writes use Dapplo.Windows.Clipboard instead of WinForms / WPF / OLE: the clipboard works on any thread, is only open for a moment (content is prepared before and decoded after), and waiting for a busy clipboard doesn't block the UI
- When another application keeps the clipboard open, the message names that application (before, it named the last application that copied something)
- Image copy: the formats are placed as text, PNG, DIBV5, DIB, HTML (richest first); DIBV5 keeps the transparency, also of premultiplied bitmaps; CF_HTML gets correct UTF-8 offsets; the `BITMAP` setting now places a DIB (Windows provides CF_BITMAP from it) instead of a .NET-only object
- Image paste and drop share one code path; images in HTML copied from Chrome / Edge (CF_HTML) are found now, relative image URLs are resolved, and JPEG, TIFF and uppercase file extensions are recognized
- Copying text from pipeline steps (e.g. the QR code step) and "copy path to clipboard" work from background threads
- Clipboard triggers recognize DIB, DIBV5 and file formats directly, and the format filter accepts a comma separated list

**Command Line Parsing**
- Migrated to System.CommandLine 2.0.3 for robust CLI argument parsing
- Replaced hand-written parser with industry-standard library
- Arguments now use `--` prefix (e.g., `--help`, `--exit`, `--reload`, `--no-run`)
- Language selection: `--language <language-code>` (was `/language [code]`)
- INI directory: `--ini-directory <directory>` (was `/inidirectory [path]`)
- Auto-generated help output with full option descriptions
- Added hidden `--restore` option for Windows Restart Manager support

**Build & Release**
- Added Chocolatey push support for releases (#742)
- Updated release scripts and versioning configuration (#717)
- Amended setup.iss to fall inline with standard practices (#837)
- Updated silent installation arguments (#786)
- By @Lakritzator, @jklingen, @danrhodes, and @hjenkel

**Code Quality**
- Fixed compiler error CS9273 in C#14 (#712)
- Fixed mixed code indentation (#618)
- Fixed mixed line endings (#617)
- Fixed comment typos (#616)
- Fixed typos in About dialogue box (#634)
- Fixed various typos (#895, #904)
- Housekeeping changes (#773, #928)
- By @Christian-Schulz, @Kissaki, @leewilmott, @ruyut, @Mr-Update, and @Lakritzator

**Documentation**
- Added copilot-instructions.md for repository onboarding (#749)
- Updated README.md (#556)
- By @Copilot and @devdrum

### New Contributors in 1.4

The following contributors made their first contributions to Greenshot during the 1.4 development cycle:

- @Copilot - Multiple AI-assisted improvements and fixes
- @danrhodes - Extensive memory leak fixes and improvements
- @ruyut - Typo fixes
- @htcfreek - MAPI detection fix
- @tsiakoulias - Memory leak fixes and localization improvements
- @Kissaki - Code quality improvements
- @leewilmott - UI typo fix
- @hjenkel - Installation improvements
- @devdrum - Documentation
- @armanatory - Persian translation
- @piotrtrkostrzewski94 - Polish translation
- @dotar - Swedish translation

---

## Release Timeline

### March 2026
- **v1.4.108** (Mar 14) - **Windows Graphics Capture API (Beta)**

### February 2026
- **v1.4.107** (Feb 14) - Windows Share & OCR fixes
- **v1.4.106** (Feb 13)
- **v1.4.105** (Feb 13) - Show beta tester info in about dialog
- **v1.4.104** (Feb 13) - Extend ServiceProvider
- **v1.4.103** (Feb 12) - Fix TrackBar clipping
- **v1.4.102** (Feb 11) - UI drawing glitch fixes
- **v1.4.100** (Feb 11) - **Text redaction with OCR (Beta)**
- **v1.4.99** (Feb 11) - **Remove transparency feature**
- **v1.4.98** (Feb 11) - Fix zoom artifacts
- **v1.4.96** (Feb 8) - **New capture technology**
- **v1.4.95** (Feb 7) - Housekeeping
- **v1.4.94** (Feb 7) - JIRA plugin fixes
- **v1.4.93-92** (Feb 5-6) - ImageSharp support
- **v1.4.91-90** (Feb 5) - Outlook & Windows Share fixes
- **v1.4.88-87** (Feb 4) - Destination picker & UI improvements

### January 2026
- **v1.4.85-83** (Jan 29) - Translation agent, Dropbox OAuth fix
- **v1.4.82-78** (Jan 28-29) - Memory leak fixes, OneNote fix
- **v1.4.77** (Jan 28) - **Confluence REST API migration**
- **v1.4.75-68** (Jan 27) - Multiple memory leak fixes, Word plugin fix
- **v1.4.67-61** (Jan 20-26) - Cursor capture, file opening fixes, MAPI fix
- **v1.4.60-53** (Jan 16-20) - File format compatibility fixes
- **v1.4.49-43** (Jan 14-15) - Chromium browser support and various fixes
- **v1.4.42-33** (Jan 10-14) - Portable app improvements, translations
- **v1.4.32-25** (Jan 9-10) - Plugin improvements, Windows integration

### December 2025
- **v1.4.24-17** (Dec 23-24) - Print footer localization, Windows 10 plugin integration
- **v1.4.16-5** (Dec 23) - Context menu fix, PNG quality fix, INI config fix, **Emoji support**

### November 2025
- **v1.4.1** (Nov 18) - **First 1.4 development build**, versioning configuration

---

## Comparison with 1.3

Greenshot 1.4 builds upon the stable 1.3 release with these key additions:

### New in 1.4
✨ Emoji support in editor  
✨ OCR-based text redaction (Beta)  
✨ Remove transparency feature  
✨ New capture technology  
✨ Windows Graphics Capture (WGC) API for higher-quality captures (Beta)  
✨ ImageSharp format support  
✨ Modernized plugin APIs (Confluence, Dropbox)  
✨ Better Windows 10/11 integration  
✨ Windows Restart Manager integration for seamless updates  
✨ Improved cursor capture  
✨ Enhanced memory management  
✨ Modern command line interface with System.CommandLine  

### Inherited from 1.3
✅ All security fixes from 1.3.290-1.3.312  
✅ Zoom functionality  
✅ High-DPI support  
✅ Portable ZIP distribution  
✅ Installation choice (per-user/all-users)  
✅ Keyboard shortcuts for editor  
✅ Enhanced crop functionality  

---

## Getting Involved

Greenshot 1.4 is under active development, and we welcome contributions!

- **Report Issues**: [GitHub Issues](https://github.com/greenshot/greenshot/issues)
- **Submit Pull Requests**: [Contributing Guide](../../CONTRIBUTING.md)
- **Test Builds**: Download and test continuous builds
- **Translations**: Help improve language support

---

## Technical Information

- **Version Scheme**: Uses NerdBank.GitVersioning
- **Build Type**: Continuous/unstable (unsigned)
- **Base Version**: 1.4 (as defined in src/version.json)
- **Development Branch**: `main`
- **Build System**: GitHub Actions workflow

For more information about the release process, see [docs/release-management.md](../release-management.md).

For detailed commit-by-commit changes, visit the [GitHub Releases page](https://github.com/greenshot/greenshot/releases) or the [Full Changelog](https://github.com/greenshot/greenshot/compare/v1.3.312...main).

---

## Migration Notes

If you're upgrading from 1.3 to a 1.4 continuous build:

1. **Backup your configuration**: Your settings in `%APPDATA%\Greenshot` should be preserved, but it's good practice to back them up
2. **Uninstall 1.3**: Completely uninstall the stable 1.3 release first
3. **Install 1.4 build**: Install the latest 1.4 continuous build
4. **Test thoroughly**: As these are development builds, test your usual workflows
5. **Update command line scripts**: If you use Greenshot with command line arguments, update from `/` style (e.g., `/exit`, `/reload`) to `--` style (e.g., `--exit`, `--reload`)

### Plugin API changes (clipboard)

- The `ClipboardHelper` methods which took a WinForms `IDataObject` were removed, and so were `GetDataObject()`, `GetFromDataObject`, `SetClipboardData(Type, object)`, the `ISurface` overloads of `SetClipboardData` / `TrySetClipboardData`, `GetImage()`, `GetImages`, `ContainsFormat`, `CurrentClipboardOwner` and `TrySetDataObjectOnce`
- Read with a `ClipboardSnapshot` (`ClipboardHelper.ReadSnapshot` / `ReadSnapshotAsync`, e.g. with `SelectImageReadFormats()`) and the `IClipboardDataSource` methods (`GetFirstImage`, `GetDrawables`, `GetText`, `GetHtmlImageUrls`, `ContainsImage`); for a drop use `new DataObjectReader((System.Runtime.InteropServices.ComTypes.IDataObject)e.Data)`
- Write with `ClipboardHelper.SetClipboardData(ClipboardContents)` / `SetClipboardDataAsync`, `SetClipboardData(string)`, or `IClipboardService`; `ClipboardHelper.ClipboardContent.DataObject` was replaced by `Contents` (a Dapplo `ClipboardContents`)
- Clipboard format names are the Win32 names reported by Dapplo (`CF_DIB`, `CF_DIBV5`, `CF_HDROP`, …) instead of the WinForms names

### Command Line Argument Changes

If you have scripts or shortcuts that use Greenshot's command line arguments, you'll need to update them:

| Old Argument | New Argument | Description |
|--------------|--------------|-------------|
| `/help`, `/h`, `/?` | `--help`, `-h` | Show help information |
| `/exit` | `--exit` | Close running Greenshot instance |
| `/reload` | `--reload` | Apply a changed greenshot-fixed.ini (greenshot.ini is locked while Greenshot runs) |
| `/norun` | `--no-run` | Start in configuration mode |
| `/language [code]` | `--language <language-code>` | Set interface language |
| `/inidirectory [path]` | `--ini-directory <directory>` | Set configuration directory |
| `[filename...]` | `[files...]` | Capture files (unchanged) |

Run `Greenshot --help` to see the complete list of available options with descriptions.

⚠️ **Important**: Since 1.4 builds are unsigned, you may see Windows SmartScreen warnings. This is expected for continuous builds.

---

## Known Issues

As 1.4 is in active development, there may be issues. Please check the [GitHub Issues](https://github.com/greenshot/greenshot/issues) page for:
- Known bugs and limitations
- Planned features
- Work in progress

Report any issues you encounter to help improve Greenshot!

---

*Last updated: March 14, 2026*  
*Latest continuous build: v1.4.108-g2fddb97*
