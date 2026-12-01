/*
 * Greenshot - a free and open source screenshot tool
 * Copyright (C) 2007-2026 Thomas Braun, Jens Klingen, Robin Krom
 * 
 * For more information see: https://getgreenshot.org/
 * The Greenshot project is hosted on GitHub https://github.com/greenshot/greenshot
 * 
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Dapplo.Ini;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Desktop;
using Dapplo.Windows.User32;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces.Video;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Contracts;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Video;
using Greenshot.Base.Expressions;
using Greenshot.Capturing;
using log4net;

namespace Greenshot.Recipes.Steps
{
    /// <summary>
    /// Experimental DAG recipe step that records screen video using Windows.Graphics.Capture.
    /// Can record full-screen, a window, or a fixed region, and outputs the resulting MP4 file
    /// into the pipeline context for downstream export or automation steps.
    /// A camera or capture card (SourceType CaptureDevice) is recorded with its own audio by Media Foundation, without the screen.
    /// </summary>
    [StepInfo(WellKnownStepTypes.RecordVideo, "Record Video", "Records a video of a monitor, window or region (Windows Graphics Capture), or of a camera or capture card.", "Video")]
    [StepParameter("SourceType", ContractDataType.Enum, DefaultValue = "ActiveWindow", Description = "What to record", AllowedValues = new[] { "ActiveWindow", "Window", "Region", "Monitor", "CaptureDevice" })]
    [StepParameter("Device", ContractDataType.String, Description = "Camera or capture card: its name or id, empty for the one chosen last (CaptureDevice, and the audio CaptureDevice)")]
    [StepParameter("DeviceFormat", ContractDataType.String, Description = "Format of the camera or capture card, e.g. 1920x1080@60, empty for the best (CaptureDevice)")]
    [StepParameter("MonitorIndex", ContractDataType.Integer, Description = "Monitor to record (Monitor)")]
    [StepParameter("WindowTitlePattern", ContractDataType.String, Description = "Window title regular expression (Window)")]
    [StepParameter("ProcessName", ContractDataType.String, Description = "Process of the window (Window)")]
    [StepParameter("MatchCase", ContractDataType.Boolean, Description = "Match the window title case-sensitively")]
    [StepParameter("RegionX", ContractDataType.Integer, Description = "Region (Region)")]
    [StepParameter("RegionY", ContractDataType.Integer, Description = "Region (Region)")]
    [StepParameter("RegionWidth", ContractDataType.Integer, Description = "Region (Region)")]
    [StepParameter("RegionHeight", ContractDataType.Integer, Description = "Region (Region)")]
    [StepParameter("DelayMs", ContractDataType.Integer, Description = "Delay before recording in milliseconds")]
    [StepParameter("DurationSeconds", ContractDataType.Integer, Description = "Length of the recording")]
    [StepParameter("UntilWindowCloses", ContractDataType.Boolean, Description = "Record until the window closes (Window)")]
    [StepParameter("Preset", ContractDataType.String, Description = "Quality preset")]
    [StepParameter("Format", ContractDataType.String, Description = "Video format")]
    [StepParameter("FrameRate", ContractDataType.Integer, Description = "Frames per second")]
    [StepParameter("Bitrate", ContractDataType.Integer, Description = "Bitrate")]
    [StepParameter("TargetWidth", ContractDataType.Integer, Description = "Output width")]
    [StepParameter("TargetHeight", ContractDataType.Integer, Description = "Output height")]
    [StepParameter("ScaleFactor", ContractDataType.Decimal, Description = "Output scale")]
    [StepParameter("ColorMode", ContractDataType.String, Description = "Color mode")]
    [StepParameter("CaptureMouseCursor", ContractDataType.Boolean, DefaultValue = true, Description = "Record the mouse cursor")]
    [StepParameter("ShowCaptureBorder", ContractDataType.Boolean, DefaultValue = false, Description = "Show the Windows capture border")]
    [StepParameter("WindowResizeBehavior", ContractDataType.String, Description = "What to do when the window is resized")]
    [StepParameter("AudioSource", ContractDataType.String, DefaultValue = "None", Description = "Audio to record: None, Microphone, SystemAudio, SystemAudioAndMicrophone or CaptureDevice (the audio of the camera or capture card, the default when recording one)")]
    [StepParameter("PreventSleepWhileRecording", ContractDataType.Boolean, DefaultValue = true, Description = "Keep the PC awake while recording")]
    [StepParameter("AutoPauseOnSessionLock", ContractDataType.Boolean, DefaultValue = true, Description = "Pause while the PC is locked")]
    [StepParameter("OutputDirectory", ContractDataType.DirectoryPath, Description = "Directory to write to")]
    [StepParameter("FilenamePattern", ContractDataType.String, Purpose = TemplatePurpose.FileName, Description = "File name in OutputDirectory, e.g. Greenshot_${time.now:yyyyMMdd_HHmmss}.mp4 (the default)")]
    [StepInputVariable("SourceType", ContractDataType.Enum, Description = "What to record, when the parameter is not set")]
    [StepInputVariable("WindowHandle", ContractDataType.Object, Description = "Window to record (set by the caller)")]
    [StepInputVariable("CaptureRegion", ContractDataType.Object, Description = "Region to record (set by the caller)")]
    [StepOutputVariable("VideoFilePath", ContractDataType.FilePath, "Path of the recorded video")]
    [StepOutputVariable("VideoRecordingResult", ContractDataType.Object, "Details of the recording")]
    public class RecordVideoRecipeStep : ICaptureStep, IRequiresRecipeAuthorization
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(RecordVideoRecipeStep));
        private static readonly ICoreConfiguration CoreConfig = IniConfigRegistry.GetSection<ICoreConfiguration>();

        public string Name { get; }
        public RecipeNodeConfig Config { get; }

        /// <summary>
        /// A recording to a configured file or directory writes there: the user has to allow file system access
        /// </summary>
        public IEnumerable<RecipeGatedAction> GetGatedActions()
        {
            string target = Config.GetParameter<string>("OutputDirectory");
            if (!string.IsNullOrWhiteSpace(target))
            {
                yield return new RecipeGatedAction(RecipeGateType.FileSystemAccess, $"Writes the video to {target}");
            }
        }

        public RecordVideoRecipeStep(RecipeNodeConfig config)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Name = config.Name ?? "RecordVideo";
        }

        public async Task ExecuteAsync(CaptureFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));

            // Optional pre-capture delay
            int delayMs = Config.GetParameter("DelayMs", 0);

            if (delayMs > 0)
            {
                Log.Info($"Delaying {delayMs}ms before video recording...");
                await Task.Delay(delayMs, cancellationToken).ConfigureAwait(false);
                if (cancellationToken.IsCancellationRequested)
                {
                    context.State = CaptureFlowState.Cancelled;
                    return;
                }
            }

            // After the delay: the window which is active then is recorded
            var options = BuildOptions(context);
            bool captureDevice = options.Target.TargetType == VideoCaptureTargetType.CaptureDevice;
            IVideoCaptureService videoService = captureDevice ? new CaptureDeviceVideoService() : new WindowsGraphicsCaptureVideoService();
            if (!videoService.IsSupported)
            {
                Log.Warn("Windows Graphics Capture is not supported on this operating system.");
                context.State = CaptureFlowState.Failed;
                return;
            }

            // Read duration or wait until window closes
            int durationSeconds = Config.GetParameter("DurationSeconds", 0);
            if (captureDevice && durationSeconds <= 0)
            {
                // A device has no window which closes
                context.Fail("Recording a camera or capture card needs DurationSeconds.");
                return;
            }

            // The audio of a camera or capture card with the screen
            if (!captureDevice && options.AudioSource == AudioCaptureSource.CaptureDevice)
            {
                options.AudioDeviceId = await CaptureDeviceAudio.FindEndpointIdAsync(DeviceParameter()).ConfigureAwait(false);
                if (options.AudioDeviceId == null)
                {
                    Log.Info("The camera or capture card has no audio (or isn't connected), the video is recorded without audio.");
                    options.AudioSource = AudioCaptureSource.None;
                }
            }

            Log.Info($"Executing RecordVideoRecipeStep: Target={options.Target}, Format={options.Format}, FPS={options.FrameRate}, Bitrate={options.Bitrate}");

            IVideoRecordingSession started;
            try
            {
                started = await videoService.StartRecordingAsync(options, cancellationToken).ConfigureAwait(false);
            }
            catch (CaptureDeviceException ex)
            {
                Log.Info($"The capture device can't be recorded: {ex.Message}");
                context.Fail(CaptureDeviceCaptureSource.DescribeProblem(ex));
                return;
            }
            using var session = started;

            bool untilWindowCloses = Config.GetParameter("UntilWindowCloses", options.Target.TargetType == VideoCaptureTargetType.Window && durationSeconds <= 0);

            if (durationSeconds > 0)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(durationSeconds), cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    await session.CancelAsync().ConfigureAwait(false);
                    context.State = CaptureFlowState.Cancelled;
                    return;
                }
            }
            else if (untilWindowCloses && options.Target.TargetType == VideoCaptureTargetType.Window)
            {
                IntPtr hWnd = options.Target.WindowHandle;
                Log.Info($"Recording window 0x{hWnd:X8} until it closes...");
                try
                {
                    while (session.State == RecordingState.Recording || session.State == RecordingState.Paused)
                    {
                        if (cancellationToken.IsCancellationRequested)
                        {
                            await session.CancelAsync().ConfigureAwait(false);
                            context.State = CaptureFlowState.Cancelled;
                            return;
                        }

                        if (hWnd != IntPtr.Zero && !IsWindow(hWnd))
                        {
                            Log.Info($"Target window (0x{hWnd:X8}) has closed. Finalizing recording.");
                            break;
                        }

                        await Task.Delay(250, cancellationToken).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException)
                {
                    await session.CancelAsync().ConfigureAwait(false);
                    context.State = CaptureFlowState.Cancelled;
                    return;
                }
            }

            var result = await session.StopAsync().ConfigureAwait(false);

            context.Properties["VideoRecordingResult"] = result;
            context.Properties["VideoFilePath"] = result.FilePath;

            if (context.Payload == null)
            {
                context.Payload = new CapturePayload();
            }
            context.Payload.Metadata["VideoRecordingResult"] = result;
            context.Payload.Metadata["VideoFilePath"] = result.FilePath;

            Log.Info($"Video recording completed successfully: {result.FilePath} ({result.FileSizeBytes} bytes)");
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr hWnd);

        /// <summary>
        /// The camera or capture card of the Device parameter, else the one chosen last in the preview
        /// </summary>
        private string DeviceParameter()
        {
            string device = Config.GetParameter<string>("Device", null);
            return string.IsNullOrWhiteSpace(device) ? CoreConfig?.CaptureDevice : device;
        }

        private VideoCaptureOptions BuildOptions(CaptureFlowContext context)
        {
            var options = new VideoCaptureOptions();

            // 1. Resolve Target / Source Type
            string sourceType = Config.GetParameter<string>("SourceType", null)
                ?? (context.Properties.TryGetValue("SourceType", out var stObj) ? stObj?.ToString() : null)
                ?? "ActiveWindow";

            if (string.Equals(sourceType, "Window", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(sourceType, "ActiveWindow", StringComparison.OrdinalIgnoreCase))
            {
                IntPtr hWnd = IntPtr.Zero;

                // Pre-supplied window handle from context or previous node
                if (context.Properties.TryGetValue("WindowHandle", out var wndObj) && wndObj is IntPtr h && h != IntPtr.Zero)
                {
                    hWnd = h;
                }
                else
                {
                    string titlePattern = Config.GetParameter<string>("WindowTitlePattern", null);
                    string processName = Config.GetParameter<string>("ProcessName", null);
                    bool matchCase = Config.GetParameter("MatchCase", false);

                    if (!string.IsNullOrEmpty(titlePattern) || !string.IsNullOrEmpty(processName))
                    {
                        var win = WindowHelper.FindMatchingWindow(titlePattern, processName, matchCase);
                        if (win != null)
                        {
                            hWnd = win.Handle;
                            Log.Info($"Resolved targeted window: '{win.GetCaption()}' (0x{hWnd:X8})");
                        }
                        else
                        {
                            Log.Warn($"No window found matching pattern='{titlePattern}', process='{processName}'. Falling back to foreground window.");
                        }
                    }

                    if (hWnd == IntPtr.Zero)
                    {
                        // The window which was active when the recording was triggered, the flow runs later on the pool
                        hWnd = context.TriggerContext != null && context.TriggerContext.HasExternalForegroundWindow
                            ? context.TriggerContext.ForegroundWindow
                            : User32Api.GetForegroundWindow();
                    }
                }

                options.Target = VideoCaptureTarget.FromWindow(hWnd);
            }
            else if (string.Equals(sourceType, "CaptureDevice", StringComparison.OrdinalIgnoreCase))
            {
                string deviceFormat = Config.GetParameter<string>("DeviceFormat", null);
                if (string.IsNullOrWhiteSpace(deviceFormat) && string.IsNullOrWhiteSpace(Config.GetParameter<string>("Device", null)))
                {
                    // The format chosen last goes with the device chosen last
                    deviceFormat = CoreConfig?.CaptureDeviceFormat;
                }
                options.Target = VideoCaptureTarget.FromCaptureDevice(DeviceParameter(), deviceFormat);
            }
            else if (string.Equals(sourceType, "Region", StringComparison.OrdinalIgnoreCase))
            {
                NativeRect region = NativeRect.Empty;
                if (context.Properties.TryGetValue("CaptureRegion", out var regObj) && regObj is NativeRect r && !r.IsEmpty)
                {
                    region = r;
                }
                else
                {
                    int x = Config.GetParameter("RegionX", 0);
                    int y = Config.GetParameter("RegionY", 0);
                    int w = Config.GetParameter("RegionWidth", 800);
                    int h = Config.GetParameter("RegionHeight", 600);
                    region = new NativeRect(x, y, w, h);
                }
                options.Target = VideoCaptureTarget.FromRegion(region);
            }
            else
            {
                // Fullscreen / Screen / Monitor
                int monitorIndex = Config.GetParameter("MonitorIndex", -1);
                var allMonitors = DisplayInfo.AllDisplayInfos;
                DisplayInfo monitor = null;

                if (monitorIndex >= 0 && monitorIndex < allMonitors.Length)
                {
                    monitor = allMonitors[monitorIndex];
                }
                else
                {
                    monitor = allMonitors.FirstOrDefault(d => d.IsPrimary) ?? allMonitors.First();
                }

                options.Target = VideoCaptureTarget.FromMonitor(monitor.MonitorHandle);
            }

            // 2. Preset (applied first so individual settings can override)
            string presetStr = Config.GetParameter<string>("Preset", null);
            if (!string.IsNullOrWhiteSpace(presetStr) && Enum.TryParse<VideoEncodingPreset>(presetStr, true, out var preset))
            {
                options.ApplyPreset(preset);
            }

            // 3. Format / Codec
            string formatStr = Config.GetParameter<string>("Format", null);
            if (!string.IsNullOrWhiteSpace(formatStr) && Enum.TryParse<VideoFormat>(formatStr, true, out var format))
            {
                options.Format = format;
            }

            // 4. Frame Rate
            int fps = Config.GetParameter("FrameRate", 0);
            if (fps > 0) options.FrameRate = fps;

            // 5. Bitrate
            int bitrate = Config.GetParameter("Bitrate", 0);
            if (bitrate > 0) options.Bitrate = bitrate;

            // 6. Target Size & Scaling
            int targetW = Config.GetParameter("TargetWidth", 0);
            int targetH = Config.GetParameter("TargetHeight", 0);
            if (targetW > 0 && targetH > 0)
            {
                options.TargetSize = new Size(targetW, targetH);
            }

            double scale = Config.GetParameter("ScaleFactor", 0.0);
            if (scale > 0.0 && scale <= 2.0)
            {
                options.ScaleFactor = scale;
            }

            // 7. Color Mode
            string colorModeStr = Config.GetParameter<string>("ColorMode", null);
            if (!string.IsNullOrWhiteSpace(colorModeStr) && Enum.TryParse<VideoColorMode>(colorModeStr, true, out var colorMode))
            {
                options.ColorMode = colorMode;
            }

            // 8. Appearance: Cursor, Capture Border & Window Resize
            options.CaptureCursor = Config.GetParameter("CaptureMouseCursor", true);

            options.ShowCaptureBorder = Config.GetParameter("ShowCaptureBorder", false);

            string resizeBehaviorStr = Config.GetParameter<string>("WindowResizeBehavior", null);
            if (!string.IsNullOrWhiteSpace(resizeBehaviorStr) && Enum.TryParse<WindowResizeBehavior>(resizeBehaviorStr, true, out var resizeBehavior))
            {
                options.WindowResizeBehavior = resizeBehavior;
            }

            // 9. Audio
            string audioSourceStr = Config.GetParameter<string>("AudioSource", null);
            if (Enum.TryParse<AudioCaptureSource>(audioSourceStr, true, out var audioSource))
            {
                options.AudioSource = audioSource;
            }
            else if (options.Target.TargetType == VideoCaptureTargetType.CaptureDevice)
            {
                // A capture card records the sound of its signal
                options.AudioSource = AudioCaptureSource.CaptureDevice;
            }

            // 10. Power & System Sleep
            options.PreventSleepWhileRecording = Config.GetParameter("PreventSleepWhileRecording", true);

            options.AutoPauseOnSessionLock = Config.GetParameter("AutoPauseOnSessionLock", true);

            // 11. Output directory & file name
            string outputDir = Config.GetParameter<string>("OutputDirectory", null);

            string filenamePattern = Config.GetParameter<string>("FilenamePattern", null);

            if (!string.IsNullOrWhiteSpace(outputDir))
            {
                // The engine rendered both: the folder (a DirectoryPath) and the file name
                options.OutputFilePath = Path.Combine(outputDir, !string.IsNullOrWhiteSpace(filenamePattern)
                    ? filenamePattern
                    : $"Greenshot_{DateTime.Now:yyyyMMdd_HHmmss}.mp4");
            }

            return options;
        }
    }
}
