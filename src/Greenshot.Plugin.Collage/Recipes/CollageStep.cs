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
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Contracts;
using Greenshot.Base.Recipes.Pipeline;

namespace Greenshot.Plugin.Collage.Recipes;

/// <summary>
/// Opens the collage window, or brings it to the front when it is open
/// </summary>
[StepInfo(StepType, "Collage", "Opens the collage window, or brings it to the front when it is open.", "Interaction")]
public sealed class CollageStep : ICaptureStep
{
    public const string StepType = "Collage";

    private readonly CollagePlugin _plugin;

    public string Name { get; }
    public RecipeNodeConfig NodeConfig { get; }

    internal CollageStep(RecipeNodeConfig config, CollagePlugin plugin)
    {
        NodeConfig = config ?? throw new ArgumentNullException(nameof(config));
        _plugin = plugin ?? throw new ArgumentNullException(nameof(plugin));
        Name = config.Name ?? StepType;
    }

    public async Task ExecuteAsync(CaptureFlowContext context, CancellationToken cancellationToken = default)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        await _plugin.ShowWindowAsync(cancellationToken).ConfigureAwait(false);
        context.LogStep("[Collage] opened");
    }
}
