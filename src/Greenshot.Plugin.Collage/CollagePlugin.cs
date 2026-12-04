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
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Dapplo.Ini;
using Greenshot.Base.Core;
using Greenshot.Base.Wpf;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Threading;
using Greenshot.Plugin.Collage.Destinations;
using Greenshot.Plugin.Collage.Files;
using Greenshot.Plugin.Collage.Recipes;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using Greenshot.Plugin.Collage.Views;

namespace Greenshot.Plugin.Collage;

/// <summary>
/// Collage: several images (files, the clipboard, captures) arranged in the placeholders of a layout, saved, copied or opened in the editor.
/// Opened from the tray menu, captures come with the destination "Add to collage". A beta feature: without "beta tester" nothing is shown.
/// See docs/vNext/collage.md.
/// </summary>
public sealed class CollagePlugin : IGreenshotPlugin, IConfigurablePlugin, IRecipeStepProvider
{
    private ICollageConfiguration _configuration;
    private CollageWindow _window;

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
        // Always registered, it is only offered for beta testers (IsAvailableFor): checking the beta setting works without a restart
        services.AddService<IDestination>(new CollageDestination(this));
        // A double click on a .gscz or .gsct file opens it in the collage window. Also without beta: the installer registers the files
        // for everyone, and such a file only exists when someone made a collage; the window shows that it is a beta feature.
        services.AddService<IFileOpener>(new CollageFileOpener(this));
        services.AddRecipeStepProvider(this);
        // The tray menu entry and a hotkey are a built-in recipe (only for beta testers), listed and changed in Settings > Recipes
        services.AddService<IBuiltInRecipeProvider>(new CollageRecipes());
    }

    public void RegisterSteps(IStepRegistry registry)
    {
        registry?.Register<CollageStep>(config => new CollageStep(config, this));
    }

    /// <summary>
    /// The settings of the [Collage] section on the Plugins page; the look is changed in the collage window
    /// </summary>
    public object CreateSettingsViewModel(IServiceProvider services) => _configuration;

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal Task ShowWindowAsync(CancellationToken cancellationToken = default) => UiDispatcher.Current.RunOnUiAsync(() => EnsureWindow(), cancellationToken);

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
