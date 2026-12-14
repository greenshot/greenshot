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
using Greenshot.Base.Recipes.Contracts;
using Greenshot.Base.Recipes.Triggers;
using Greenshot.Plugin.Collage.Destinations;

namespace Greenshot.Plugin.Collage.Recipes;

/// <summary>
/// The built-in recipe of the collage: its entry in the tray menu and a hotkey (none by default), only for beta testers.
/// Listed in Settings > Recipes like the other built-in recipes, the hotkey is changed there.
/// </summary>
internal sealed class CollageRecipes : IBuiltInRecipeProvider
{
    public const string RecipeId = "recipe_collage";
    private const string BetaTesterCondition = "${config.Core.BetaTester}";
    private const string HotkeyOption = "hotkey";

    public IEnumerable<CaptureRecipe> CreateRecipes()
    {
        var recipe = new CaptureRecipe(RecipeId, "Collage", "Opens the collage window")
            .AddNode(new RecipeNodeConfig("collage", CollageStep.StepType, "Collage"));
        recipe.Flow = new RecipeFlowConfig("collage");
        recipe.Options = new List<RecipeOption>
        {
            new RecipeOption
            {
                Key = HotkeyOption,
                Type = ContractDataType.Hotkey,
                DefaultValue = string.Empty,
                Label = "Collage.hotkey"
            }
        };

        var hotkey = TriggerConfig.CreateHotkey("${option." + HotkeyOption + "}", "Collage Hotkey");
        hotkey.When = BetaTesterCondition;
        recipe.AddTrigger(hotkey);
        // Next to GreenBoard (60) in the tray menu
        var menu = TriggerConfig.CreateMainMenu("Collage.menu", 70, CollageIconProvider.IconKey);
        menu.When = BetaTesterCondition;
        recipe.AddTrigger(menu);
        yield return recipe;
    }
}
