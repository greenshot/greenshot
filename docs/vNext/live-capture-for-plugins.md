# Live pictures and overlays for plugins

What a plugin can use to show a live picture of a window or monitor, to draw over the screen, and to tie that to hotkeys, a
selection and the editor. Greenshot uses the same parts itself (the capture window on the live screen). Everything here is Windows
only, the live picture needs Windows Graphics Capture (`LiveCaptureSource.IsSupported`).

## A live picture: `LiveCaptureSource` and `LiveCaptureImage`

`Greenshot.Base.Capturing.LiveCaptureSource` captures a window or a monitor continuously with Windows Graphics Capture:

```csharp
var source = await LiveCaptureSource.StartForWindowAsync(windowHandle, includeCursor: true);
// or: await LiveCaptureSource.StartForMonitorAsync(displayInfo.MonitorHandle);
if (source == null)
{
    // Windows Graphics Capture can't capture it (not supported, a protected window, ...)
}
```

- Every frame stays on the graphics card: it is copied into a texture which `LiveCaptureImage` shows without a copy through the CPU.
- A window source holds only that window, also when other windows cover it. A minimized window sends no frames.
- `contentOnly: true` cuts every frame of a window to its content (client area), without title bar and frame; applications which
  draw their own title bar keep it.
- A monitor source holds everything on the monitor, except windows which are excluded from capture (see `SeeThroughWindow` below).
  Don't show the picture of a monitor on the same monitor: it shows itself again and again.
- Windows only sends a frame when something changed. `FrameArrived` is raised on a thread of the thread pool, `Closed` when the window
  closed or the monitor went away.
- `Size` follows the window's size. `IncludeCursor` can change while it runs.
- `GetFrameAsync()` gives the newest picture as a `Bitmap`, e.g. to capture what is shown.
- It has its own Direct3D 11 device, so it doesn't hold the device of the screenshots. Dispose it when it isn't needed anymore.

**HDR**: on an HDR monitor the frames are tone mapped on the graphics card to 8-bit SDR, the same way as an HDR screenshot
(see [hdr.md](hdr.md)). The brightness is measured twice a second and the white level follows it smoothly (half way after 0.4 s),
so the picture doesn't jump when a bright window opens or a video cuts. So a window with this picture can be shared in a video call
or recorded, and looks like the screen. The format is chosen when the source starts: a window which moves to a monitor with other
HDR settings keeps the format of the start. There is no HDR output.

`Greenshot.Base.Wpf.LiveCaptureImage` is an `Image` which shows a source (any `ILiveFrameSource`):

```csharp
_hardware = HardwareRendering.Use(); // before the window is created
var image = new LiveCaptureImage { CaptureSource = source };
// ... put it into a window, scale or zoom it like any element (RenderTransform, Viewbox, Clip): WPF does it on the graphics card
// when done (on the UI thread): image.Dispose(); source.Dispose(); _hardware.Dispose();
```

- Use it in a window which renders with the graphics card (`HardwareRendering.Use()`). Without it WPF copies every frame in software,
  which works but is slow for a large picture.
- It skips frames when the UI thread is busy, it never queues them up.
- Draw on top of it with other WPF elements in the same window.
- WPF shows only 8-bit pictures, which is why the source tone maps.

## A camera or capture card: `CaptureDeviceSource`

`Greenshot.Base.Capturing.CaptureDeviceSource` reads a camera, an HDMI capture card or a document camera with
Windows.Media.Capture. It is an `ILiveFrameSource` like `LiveCaptureSource`, so `LiveCaptureImage` shows it the same way:

```csharp
var devices = await CaptureDeviceInfo.FindAllAsync();           // name, id and formats of each device
try
{
    var source = await CaptureDeviceSource.StartAsync(devices[0].Id, "1920x1080@60"); // format: null for the best
    image.CaptureSource = source;
}
catch (CaptureDeviceException ex)
{
    // ex.Problem: NotFound, AccessDenied (Windows privacy settings), InUse, Failed
}
```

- Windows converts the frames of the device (NV12, YUY2, MJPEG, ...) to BGRA, they are copied into the shared texture once.
  Only 8-bit formats are chosen (`CaptureDeviceFormat.IsUsable`), a 10-bit format of a capture card isn't.
