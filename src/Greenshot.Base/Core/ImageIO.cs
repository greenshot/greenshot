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
using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Greenshot.Base.Core.FileFormatHandlers;
using Dapplo.Ini;
using Greenshot.Base.Core.FileFormat;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Interfaces.Plugin;
using Greenshot.Base.Threading;
using log4net;

namespace Greenshot.Base.Core
{
    /// <summary>
    /// This contains all io related logic for image
    /// </summary>
    public static class ImageIO
    {
        private static readonly ILog Log = LogManager.GetLogger(typeof(ImageIO));
        private static readonly ICoreConfiguration CoreConfig = IniConfigRegistry.GetSection<ICoreConfiguration>();
        private static readonly int PROPERTY_TAG_SOFTWARE_USED = 0x0131;
        // The temporary files which are still there, removed by the housekeeping after TmpFileLifetime or at exit
        private static readonly ConcurrentDictionary<string, bool> TmpFiles = new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static readonly TimeSpan TmpFileLifetime = TimeSpan.FromHours(10);

        /// <summary>
        /// Creates a PropertyItem (Metadata) to store with the image.
        /// For the possible ID's see: https://msdn.microsoft.com/de-de/library/system.drawing.imaging.propertyitem.id(v=vs.80).aspx
        /// This code uses Reflection to create a PropertyItem, although it's not advised it's not as stupid as having a image in the project so we can read a PropertyItem from that!
        /// </summary>
        /// <param name="id">ID</param>
        /// <param name="text">Text</param>
        /// <returns></returns>
        private static PropertyItem CreatePropertyItem(int id, string text)
        {
            PropertyItem propertyItem = null;
            try
            {
                ConstructorInfo ci = typeof(PropertyItem).GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public, null, new Type[]
                {
                }, null);
                propertyItem = (PropertyItem) ci.Invoke(null);
                // Make sure it's of type string
                propertyItem.Type = 2;
                // Set the ID
                propertyItem.Id = id;
                // Set the text
                byte[] byteString = Encoding.ASCII.GetBytes(text + " ");
                // Set Zero byte for String end.
                byteString[byteString.Length - 1] = 0;
                propertyItem.Value = byteString;
                propertyItem.Len = text.Length + 1;
            }
            catch (Exception e)
            {
                Log.WarnFormat("Error creating a PropertyItem: {0}", e.Message);
            }

            return propertyItem;
        }

        /// <summary>
        /// Saves ISurface to stream with specified output settings
        /// </summary>
        /// <param name="surface">ISurface to save</param>
        /// <param name="stream">Stream to save to</param>
        /// <param name="outputSettings">SurfaceOutputSettings</param>
        public static void SaveToStream(ISurface surface, Stream stream, SurfaceOutputSettings outputSettings)
        {
            bool disposeImage = CreateImageFromSurface(surface, outputSettings, out var imageToSave);
            SaveToStream(imageToSave, surface, stream, outputSettings);
            // cleanup if needed
            if (disposeImage)
            {
                imageToSave?.Dispose();
            }
        }

