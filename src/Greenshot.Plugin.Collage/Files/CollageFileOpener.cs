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
using Greenshot.Base.Interfaces;
using Greenshot.Base.Languages;

namespace Greenshot.Plugin.Collage.Files;

/// <summary>
/// Greenshot gives the collage files (.gscz, .gsct) which are opened, e.g. with a double click, to the collage window
/// </summary>
internal sealed class CollageFileOpener : IFileOpener
{
    private readonly CollagePlugin _plugin;

    public CollageFileOpener(CollagePlugin plugin) => _plugin = plugin;

    // Read when needed, the descriptions follow the language
    public IReadOnlyCollection<PluginFileType> FileTypes
    {
        get
        {
            var texts = Texts.Get<ICollageLanguage>();
            return new[] { new PluginFileType(CollageFile.CollageExtension, texts.CollageFile), new PluginFileType(CollageFile.TemplateExtension, texts.TemplateFile) };
        }
    }

    public void Open(string path) => _plugin.OpenFile(path);
}