- When another program uses the device, Greenshot reads it shared: `IsShared` is true and `Format` is what that program chose.
- `Closed` is raised when the device is unplugged.
- `WaitForPictureAsync` waits for the first picture which isn't black (a card without signal, a camera which starts).
- Remember a device by `CaptureDeviceInfo.Id`; names aren't unique.

`ILiveFrameSource` is the contract of both: `Size`, `FrameArrived`, `Closed`, `SharedFrame` (the shared handle of an 8-bit
B8G8R8A8 texture with a version which changes for a new texture) and `GetFrameAsync`. Another source of live pictures can
implement it to be shown by `LiveCaptureImage`.

## Drawing over the screen: `SeeThroughWindow`

`Greenshot.Base.Wpf.SeeThroughWindow` makes a WPF window see-through where it draws nothing, while WPF still renders it with the
graphics card (the window isn't a layered window, DWM blends its alpha). The capture window uses it on the live screen.

```csharp
protected override void OnSourceInitialized(EventArgs e)
{
    base.OnSourceInitialized(e);
    _seeThrough = SeeThroughWindow.Apply(this, excludeFromCapture: false);
    _seeThrough.TakesNoFocus = true; // clicks don't take the focus from the application below
}
```

- `excludeFromCapture: true` leaves the window out of every capture of the screen: Greenshot's own captures, a monitor source of
  `LiveCaptureSource`, but also a screen share or a recording of other programs. Use `false` for something the audience has to see.
- `TakesNoFocus` (WS_EX_NOACTIVATE): the window doesn't take the focus when it is clicked, its keys then come from a keyboard hook
  (`KeyboardHook` of Dapplo.Windows.Input).
- The window gets every click, also where it is transparent. `IsClickThrough = true` lets the clicks through to the windows below
  it, also of other applications (WS_EX_LAYERED | WS_EX_TRANSPARENT, with the layered alpha at 255). Switch it on for a pointer or
  drawings which stay while the user works in the application below, off to draw. Windows lets clicks through a layered window only,
  and WPF removes WS_EX_LAYERED from a window which it renders with the graphics card (its HwndTarget, in WM_STYLECHANGING), so
  `SeeThroughWindow` keeps it with a hook while the window is click-through. WPF keeps rendering with the graphics card, there is no
  copy through the CPU as with `AllowsTransparency`. Sources: [Transparent windows in WPF](https://learn.microsoft.com/en-us/archive/blogs/dwayneneed/transparent-windows-in-wpf)
  (WPF enforces WS_EX_LAYERED), [lindexi](https://lindexi-blog.vercel.app/posts/WPF-制作支持点击穿透的高性能的透明背景异形窗口) (the hook).

## What plugins can use already

**A hotkey**: register a built-in recipe with a hotkey trigger, `services.AddService<IBuiltInRecipeProvider>(...)` in
`ConfigureServices`. Its hotkey is listed and can be changed in the settings and in the Self-Service window, with the check for
conflicts. The recipe runs a step of the plugin (`AddRecipeStepProvider`). Let the hotkey refer to a recipe option, so the user can
change it without editing the recipe.

**Picking a window or an area**: the recipe has a Source step and an `InteractiveSelection` step; the plugin's step reads
`context.Properties["SelectedWindow"]` (an `IInteropWindow`) or the selection of the capture. With `ScreenMode` `Live` the user selects
on the live screen. A capture tool of the plugin which implements `ISelectionCaptureTool` takes over what happens with the
selection, see [capture-tools.md](capture-tools.md).

**Opening a picture in the editor with editable elements**: create a surface with `SimpleServiceProvider.Current.GetInstance<Func<ISurface>>()`,
add elements with `RecipeDrawableRegistry.Instance.CreateDrawable("Arrow", surface, parameters, context)` (the same types and properties
as the Annotation step of a recipe, see `AnnotationProperties`; the built-in types don't need a context, pass null outside of a recipe) and `surface.AddElement(...)`, then export it to the `Editor` destination
with `DestinationExporter.ExportAsync`.

**Recording a video**: `new WindowsGraphicsCaptureVideoService()` (`IVideoCaptureService`) records a window, a monitor or an area with sound (`AudioCaptureSource`).
