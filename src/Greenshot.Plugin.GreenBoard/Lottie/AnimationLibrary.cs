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
using System.IO;
using System.Linq;
using System.Reflection;
using Greenshot.Base.Http;

namespace Greenshot.Plugin.GreenBoard.Lottie;

/// <summary>
/// One animation of the library: Greenshot's own (embedded in GreenBoard) or a file of the Animations folder
/// </summary>
internal sealed class AnimationEntry
{
    public AnimationEntry(string key, string name, string category)
    {
        Key = key;
        Name = name;
        Category = category ?? string.Empty;
    }

    /// <summary>"greenshot:name" for Greenshot's own, else the path relative to the Animations folder (the BreakAnimation setting)</summary>
    public string Key { get; }

    public string Name { get; }

    /// <summary>The sub folder, Greenshot for Greenshot's own</summary>
    public string Category { get; }
}

/// <summary>
/// The animations: Greenshot's own and the .json and .lottie files of "Animations" next to greenshot.ini (sub folders are
/// categories, like the stamps library). Each is read once, when it is first shown.
/// </summary>
internal static class AnimationLibrary
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(AnimationLibrary));
    internal const string OwnPrefix = "greenshot:";
    private const string ResourcePrefix = "Greenshot.Plugin.GreenBoard.Animations.";
    private static readonly Dictionary<string, LottieAnimation> Loaded = new Dictionary<string, LottieAnimation>(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folder of the user's animations</summary>
    public static string Directory => DownloadFolder.NextToSettings("Animations");

    /// <summary>
    /// All animations, Greenshot's own first; the folder is read each time (new files show at the next opening)
    /// </summary>
    public static IReadOnlyList<AnimationEntry> List(string ownCategory)
    {
        var list = Assembly.GetExecutingAssembly().GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal))
            .Select(name => name.Substring(ResourcePrefix.Length))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .Select(name => new AnimationEntry(OwnPrefix + name, Readable(Path.GetFileNameWithoutExtension(name)), ownCategory))
            .ToList();
        string directory = Directory;
        if (!System.IO.Directory.Exists(directory)) return list;
        try
        {
            list.AddRange(System.IO.Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories)
                .Where(IsAnimationFile)
                .Select(path => path.Substring(directory.Length).TrimStart(Path.DirectorySeparatorChar))
                .OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase)
                .Select(relative => new AnimationEntry(relative, Readable(Path.GetFileNameWithoutExtension(relative)), Path.GetDirectoryName(relative))));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn($"Couldn't read the animations in {directory}", ex);
        }
        return list;
    }

    public static bool IsAnimationFile(string path)
    {
        string extension = Path.GetExtension(path);
        return string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase) || string.Equals(extension, ".lottie", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// The animation of the key (or a dropped file's full path), read once; null when it can't be read or played
    /// </summary>
    public static LottieAnimation Get(string key)
    {
        if (string.IsNullOrEmpty(key) || !LottieRuntime.EnsureLoaded()) return null;
        if (Loaded.TryGetValue(key, out var animation)) return animation;
        try
        {
            animation = key.StartsWith(OwnPrefix, StringComparison.Ordinal)
                ? LottieAnimation.FromResource(ResourcePrefix + key.Substring(OwnPrefix.Length))
                : LottieAnimation.Load(Path.IsPathRooted(key) ? key : Path.Combine(Directory, key));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException or ArgumentException)
        {
            Log.Warn($"Couldn't read the animation {key}", ex);
            animation = null;
        }
        Loaded[key] = animation;
        return animation;
    }

    /// <summary>
    /// Sites with free Lottie animations, named in the settings (names of sites, not translated). Their licenses differ: the user
    /// checks them, Greenshot doesn't download from them itself.
    /// </summary>
    public static IReadOnlyList<(string Name, string Url)> Sites { get; } = new[]
    {
        ("LottieFiles", "https://lottiefiles.com/free-animations"),
        ("useAnimations", "https://useanimations.com"),
        ("Icons8", "https://icons8.com/icons/set/popular--animated"),
        ("IconKing", "https://www.iconking.net/all-assets?price=free&type=lottie"),
        ("IconKing preview", "https://www.iconking.net/preview")
    };

    /// <summary>
    /// Forgets the animations which were read (GreenBoard closed): the picker reads all of them, they aren't kept for the rest of
    /// Greenshot's run
    /// </summary>
    public static void Forget() => Loaded.Clear();

    /// <summary>
    /// The animation of the break: none, a random one (*) or the chosen one
    /// </summary>
    public static LottieAnimation ForBreak(string setting, string ownCategory)
    {
        if (string.IsNullOrEmpty(setting)) return null;
        if (setting != "*") return Get(setting);
        var all = List(ownCategory);
        return all.Count == 0 ? null : Get(all[new Random().Next(all.Count)].Key);
    }

    /// <summary>
    /// coffee-break -> Coffee break
    /// </summary>
    internal static string Readable(string name)
    {
        string spaced = name.Replace('-', ' ').Replace('_', ' ').Trim();
        return spaced.Length == 0 ? name : char.ToUpper(spaced[0]) + spaced.Substring(1);
    }
}
