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
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Greenshot.Base.Http;

/// <summary>
/// A file which is downloaded when the user wants a feature (e.g. onnxruntime.dll for RapidOCR, libSkiaSharp.dll for animations):
/// where it comes from and the SHA-256 it must have. A file with another hash is never used.
/// </summary>
public sealed class DownloadFile
{
    public DownloadFile(string name, string url, string zipEntry, long size, long transferSize, string sha256)
    {
        Name = name;
        Url = url;
        ZipEntry = zipEntry;
        Size = size;
        TransferSize = transferSize;
        Sha256 = sha256;
    }

    /// <summary>The name in the folder</summary>
    public string Name { get; }

    public string Url { get; }

    /// <summary>The entry in the zip at the url (read with <see cref="RemoteZip"/>), null when the url is the file itself</summary>
    public string ZipEntry { get; }

    public long Size { get; }

    /// <summary>What is transferred: the compressed size of a zip entry, else the size</summary>
    public long TransferSize { get; }

    public string Sha256 { get; }
}

/// <summary>
/// How far a download is: the file which is downloaded now (null at the end) and the bytes of all files
/// </summary>
public sealed class DownloadProgress
{
    public DownloadProgress(string file, long received, long total)
    {
        File = file;
        Received = received;
        Total = total;
    }

    public string File { get; }

    public long Received { get; }

    public long Total { get; }

    /// <summary>0 to 100</summary>
    public double Percentage => Total <= 0 ? 100 : 100.0 * Received / Total;
}

/// <summary>
/// Downloaded files in their folder: which are there, downloading the missing ones, checking them before they are used.
/// Optional parts which are too large to ship with Greenshot use it, the download window is <see cref="Wpf.Views.DownloadWindow"/>.
/// </summary>
public class DownloadFolder
{
    private readonly Func<IReadOnlyList<DownloadFile>> _needed;
    private readonly IReadOnlyList<string> _unused;

    /// <param name="directory">the folder of the files</param>
    /// <param name="needed">the files needed now, read each time (they can depend on a setting)</param>
    /// <param name="unused">files of earlier versions which aren't used anymore, removed after a download</param>
    public DownloadFolder(string directory, Func<IReadOnlyList<DownloadFile>> needed, IReadOnlyList<string> unused = null)
    {
        Directory = directory;
        _needed = needed ?? throw new ArgumentNullException(nameof(needed));
        _unused = unused ?? Array.Empty<string>();
    }

    /// <summary>
    /// The folder for downloaded files next to greenshot.ini (e.g. "RapidOCR"), so the portable Greenshot keeps them next to itself
    /// </summary>
    public static string NextToSettings(string name)
    {
        string iniDirectory = Path.GetDirectoryName(Core.GreenshotEnvironment.ConfigLocation);
        if (string.IsNullOrEmpty(iniDirectory))
        {
            iniDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Greenshot");
        }
        return Path.Combine(iniDirectory, name);
    }

    /// <summary>The folder of the files</summary>
    public string Directory { get; }

    /// <summary>The files needed now</summary>
    public IReadOnlyList<DownloadFile> Needed => _needed();

    /// <summary>What a download transfers now, in MB: the needed files which are missing or have another size (no hash, it runs on the UI thread)</summary>
    public double DownloadMegabytes => Needed.Where(file => !HasSize(file)).Sum(file => file.TransferSize) / 1024.0 / 1024.0;

    public string PathOf(string name) => Path.Combine(Directory, name);

    /// <summary>
    /// All files are there with the right size (the hash is checked when they are loaded)
    /// </summary>
    public bool AreComplete => Needed.All(HasSize);

    private bool HasSize(DownloadFile file)
    {
        var info = new FileInfo(PathOf(file.Name));
        return info.Exists && info.Length == file.Size;
    }

    /// <summary>
    /// The file is the expected one: its SHA-256
    /// </summary>
    public bool IsValid(DownloadFile file) => IsValid(file, PathOf(file.Name));

    /// <summary>
    /// The file checked (size and SHA-256) and held open so nobody can change, replace or delete it until the result is disposed: load
    /// a native library while holding it, so the library loaded is the one checked (the folder is writable by the user). Once Windows
    /// has loaded it, the loaded image itself keeps the file from being written.
    /// </summary>
    /// <returns>the open file, to dispose after the use; null when the file is missing or not the expected one</returns>
    public IDisposable OpenChecked(DownloadFile file)
    {
        string path = PathOf(file.Name);
        if (!File.Exists(path)) return null;
        // Others may read (and so load) it, but not write, rename or delete it while this is open
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            if (stream.Length == file.Size && string.Equals(Hash(stream), file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                return stream;
            }
        }
        catch
        {
            stream.Dispose();
            throw;
        }
        stream.Dispose();
        return null;
    }

    private static bool IsValid(DownloadFile file, string path)
    {
        if (!File.Exists(path)) return false;
        using var stream = File.OpenRead(path);
        return stream.Length == file.Size && string.Equals(Hash(stream), file.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Download every file which is missing or not as expected; each is checked before it is saved
    /// </summary>
    /// <exception cref="InvalidDataException">a downloaded file isn't the expected one</exception>
    public Task DownloadAsync(HttpService http, CancellationToken cancellationToken) => DownloadAsync(http, null, cancellationToken);

    /// <summary>
    /// Download every file which is missing or not as expected, reporting the bytes of all of them; each is checked before it is saved
    /// </summary>
    /// <exception cref="InvalidDataException">a downloaded file isn't the expected one</exception>
    public async Task DownloadAsync(HttpService http, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var missing = Needed.Where(file => !IsValid(file)).ToList();
        long total = missing.Sum(file => file.TransferSize);
        long done = 0;
        foreach (var file in missing)
        {
            long before = done;
            var received = progress == null ? null : new SynchronousProgress<long>(bytes =>
                progress.Report(new DownloadProgress(file.Name, Math.Min(total, before + bytes), total)));
            received?.Report(0);

            // Written next to it first and checked there, so an interrupted or wrong download leaves no file under the name.
            // The files go straight to the disk, never into memory as a whole
            string path = PathOf(file.Name);
            string temporary = path + ".download";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 81920))
                {
                    if (file.ZipEntry == null)
                    {
                        await http.CopyToAsync(new HttpRequestMessage(HttpMethod.Get, file.Url), stream, received, cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await RemoteZip.ReadEntryAsync(http, file.Url, file.ZipEntry, stream, received, cancellationToken).ConfigureAwait(false);
                    }
                }
                done += file.TransferSize;
                if (!IsValid(file, temporary))
                {
                    throw new InvalidDataException($"{file.Name} isn't the expected file");
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        RemoveUnused();
        progress?.Report(new DownloadProgress(null, total, total));
    }

    /// <summary>
    /// Files of earlier versions which aren't used anymore; a file which can't be removed now stays until the next download
    /// </summary>
    private void RemoveUnused()
    {
        foreach (string name in _unused)
        {
            try
            {
                File.Delete(PathOf(name));
            }
            catch (IOException)
            {
                // In use or locked, tried again after the next download
            }
            catch (UnauthorizedAccessException)
            {
                // Read only, tried again after the next download
            }
        }
    }

    /// <summary>
    /// Calls the action right away, on the thread which reports: the bytes are turned into one report for the caller,
    /// whose own IProgress then goes to its thread
    /// </summary>
    private sealed class SynchronousProgress<T> : IProgress<T>
    {
        private readonly Action<T> _action;

        public SynchronousProgress(Action<T> action) => _action = action;

        public void Report(T value) => _action(value);
    }

    private static string Hash(Stream stream)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
    }
}
