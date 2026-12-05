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
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Http;
using Greenshot.Base.Interfaces;

namespace Greenshot.Base.Wpf.ViewModels;

/// <summary>
/// Where the download window is: the question, the download, or how it ended
/// </summary>
public enum DownloadStage
{
    Asking,
    Downloading,
    Ready,
    Failed,
    Cancelled
}

/// <summary>
/// A download of optional files (<see cref="DownloadFolder"/>) in one window: the question, the progress, the result. Closing the
/// window while the files are downloaded doesn't stop the download, Greenshot then informs with a notification when it ends.
/// </summary>
public sealed class DownloadViewModel : INotifyPropertyChanged
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(DownloadViewModel));
    private readonly DownloadTexts _texts;
    private readonly Func<IProgress<DownloadProgress>, CancellationToken, Task> _download;
    private readonly Action<NotificationKind, string> _notify;
    private readonly CancellationTokenSource _cancel;
    private readonly TaskCompletionSource<bool> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private DownloadStage _stage = DownloadStage.Asking;
    private double _percentage;
    private string _progressText;
    private string _currentFile;
    private string _resultText;
    private bool _windowClosed;

    /// <param name="texts">the texts of the window, in the words of the feature which downloads</param>
    /// <param name="download">downloads the files, reporting the progress</param>
    /// <param name="notify">shows a notification, used when the window was closed before the download ended</param>
    /// <param name="cancellationToken">cancels the download from outside</param>
    public DownloadViewModel(DownloadTexts texts, Func<IProgress<DownloadProgress>, CancellationToken, Task> download,
        Action<NotificationKind, string> notify, CancellationToken cancellationToken)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _download = download;
        _notify = notify;
        _cancel = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    }

    /// <summary>
    /// What the download transfers, shown until the first progress report
    /// </summary>
    public double DownloadMegabytes { get; set; }

    public event PropertyChangedEventHandler PropertyChanged;

    /// <summary>
    /// The window asks the window to close (e.g. after Not now or Close)
    /// </summary>
    public event EventHandler CloseRequested;

    /// <summary>
    /// True when the files are there, false when the user declined, cancelled or the download failed
    /// </summary>
    public Task<bool> Completion => _completion.Task;

    /// <summary>The texts of the window</summary>
    public DownloadTexts Texts => _texts;

    public string Question => _texts.Question;

    public string DeclineText => _texts.Decline;

    public DownloadStage Stage
    {
        get => _stage;
        private set
        {
            if (_stage == value) return;
            _stage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsAsking));
            OnPropertyChanged(nameof(IsDownloading));
            OnPropertyChanged(nameof(IsFinished));
            OnPropertyChanged(nameof(IsError));
        }
    }

    public bool IsAsking => _stage == DownloadStage.Asking;

    public bool IsDownloading => _stage == DownloadStage.Downloading;

    public bool IsFinished => _stage is DownloadStage.Ready or DownloadStage.Failed or DownloadStage.Cancelled;

    public bool IsError => _stage == DownloadStage.Failed;

    /// <summary>0 to 100</summary>
    public double Percentage
    {
        get => _percentage;
        private set
        {
            _percentage = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The file which is downloaded now</summary>
    public string CurrentFile
    {
        get => _currentFile;
        private set
        {
            _currentFile = value;
            OnPropertyChanged();
        }
    }

    /// <summary>MB received of MB</summary>
    public string ProgressText
    {
        get => _progressText;
        private set
        {
            _progressText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>How it ended</summary>
    public string ResultText
    {
        get => _resultText;
        private set
        {
            _resultText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Not now: nothing is downloaded
    /// </summary>
    public void Decline()
    {
        if (!IsAsking) return;
        Log.InfoFormat("The download ({0}) was declined", _texts.Title);
        Stage = DownloadStage.Cancelled;
        _completion.TrySetResult(false);
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Download: the window shows the progress until it ends. Called on the UI thread.
    /// </summary>
    public async Task DownloadAsync()
    {
        if (!IsAsking) return;
        Stage = DownloadStage.Downloading;
        ProgressText = string.Format(_texts.Progress, 0.0, DownloadMegabytes);
#pragma warning disable RS0030 // R9: UI code, DownloadAsync starts with the click in the window, so the reports go to the UI thread
        var progress = new Progress<DownloadProgress>(OnProgress);
#pragma warning restore RS0030
        bool ready = false;
        try
        {
            await _download(progress, _cancel.Token).ConfigureAwait(true);
            ready = true;
            Percentage = 100;
            Stage = DownloadStage.Ready;
            ResultText = _texts.Ready;
            Log.InfoFormat("Downloaded: {0}", _texts.Title);
        }
        catch (OperationCanceledException) when (_cancel.IsCancellationRequested)
        {
            Log.InfoFormat("The download ({0}) was cancelled", _texts.Title);
            Stage = DownloadStage.Cancelled;
            ResultText = _texts.Cancelled;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or TimeoutException or InvalidDataException)
        {
            Log.Warn($"The download ({_texts.Title}) failed", ex);
            Stage = DownloadStage.Failed;
            ResultText = string.Format(_texts.Failed, ex.Message);
        }

        // Nobody sees the window anymore: a notification says how it ended (a cancel was the user's own choice)
        if (_windowClosed && _stage != DownloadStage.Cancelled)
        {
            _notify?.Invoke(ready ? NotificationKind.Info : NotificationKind.Error, ResultText);
        }
        _completion.TrySetResult(ready);
    }

    /// <summary>
    /// Cancel the running download
    /// </summary>
    public void Cancel()
    {
        if (IsDownloading) _cancel.Cancel();
    }

    /// <summary>
    /// Inform me: the window closes, the download goes on
    /// </summary>
    public void InformWhenDone() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Close after the download ended
    /// </summary>
    public void Close() => CloseRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// The window was closed (by a button, the title bar or with its owner): while asking that is Not now, while downloading
    /// the download goes on and informs when it ends
    /// </summary>
    public void WindowClosed()
    {
        _windowClosed = true;
        if (IsAsking) Decline();
    }

    private void OnProgress(DownloadProgress progress)
    {
        // A report which arrives after the end changes nothing
        if (!IsDownloading || progress == null) return;
        Percentage = progress.Percentage;
        ProgressText = string.Format(_texts.Progress, progress.Received / 1024.0 / 1024.0, progress.Total / 1024.0 / 1024.0);
        if (progress.File != null) CurrentFile = progress.File;
    }

    private void OnPropertyChanged([CallerMemberName] string name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// The texts of a download window (<see cref="DownloadViewModel"/>), in the words of the feature which downloads
/// </summary>
public sealed class DownloadTexts
{
    /// <summary>The title, e.g. Download RapidOCR</summary>
    public string Title { get; set; }

    /// <summary>What is asked before anything is downloaded: what, how large, from where, into which folder</summary>
    public string Question { get; set; }

    /// <summary>The button which downloads</summary>
    public string Download { get; set; }

    /// <summary>The button which downloads nothing (Not now, or e.g. Use Windows OCR)</summary>
    public string Decline { get; set; }

    /// <summary>Shown while downloading</summary>
    public string Running { get; set; }

    /// <summary>The button which closes the window while the download goes on</summary>
    public string Inform { get; set; }

    /// <summary>MB received of MB: {0} and {1}</summary>
    public string Progress { get; set; }

    /// <summary>The end: the files are there</summary>
    public string Ready { get; set; }

    /// <summary>The end: cancelled</summary>
    public string Cancelled { get; set; }

    /// <summary>The end: failed, {0} is the reason</summary>
    public string Failed { get; set; }

    /// <summary>The button which closes the window after the end</summary>
    public string Close { get; set; }
}
