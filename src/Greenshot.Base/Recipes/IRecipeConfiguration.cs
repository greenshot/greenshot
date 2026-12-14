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

using System.ComponentModel;
using System.Runtime.Serialization;
using Dapplo.Ini.Attributes;
using Dapplo.Ini.Interfaces;
using Dapplo.Ini.WindowsPolicies;
using Greenshot.Base.Core;

namespace Greenshot.Base.Recipes
{
    /// <summary>
    /// Configuration for the Recipe Editor plugin.
    /// </summary>
    [IniSection("Recipe")]
    [Description("Greenshot Recipe Editor configuration")]
    public interface IRecipeConfiguration : IIniSection
    {
        [DataMember(Name = "EnableRecipeFeature")]
        [Description("Whether to enable the recipe editor extension.")]
        [DefaultValue(true)]
        bool Enabled { get; set; }

        [Description("Semicolon-separated list of explicit recipe file paths to load. Automatic directory scanning is disabled for security.")]
        [DefaultValue(null)]
        [NotChangeableByLink]
        string RecipeFiles { get; set; }

        [Description("Semicolon-separated list of deactivated/disabled recipe IDs.")]
        [DefaultValue(null)]
        string DisabledRecipeIds { get; set; }

        [Description("Whether recipes can be installed from the Greenshot recipe catalog (greenshot:install-recipe links). An administrator switches it off in greenshot-fixed.ini.")]
        [DefaultValue(true)]
        [PolicyCategory(PolicyCategories.Common)]
        [NotChangeableByLink]
        bool AllowCatalogInstall { get; set; }
    }
}
