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
using System.Threading;
using System.Threading.Tasks;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Languages;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Pipeline;
using Greenshot.Base.Interfaces;
using Greenshot.Plugin.GreenBoard.Recipes;
using Greenshot.Plugin.GreenBoard.Views;

namespace Greenshot.Plugin.GreenBoard;

/// <summary>
/// GreenBoard: draw on the live screen and point at it while presenting. A see-through overlay window on one monitor
/// (SeeThroughWindow of Greenshot.Base), which lets the clicks through to the applications below in pointer mode.
/// A beta feature: its hotkey and menu entry are only there for beta testers. See docs/vNext/greenboard.md.
/// </summary>
public sealed class GreenBoardPlugin : IGreenshotPlugin, IConfigurablePlugin, IRecipeStepProvider
{
    private IGreenBoardConfiguration _configuration;

    public string Name => "GreenBoard";

    public ValueTask DisposeAsync() => default;

    public void ConfigureServices(IPluginServices services)
    {
        Texts.Register<IGreenBoardLanguage>(new GreenBoardLanguageImpl());
        var configuration = new GreenBoardConfigurationImpl();
        services.AddConfiguration(configuration);
        _configuration = configuration;
        services.AddRecipeStepProvider(this);
        services.AddService<IIconProvider>(new GreenBoardIconProvider());
        // The hotkey and the menu entry are a built-in recipe, so they are listed and can be changed like the others
        services.AddService<IBuiltInRecipeProvider>(new GreenBoardRecipes());
        // Settings > Plugins: the keys (key map)
        services.AddSettingsView<IGreenBoardConfiguration>(config => new GreenBoardSettingsView(config));
    }

    public object CreateSettingsViewModel(IServiceProvider services) => _configuration;

    public void RegisterSteps(IStepRegistry registry)
    {
        registry?.Register<GreenBoardStep>(config => new GreenBoardStep(config));
    }

    public Task StartAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
