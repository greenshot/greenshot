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
using Greenshot.Plugin.GreenBoard.Views;

namespace Greenshot.Plugin.GreenBoard.Recipes;

/// <summary>
/// Opens GreenBoard on the monitor under the mouse; when it is open, switches between drawing and the pointer
/// </summary>
[StepInfo(StepType, "GreenBoard", "Opens GreenBoard to draw on the screen; when it is open, switches between drawing and the pointer.", "Interaction")]
public sealed class GreenBoardStep : ICaptureStep
{
    public const string StepType = "GreenBoard";

    public string Name { get; }
    public RecipeNodeConfig NodeConfig { get; }

    public GreenBoardStep(RecipeNodeConfig config)
    {
        NodeConfig = config ?? throw new ArgumentNullException(nameof(config));
        Name = config.Name ?? StepType;
    }

    public async Task ExecuteAsync(CaptureFlowContext context, CancellationToken cancellationToken = default)
    {
        if (context == null) throw new ArgumentNullException(nameof(context));
        await context.Ui.InvokeAsync(GreenBoardWindow.OpenOrSwitchMode, cancellationToken).ConfigureAwait(false);
        context.LogStep("[GreenBoard] opened or switched");
    }
}
