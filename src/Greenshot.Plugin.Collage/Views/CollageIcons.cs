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
using System.Windows.Media;
using Greenshot.Base.Core;
using Greenshot.Base.Wpf;
using Greenshot.Editor.Forms;
using log4net;

namespace Greenshot.Plugin.Collage.Views;

/// <summary>
/// The icons of the buttons of the collage window: the icons Greenshot already has for the same action (editor, destinations), so the
/// collage looks like the rest of Greenshot. Actions without an icon in Greenshot use a symbol of the Segoe Fluent Icons font, see
/// <see cref="Glyphs"/>. Null when an icon can't be loaded: the button shows its text then.
/// </summary>
public static class CollageIcons
{
    private static readonly ILog Log = LogManager.GetLogger(typeof(CollageIcons));

    public static ImageSource Undo { get; } = FromEditor("btnUndo.Image");

    public static ImageSource Redo { get; } = FromEditor("btnRedo.Image");

    public static ImageSource Paste { get; } = FromEditor("btnPaste.Image");

    public static ImageSource Remove { get; } = FromEditor("btnDelete.Image");

    /// <summary>
    /// The icon of the editor destination
    /// </summary>
    public static ImageSource OpenInEditor { get; } = Load(() =>
    {
        using var icon = GreenshotResources.GetGreenshotIcon();
        using var small = new System.Drawing.Icon(icon, 16, 16);
        using var bitmap = small.ToBitmap();
        return ThemedMenu.ToImageSource(bitmap);
    });

    /// <summary>
    /// The icon of the file destinations
    /// </summary>
    public static ImageSource Save { get; } = FromResources("Save.Image");

    /// <summary>
    /// The icon of the clipboard destination
    /// </summary>
    public static ImageSource Copy { get; } = FromResources("Clipboard.Image");

    private static ImageSource FromEditor(string name) => Load(() =>
    {
        using var image = EmbeddedResources.GetImage(typeof(ImageEditorForm), name);
        return ThemedMenu.ToImageSource(image);
    });

    private static ImageSource FromResources(string name) => Load(() =>
    {
        using var image = GreenshotResources.GetImage(name);
        return ThemedMenu.ToImageSource(image);
    });

    private static ImageSource Load(Func<ImageSource> load)
    {
        try
        {
            return load();
        }
        catch (Exception ex)
        {
            Log.Debug("Couldn't load an icon of the collage window", ex);
            return null;
        }
    }

    /// <summary>
    /// Symbols of the Segoe Fluent Icons font (Segoe MDL2 Assets on Windows 10) for the actions Greenshot has no icon for
    /// </summary>
    public static class Glyphs
    {
        public const string Camera = "";
        public const string CaptureRegion = "";
        public const string OpenFolder = "";
        public const string AddFiles = "";
        public const string SaveImages = "";
        public const string FillEmpty = "";
        public const string EmptyAll = "";
        public const string Export = "";
    }
}
