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
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Greenshot.Base.Core;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Threading;
using Greenshot.Base.Wpf;
using Greenshot.Base.Wpf.Views;
using log4net;
using Greenshot.Base.Languages;

namespace Greenshot.Base.Controls
{
    /// <summary>
    /// <see cref="IUserInteraction"/> with UI: called from the pool, every dialog is shown on the UI thread through the dispatcher.
    /// At most one modal prompt at a time (app-wide): parallel flows queue their prompts instead of stacking modal loops.
    /// </summary>
    public sealed class InteractiveUserInteraction : IUserInteraction, IDialogViewRegistry
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(InteractiveUserInteraction));
        private static readonly TimeSpan ProgressDialogDelay = TimeSpan.FromMilliseconds(300);
        private readonly IUiDispatcher _ui;
        private readonly SemaphoreSlim _modal = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<Type, Func<object, CancellationToken, Task<object>>> _views = new ConcurrentDictionary<Type, Func<object, CancellationToken, Task<object>>>();

        public InteractiveUserInteraction(IUiDispatcher ui)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        public bool IsInteractive => true;

        /// <summary>
        /// Run a modal prompt on the UI thread, one at a time.
        /// </summary>
        private async Task<T> ModalAsync<T>(Func<T> prompt, CancellationToken cancellationToken)
        {
            await _modal.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await _ui.InvokeAsync(prompt, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _modal.Release();
            }
        }

        private async Task<T> ModalTaskAsync<T>(Func<Task<T>> prompt, CancellationToken cancellationToken)
        {
            await _modal.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await _ui.InvokeAsync(prompt, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _modal.Release();
            }
        }

        public Task<string> PickSaveFileAsync(SaveFileRequest request, CancellationToken cancellationToken)
        {
            return ModalAsync(() =>
            {
                var saveImageFileDialog = new SaveImageFileDialog(request?.CaptureDetails, request?.HdrAvailable == true, request?.SuggestedPath);
                if (!string.IsNullOrWhiteSpace(request?.Format))
                {
                    saveImageFileDialog.Extension = request.Format;
                }
                return saveImageFileDialog.ShowDialog() ? saveImageFileDialog.FileNameWithExtension : null;
            }, cancellationToken);
        }

        public Task<string> PickOpenFileAsync(CancellationToken cancellationToken)
        {
            return ModalAsync(() =>
            {
                var fileFormatRegistry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
                return FileDialogs.PickFileToOpen(IntPtr.Zero, OpenImageFilter(fileFormatRegistry?.GetLoadableFileFormats(), FileOpeners.AllFileFormats()));
            }, cancellationToken);
        }

        /// <summary>
        /// The file types of the open dialog for images: first all formats Greenshot can open together,
        /// then each format on its own (its extensions together, e.g. jpg and jpeg), then the file types of the plugins (e.g. a collage),
        /// then all files
        /// </summary>
        /// <param name="formats">the formats that can be opened, ordered as they should be listed</param>
        /// <param name="pluginFormats">the formats the plugins open, null for none</param>
        /// <returns>the filter text for the dialog</returns>
        internal static string OpenImageFilter(IEnumerable<FileFormatDefinition> formats, IEnumerable<FileFormatDefinition> pluginFormats = null)
        {
            var loadable = (formats ?? Enumerable.Empty<FileFormatDefinition>())
                .Where(format => format != null && format.LoadableExtensions.Count > 0)
                .ToList();
            var filter = new List<string>();
            if (loadable.Count > 0)
            {
                var allPatterns = loadable
                    .SelectMany(format => format.LoadableExtensions)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(extension => extension, StringComparer.OrdinalIgnoreCase)
                    .Select(extension => $"*.{extension}")
                    .ToList();
                filter.Add($"Image files ({string.Join(", ", allPatterns)})");
                filter.Add(string.Join(";", allPatterns));
                foreach (var format in loadable)
                {
                    var patterns = format.LoadableExtensions.Select(extension => $"*.{extension}").ToList();
                    // A '|' would split the filter text
                    string name = (format.GetDisplayName() ?? format.Id).Replace("|", " ");
                    filter.Add($"{name} ({string.Join(", ", patterns)})");
                    filter.Add(string.Join(";", patterns));
                }
            }

            foreach (var format in (pluginFormats ?? Enumerable.Empty<FileFormatDefinition>()).Where(format => format.LoadableExtensions.Count > 0))
            {
                var patterns = format.LoadableExtensions.Select(extension => $"*.{extension}").ToList();
                filter.Add($"{format.GetDisplayName().Replace("|", " ")} ({string.Join(", ", patterns)})");
                filter.Add(string.Join(";", patterns));
            }

            filter.Add("All files (*.*)");
            filter.Add("*.*");
            return string.Join("|", filter);
        }

        public Task<SurfaceOutputSettings> PromptOutputSettingsAsync(SurfaceOutputSettings current, CancellationToken cancellationToken)
        {
            return ModalAsync(() =>
            {
                var qualityWindow = new QualityWindow(current);
                // Cancel or Escape: the user doesn't want to save
                return qualityWindow.ShowDialog() == true ? qualityWindow.Settings : null;
            }, cancellationToken);
        }

        public Task<IDestination> PickDestinationAsync(IReadOnlyList<IDestination> choices, ICaptureDetails captureDetails, CancellationToken cancellationToken)
        {
            return ModalTaskAsync(() => DestinationPicker.ShowAsync(choices, captureDetails, cancellationToken), cancellationToken);
        }

        public void Register<TViewModel, TResult>(Func<TViewModel, TResult> showDialog) where TViewModel : IDialogViewModel<TResult>
        {
            if (showDialog == null) throw new ArgumentNullException(nameof(showDialog));
            _views[typeof(TViewModel)] = (viewModel, _) => Task.FromResult<object>(showDialog((TViewModel)viewModel));
        }

        public void RegisterAsyncView<TViewModel, TResult>(Func<TViewModel, CancellationToken, Task<TResult>> showDialog) where TViewModel : IDialogViewModel<TResult>
        {
            if (showDialog == null) throw new ArgumentNullException(nameof(showDialog));
            _views[typeof(TViewModel)] = async (viewModel, cancellationToken) => (object)await showDialog((TViewModel)viewModel, cancellationToken).ConfigureAwait(true);
        }

        public async Task<TResult> ShowDialogAsync<TResult>(IDialogViewModel<TResult> viewModel, CancellationToken cancellationToken)
        {
            if (viewModel == null) throw new ArgumentNullException(nameof(viewModel));
            if (!_views.TryGetValue(viewModel.GetType(), out var showDialog))
            {
                throw new InvalidOperationException($"No view registered for {viewModel.GetType().Name}");
            }

            var result = await ModalTaskAsync(() => showDialog(viewModel, cancellationToken), cancellationToken).ConfigureAwait(false);
            return result is TResult typed ? typed : default;
        }

        public async Task<T> RunWithProgressAsync<T>(string title, Func<IProgress<ProgressInfo>, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        {
            if (work == null) throw new ArgumentNullException(nameof(work));
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var progress = new DialogProgress(_ui);
            // The work runs on the calling (pool) thread
            var workTask = work(progress, cancellation.Token);

            // Only show a dialog when the work takes a while (no flicker for fast uploads)
            if (await Task.WhenAny(workTask, Task.Delay(ProgressDialogDelay, CancellationToken.None)).ConfigureAwait(false) == workTask)
            {
                return await workTask.ConfigureAwait(false);
            }

            ProgressWindow dialog = null;
            try
            {
                dialog = await _ui.InvokeAsync(() =>
                {
                    var progressDialog = new ProgressWindow(title, () =>
                    {
                        try
                        {
                            cancellation.Cancel();
                        }
                        catch (ObjectDisposedException)
                        {
                            // The work ended in the meantime
                        }
                    });
                    progress.Attach(progressDialog);
                    progressDialog.Show();
                    return progressDialog;
                }, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warn("Couldn't show the progress dialog", ex);
            }

            try
            {
                return await workTask.ConfigureAwait(false);
            }
            finally
            {
                if (dialog != null)
                {
                    progress.Detach();
                    _ui.InvokeAsync(() =>
                    {
                        dialog.DetachCancel();
                        dialog.CloseByCode();
                    }, CancellationToken.None).FireAndLog("Close the progress dialog", Log);
                }
            }
        }

        public Task NotifyAsync(Notification notification)
        {
            if (notification == null)
            {
                return Task.CompletedTask;
            }

            var notificationService = SimpleServiceProvider.Current.GetInstance<INotificationService>(isOptional: true);
            if (notificationService == null)
            {
                Log.InfoFormat("Notification ({0}): {1}", notification.Kind, notification.Message);
                return Task.CompletedTask;
            }

            // Notifications are shown on the UI thread, but nobody waits for the user
            return _ui.InvokeAsync(() => notificationService.ShowNotification(notification));
        }

        public Task<bool?> ConfirmAsync(string title, string message, bool isError, CancellationToken cancellationToken)
        {
            return ModalAsync<bool?>(() =>
            {
                var buttons = isError
                    ? new[] { Texts.Core.Ok }
                    : new[] { Texts.Core.Ok, Texts.Core.Cancel };
                // Flows run without a window of their own, so the box is shown over all windows
                int choice = ThemedMessageBox.ShowChoice(null, title, message, isError ? MessageBoxImage.Error : MessageBoxImage.Question, buttons,
                    defaultIndex: 0, cancelIndex: buttons.Length - 1, onTop: true);
                return choice == 0;
            }, cancellationToken);
        }

        /// <summary>
        /// Progress which reports to the dialog through the dispatcher (not Progress&lt;T&gt;: that captures the creating thread's context).
        /// </summary>
        private sealed class DialogProgress : IProgress<ProgressInfo>
        {
            private readonly IUiDispatcher _ui;
            private ProgressWindow _dialog;
            private ProgressInfo _last;

            public DialogProgress(IUiDispatcher ui)
            {
                _ui = ui;
            }

            public void Attach(ProgressWindow dialog)
            {
                _dialog = dialog;
                if (_last != null)
                {
                    dialog.Report(_last);
                }
            }

            public void Detach()
            {
                _dialog = null;
            }

            public void Report(ProgressInfo value)
            {
                _last = value;
                var dialog = _dialog;
                if (dialog == null)
                {
                    return;
                }

                _ui.InvokeAsync(() => dialog.Report(value)).FireAndLog("Report progress", Log);
            }
        }
    }
}
