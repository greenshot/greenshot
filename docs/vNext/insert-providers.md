# Insert providers (for plugin developers)

A plugin can offer something to insert, for parts of Greenshot which don't know the plugin. GreenBoard (beta) shows every
provider in the Insert group of its bar. The Zxing plugin offers QR codes and barcodes this way.

## The contract

`IInsertProvider` (`Greenshot.Base/Interfaces`):

- `Name`: what the user sees, in the current language (e.g. "QR / Barcode").
- `Symbol`: one or two characters for a button or a menu entry (e.g. "▦").
- `CreateAsync(owner, cancellationToken)`: asks the user what to insert, in a window of the provider, owned by `owner` (it
  stays above it, also when `owner` is always on top). Returns `null` when the user cancelled.

The result is an `InsertContent`:

- `Name`: what it is, for screen readers and tooltips (e.g. the link of a QR code).
- `AspectRatio`: width / height.
- `Render(width)`: draws the picture with that width in pixels and returns a frozen `BitmapSource`. The part that shows it asks
  again when the size changes (thickness, zoom, export), so the picture stays sharp at every size.

Everything runs on the UI thread.

## Registering

```csharp
public void ConfigureServices(IPluginServices services)
{
    services.AddService<IInsertProvider>(new MyInsertProvider());
}
```

A provider which is only for beta testers registers with `AddServices<IInsertProvider>(() => ...)`, like the stamps
(`IStampProvider`, see [stamps.md](stamps.md)). A part asks with
`SimpleServiceProvider.Current.GetAllInstances<IInsertProvider>()` and shows nothing when there is none.

## QR codes and barcodes (Zxing)

`ZxingInsertProvider` opens the barcode window of the editor (`ZxingEditorWindow`): text and links, Wi-Fi, business card,
payment, e-mail, event, phone, SMS, location, and the other barcode formats. A link or text on the clipboard is filled in.
The quiet zone is 2 modules, so the code can be scanned from a screen share or a beamer.
