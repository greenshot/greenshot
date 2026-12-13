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
using System.Windows;
using System.Windows.Interop;
using Dapplo.Windows.Common.Extensions;
using Dapplo.Windows.Common.Structs;
using Dapplo.Windows.Kernel32;
using Greenshot.Base.Core;
using Greenshot.Base.Http;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Ocr;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Base.Wpf;
using Greenshot.Plugin.RapidOcr.Files;
using Greenshot.Plugin.RapidOcr.Recognition;
using Greenshot.Base.Wpf.ViewModels;
using Greenshot.Base.Wpf.Views;

namespace Greenshot.Plugin.RapidOcr;

/// <summary>
/// The OCR engine RapidOcr: the PaddleOCR models on ONNX Runtime, both downloaded when the user agrees (see docs/vNext/text-recognition.md)
/// </summary>
internal sealed class RapidOcrEngine : IOcrEngine, IDisposable
{
    internal const string EngineId = "RapidOcr";
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(RapidOcrEngine));
    /// <summary>The time between two reports of read lines (but the first and last of a part right away)</summary>
    private const int ReportInterval = 150;
    private readonly RapidOcrFiles _files;
    private readonly IRapidOcrConfiguration _configuration;
    private readonly object _lock = new();
    private RapidOcrPipeline _pipeline;
    // The models of _pipeline, and the models whose files were checked
    private RapidOcrModels _pipelineModels;
    private RapidOcrModels _checkedModels;
    // The OCR runs using the pipeline right now: it is only unloaded when none uses it
    private int _users;
    private bool _filesChecked;
    private bool _invalid;
    private Task<bool> _preparing;
    private Window _window;

    public RapidOcrEngine(RapidOcrFiles files, IRapidOcrConfiguration configuration)
    {
        _files = files;
        _configuration = configuration;
    }

    private static IRapidOcrLanguage Language => Texts.Get<IRapidOcrLanguage>();

    public string Id => EngineId;

    public string DisplayName => Language.EngineName;

    /// <summary>
    /// The files are downloaded (and weren't found damaged)
    /// </summary>
    public bool IsReady => !_invalid && _files.AreComplete;

    /// <summary>
    /// Asks in the download window and downloads; must be called on the UI thread. While a download runs, its window comes
    /// to the front (if still open) and the same download is awaited.
    /// </summary>
    /// <returns>true when the files are there, false when the user declined or cancelled, or the download failed</returns>
    public Task<bool> PrepareAsync(IntPtr owner, bool isChosen, CancellationToken cancellationToken)
    {
        if (IsReady) return Task.FromResult(true);
        if (_preparing is { IsCompleted: false })
        {
            _window?.Activate();
            return _preparing;
        }

        // Chosen but not usable: the files were deleted or changed, the other answer is Windows OCR
        double megabytes = _files.DownloadMegabytes;
        string question = string.Format(isChosen ? Language.RepairQuestion : Language.DownloadQuestion, megabytes, Environment.NewLine, RapidOcrFiles.ModelHost, _files.Directory);
        var texts = new DownloadTexts
        {
            Title = Language.DownloadTitle,
            Question = question,
            Download = Language.DownloadButton,
            Decline = isChosen ? Language.UseWindowsOcr : Language.DownloadLater,
            Running = Language.DownloadRunning,
            Inform = Language.DownloadInform,
            Progress = Language.DownloadProgress,
            Ready = Language.DownloadReady,
            Cancelled = Language.DownloadCancelled,
            Failed = Language.DownloadFailed,
            Close = Language.DownloadClose
        };
        var viewModel = new DownloadViewModel(texts, (progress, token) => _files.DownloadAsync(HttpService.Current, progress, token), Notify, cancellationToken)
        {
            DownloadMegabytes = megabytes
        };
        var window = new DownloadWindow(viewModel);
        if (owner != IntPtr.Zero)
        {
            new WindowInteropHelper(window).Owner = owner;
        }
        else
        {
            window.Owner = ActiveWindow();
            if (window.Owner == null) window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        window.Closed += (_, _) => _window = null;
        _window = window;
        window.Show();
        _preparing = FinishAsync(viewModel);
        return _preparing;
    }

    private async Task<bool> FinishAsync(DownloadViewModel viewModel)
    {
        bool ready = await viewModel.Completion.ConfigureAwait(false);
        if (ready)
        {
            _invalid = false;
            _filesChecked = false;
            Log.InfoFormat("RapidOCR is in {0}", _files.Directory);
        }
        return ready;
    }

    public Task<List<IOcrLineFeature>> DoOcrAsync(ISurface surface, string languageTag = null) => DoOcrAsync(surface?.Image, languageTag);

    /// <summary>
    /// The pixels are copied before this returns; the models read every language they know, the language tag isn't used
    /// </summary>
    public Task<List<IOcrLineFeature>> DoOcrAsync(Image image, string languageTag = null) => DoOcrAsync(image, null, null, null, null, languageTag);

    /// <summary>
    /// The parts one after the other with the same models (loaded once for all parts); the pixels are copied before this returns.
    /// The lines are reported while they are read, a few at a time: the user sees the progress and can take finished text.
    /// Boxes in areas with known text, or outside of the needed area, are left out before their lines are read: reading is most of the
    /// time (about 11 ms per line).
    /// </summary>
    public Task<List<IOcrLineFeature>> DoOcrAsync(Image image, IReadOnlyList<NativeRect> parts, IProgress<OcrProgress> progress,
        Func<IReadOnlyList<NativeRect>> knownText, Func<NativeRect?> neededArea, string languageTag = null, CancellationToken cancellationToken = default)
    {
        if (image is not Bitmap bitmap) return Task.FromResult(new List<IOcrLineFeature>());

        var areas = OcrParts.Within(parts, bitmap.Width, bitmap.Height);
        var pixels = RapidOcrPipeline.FromBitmap(bitmap);
        // PARALLEL: the models take about a second on a full screen capture, the caller (often the UI) must not wait for it
#pragma warning disable RS0030 // R10: documented parallel branch
        return Task.Run(() =>
        {
            using (pixels)
            {
                var pipeline = Acquire();
                if (pipeline == null) return new List<IOcrLineFeature>();
                try
                {
                    var lines = new List<IOcrLineFeature>();
                    int partsRead = 0;
                    foreach (var area in areas)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        if (neededArea?.Invoke() is { } needed && !needed.IntersectsWith(area))
                        {
                            // Nothing of this part is needed anymore (the user took a selection elsewhere): not even detected
                            progress?.Report(new OcrProgress(new List<IOcrLineFeature>(), ++partsRead, 0, 0));
                            continue;
                        }
                        // The lines are passed on a few at a time, not with every batch: each report redraws the capture window
                        var pending = new List<IOcrLineFeature>();
                        var sinceReport = System.Diagnostics.Stopwatch.StartNew();
                        int read = partsRead;
                        lines.AddRange(pipeline.Read(pixels, area, knownText, neededArea, (newLines, linesRead, linesToRead) =>
                        {
                            pending.AddRange(newLines);
                            if (linesRead > 0 && linesRead < linesToRead && sinceReport.ElapsedMilliseconds < ReportInterval) return;
                            progress?.Report(new OcrProgress(pending, read, linesRead, linesToRead));
                            pending = new List<IOcrLineFeature>();
                            sinceReport.Restart();
                        }));
                        progress?.Report(new OcrProgress(pending, ++partsRead, 0, 0));
                    }
                    return lines;
                }
                finally
                {
                    Release();
                }
            }
        }, cancellationToken);
#pragma warning restore RS0030
    }

    /// <summary>
    /// One set of languages for all: the models aren't chosen by language
    /// </summary>
    public IList<OcrLanguage> GetAvailableLanguages() => new List<OcrLanguage>();

    /// <summary>
    /// The pipeline for one OCR run, given back with Release
    /// </summary>
    private RapidOcrPipeline Acquire()
    {
        lock (_lock)
        {
            var pipeline = Pipeline();
            if (pipeline != null) _users++;
            return pipeline;
        }
    }

    /// <summary>
    /// Unless KeepModelsLoaded is set, the models (about 80 MB) are unloaded after each use, once no other run uses them; the next OCR
    /// loads them again (about 0.1-0.2 s). Models which aren't the chosen ones anymore are always unloaded.
    /// </summary>
    private void Release()
    {
        lock (_lock)
        {
            _users--;
            if (_users > 0 || _pipeline == null || (_configuration.KeepModelsLoaded && _pipelineModels == _files.Models)) return;
            _pipeline.Dispose();
            _pipeline = null;
        }
    }

    /// <summary>
    /// The models, loaded when needed: every file checked against its SHA-256 before ONNX Runtime and the models are loaded. Called
    /// under the lock
    /// </summary>
    private RapidOcrPipeline Pipeline()
    {
        var models = _files.Models;
        // Other models were chosen in the settings: the loaded ones are replaced once no run uses them
        if (_pipeline != null && _pipelineModels != models && _users == 0)
        {
            _pipeline.Dispose();
            _pipeline = null;
        }
        if (_pipeline != null || _invalid) return _pipeline;
        if ((!_filesChecked || _checkedModels != models) && !CheckFiles(models)) return null;

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        _pipeline = new RapidOcrPipeline(_files.PathOf(RapidOcrFiles.DetectionFile), _files.PathOf(_files.RecognitionFile));
        _pipelineModels = models;
        int threads = RapidOcrPipeline.DefaultThreads;
        Log.InfoFormat("RapidOCR models ({0}) loaded in {1} ms, {2}", models, stopwatch.ElapsedMilliseconds, threads > 0 ? $"{threads} threads (performance cores)" : "default threads");
        return _pipeline;
    }

    /// <summary>
    /// Once per run of Greenshot and choice of models, before the first load: the SHA-256 of every needed file, and onnxruntime.dll loaded from its full path
    /// </summary>
    private bool CheckFiles(RapidOcrModels models)
    {
        var damaged = _files.Needed.Where(file => !_files.IsValid(file)).Select(file => file.Name).ToList();
        if (damaged.Count > 0)
        {
            // Not ready anymore: Greenshot recognizes this capture with Windows OCR and asks to download them again
            _invalid = true;
            Log.WarnFormat("RapidOCR files not as expected, not used: {0}", string.Join(", ", damaged));
            return false;
        }

        if (Environment.OSVersion.Platform == PlatformID.Win32NT)
        {
            // Loaded with its full path; ONNX Runtime's own lookup of "onnxruntime" then finds this module
            // Checked again and held while it is loaded: the folder is the user's, the DLL loaded is the one with the pinned hash
            string native = _files.PathOf(RapidOcrFiles.OnnxRuntimeFile);
            using (var checkedFile = _files.OpenChecked(_files.Needed.First(file => file.Name == RapidOcrFiles.OnnxRuntimeFile)))
            {
                if (checkedFile == null || Kernel32Api.LoadLibrary(native) == IntPtr.Zero)
                {
                    _invalid = true;
                    Log.WarnFormat("Couldn't load {0}", native);
                    return false;
                }
            }
        }

        _filesChecked = true;
        _checkedModels = models;
        return true;
    }

    private static Window ActiveWindow() =>
        Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive);

    private static void Notify(NotificationKind kind, string message)
    {
        try
        {
            SimpleServiceProvider.Current.GetInstance<INotificationService>(isOptional: true)?.ShowNotification(new Notification(kind, message));
        }
        catch (Exception ex)
        {
            Log.Warn("Couldn't show the notification", ex);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _pipeline?.Dispose();
            _pipeline = null;
        }
    }
}
