# Capturing from a camera or capture card

Greenshot can take a picture from a camera, an HDMI capture card (a frame grabber) or a document camera: anything Windows
lists as a camera. The capture then goes to the editor, a destination or a recipe like any other capture.

This is a beta feature: the menu item and the hotkey are there when *Enable beta-test features* is on (Expert settings). Recipes can
use it always.

## Taking a picture

1. Choose **Capture from camera or capture card...** in the tray menu, or press its hotkey (set it in the settings with the
   other hotkeys, it has none at first).
2. A window shows the live picture. Pick the **Device**, the **Format** (size and frames per second) and, if you want
   time to get ready, a **Countdown** of 3 or 10 seconds.
3. Press **Space** or **Enter** (or click **Capture**) at the right moment, e.g. for the right pose or the right frame of a
   video. With a countdown the picture is taken when it reaches zero, **Esc** stops the countdown.
4. **Esc** or **Cancel** closes the window without a capture.

**Close after capture** is on at first: the window closes with the capture. Turn it off to take several pictures one after
the other, e.g. for a collage: the window stays open, each capture goes to the destinations (or the destination picker)
on its own, and the window shows how many were taken. Close it with **Esc** or **Cancel** when you are done.

The picture is taken in the full size of the format, not in the size of the window. Greenshot remembers the device, the
format, the countdown and **Close after capture** for the next time.

## Which format

Without a choice Greenshot takes the largest picture with 25 to 60 frames per second, uncompressed when the device
offers it (no compression artifacts), e.g. 3840 x 2160 at 30 for a 4K capture card. Smaller formats with more frames per
second make a smoother preview. Greenshot uses 8-bit YUV formats and MJPEG: a 10-bit (HDR) format of a capture card isn't offered, and neither are RGB
formats (devices send them upside down in memory, Windows can't convert that; every device which offers RGB also offers
YUV).

## When another program uses the device

When another program (a video call, OBS, the Camera app) already uses the camera or capture card, Greenshot shows the same
picture: Windows shares it. The format is the one that program chose and can't be changed in Greenshot; the window says
so. A few older programs don't share the device, then Greenshot says that the device is in use.

## What a capture card delivers

Greenshot gets only what the capture card sends to the PC:

- **No signal**: without a source, or when the source is off, a card sends black or its own "no signal" picture. The
  window shows that picture. A recipe without the preview waits up to 10 seconds for a picture which isn't black, then
  fails with *No picture from ...*.
- **The logo of the card**: some cards show their own logo while they start, e.g. the UGREEN CM700 for about 6 seconds,
  only the first time after it was plugged in. In the preview, wait until your source shows. A recipe without the preview
  would take the logo then: when it may run right after plugging in, set `WarmUpMs` to a bit more (e.g. 7000).
- **Copy protection (HDCP)**: whether protected content (streaming apps, Blu-ray) comes through depends on the card. Most
  cards send black for it. Some sources (game consoles) can switch HDCP off in their settings.
- **HDR**: the card converts HDR input to a normal (SDR) picture, or sends a 10-bit format which Greenshot doesn't use.
- **Sound** isn't part of a screenshot. A recording takes it, see [Recording a video](#recording-a-video).

## When it doesn't work

- *No camera or capture card is connected*: Windows lists none. Some capture cards (mostly PCIe cards) need the driver
  of their maker before they appear as a camera.
- *Windows doesn't allow Greenshot to use the camera*: switch on **Let desktop apps access your camera** in Windows
  Settings > Privacy & security > Camera.
- *... was disconnected*: the device was unplugged while the window was open. Plug it in and choose it again.

## In recipes

The `Source` step with `SourceType` `CaptureDevice`, see [capture-recipes.md](capture-recipes.md#built-in-recipes-and-the-tray-menu). Its parameters
are `Device` (name or device id), `DeviceFormat` (e.g. `1920x1080@60`), `Preview` and `WarmUpMs` (pictures in the
first milliseconds after the start are skipped, default 500). Without `Preview`, or when the recipe
runs unattended, Greenshot takes the first picture which isn't black, so a recipe never waits for a click.

For a hotkey which captures straight away, choose **New** > **Capture from a camera without preview** in the recipe
editor and record a key: it captures the device chosen last in the preview and sends the picture to your destinations.

```json
{ "id": "acquire", "stepType": "Source", "parameters": { "SourceType": "CaptureDevice", "Device": "UGREEN 25173", "Preview": true } }
```

## Recording a video

The `RecordVideo` recipe step records a camera or capture card with `SourceType` `CaptureDevice`. It records the picture
straight from the device, in its size and frame rate, with the sound of the device (e.g. the HDMI audio of a capture card),
into an MP4 file. Windows encodes it, with the graphics card when it can. The parameters:

- `Device` and `DeviceFormat`, like the `Source` step. Without them, the device and format chosen last in the preview.
- `DurationSeconds`: how long to record. It is needed, a device has no window which closes.
- `AudioSource`: `CaptureDevice` (the default here) records the sound of the device, `Microphone` the microphone, `None`
  no sound. What the speakers play (`SystemAudio`) can't be recorded with a device.
- `Format` (`Mp4_H264` or `Mp4_HEVC`), `Bitrate`, `OutputDirectory` and `FilenamePattern` as for a screen recording.
  The size, frame rate and color settings of a screen recording don't apply: the video has those of the device.

```json
{ "id": "record", "stepType": "RecordVideo", "parameters": { "SourceType": "CaptureDevice", "Device": "UGREEN 25173", "DurationSeconds": 60 } }
```

A screen recording can take the sound of a capture card too: `AudioSource` `CaptureDevice` records the audio input of
the device named in `Device` (or chosen last), e.g. for a recording of a game window with the sound from the console.

When another program uses the device, Windows may not allow a second program to record it; the step then fails with
*... is used by another program*.

For developers: the live picture comes from `CaptureDeviceSource`, an `ILiveFrameSource` which
`LiveCaptureImage` shows, see [live-capture-for-plugins.md](live-capture-for-plugins.md). Windows converts (and decodes) the frames
on the graphics card when there is one, they stay there; only without one they go through the CPU. A source for a monitor
(like GreenBoard's background) passes the monitor size as `largest` to `StartAsync`: a bigger picture is only work.
