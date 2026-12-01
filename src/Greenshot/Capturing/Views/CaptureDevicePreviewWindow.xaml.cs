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
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Dapplo.Ini;
using Greenshot.Base.Capturing;
using Greenshot.Base.Core;
using Greenshot.Base.Threading;
using Greenshot.Base.Wpf;
using Greenshot.Capturing.ViewModels;
using log4net;

namespace Greenshot.Capturing.Views
{
    /// <summary>
    /// The live picture of a camera or capture card: the user picks the device, the format and a countdown, and captures at the right moment.
    /// Space or Enter captures, Esc stops a countdown or closes the window.
    /// With "Close after capture" off the window stays open for more captures, each runs the recipe again.
    /// </summary>
    public partial class CaptureDevicePreviewWindow : Window
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDevicePreviewWindow));
        private static readonly ICoreConfiguration CoreConfig = IniConfigRegistry.GetSection<ICoreConfiguration>();
        private readonly CaptureDevicePreviewViewModel _viewModel;
        private readonly LiveCaptureImage _image = new LiveCaptureImage();
        private readonly TaskCompletionSource<CaptureDevicePreviewResult> _result = new TaskCompletionSource<CaptureDevicePreviewResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Func<CaptureDevicePreviewResult, Task<bool>> _furtherCapture;
        private readonly IDisposable _hardware;
        private CancellationTokenSource _countdown;
        private bool _closing;

        private CaptureDevicePreviewWindow(Func<CaptureDevicePreviewResult, Task<bool>> furtherCapture, IDisposable hardware)
        {
            _furtherCapture = furtherCapture;
            _hardware = hardware;
            _viewModel = new CaptureDevicePreviewViewModel(Dispatcher, CoreConfig?.CaptureDeviceCountdown ?? 0, CoreConfig?.CaptureDeviceCloseAfterCapture ?? true);
            DataContext = _viewModel;
            InitializeComponent();
            System.Windows.Automation.AutomationProperties.SetName(_image, _viewModel.Title);
            PictureHost.Content = _image;
            _viewModel.SourceChanged += (sender, args) => _image.CaptureSource = _viewModel.Source;
            PreviewKeyDown += OnPreviewKeyDown;
            Closing += OnClosing;
            Closed += (sender, args) => _hardware.Dispose();
        }

        /// <summary>
        /// Show the preview, on the UI thread
        /// </summary>
        /// <param name="device">Id or name of the device, null or empty for the first one</param>
        /// <param name="format">The wanted format, null or empty for the best</param>
        /// <param name="furtherCapture">Takes each capture after the first while the window stays open, false when it can't (the picture is disposed then)</param>
        /// <param name="cancellationToken">Closes the window until the first capture</param>
        /// <returns>The first captured picture with the device and format, null when the user closed the window</returns>
        public static async Task<CaptureDevicePreviewResult> ShowAsync(string device, string format, Func<CaptureDevicePreviewResult, Task<bool>> furtherCapture, CancellationToken cancellationToken)
        {
            // Before the window is created: the picture goes from the graphics card to the screen, while the window is open
            var hardware = HardwareRendering.Use();
            CaptureDevicePreviewWindow window;
            try
            {
                window = new CaptureDevicePreviewWindow(furtherCapture, hardware);
            }
            catch
            {
                hardware.Dispose();
                throw;
            }
            // The flow which opened the window ends with the first capture, the window may stay open
            using var registration = cancellationToken.Register(() => _ = window.Dispatcher.BeginInvoke(new Action(window.Close)));
            window.Show();
            window.Activate();
            window.CaptureButton.Focus();
            AsyncCommand.Run(() => window._viewModel.InitializeAsync(device, format), "Start the capture device preview");
            return await window._result.Task;
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && _countdown != null)
            {
                _countdown.Cancel();
                e.Handled = true;
                return;
            }
            // Space captures, also when a button has the focus; not while a list is open
            if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && !(e.OriginalSource is ComboBoxItem) &&
                !(Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }))
            {
                e.Handled = true;
                StartCapture();
            }
        }

        private void CaptureButton_Click(object sender, RoutedEventArgs e) => StartCapture();

        private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

        private void StartCapture()
        {
            if (!_viewModel.CanCapture)
            {
                return;
            }
            AsyncCommand.Run(CaptureAsync, "Capture from the capture device");
        }

        private async Task CaptureAsync()
        {
            using var countdown = new CancellationTokenSource();
            _countdown = countdown;
            Bitmap picture;
            try
            {
                picture = await _viewModel.CaptureAsync(countdown.Token);
            }
            finally
            {
                _countdown = null;
            }
            if (picture == null)
            {
                return;
            }
            if (_closing)
            {
                // Closed while the picture was taken
                picture.Dispose();
                return;
            }
            var source = _viewModel.Source;
            var result = new CaptureDevicePreviewResult(picture, source?.Device, source?.Format);
            if (CoreConfig != null)
            {
                CoreConfig.CaptureDeviceCountdown = _viewModel.SelectedCountdown?.Seconds ?? 0;
                CoreConfig.CaptureDeviceCloseAfterCapture = _viewModel.CloseAfterCapture;
            }
            // The first capture goes to the recipe which opened the window, every further one runs it again
            bool taken = _result.TrySetResult(result) || _furtherCapture != null && await _furtherCapture(result);
            if (!taken)
            {
                picture.Dispose();
                return;
            }
            if (_viewModel.CloseAfterCapture)
            {
                Close();
            }
            else
            {
                _viewModel.CountCapture();
            }
        }

        private void OnClosing(object sender, CancelEventArgs e)
        {
            _closing = true;
            _countdown?.Cancel();
            _image.Dispose();
            _viewModel.Dispose();
            _result.TrySetResult(null);
            Log.Debug("The capture device preview closed.");
        }
    }

    /// <summary>
    /// What the preview captured
    /// </summary>
    public sealed class CaptureDevicePreviewResult
    {
        public CaptureDevicePreviewResult(Bitmap picture, CaptureDeviceInfo device, CaptureDeviceFormat format)
        {
            Picture = picture;
            Device = device;
            Format = format;
        }

        public Bitmap Picture { get; }

        public CaptureDeviceInfo Device { get; }

        public CaptureDeviceFormat Format { get; }
    }
}
