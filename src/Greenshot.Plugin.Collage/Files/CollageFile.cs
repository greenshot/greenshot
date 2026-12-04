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
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using Greenshot.Plugin.Collage.Layouts;
using Greenshot.Plugin.Collage.Rendering;
using Greenshot.Plugin.Collage.ViewModels;
using DrawingColor = System.Drawing.Color;
using MediaColor = System.Windows.Media.Color;

namespace Greenshot.Plugin.Collage.Files;

/// <summary>
/// The collage in a file: a template (".gsct", JSON: layout, size, look and the shape, effect and border of every placeholder) or the whole
/// collage (".gscz", a zip: the same JSON with the images, the zoom, move and rotation of every image and the background, plus the image
/// files).
/// Opening the zip brings the collage back as it was.
/// </summary>
internal static class CollageFile
{
    public const string FormatName = "greenshot-collage";

    /// <summary>
    /// 2: the frames of the free layout are in pixels of the arrangement (version 1: relative to the area of the images)
    /// </summary>
    public const int Version = 2;

    /// <summary>
    /// A Greenshot collage template: the layout and the look as JSON, without images
    /// </summary>
    public const string TemplateExtension = ".gsct";

    /// <summary>
    /// A Greenshot collage with its images: a zip
    /// </summary>
    public const string CollageExtension = ".gscz";

    /// <summary>
    /// The JSON in the zip
    /// </summary>
    public const string CollageEntry = "collage.json";

    private const string ImageFolder = "images/";

    /// <summary>
    /// No image file in a collage is larger: a broken or hostile zip can't take all memory
    /// </summary>
    private const long MaxImageBytes = 512L * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>
    /// The collage with its images as a file format, named in the language of Greenshot (not an image format of the registry)
    /// </summary>
    public static Greenshot.Base.Core.FileFormat.FileFormatDefinition CollageFormat(string displayName) =>
        new("greenshot-collage", new[] { CollageExtension }, new[] { CollageExtension }, CollageExtension, "application/x-greenshot-collage+zip", null, displayName);

    /// <summary>
    /// The template as a file format, named in the language of Greenshot
    /// </summary>
    public static Greenshot.Base.Core.FileFormat.FileFormatDefinition TemplateFormat(string displayName) =>
        new("greenshot-collage-template", new[] { TemplateExtension }, new[] { TemplateExtension }, TemplateExtension, "application/x-greenshot-collage-template+json", null, displayName);

    /// <summary>
    /// A template or a collage file
    /// </summary>
    public static bool IsCollageFile(string path) =>
        string.Equals(Path.GetExtension(path), TemplateExtension, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Path.GetExtension(path), CollageExtension, StringComparison.OrdinalIgnoreCase);

    #region writing

    /// <summary>
    /// The layout as JSON, without images
    /// </summary>
    public static string LayoutJson(CollageState state) => JsonSerializer.Serialize(ToDocument(state, null), Options);

    public static void SaveTemplate(string path, CollageState state) => File.WriteAllText(path, LayoutJson(state), new UTF8Encoding(false));