        /// <summary>
        /// Saves image to stream with specified quality
        /// To prevent problems with GDI version of before Windows 7:
        /// the stream is checked if it's seekable and if needed a MemoryStream as "cache" is used.
        /// </summary>
        /// <param name="imageToSave">image to save</param>
        /// <param name="surface">surface for the elements, needed if the greenshot format is used</param>
        /// <param name="stream">Stream to save to</param>
        /// <param name="outputSettings">SurfaceOutputSettings</param>
        public static void SaveToStream(Image imageToSave, ISurface surface, Stream stream, SurfaceOutputSettings outputSettings)
        {
            bool useMemoryStream = false;
            MemoryStream memoryStream = null;
            if (WellKnownFileFormats.IsEqualFormat(WellKnownFileFormats.Greenshot, outputSettings.Format) && surface == null)
            {
                throw new ArgumentException("Surface needs to be set when using OutputFormat .greenshot");
            }

            try
            {
                // Check if we want to use a memory stream, to prevent issues with non seekable streams
                // The save is made to the targetStream, this is directed to either the MemoryStream or the original
                Stream targetStream = stream;
                if (!stream.CanSeek)
                {
                    useMemoryStream = true;
                    Log.Warn("Using a memory stream prevent an issue with saving to a non seekable stream.");
                    memoryStream = RecyclableMemoryStreamFactory.GetStream("ImageIO.SaveToStream");
                    targetStream = memoryStream;
                }

                var fileFormatHandlers = SimpleServiceProvider.Current.GetAllInstances<IFileFormatHandler>();
                if (!fileFormatHandlers.TrySaveToStream(imageToSave as Bitmap, targetStream, FileFormatRegistry.GetPreferredExtension(outputSettings.Format), surface, outputSettings))
                {
                    throw new InvalidOperationException($"No file format handler could save an image using format '{outputSettings.Format}'.");
                }

                // If we used a memory stream, we need to stream the memory stream to the original stream.
                if (useMemoryStream)
                {
                    memoryStream.WriteTo(stream);
                }
            }
            finally
            {
                memoryStream?.Dispose();
            }
        }

        /// <summary>
        /// Write the .greenshot format: the image as PNG, then the serialized elements, their length and the marker "GreenshotXX.YY"
        /// (see <see cref="LoadGreenshotSurface(Stream, ISurface)"/>). Doesn't touch the surface, so it can run on any thread which owns the image.
        /// </summary>
        /// <param name="destination">Stream to write to</param>
        /// <param name="image">The image of the surface, without the elements</param>
        /// <param name="elements">The elements, from ISurface.SaveElementsToStream</param>
        /// <param name="elementsLength">The length SaveElementsToStream returned</param>
        public static void WriteGreenshotFormat(Stream destination, Image image, MemoryStream elements, long elementsLength)
        {
            image.Save(destination, ImageFormat.Png);
            elements.WriteTo(destination);
            using var writer = new BinaryWriter(destination, Encoding.ASCII, true);
            writer.Write(elementsLength);
            Version v = typeof(ImageIO).Assembly.GetName().Version;
            writer.Write(Encoding.ASCII.GetBytes($"Greenshot{v.Major:00}.{v.Minor:00}"));
        }

        /// <summary>
        /// Create an image from a surface with the settings from the output settings applied
        /// </summary>
        /// <param name="surface"></param>
        /// <param name="outputSettings"></param>
        /// <param name="imageToSave"></param>
        /// <returns>true if the image must be disposed</returns>
        public static bool CreateImageFromSurface(ISurface surface, SurfaceOutputSettings outputSettings, out Image imageToSave)
        {
            if (WellKnownFileFormats.IsEqualFormat(WellKnownFileFormats.Greenshot, outputSettings.Format) || outputSettings.SaveBackgroundOnly)
            {
                // We save the image of the surface, this should not be disposed
                imageToSave = surface.Image;
                // The following block of modifications should be skipped when saving the greenshot format, no effects or otherwise!
                if (WellKnownFileFormats.IsEqualFormat(WellKnownFileFormats.Greenshot, outputSettings.Format))
                {
                    return false;
                }

                return CreateImageForOutput(imageToSave, false, outputSettings, out imageToSave);
            }

            // We create the export image of the surface to save
            return CreateImageForOutput(surface.GetImageForExport(), true, outputSettings, out imageToSave);
        }

