# Greenshot 1.4 (vNext) documentation

These documents describe Greenshot 1.4, which is in development on the `main` branch. The features are not in Greenshot 1.3 or
work differently there, and they can still change before the release. The documentation of the current release is in the
[parent folder](../README.md).

**For users**

The image editor includes a **Draw polyline (P)** tool in the toolbar and Object menu.
Click to place each corner and preview the next straight segment. Hold Shift to snap the
segment's angle to 15° steps, like the line tool. After two segments, click near the first point to close
the shape: the last corner connects back to the start, which stays one joined corner.
Double-click, right-click, or press Enter to finish an open polyline; Escape cancels it.
Switching tools keeps the placed segments. Select a completed polyline to drag individual vertex handles; Shift snaps
a dragged vertex to 15° steps from the previous vertex (or the next vertex for the first point of an open polyline).
Drag a segment with the selection tool to move the whole polyline. Polylines can be styled,
copied, and undone as one object, and stay editable when saved in the `.greenshot` format.

| Document | What it is about |
|---|---|
| [capture-user-guide.md](capture-user-guide.md) | Taking a screenshot: modes, helpers, keys and settings |
| [capture-recipes.md](capture-recipes.md) | Recipes: automating what happens with a capture |
| [capture-device.md](capture-device.md) | Capturing from a camera, an HDMI capture card or a document camera, with a live preview (beta) |
| [viewer.md](viewer.md) | The viewer: a capture in a small window of its own, e.g. on top to compare it |
| [image-formats.md](image-formats.md) | Which image formats Greenshot opens and saves, and more formats with codecs installed in Windows |
| [external-commands.md](external-commands.md) | External commands: handing a capture to another program, sharing a command as a file |
| [custom-uploader.md](custom-uploader.md) | Uploading to a service of your choice with an uploader file (.sxcu) |
| [image-search.md](image-search.md) | Searching the web for a capture with Bing or Yandex (beta) |
| [editor-panels.md](editor-panels.md) | The panel area of the editor: the Selection panel with size, position and the emoji picker |
| [stamps.md](stamps.md) | Stamps: small images to insert into the editor or give to other programs |
| [greenboard.md](greenboard.md) | GreenBoard (beta): draw on the screen and point at it while presenting |
| [collage.md](collage.md) | Collages: several images in one, arranged with a layout (beta) |
| [text-recognition.md](text-recognition.md) | Text in your captures: what OCR is, copying text from the screen, the OCR engines (Windows OCR, RapidOCR) and text from the applications |
| [self-service.md](self-service.md) | The Self-Service window: checking that Greenshot is set up as expected |
| [welcome-window.md](welcome-window.md) | The welcome window at the first start |
| [autostart.md](autostart.md) | Starting Greenshot with Windows |
| [plugins-and-destinations.md](plugins-and-destinations.md) | Switching plugins and destinations on or off, and locking it for all users |
| [policies.md](policies.md) | Configuring Greenshot with Windows policies (Group Policy, Intune), and what greenshot.ini keeps |
| [plugin-loading.md](plugin-loading.md) | How plugins are loaded, the signature check and the question about unsigned plugins |
| [mcp-server.md](mcp-server.md) | Letting AI tools use Greenshot through greenshot-mcp.exe |
| [hiding-text.md](hiding-text.md) | Hiding text: blur, pixelate, Redact Text, how strong they are and what they don't protect |

**For developers**

| Document | What it is about |
|---|---|
| [code-structure.md](code-structure.md) | Where code goes and how it is named |
| [accessibility.md](accessibility.md) | Rules for screen readers, keyboard, high contrast and text size, and how to check them |
| [ui-how-to.md](ui-how-to.md) | Building windows and settings pages: styles, texts, settings |
| [translation](translation/README.md) | Language packs and how to translate Greenshot |
| [hdr.md](hdr.md) | HDR captures: SDR and HDR, tone mapping, the HDR image, the edits of the editor and writing JPEG XR files |
| [editor-panels.md](editor-panels.md#for-developers) | Adding panels and sections to the panel area of the editor |
| [capture-tools.md](capture-tools.md) | How the capture modes and helpers are built, and how a plugin adds its own |
| [live-capture-for-plugins.md](live-capture-for-plugins.md) | Live pictures of a window or monitor (also HDR), see-through windows over the screen, and what plugins use for hotkeys, selections and the editor |
| [notifications.md](notifications.md) | Notifications: toasts and the tray icon |
| [http.md](http.md) | Talking to services on the Internet with `HttpService` |
| [destination-definitions.md](destination-definitions.md) | Destinations made of code plus definitions (data), like the custom uploader |
| [greenshot-proxy-and-integration.md](greenshot-proxy-and-integration.md) | The native proxy, IPC, command line and the browser extension |
| [async-threading-roadmap.md](async-threading-roadmap.md) | The threading model and the async rules |
| [recipe-contracts-cli-query-plan.md](recipe-contracts-cli-query-plan.md) | Plan: recipe contracts, CLI queries and error handling |
| [expression-engine.md](expression-engine.md) | Design: one syntax and one resolver for variables (`${...}`) in settings, recipes and plugins |
| [recipe.schema.json](recipe.schema.json), [examples](examples) | The JSON schema of recipes and example recipes; more recipes are in [greenshot/greenshot-recipes](https://github.com/greenshot/greenshot-recipes) |
| [upstream](upstream/wpf-notifyicon-prompt.md) | Changes Greenshot would like in libraries it uses |