    /// <summary>
    /// The collage as zip: the JSON with the links to the image files, and the image files. Thread safe, the images are frozen.
    /// </summary>
    public static void SaveCollage(string path, CollageState state)
    {
        // Into a new file first: a failure doesn't destroy the collage which was there
        string temporary = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write))
            {
                WriteCollage(stream, state);
            }

            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }

    public static void WriteCollage(Stream stream, CollageState state)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        var files = new List<string>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < state.Images.Count; i++)
        {
            var data = state.Images[i].Data;
            var (bytes, extension) = EncodedImage(data);
            string file = ImageFolder + UniqueName(used, $"{i + 1:00}-{SafeName(data.Name)}", extension);
            files.Add(file);
            // The image formats are compressed already
            var entry = archive.CreateEntry(file, CompressionLevel.NoCompression);
            using var entryStream = entry.Open();
            entryStream.Write(bytes, 0, bytes.Length);
        }

        var json = archive.CreateEntry(CollageEntry, CompressionLevel.Optimal);
        using var jsonStream = json.Open();
        var text = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(ToDocument(state, files), Options));
        jsonStream.Write(text, 0, text.Length);
    }

    /// <summary>
    /// The file of the image as it is: read from a collage, the file it came from, else a PNG
    /// </summary>
    private static (byte[] Bytes, string Extension) EncodedImage(CollageImageData data)
    {
        if (data.Encoded != null)
        {
            return (data.Encoded, data.EncodedExtension ?? ".png");
        }

        if (data.FilePath != null)
        {
            try
            {
                string extension = Path.GetExtension(data.FilePath);
                if (!string.IsNullOrEmpty(extension) && File.Exists(data.FilePath))
                {
                    return (File.ReadAllBytes(data.FilePath), extension.ToLowerInvariant());
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Gone or locked: the image in the window is saved instead
            }
        }

        return (CollageImages.EncodePng(data.Image), ".png");
    }

    private static string UniqueName(HashSet<string> used, string name, string extension)
    {
        string candidate = name + extension;
        for (int i = 2; !used.Add(candidate); i++)
        {
            candidate = $"{name}-{i}{extension}";
        }

        return candidate;
    }

    /// <summary>
    /// A name which is a file name everywhere
    /// </summary>
    internal static string SafeName(string name)
    {
        var invalid = new HashSet<char>(Path.GetInvalidFileNameChars()) { '/', '\\', ':' };
        var builder = new StringBuilder();
        foreach (char c in name ?? string.Empty)
        {
            builder.Append(invalid.Contains(c) || char.IsControl(c) ? '_' : c);
        }

        string result = builder.ToString().Trim(' ', '.');
        if (result.Length > 60)
        {
            result = result.Substring(0, 60).Trim(' ', '.');
        }

        return result.Length == 0 ? "image" : result;
    }

    private static CollageDocument ToDocument(CollageState state, IReadOnlyList<string> files)
    {
        bool withImages = files != null;
        int count = Math.Max(Math.Max(state.Shapes.Count, state.Placements.Count), state.Frames.Count);
        var document = new CollageDocument
        {
            Format = FormatName,
            Version = Version,
            Kind = withImages ? CollageDocument.CollageKind : CollageDocument.LayoutKind,
            Layout = state.Layout,
            Width = state.Width,
            Height = state.Height,
            OriginalSize = state.OriginalSize,
            Spacing = state.Spacing,
            Margin = state.Margin,
            CornerRadius = state.CornerRadius,
            Shadow = state.Shadow,
            BlurredFill = state.BlurredFill,
            SharedBorders = state.SharedBorders,
            Font = state.Font,
            CaptionSize = state.CaptionSize,
            BackgroundColor = ToText(state.BackgroundColor),
            Title = state.Title,
            StepNumbers = state.StepNumbers,
            ColumnWeights = state.ColumnWeights?.ToList(),
            RowWeights = state.RowWeights?.ToList(),
            Placeholders = new List<PlaceholderDocument>(),
        };
        for (int i = 0; i < count; i++)
        {
            var placement = i < state.Placements.Count ? state.Placements[i] : null;
            var placeholder = new PlaceholderDocument
            {
                Shape = (i < state.Shapes.Count ? state.Shapes[i] : CollageShape.Rectangle).ToString(),
                Frame = i < state.Frames.Count && state.Frames[i] is { } frame ? new FrameDocument(frame) : null,
            };
            if (placement != null)
            {
                placeholder.Effect = placement.Effect.ToString();
                placeholder.BorderWidth = placement.BorderWidth;
                placeholder.BorderColor = ToText(placement.BorderColor);
                if (withImages)
                {
                    placeholder.Image = IndexOf(state.Images, placement.Image);
                    placeholder.Zoom = placement.Zoom;
                    placeholder.OffsetX = placement.Offset.X;
                    placeholder.OffsetY = placement.Offset.Y;
                    placeholder.Rotation = placement.Rotation;
                    placeholder.Caption = placement.Caption;
                }
            }

            document.Placeholders.Add(placeholder);
        }

        if (withImages)
        {
            document.Images = state.Images.Select((image, index) => new ImageDocument
            {
                Name = image.Name,
                File = files[index],
                Source = image.Data.FilePath,
            }).ToList();
            document.Background = state.BackgroundImage == null ? null : IndexOf(state.Images, state.BackgroundImage);
        }

        return document;
    }

    private static int? IndexOf(IReadOnlyList<CollageImageViewModel> images, CollageImageViewModel image)
    {
        for (int i = 0; i < images.Count; i++)
        {
            if (ReferenceEquals(images[i], image))
            {
                return i;
            }
        }

        return null;
    }

    #endregion

    #region reading

    /// <summary>
    /// Read a template or a collage; the images of a collage are read too. A collage is known by what is in the file (a zip), not by
    /// its extension. Thread safe.
    /// </summary>
    /// <exception cref="InvalidDataException">the file isn't a collage or template of Greenshot</exception>
    public static CollageFileContent Open(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (IsZip(stream))
        {
            return ReadCollage(stream, path);
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return new CollageFileContent(Parse(reader.ReadToEnd()), Array.Empty<CollageImageData>());
    }

    /// <summary>
    /// The stream starts with the signature of a zip ("PK" 3 4); it is at its start again afterwards
    /// </summary>
    private static bool IsZip(Stream stream)
    {
        var start = new byte[4];
        int read = 0;
        while (read < start.Length)
        {
            int count = stream.Read(start, read, start.Length - read);
            if (count == 0)
            {
                break;
            }

            read += count;
        }

        stream.Position = 0;
        return read == 4 && start[0] == (byte)'P' && start[1] == (byte)'K' && start[2] == 3 && start[3] == 4;
    }

    public static CollageFileContent ReadCollage(Stream stream, string path)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var json = archive.GetEntry(CollageEntry) ?? throw new InvalidDataException($"{CollageEntry} is missing");
        CollageDocument document;
        using (var reader = new StreamReader(json.Open(), Encoding.UTF8))
        {
            document = Parse(reader.ReadToEnd());
        }

        var images = new List<CollageImageData>();
        foreach (var image in document.Images ?? new List<ImageDocument>())
        {
            // Only the files the JSON names, read into memory: nothing is written outside the zip
            var entry = string.IsNullOrEmpty(image?.File) ? null : archive.GetEntry(image.File);
            if (entry == null || entry.Length > MaxImageBytes)
            {
                images.Add(null);
                continue;
            }

            var bytes = ReadLimited(entry);
            if (bytes == null)
            {
                images.Add(null);
                continue;
            }

            string name = string.IsNullOrWhiteSpace(image.Name) ? Path.GetFileNameWithoutExtension(image.File) : image.Name;
            var data = CollageImages.FromBytes(bytes, Path.GetExtension(image.File), name);
            if (data != null)
            {
                data.CollageFilePath = path;
            }

            images.Add(data);
        }

        return new CollageFileContent(document, images);
    }

    /// <summary>
    /// The bytes of the entry, null when it is larger than an image may be: the size in the zip can be wrong, so it is counted while reading
    /// </summary>
    private static byte[] ReadLimited(ZipArchiveEntry entry)
    {
        using var entryStream = entry.Open();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = entryStream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (memory.Length + read > MaxImageBytes)
            {
                return null;
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    /// <exception cref="InvalidDataException">the text isn't a collage or layout of Greenshot</exception>
    public static CollageDocument Parse(string json)
    {
        CollageDocument document;
        try
        {
            document = JsonSerializer.Deserialize<CollageDocument>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(ex.Message, ex);
        }

        if (document == null || !string.Equals(document.Format, FormatName, StringComparison.Ordinal))
        {
            throw new InvalidDataException("This isn't a collage of Greenshot");
        }

        if (document.Version > Version)
        {
            throw new InvalidDataException($"The collage is of version {document.Version}, this Greenshot reads up to version {Version}");
        }

        return document;
    }

    /// <summary>
    /// The state the window gets from a file. A layout keeps the images, which image is in which placeholder and the background of the
    /// current collage and takes the rest from the file; a collage replaces everything.
    /// </summary>
    /// <param name="content">what was read</param>
    /// <param name="current">the collage in the window</param>
    /// <param name="isLayout">id of a layout which exists</param>
    public static CollageState ToState(CollageFileContent content, CollageState current, Func<string, bool> isLayout)
    {
        var document = content.Document;
        bool withImages = document.Images != null;
        var images = withImages
            ? content.Images.Select(data => data == null ? null : new CollageImageViewModel(data)).ToList()
            : current.Images.ToList();
        var placeholders = document.Placeholders ?? new List<PlaceholderDocument>();
        var placements = new List<PlacementState>();
        var shapes = new List<CollageShape>();
        var frames = new List<CollageFrame?>();
        // Version 1 had the frames relative to the area of the images: in pixels as they were shown in the collage of the file
        int legacyWidth = ClampSide(document.Width, current.Width), legacyHeight = ClampSide(document.Height, current.Height);
        int legacyMargin = Math.Max(0, Math.Min(document.Margin ?? current.Margin, Math.Min(legacyWidth, legacyHeight) / 4));
        var legacyArea = new Int32Rect(legacyMargin, legacyMargin, Math.Max(1, legacyWidth - 2 * legacyMargin), Math.Max(1, legacyHeight - 2 * legacyMargin));
        int count = withImages ? placeholders.Count : Math.Max(placeholders.Count, current.Placements.Count);
        for (int i = 0; i < count; i++)
        {
            var placeholder = i < placeholders.Count ? placeholders[i] : null;
            shapes.Add(placeholder == null ? (i < current.Shapes.Count ? current.Shapes[i] : CollageShape.Rectangle) : ParseEnum(placeholder.Shape, CollageShape.Rectangle));
            frames.Add(placeholder == null ? (i < current.Frames.Count ? current.Frames[i] : null) : placeholder.Frame?.ToFrame(legacyArea));
            CollagePlacement placement = null;
            if (withImages)
            {
                if (placeholder?.Image is { } index && index >= 0 && index < images.Count && images[index] != null)
                {
                    placement = new CollagePlacement(images[index])
                    {
                        Zoom = CollageGeometry.ClampZoom(placeholder.Zoom ?? 1),
                        Offset = new Vector(Finite(placeholder.OffsetX), Finite(placeholder.OffsetY)),
                        Rotation = CollageImages.NormalizeRotation(placeholder.Rotation ?? 0),
                        Caption = string.IsNullOrWhiteSpace(placeholder.Caption) ? null : placeholder.Caption,
                    };
                }
            }
            else if (i < current.Placements.Count && current.Placements[i] != null)
            {
                placement = current.Placements[i].ToPlacement();
            }

            if (placement != null && placeholder != null)
            {
                placement.Effect = ParseEnum(placeholder.Effect, CollageEffect.None);
                placement.BorderWidth = Math.Max(0, placeholder.BorderWidth ?? 0);
                placement.BorderColor = ParseMediaColor(placeholder.BorderColor, placement.BorderColor);
            }

            placements.Add(placement == null ? null : new PlacementState(placement));
        }

        CollageImageViewModel background = current.BackgroundImage;
        if (withImages)
        {
            background = document.Background is { } backgroundIndex && backgroundIndex >= 0 && backgroundIndex < images.Count ? images[backgroundIndex] : null;
        }

        string layout = !string.IsNullOrEmpty(document.Layout) && isLayout(document.Layout) ? document.Layout : current.Layout;
        return new CollageState(images.Where(image => image != null).ToList(), placements, layout,
            ClampSide(document.Width, current.Width), ClampSide(document.Height, current.Height),
            Math.Max(0, document.Spacing ?? current.Spacing), Math.Max(0, document.Margin ?? current.Margin), Math.Max(0, document.CornerRadius ?? current.CornerRadius),
            ParseDrawingColor(document.BackgroundColor, current.BackgroundColor), document.OriginalSize ?? current.OriginalSize, shapes, background,
            withImages ? document.Title : document.Title ?? current.Title, document.StepNumbers ?? current.StepNumbers,
            document.ColumnWeights, document.RowWeights, Math.Max(0, document.Shadow ?? current.Shadow),
            document.BlurredFill ?? current.BlurredFill, frames, document.Font ?? current.Font, document.CaptionSize ?? current.CaptionSize)
        {
            SharedBorders = document.SharedBorders ?? current.SharedBorders
        };
    }

    private static int ClampSide(int? value, int fallback) => value is { } side ? Math.Max(CollageViewModel.MinSide, Math.Min(CollageRenderer.MaxSide, side)) : fallback;

    private static double Finite(double? value) => value is { } number && !double.IsNaN(number) && !double.IsInfinity(number) ? number : 0;

    private static T ParseEnum<T>(string text, T fallback) where T : struct => Enum.TryParse(text, true, out T value) && Enum.IsDefined(typeof(T), value) ? value : fallback;

    #endregion

    #region colors

    private static string ToText(DrawingColor color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    private static string ToText(MediaColor color) => $"#{color.A:X2}{color.R:X2}{color.G:X2}{color.B:X2}";

    /// <summary>
    /// "#AARRGGBB" or "#RRGGBB"
    /// </summary>
    private static bool TryParseColor(string text, out byte a, out byte r, out byte g, out byte b)
    {
        a = r = g = b = 0;
        if (string.IsNullOrEmpty(text) || text[0] != '#' || (text.Length != 7 && text.Length != 9) ||
            !uint.TryParse(text.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint value))
        {
            return false;
        }

        a = text.Length == 7 ? (byte)255 : (byte)((value >> 24) & 0xFF);
        r = (byte)((value >> 16) & 0xFF);
        g = (byte)((value >> 8) & 0xFF);
        b = (byte)(value & 0xFF);
        return true;
    }

    private static DrawingColor ParseDrawingColor(string text, DrawingColor fallback) =>
        TryParseColor(text, out var a, out var r, out var g, out var b) ? DrawingColor.FromArgb(a, r, g, b) : fallback;

    private static MediaColor ParseMediaColor(string text, MediaColor fallback) =>
        TryParseColor(text, out var a, out var r, out var g, out var b) ? MediaColor.FromArgb(a, r, g, b) : fallback;

    #endregion
}

/// <summary>
/// What was read from a collage file: the JSON and the images it names (null for an image which couldn't be read)
/// </summary>
internal sealed class CollageFileContent
{
    public CollageFileContent(CollageDocument document, IReadOnlyList<CollageImageData> images)
    {
        Document = document;
        Images = images;
    }

    public CollageDocument Document { get; }

    public IReadOnlyList<CollageImageData> Images { get; }

    /// <summary>
    /// Images the file names but which couldn't be read
    /// </summary>
    public int MissingImages => Images.Count(image => image == null);
}

/// <summary>
/// The JSON of a collage file
/// </summary>
internal sealed class CollageDocument
{
    public const string LayoutKind = "layout";

    public const string CollageKind = "collage";

    public string Format { get; set; }

    public int Version { get; set; }

    /// <summary>
    /// "layout" or "collage", for the reader of the file
    /// </summary>
    public string Kind { get; set; }

    public string Layout { get; set; }

    public int? Width { get; set; }

    public int? Height { get; set; }

    public bool? OriginalSize { get; set; }

    public int? Spacing { get; set; }

    public int? Margin { get; set; }

    public int? CornerRadius { get; set; }

    public int? Shadow { get; set; }

    public bool? BlurredFill { get; set; }

    public bool? SharedBorders { get; set; }

    public string Font { get; set; }

    public int? CaptionSize { get; set; }

    public string BackgroundColor { get; set; }

    /// <summary>
    /// The title above the placeholders, null for none
    /// </summary>
    public string Title { get; set; }

    public bool? StepNumbers { get; set; }

    /// <summary>
    /// The shares of the columns and rows after dividers were moved, null for equal ones
    /// </summary>
    public List<double> ColumnWeights { get; set; }

    public List<double> RowWeights { get; set; }

    public List<PlaceholderDocument> Placeholders { get; set; }

    /// <summary>
    /// Only in a collage: the images with the files in the zip
    /// </summary>
    public List<ImageDocument> Images { get; set; }

    /// <summary>
    /// Only in a collage: the number of the image which is the background, counted from 0
    /// </summary>
    public int? Background { get; set; }
}

internal sealed class PlaceholderDocument
{
    public string Shape { get; set; }

    /// <summary>
    /// Only in a collage: the number of the image, counted from 0; null for an empty placeholder
    /// </summary>
    public int? Image { get; set; }

    public double? Zoom { get; set; }

    public double? OffsetX { get; set; }

    public double? OffsetY { get; set; }

    public int? Rotation { get; set; }

    public string Effect { get; set; }

    public int? BorderWidth { get; set; }

    public string BorderColor { get; set; }

    /// <summary>
    /// Only in a collage: the text on the bottom of the image
    /// </summary>
    public string Caption { get; set; }

    /// <summary>
    /// Free layout: where the image is; null where it wasn't moved
    /// </summary>
    public FrameDocument Frame { get; set; }
}

/// <summary>
/// Where an image of the free layout is, see <see cref="CollageFrame"/>
/// </summary>
internal sealed class FrameDocument
{
    public FrameDocument()
    {
    }

    public FrameDocument(CollageFrame frame)
    {
        X = frame.CenterX;
        Y = frame.CenterY;
        Length = frame.Length;
        Angle = frame.Angle;
    }

    /// <summary>
    /// The center in pixels of the arrangement (version 1: from the left edge of the area of the images, 0 to 1)
    /// </summary>
    public double X { get; set; }

    /// <summary>
    /// The center in pixels of the arrangement (version 1: from the top edge of the area of the images, 0 to 1)
    /// </summary>
    public double Y { get; set; }

    /// <summary>
    /// The longer side of the image in pixels of the arrangement, as long as the image itself is 1:1; null in version 1
    /// </summary>
    public double? Length { get; set; }

    /// <summary>
    /// Version 1: the longer side of the image compared to the shorter side of the area, null since version 2
    /// </summary>
    public double? Size { get; set; }

    /// <summary>
    /// Tilted clockwise in degrees
    /// </summary>
    public double Angle { get; set; }

    /// <summary>
    /// The frame in pixels of the arrangement; values out of range (or NaN) are corrected by the frame
    /// </summary>
    /// <param name="legacyArea">version 1: the area of the images in the collage of the file, the frame was relative to it</param>
    public CollageFrame ToFrame(Int32Rect legacyArea) => Length is { } length ? new CollageFrame(X, Y, length, Angle) : CollageFrame.InArea(X, Y, Size ?? 0.5, Angle, legacyArea);
}

internal sealed class ImageDocument
{
    public string Name { get; set; }

    /// <summary>
    /// The image file in the zip, e.g. "images/01-capture.png"
    /// </summary>
    public string File { get; set; }

    /// <summary>
    /// The file the image came from when it was added, for information; the image in the zip is used
    /// </summary>
    public string Source { get; set; }
}