        /// <summary>
        /// Apply the output settings (effects, color reduction) to an already rendered image, without the surface: this can run on any thread
        /// which owns (or borrows, and doesn't share) the source image.
        /// </summary>
        /// <param name="sourceImage">The rendered capture</param>
        /// <param name="ownsSourceImage">True when the source image may be disposed here once it is replaced</param>
        /// <param name="outputSettings">SurfaceOutputSettings</param>
        /// <param name="imageToSave">The result, can be the source image</param>
        /// <returns>true if the result is a new image (or the owned source image) which the caller must dispose</returns>
        public static bool CreateImageForOutput(Image sourceImage, bool ownsSourceImage, SurfaceOutputSettings outputSettings, out Image imageToSave)
        {
            imageToSave = sourceImage;
            bool disposeImage = ownsSourceImage;

            Image tmpImage;
            if (outputSettings.Effects != null && outputSettings.Effects.Count > 0)
            {
                // apply effects, if there are any
                using (Matrix matrix = new Matrix())
                {
                    tmpImage = ImageHelper.ApplyEffects(imageToSave, outputSettings.Effects, matrix);
                }

                if (tmpImage != null)
                {
                    if (disposeImage)
                    {
                        imageToSave.Dispose();
                    }

                    imageToSave = tmpImage;
                    disposeImage = true;
                }
            }

            // check for color reduction, forced or automatically, only when the DisableReduceColors is false 
            if (outputSettings.DisableReduceColors || (!CoreConfig.OutputFileAutoReduceColors && !outputSettings.ReduceColors))
            {
                return disposeImage;
            }

            bool isAlpha = Image.IsAlphaPixelFormat(imageToSave.PixelFormat);
            if (outputSettings.ReduceColors || (!isAlpha && CoreConfig.OutputFileAutoReduceColors))
            {
                using var quantizer = new WuQuantizer((Bitmap) imageToSave);
                int colorCount = quantizer.GetColorCount();
                Log.InfoFormat("Image with format {0} has {1} colors", imageToSave.PixelFormat, colorCount);
                if (!outputSettings.ReduceColors && colorCount >= 256)
                {
                    return disposeImage;
                }

                try
                {
                    Log.Info("Reducing colors on bitmap to 256.");
                    tmpImage = quantizer.GetQuantizedImage(CoreConfig.OutputFileReduceColorsTo);
                    if (disposeImage)
                    {
                        imageToSave.Dispose();
                    }

                    imageToSave = tmpImage;
                    // Make sure the "new" image is disposed
                    disposeImage = true;
                }
                catch (Exception e)
                {
                    Log.Warn("Error occurred while Quantizing the image, ignoring and using original. Error: ", e);
                }
            }
            else if (isAlpha && !outputSettings.ReduceColors)
            {
                Log.Info("Skipping 'optional' color reduction as the image has alpha");
            }

            return disposeImage;
        }

        /// <summary>
        /// Add the greenshot property!
        /// </summary>
        /// <param name="imageToSave"></param>
        public static void AddTag(this Image imageToSave)
        {
            // Create meta-data
            PropertyItem softwareUsedPropertyItem = CreatePropertyItem(PROPERTY_TAG_SOFTWARE_USED, "Greenshot");
            if (softwareUsedPropertyItem == null) return;
            try
            {
                imageToSave.SetPropertyItem(softwareUsedPropertyItem);
            }
            catch (Exception)
            {
                Log.WarnFormat("Couldn't set property {0}", softwareUsedPropertyItem.Id);
            }
        }

        /// <summary>
        /// Load a Greenshot surface
        /// </summary>
        /// <param name="fullPath"></param>
        /// <param name="returnSurface"></param>
        /// <returns></returns>
        public static ISurface LoadGreenshotSurface(string fullPath, ISurface returnSurface)
        {
            if (string.IsNullOrEmpty(fullPath))
            {
                return null;
            }

            Log.InfoFormat("Loading image from file {0}", fullPath);
            // Fixed lock problem Bug #3431881
            using (Stream surfaceFileStream = File.OpenRead(fullPath))
            {
                returnSurface = LoadGreenshotSurface(surfaceFileStream, returnSurface);
            }

            if (returnSurface != null)
            {
                Log.InfoFormat("Information about file {0}: {1}x{2}-{3} Resolution {4}x{5}", fullPath, returnSurface.Image.Width, returnSurface.Image.Height,
                    returnSurface.Image.PixelFormat, returnSurface.Image.HorizontalResolution, returnSurface.Image.VerticalResolution);
            }

            return returnSurface;
        }

