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
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Greenshot.Base.Capturing;
using Greenshot.Base.Languages;
using Greenshot.Base.Threading;
using log4net;

namespace Greenshot.Capturing.ViewModels
{
    /// <summary>
    /// The preview of a camera or capture card: which device and format, the countdown, and the running source.
    /// On the UI thread.
    /// </summary>
    public sealed class CaptureDevicePreviewViewModel : INotifyPropertyChanged, IDisposable
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(CaptureDevicePreviewViewModel));
        private readonly Dispatcher _dispatcher;
        private CaptureDeviceInfo _selectedDevice;
        private CaptureDeviceFormat _selectedFormat;
        private IReadOnlyList<CaptureDeviceFormat> _formats = Array.Empty<CaptureDeviceFormat>();
        private CountdownOption _selectedCountdown;
        private CaptureDeviceSource _source;
        private string _status = string.Empty;
        private string _countdownText = string.Empty;
        private bool _isCountingDown;
        private bool _closeAfterCapture;
        private int _captureCount;
        private bool _updating;
        private int _startVersion;
        private bool _disposed;

        public CaptureDevicePreviewViewModel(Dispatcher dispatcher, int countdownSeconds, bool closeAfterCapture = true)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _closeAfterCapture = closeAfterCapture;
            Countdowns = new[] { 0, 3, 10 }.Select(s => new CountdownOption(s)).ToList();
            _selectedCountdown = Countdowns.FirstOrDefault(c => c.Seconds == countdownSeconds) ?? Countdowns[0];
        }

        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>
        /// The source changed (another device or format): the image shows the new one
        /// </summary>
        public event EventHandler SourceChanged;

        public string Title => Texts.Core.CaptureDeviceTitle;
        public string DeviceLabel => Texts.Core.CaptureDeviceDevice;
        public string FormatLabel => Texts.Core.CaptureDeviceFormat;
        public string CountdownLabel => Texts.Core.CaptureDeviceCountdown;
        public string CaptureText => Texts.Core.CaptureDeviceCapture;
        public string CancelText => Texts.Core.Cancel;
        public string KeysText => Texts.Core.CaptureDeviceKeys;
        public string CloseAfterCaptureText => Texts.Core.CaptureDeviceCloseAfterCapture;

        public ObservableCollection<CaptureDeviceInfo> Devices { get; } = new ObservableCollection<CaptureDeviceInfo>();

        public IReadOnlyList<CountdownOption> Countdowns { get; }

        /// <summary>
        /// The device which is shown, choosing another one starts it
        /// </summary>
        public CaptureDeviceInfo SelectedDevice
        {
            get => _selectedDevice;
            set
            {
                if (ReferenceEquals(_selectedDevice, value) || value == null)
                {
                    return;
                }
                _selectedDevice = value;
                OnPropertyChanged();
                if (!_updating)
                {
                    StartAsync(value, null).FireAndLog("Start the capture device", Log);
                }
            }
        }

        /// <summary>
        /// The formats of the device
        /// </summary>
        public IReadOnlyList<CaptureDeviceFormat> Formats
        {
            get => _formats;
            private set
            {
                _formats = value ?? Array.Empty<CaptureDeviceFormat>();
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// The format the device sends, choosing another one starts the device with it
        /// </summary>
        public CaptureDeviceFormat SelectedFormat
        {
            get => _selectedFormat;
            set
            {
                if (ReferenceEquals(_selectedFormat, value) || value == null)
                {
                    return;
                }
                _selectedFormat = value;
                OnPropertyChanged();
                if (!_updating && _selectedDevice != null)
                {
                    StartAsync(_selectedDevice, value.ToString()).FireAndLog("Change the format of the capture device", Log);
                }
            }
        }

        /// <summary>
        /// The format can be chosen: Greenshot controls the device
        /// </summary>
        public bool CanChooseFormat => _source != null && !_source.IsShared && Formats.Count > 0;

        public CountdownOption SelectedCountdown
        {
            get => _selectedCountdown;
            set
            {
                if (value == null || ReferenceEquals(_selectedCountdown, value))
                {
                    return;
                }
                _selectedCountdown = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// The window closes after a capture; off: it stays open for more captures
        /// </summary>
        public bool CloseAfterCapture
        {
            get => _closeAfterCapture;
            set
            {
                if (_closeAfterCapture == value)
                {
                    return;
                }
                _closeAfterCapture = value;
                OnPropertyChanged();
            }
        }

        /// <summary>
        /// How many captures were taken while the window stayed open, e.g. "3 captured"
        /// </summary>
        public string CaptureCountText => _captureCount == 0 ? string.Empty : string.Format(Texts.Core.CaptureDeviceCaptured, _captureCount);

        /// <summary>
        /// A capture was taken and the window stays open
        /// </summary>
        public void CountCapture()
        {
            _captureCount++;
            OnPropertyChanged(nameof(CaptureCountText));
        }

        /// <summary>
        /// The running source, null while none runs
        /// </summary>
        public CaptureDeviceSource Source => _source;

        /// <summary>
        /// What is going on or what went wrong, empty when the picture is shown
        /// </summary>
        public string Status
        {
            get => _status;
            private set
            {
                _status = value ?? string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasStatus));
            }
        }

        public bool HasStatus => !string.IsNullOrEmpty(_status);

        /// <summary>
        /// The seconds left of the countdown
        /// </summary>
        public string CountdownText
        {
            get => _countdownText;
            private set
            {
                _countdownText = value ?? string.Empty;
                OnPropertyChanged();
            }
        }

        public bool IsCountingDown
        {
            get => _isCountingDown;
            private set
            {
                _isCountingDown = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanCapture));
            }
        }

        /// <summary>
        /// A picture is there and no countdown runs
        /// </summary>
        public bool CanCapture => _source != null && !_isCountingDown;

        /// <summary>
        /// List the devices and start the wanted one (else the first)
        /// </summary>
        /// <param name="device">Id or name of the device, null or empty for the first one</param>
        /// <param name="format">The wanted format, null or empty for the best</param>
        public async Task InitializeAsync(string device, string format)
        {
            var devices = await CaptureDeviceInfo.FindAllAsync();
            if (_disposed)
            {
                return;
            }
            Devices.Clear();
            foreach (var info in devices)
            {
                Devices.Add(info);
            }
            var wanted = CaptureDeviceInfo.Find(devices, device) ?? devices.FirstOrDefault();
            if (wanted == null)
            {
                Status = Texts.Core.CaptureDeviceNotFound;
                return;
            }
            _updating = true;
            try
            {
                SelectedDevice = wanted;
            }
            finally
            {
                _updating = false;
            }
            // The format used last belongs to the device used last
            bool sameDevice = wanted == CaptureDeviceInfo.Find(devices, device);
            await StartAsync(wanted, sameDevice ? format : null);
        }

        /// <summary>
        /// Stop the running source and start the device with the format
        /// </summary>
        private async Task StartAsync(CaptureDeviceInfo device, string format)
        {
            int version = ++_startVersion;
            ReplaceSource(null);
            Status = string.Format(Texts.Core.CaptureDeviceStarting, device.Name);
            Formats = device.Formats;
            CaptureDeviceSource source;
            try
            {
                source = await CaptureDeviceSource.StartAsync(device.Id, format);
            }
            catch (CaptureDeviceException ex)
            {
                if (version == _startVersion && !_disposed)
                {
                    Status = CaptureDeviceCaptureSource.DescribeProblem(ex);
                }
                return;
            }
            if (version != _startVersion || _disposed)
            {
                // Another device or format was chosen meanwhile, or the window closed
                source.Dispose();
                return;
            }
            ReplaceSource(source);
            _updating = true;
            try
            {
                SelectedFormat = Formats.FirstOrDefault(f => f.ToString() == source.Format?.ToString()) ?? source.Format;
            }
            finally
            {
                _updating = false;
            }
            Status = source.IsShared ? string.Format(Texts.Core.CaptureDeviceShared, device.Name) : string.Empty;
        }

        private void ReplaceSource(CaptureDeviceSource source)
        {
            var old = _source;
            if (old != null)
            {
                old.Closed -= OnSourceClosed;
            }
            _source = source;
            if (source != null)
            {
                source.Closed += OnSourceClosed;
            }
            OnPropertyChanged(nameof(Source));
            OnPropertyChanged(nameof(CanChooseFormat));
            OnPropertyChanged(nameof(CanCapture));
            // The image lets go of the old source before it is disposed
            SourceChanged?.Invoke(this, EventArgs.Empty);
            old?.Dispose();
        }

        /// <summary>
        /// The device was unplugged or stopped, on a thread of the pool
        /// </summary>
        private void OnSourceClosed(object sender, EventArgs e)
        {
            _ = _dispatcher.BeginInvoke(new Action(() =>
            {
                if (!ReferenceEquals(sender, _source) || _disposed)
                {
                    return;
                }
                string name = _source.Device.Name;
                ReplaceSource(null);
                Status = string.Format(Texts.Core.CaptureDeviceClosed, name);
            }));
        }

        /// <summary>
        /// Count down (when chosen) and take the picture which is shown then
        /// </summary>
        /// <returns>The picture, null when there is none (or the countdown was stopped)</returns>
        public async Task<Bitmap> CaptureAsync(CancellationToken cancellationToken)
        {
            if (!CanCapture)
            {
                return null;
            }
            IsCountingDown = true;
            try
            {
                for (int left = _selectedCountdown.Seconds; left > 0; left--)
                {
                    CountdownText = left.ToString();
                    await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            finally
            {
                CountdownText = string.Empty;
                IsCountingDown = false;
            }
            var source = _source;
            if (source == null)
            {
                return null;
            }
            var picture = await source.GetFrameAsync(cancellationToken);
            if (picture == null)
            {
                Status = string.Format(Texts.Core.CaptureDeviceNoPicture, source.Device.Name);
            }
            return picture;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            ReplaceSource(null);
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        /// <summary>
        /// A choice of the countdown
        /// </summary>
        public sealed class CountdownOption
        {
            public CountdownOption(int seconds)
            {
                Seconds = seconds;
            }

            public int Seconds { get; }

            public override string ToString() => Seconds == 0 ? Texts.Core.CaptureDeviceCountdownOff : string.Format(Texts.Core.CaptureDeviceCountdownSeconds, Seconds);
        }
    }
}
