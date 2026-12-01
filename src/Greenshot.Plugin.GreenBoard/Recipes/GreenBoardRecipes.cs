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

using System.Collections.Generic;
using Greenshot.Base.Recipes;
using Greenshot.Base.Recipes.Triggers;

namespace Greenshot.Plugin.GreenBoard.Recipes;

/// <summary>
/// The built-in recipe of GreenBoard: its hotkey and its entry in the tray menu, only for beta testers
/// </summary>
internal sealed class GreenBoardRecipes : IBuiltInRecipeProvider
{
    public const string RecipeId = "recipe_greenboard";
    private const string BetaTesterCondition = "${config.Core.BetaTester}";

    public IEnumerable<CaptureRecipe> CreateRecipes()
    {
        var recipe = new CaptureRecipe(RecipeId, "GreenBoard", "Opens GreenBoard to draw on the screen, again switches between drawing and the pointer")
            .AddNode(new RecipeNodeConfig("greenboard", GreenBoardStep.StepType, "GreenBoard"));
        recipe.Flow = new RecipeFlowConfig("greenboard");

        var hotkey = TriggerConfig.CreateHotkey("${config.GreenBoard.Hotkey}", "GreenBoard Hotkey");
        hotkey.When = BetaTesterCondition;
        recipe.AddTrigger(hotkey);
        var menu = TriggerConfig.CreateMainMenu("GreenBoard.menu", 60);
        menu.When = BetaTesterCondition;
        recipe.AddTrigger(menu);
        yield return recipe;
    }
}
