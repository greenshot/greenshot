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
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using SkiaSharp;
using SkiaSharp.Resources;
using SkiaSharp.Skottie;

namespace Greenshot.Plugin.GreenBoard.Lottie;

/// <summary>
/// A Lottie animation as read from its file: a .json (Bodymovin) or a .lottie (dotLottie, a zip with the JSON and its pictures).
/// Pictures of a .lottie are put into the JSON as data URIs, so nothing is unpacked to the disk; pictures next to a .json are read
/// from its folder. Each player builds its own Skottie animation from it (a Skottie animation isn't shared between players).
/// </summary>
internal sealed class LottieAnimation
{
    // UTF-8, as Skottie reads it: made once, not for every player (a .NET string is twice as large, and was encoded again each time)
    private readonly byte[] _json;
    private readonly string _directory;

    private LottieAnimation(string name, string json, string directory)
    {
        Name = name;
        _json = Encoding.UTF8.GetBytes(json);
        _directory = directory;
        using var animation = Create();
        Size = new System.Windows.Size(Math.Max(1, animation.Size.Width), Math.Max(1, animation.Size.Height));
        Duration = animation.Duration;
        Fps = animation.Fps;
    }

    /// <summary>The file name without its extension</summary>
    public string Name { get; }

    /// <summary>The size it was made for</summary>
    public System.Windows.Size Size { get; }

    public TimeSpan Duration { get; }

    public double Fps { get; }

    /// <summary>
    /// The animation of the file; needs <see cref="LottieRuntime.EnsureLoaded"/>
    /// </summary>
    /// <exception cref="InvalidDataException">not a Lottie animation Skottie can play</exception>
    public static LottieAnimation Load(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        if (string.Equals(Path.GetExtension(path), ".lottie", StringComparison.OrdinalIgnoreCase))
        {
            using var zip = ZipFile.OpenRead(path);
            return new LottieAnimation(name, FromDotLottie(zip), null);
        }
        return new LottieAnimation(name, File.ReadAllText(path, Encoding.UTF8), Path.GetDirectoryName(path));
    }

    /// <summary>
    /// One of Greenshot's own animations (embedded in GreenBoard)
    /// </summary>
    public static LottieAnimation FromResource(string resourceName)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName)
                           ?? throw new FileNotFoundException(resourceName);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string name = Path.GetFileNameWithoutExtension(resourceName.Substring(resourceName.LastIndexOf(".Animations.", StringComparison.Ordinal) + 12));
        return new LottieAnimation(name, reader.ReadToEnd(), null);
    }

    /// <summary>
    /// A new Skottie animation of it, for one player
    /// </summary>
    /// <exception cref="InvalidDataException">not a Lottie animation Skottie can play</exception>
    public Animation Create()
    {
        ResourceProvider provider = _directory == null
            ? new DataUriResourceProvider(true)
            : new DataUriResourceProvider(new FileResourceProvider(_directory, true), true);
        using var data = SKData.CreateCopy(_json);
        var animation = Animation.CreateBuilder(AnimationBuilderFlags.None)
            .SetResourceProvider(new CachingResourceProvider(provider))
            .SetFontManager(SKFontManager.Default)
            .Build(data);
        return animation ?? throw new InvalidDataException($"{Name} isn't a Lottie animation which can be played");
    }

    /// <summary>
    /// The JSON of the first animation of a dotLottie (v1: animations/id.json, v2: a/id.json), its pictures as data URIs
    /// </summary>
    internal static string FromDotLottie(ZipArchive zip)
    {
        string id = null;
        var manifest = zip.GetEntry("manifest.json");
        if (manifest != null)
        {
            using var reader = new StreamReader(manifest.Open(), Encoding.UTF8);
            id = (JsonNode.Parse(reader.ReadToEnd())?["animations"] as JsonArray)?.FirstOrDefault()?["id"]?.GetValue<string>();
        }
        var entry = (id == null ? null : zip.GetEntry($"animations/{id}.json") ?? zip.GetEntry($"a/{id}.json"))
                    ?? zip.Entries.FirstOrDefault(e => (e.FullName.StartsWith("animations/", StringComparison.Ordinal) || e.FullName.StartsWith("a/", StringComparison.Ordinal))
                                                       && e.FullName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidDataException("No animation in the .lottie file");
        string json;
        using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
        {
            json = reader.ReadToEnd();
        }
        var root = JsonNode.Parse(json);
        if (root?["assets"] is not JsonArray assets) return json;
        bool changed = false;
        foreach (var asset in assets.OfType<JsonObject>())
        {
            string file = asset["p"]?.GetValue<string>();
            if (string.IsNullOrEmpty(file) || file.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) continue;
            string folder = (asset["u"]?.GetValue<string>() ?? string.Empty).TrimStart('/');
            var picture = zip.GetEntry(folder + file) ?? zip.GetEntry("images/" + file) ?? zip.GetEntry("i/" + file);
            if (picture == null) continue;
            using var stream = picture.Open();
            using var memory = new MemoryStream();
            stream.CopyTo(memory);
            string type = Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".webp" => "image/webp",
                ".svg" => "image/svg+xml",
                _ => "image/png"
            };
            asset["u"] = string.Empty;
            asset["p"] = $"data:{type};base64,{Convert.ToBase64String(memory.ToArray())}";
            asset["e"] = 1;
            changed = true;
        }
        return changed ? root.ToJsonString() : json;
    }
}