        /// <summary>
        /// Saves image to specific path with specified quality
        /// </summary>
        public static void Save(ISurface surface, string fullPath, bool allowOverwrite, SurfaceOutputSettings outputSettings, bool copyPathToClipboard)
        {
            fullPath = FilenameHelper.MakeFqFilenameSafe(fullPath);
            string path = Path.GetDirectoryName(fullPath);

            // check whether path exists - if not create it
            if (path != null)
            {
                DirectoryInfo di = new DirectoryInfo(path);
                if (!di.Exists)
                {
                    Directory.CreateDirectory(di.FullName);
                }
            }

            if (!allowOverwrite && File.Exists(fullPath))
            {
                ArgumentException throwingException = new ArgumentException("File '" + fullPath + "' already exists.");
                throwingException.Data.Add("fullPath", fullPath);
                throw throwingException;
            }

            Log.DebugFormat("Saving surface to {0}", fullPath);
            // Create the stream and call SaveToStream
            using (FileStream stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            {
                SaveToStream(surface, stream, outputSettings);
            }

            if (copyPathToClipboard)
            {
                ClipboardHelper.SetClipboardData(fullPath);
            }
        }

        /// <summary>
        /// Saves a pre-rendered bitmap to disk. Unlike <see cref="Save"/>, this method does not call
        /// <see cref="CreateImageFromSurface"/> — the caller is responsible for rendering the bitmap on the
        /// UI thread before calling this method, allowing the encode+write work to run on a background thread.
        /// If <paramref name="copyPathToClipboard"/> is true the path is placed on the clipboard, which works on any thread.
        /// </summary>
        /// <param name="uiContext">Not used anymore, the clipboard doesn't need the UI thread</param>
        public static void SaveRenderedImage(Image renderedBitmap, string fullPath, bool allowOverwrite,
            SurfaceOutputSettings outputSettings, bool copyPathToClipboard, SynchronizationContext uiContext = null)
        {
            // Check before the file is created, otherwise an empty file is left behind
            if (WellKnownFileFormats.IsEqualFormat(WellKnownFileFormats.Greenshot, outputSettings.Format))
            {
                throw new NotSupportedException($"The greenshot format needs the surface, use {nameof(Save)} instead.");
            }

            fullPath = FilenameHelper.MakeFqFilenameSafe(fullPath);
            string path = Path.GetDirectoryName(fullPath);

            if (path != null)
            {
                DirectoryInfo di = new DirectoryInfo(path);
                if (!di.Exists)
                {
                    Directory.CreateDirectory(di.FullName);
                }
            }

            if (!allowOverwrite && File.Exists(fullPath))
            {
                ArgumentException throwingException = new ArgumentException("File '" + fullPath + "' already exists.");
                throwingException.Data.Add("fullPath", fullPath);
                throw throwingException;
            }

            Log.DebugFormat("Saving pre-rendered bitmap to {0}", fullPath);
            using (FileStream stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
            {
                SaveToStream(renderedBitmap, null, stream, outputSettings);
            }

            if (copyPathToClipboard)
            {
                // The clipboard works on any thread
                ClipboardHelper.SetClipboardData(fullPath);
            }
        }

        /// <summary>
        /// Get the registered file format ID for a filename
        /// </summary>
        /// <param name="fullPath">filename (can be a complete path)</param>
        /// <returns>File format ID</returns>
        public static string FormatForFilename(string fullPath)
        {
            string extension = Path.GetExtension(fullPath)?.TrimStart('.');
            var registry = SimpleServiceProvider.Current.GetInstance<IFileFormatRegistry>(true);
            var fallbackExtension = WellKnownFileFormats.Png;
            if (registry is null)
            {
                Log.WarnFormat("File format registry is not available, defaulting to ({0})", fallbackExtension);
                return fallbackExtension;
            }
            var formatId =  registry.GetByExtension(extension)?.Id;
            if (string.IsNullOrEmpty(formatId))
            {
                Log.WarnFormat("No file format registered for extension {0}, defaulting to ({1})", extension, fallbackExtension);
                return fallbackExtension;
            } 
            return formatId;
        }

        /// <summary>
        /// Remove a tmpfile which was created by SaveNamedTmpFile
        /// Used e.g. by the email export
        /// </summary>
        /// <param name="tmpfile"></param>
        /// <returns>true if it worked</returns>
        public static bool DeleteNamedTmpFile(string tmpfile)
        {
            Log.Debug("Deleting TMP File: " + tmpfile);
            try
            {
                if (File.Exists(tmpfile))
                {
                    File.Delete(tmpfile);
                }
                TmpFiles.TryRemove(tmpfile, out _);

                return true;
            }
            catch (Exception ex)
            {
                Log.Warn("Error deleting tmp file: ", ex);
            }

            return false;
        }

        /// <summary>
        /// Writes already encoded image bytes to a temp file, so an image which was encoded once doesn't need to be encoded again.
        /// The file is removed later, see RegisterTmpFile.
        /// </summary>
        /// <param name="encoded">MemoryStream with the encoded image, the position isn't changed</param>
        /// <param name="format">the format of the encoded bytes, used for the extension</param>
        /// <param name="destinationPath">directory, null for Greenshot's temp directory (see GetTmpDirectory)</param>
        /// <returns>the path of the temp file, null when it couldn't be written</returns>
        public static string SaveEncodedToTmpFile(MemoryStream encoded, string format, string destinationPath)
        {
            string tmpPath = CreateTmpFilePath(format, destinationPath);
            try
            {
                using (var stream = new FileStream(tmpPath, FileMode.Create, FileAccess.Write))
                {
                    encoded.WriteTo(stream);
                }
                RegisterTmpFile(tmpPath);
            }
            catch (Exception)
            {
                return null;
            }

            return tmpPath;
        }

        /// <summary>
        /// A path for a temp file with a random name and the extension of the format
        /// </summary>
        /// <param name="format">the file format, used for the extension</param>
        /// <param name="destinationPath">directory, null for Greenshot's temp directory (see GetTmpDirectory)</param>
        /// <returns>the path, the file isn't created</returns>
        public static string CreateTmpFilePath(string format, string destinationPath)
        {
            string tmpFile = Path.GetRandomFileName() + FileFormatRegistry.GetPreferredExtensionWithDot(format);
            // Prevent problems with "other characters", which could cause problems
            tmpFile = Regex.Replace(tmpFile, @"[^\d\w\.]", string.Empty);
            string tmpPath = Path.Combine(destinationPath ?? GetTmpDirectory(), tmpFile);
            Log.Debug("Creating TMP File : " + tmpPath);
            return tmpPath;
        }

        /// <summary>
        /// Greenshot's own folder for temporary files (%TEMP%\Greenshot\Files), created when missing. What is left there (a file still in use
        /// at exit, or after a crash) is removed at a later start by RemoveExpiredTmpFiles, without remembering anything.
        /// </summary>
        public static string GetTmpDirectory()
        {
            Directory.CreateDirectory(TmpDirectory);
            return TmpDirectory;
        }

        private static string TmpDirectory => Path.Combine(Path.GetTempPath(), "Greenshot", "Files");

        /// <summary>
        /// Removes the files in Greenshot's temp directory which are older than the lifetime of a temp file, e.g. left by an earlier run
        /// </summary>
        public static void RemoveExpiredTmpFiles()
        {
            if (!Directory.Exists(TmpDirectory))
            {
                return;
            }
            var expired = DateTime.UtcNow - TmpFileLifetime;
            foreach (var file in new DirectoryInfo(TmpDirectory).EnumerateFiles())
            {
                if (file.LastWriteTimeUtc < expired)
                {
                    TryDeleteTmpFile(file.FullName);
                }
            }
        }

        /// <summary>
        /// Remember a temporary file, the housekeeping removes it after a while, RemoveTmpFiles at exit.
        /// </summary>
        public static void RegisterTmpFile(string tmpFile)
        {
            if (string.IsNullOrEmpty(tmpFile) || !TmpFiles.TryAdd(tmpFile, true))
            {
                return;
            }
            Housekeeping.Current?.Enqueue("Remove an expired temp file", cancellationToken =>
            {
                if (TmpFiles.ContainsKey(tmpFile) && TryDeleteTmpFile(tmpFile))
                {
                    TmpFiles.TryRemove(tmpFile, out _);
                }
                return Task.CompletedTask;
            }, TmpFileLifetime);
        }

        /// <summary>
        /// Cleanup all created tmpfiles
        /// </summary>	
        public static void RemoveTmpFiles()
        {
            foreach (string tmpFile in TmpFiles.Keys)
            {
                TryDeleteTmpFile(tmpFile);
                TmpFiles.TryRemove(tmpFile, out _);
            }
            // Nothing stays behind when the folder is empty (the parent can still hold the state of a restart)
            TryDeleteEmptyDirectory(TmpDirectory);
            TryDeleteEmptyDirectory(Path.GetDirectoryName(TmpDirectory));
        }

        private static void TryDeleteEmptyDirectory(string directory)
        {
            try
            {
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.DebugFormat("Couldn't remove the folder {0}: {1}", directory, ex.Message);
            }
        }

        /// <summary>
        /// Deletes the temp file, a file which is still in use (e.g. opened by the app it was handed to) is left
        /// </summary>
        /// <returns>false when it couldn't be deleted</returns>
        private static bool TryDeleteTmpFile(string tmpFile)
        {
            try
            {
                if (File.Exists(tmpFile))
                {
                    Log.DebugFormat("Removing temp file {0}", tmpFile);
                    File.Delete(tmpFile);
                }
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Log.WarnFormat("Couldn't remove the temp file {0}: {1}", tmpFile, ex.Message);
                return false;
            }
        }

        /// <summary>
        /// Load an image from file
        /// </summary>
        /// <param name="filename"></param>
        /// <returns></returns>
        public static Image LoadImage(string filename)
        {
            if (string.IsNullOrEmpty(filename))
            {
                return null;
            }

            if (!File.Exists(filename))
            {
                return null;
            }

            Image fileImage;
            Log.InfoFormat("Loading image from file {0}", filename);
            // Fixed lock problem Bug #3431881
            using (Stream imageFileStream = File.OpenRead(filename))
            {
                fileImage = FromStream(imageFileStream, Path.GetExtension(filename));
            }

            if (fileImage != null)
            {
                Log.InfoFormat("Information about file {0}: {1}x{2}-{3} Resolution {4}x{5}", filename, fileImage.Width, fileImage.Height, fileImage.PixelFormat,
                    fileImage.HorizontalResolution, fileImage.VerticalResolution);
            }

            return fileImage;
        }

        /// <summary>
        /// Create an image from a stream, if an extension is supplied more formats are supported.
        /// </summary>
        /// <param name="stream">Stream</param>
        /// <param name="extension"></param>
        /// <returns>Image</returns>
        public static Image FromStream(Stream stream, string extension = null)
        {
            if (stream == null)
            {
                return null;
            }

            var fileFormatHandlers = SimpleServiceProvider.Current.GetAllInstances<IFileFormatHandler>();
            var startingPosition = stream.Position;
            // Make sure we can try multiple times
            if (!stream.CanSeek)
            {
                var memoryStream = RecyclableMemoryStreamFactory.GetStream("ImageIO.LoadImageFromStream");
                stream.CopyTo(memoryStream);
                stream = memoryStream;
                // As we are if a different stream, which starts at 0, change the starting position
                startingPosition = 0;
            }

            try
            {
                if (fileFormatHandlers.TryLoadFromStream(stream, extension, out var bitmap))
                {
                    return bitmap;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Couldn't read file contents", ex);
            }
            finally
            {
                stream?.Dispose();
            }

            return null;
        }

        /// <summary>
        /// Read an image from a stream as a WPF image, e.g. for a plugin with a WPF window: the file format handlers of Greenshot
        /// in their usual order, WIC decodes straight into the BitmapSource
        /// </summary>
        /// <param name="stream">the stream with the image, disposed when done</param>
        /// <param name="extension">the extension of the file, e.g. ".png", more formats are supported with it</param>
        /// <returns>the image, frozen, or null when no handler can read it</returns>
        public static BitmapSource BitmapSourceFromStream(Stream stream, string extension = null)
        {
            if (stream == null)
            {
                return null;
            }

            var fileFormatHandlers = SimpleServiceProvider.Current.GetAllInstances<IFileFormatHandler>();
            // Make sure we can try multiple times
            if (!stream.CanSeek)
            {
                var memoryStream = RecyclableMemoryStreamFactory.GetStream("ImageIO.BitmapSourceFromStream");
                stream.CopyTo(memoryStream);
                stream.Dispose();
                memoryStream.Position = 0;
                stream = memoryStream;
            }

            try
            {
                if (fileFormatHandlers.TryLoadBitmapSource(stream, extension, out var bitmapSource))
                {
                    return bitmapSource;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Couldn't read file contents", ex);
            }
            finally
            {
                stream.Dispose();
            }

            return null;
        }

        /// <summary>
        /// Load a Greenshot surface from a stream
        /// </summary>
        /// <param name="surfaceFileStream">Stream</param>
        /// <param name="returnSurface"></param>
        /// <returns>ISurface</returns>
        public static ISurface LoadGreenshotSurface(Stream surfaceFileStream, ISurface returnSurface)
        {
            Image fileImage;
            // Fixed problem that the bitmap stream is disposed... by Cloning the image
            // This also ensures the bitmap is correctly created

            // We create a copy of the bitmap, so everything else can be disposed
            surfaceFileStream.Position = 0;
            using (Image tmpImage = Image.FromStream(surfaceFileStream, true, true))
            {
                Log.DebugFormat("Loaded .greenshot file with Size {0}x{1} and PixelFormat {2}", tmpImage.Width, tmpImage.Height, tmpImage.PixelFormat);
                fileImage = ImageHelper.Clone(tmpImage);
            }

            // Start at -14 read "GreenshotXX.YY" (XX=Major, YY=Minor)
            const int markerSize = 14;
            surfaceFileStream.Seek(-markerSize, SeekOrigin.End);
            using (StreamReader streamReader = new StreamReader(surfaceFileStream))
            {
                var greenshotMarker = streamReader.ReadToEnd();
                if (!greenshotMarker.StartsWith("Greenshot"))
                {
                    throw new ArgumentException("Stream is not a Greenshot file!");
                }

                Log.InfoFormat("Greenshot file format: {0}", greenshotMarker);
                const int filesizeLocation = 8 + markerSize;
                surfaceFileStream.Seek(-filesizeLocation, SeekOrigin.End);
                using BinaryReader reader = new BinaryReader(surfaceFileStream);
                long bytesWritten = reader.ReadInt64();
                surfaceFileStream.Seek(-(bytesWritten + filesizeLocation), SeekOrigin.End);
                returnSurface.LoadElementsFromStream(surfaceFileStream);
            }

            if (fileImage != null)
            {
                returnSurface.Image = fileImage;
                Log.InfoFormat("Information about .greenshot file: {0}x{1}-{2} Resolution {3}x{4}", fileImage.Width, fileImage.Height, fileImage.PixelFormat,
                    fileImage.HorizontalResolution, fileImage.VerticalResolution);
            }

            return returnSurface;
        }

    }
}