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
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Dapplo.Ini;
using Greenshot.Base.Core;
using Greenshot.Base.Wpf;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Base.Threading;
using Greenshot.Plugin.Collage.Destinations;
using Greenshot.Plugin.Collage.Files;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using Greenshot.Plugin.Collage.Views;
using log4net;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// Collage: several images (files, the clipboard, captures) arranged in the placeholders of a layout, saved, copied or opened in the editor.
/// Opened from the tray menu, captures come with the destination "Add to collage". A beta feature: without "beta tester" nothing is shown.
/// See docs/vNext/collage.md.
/// </summary>
public sealed class CollagePlugin : IGreenshotPlugin, IConfigurablePlugin
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CollagePlugin));
    private ICollageConfiguration _configuration;
    private CollageWindow _window;
    private TrayMenuEntry _trayMenuEntry;
    private INotifyPropertyChanged _coreConfiguration;

    public string Name => "Collage";

    /// <summary>
    /// The feature is for beta testers only
    /// </summary>
    internal static bool IsEnabled => IniConfigRegistry.GetSection<ICoreConfiguration>()?.IsBetaTester == true;

    public ValueTask DisposeAsync() => default;

    public void ConfigureServices(IPluginServices services)
    {
        Texts.Register<ICollageLanguage>(new CollageLanguageImpl());
        var section = new CollageConfigurationImpl();
        services.AddConfiguration(section);
        _configuration = section;
        services.AddService<IIconProvider>(new CollageIconProvider());
        services.AddSettingsView<ICollageConfiguration>(configuration => new CollageSettingsView(configuration));
        services.AddServices<IDestination>(() => IsEnabled ? new IDestination[] { new CollageDestination(this) } : Array.Empty<IDestination>());
        // A double click on a .gscz or .gsct file opens it in the collage window
        services.AddServices<IFileOpener>(() => IsEnabled ? new IFileOpener[] { new CollageFileOpener(this) } : Array.Empty<IFileOpener>());
    }

    /// <summary>
    /// The settings of the [Collage] section on the Plugins page; the look is changed in the collage window
    /// </summary>
    public object CreateSettingsViewModel(IServiceProvider services) => _configuration;

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        _trayMenuEntry = new TrayMenuEntry(Texts.Get<ICollageLanguage>().Menu) { Visible = IsEnabled, Image = CollageIconProvider.Draw(32) };
        _trayMenuEntry.Click += (s, e) => ShowWindow();
        PluginUtils.AddToContextMenu(_trayMenuEntry);
        Texts.Get<ICollageLanguage>().PropertyChanged += OnLanguageChanged;
        // Switching "beta tester" on or off shows or hides the menu entry at once
        _coreConfiguration = IniConfigRegistry.GetSection<ICoreConfiguration>() as INotifyPropertyChanged;
        if (_coreConfiguration != null)
        {
            _coreConfiguration.PropertyChanged += OnCoreConfigurationChanged;
        }

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Texts.Get<ICollageLanguage>().PropertyChanged -= OnLanguageChanged;
        if (_coreConfiguration != null)
        {
            _coreConfiguration.PropertyChanged -= OnCoreConfigurationChanged;
        }

        _trayMenuEntry?.Dispose();
        _trayMenuEntry = null;
        return Task.CompletedTask;
    }

    private void OnLanguageChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_trayMenuEntry != null)
        {
            _trayMenuEntry.Text = Texts.Get<ICollageLanguage>().Menu;
        }
    }

    private void OnCoreConfigurationChanged(object sender, PropertyChangedEventArgs e)
    {
        if (_trayMenuEntry != null && (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(ICoreConfiguration.IsBetaTester)))
        {
            _trayMenuEntry.Visible = IsEnabled;
        }
    }

    /// <summary>
    /// Show the collage window, there is only one
    /// </summary>
    internal void ShowWindow() => UiDispatcher.Current.RunOnUiAsync(() => EnsureWindow()).FireAndLog("Show the collage window", Log);

    /// <summary>
    /// Add images to the collage, the window opens when it isn't shown
    /// </summary>
    internal Task AddImagesAsync(IReadOnlyList<CollageImageData> images, CancellationToken cancellationToken = default) =>
        UiDispatcher.Current.RunOnUiAsync(() => EnsureWindow().AddImages(images), cancellationToken);

    /// <summary>
    /// On the UI thread: open a collage or template file in the window
    /// </summary>
    internal void OpenFile(string path) => EnsureWindow().OpenFile(path);

    /// <summary>
    /// On the UI thread: the window, brought to the front
    /// </summary>
    private CollageWindow EnsureWindow()
    {
        if (_window == null)
        {
            // Dragging over a large background is slow when the CPU draws it: the graphics card while the window is open
            var hardware = HardwareRendering.Use();
            try
            {
                _window = new CollageWindow(new CollageViewModel(_configuration));
            }
            catch
            {
                hardware.Dispose();
                throw;
            }

            _window.Closed += (s, e) =>
            {
                hardware.Dispose();
                // The images and the undo steps of the collage are garbage now: collected a few seconds later
                PooledMemory.ReleaseWhenIdle(s);
                _window = null;
            };
            _window.Show();
        }
        else if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        return _window;
    }
}
