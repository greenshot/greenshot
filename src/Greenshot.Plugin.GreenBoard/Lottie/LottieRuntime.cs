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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Dapplo.Windows.Kernel32;
using Greenshot.Base.Http;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Languages;
using Greenshot.Base.Wpf.ViewModels;
using Greenshot.Base.Wpf.Views;

namespace Greenshot.Plugin.GreenBoard.Lottie;

/// <summary>
/// The player of the Lottie animations is Skottie of Skia (SkiaSharp.Skottie). Its managed part comes with GreenBoard, the native
/// libSkiaSharp.dll (about 13 MB, about 5 MB to download) only when the user turns the animations on: read out of Microsoft's NuGet package
/// with range requests, SHA-256 pinned, into "Skia" next to greenshot.ini (<see cref="DownloadFolder"/>, like RapidOCR).
/// Before the first use the hash is checked and the DLL loaded with its full path, SkiaSharp then finds the loaded module.
/// </summary>
internal static class LottieRuntime
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(LottieRuntime));

    /// <summary>The version of SkiaSharp in the project file, the native part must be the same</summary>
    internal const string SkiaVersion = "4.159.0";
    internal const string PackageHost = "api.nuget.org";
    private const string Package = "https://" + PackageHost + "/v3-flatcontainer/skiasharp.nativeassets.win32/" + SkiaVersion + "/skiasharp.nativeassets.win32." + SkiaVersion + ".nupkg";
    internal const string NativeFile = "libSkiaSharp.dll";

    internal static readonly IReadOnlyList<DownloadFile> Files = new[]
    {
        new DownloadFile(NativeFile, Package, "runtimes/win-x64/native/libSkiaSharp.dll", 13272416, 5600524,
            "9f01058a37f223fd03ce5e25cdf7a7d986ea5421cc6f291dc27520e646138a44"),
        // The licenses of SkiaSharp and Skia and the notices of the libraries built into the DLL go with it
        new DownloadFile("SkiaSharp-LICENSE.txt", Package, "LICENSE.txt", 1129, 680,
            "89101e35a8c66fd4d6dffc1763259161d35cb564c169714ec227a768c89f2938"),
        new DownloadFile("SkiaSharp-THIRD-PARTY-NOTICES.txt", Package, "THIRD-PARTY-NOTICES.txt", 112187, 23934,
            "243f2276bde636931b1cf8517fb11c0451be857996fbe1a2c690a3c7d39502ac")
    };

    private static readonly object Lock = new object();
    private static DownloadFolder _folder;
    private static bool _loaded;
    private static bool _failed;
    private static Window _window;
    private static Task<bool> _preparing;

    /// <summary>"Skia" next to greenshot.ini</summary>
    internal static DownloadFolder Folder => _folder ??= new DownloadFolder(DownloadFolder.NextToSettings("Skia"), () => Files);

    /// <summary>
    /// The files are there (by their size, no hash: cheap enough for the UI)
    /// </summary>
    internal static bool IsDownloaded => Folder.AreComplete;

    /// <summary>
    /// Skottie can be used: the files are the expected ones and libSkiaSharp.dll is loaded. Checked once per run of Greenshot.
    /// Only 64 bit: the full Greenshot is x64.
    /// </summary>
    internal static bool EnsureLoaded()
    {
        lock (Lock)
        {
            if (_loaded) return true;
            if (_failed || !Environment.Is64BitProcess || Environment.OSVersion.Platform != PlatformID.Win32NT) return false;
            var damaged = Files.Where(file => !Folder.IsValid(file)).Select(file => file.Name).ToList();
            if (damaged.Count > 0)
            {
                Log.WarnFormat("The animation player's files are missing or not as expected, not used: {0}", string.Join(", ", damaged));
                return false;
            }
            string native = Folder.PathOf(NativeFile);
            // Checked again and held while it is loaded: the folder is the user's, the DLL loaded is the one with the pinned hash
            using (var checkedFile = Folder.OpenChecked(Files.First(file => file.Name == NativeFile)))
            {
                if (checkedFile == null)
                {
                    Log.WarnFormat("{0} isn't the expected file, not loaded", native);
                    return false;
                }
                if (Kernel32Api.LoadLibrary(native) == IntPtr.Zero)
                {
                    _failed = true;
                    Log.WarnFormat("Couldn't load {0}", native);
                    return false;
                }
            }
            Log.InfoFormat("Lottie animations with Skia {0} from {1}", SkiaVersion, Folder.Directory);
            _loaded = true;
            return true;
        }
    }

    /// <summary>
    /// Asks in the download window and downloads; on the UI thread. A second call while it runs brings its window to the front.
    /// </summary>
    /// <returns>true when the player can be used, false when the user declined or cancelled, or the download failed</returns>
    internal static Task<bool> PrepareAsync(Window owner, CancellationToken cancellationToken = default)
    {
        if (IsDownloaded && EnsureLoaded()) return Task.FromResult(true);
        if (_preparing is { IsCompleted: false })
        {
            _window?.Activate();
            return _preparing;
        }

        var texts = Texts.Get<IGreenBoardLanguage>();
        double megabytes = Folder.DownloadMegabytes;
        var viewModel = new DownloadViewModel(new DownloadTexts
        {
            Title = texts.AnimationsDownloadTitle,
            Question = string.Format(texts.AnimationsDownloadQuestion, megabytes, Environment.NewLine, PackageHost, Folder.Directory),
            Download = texts.AnimationsDownloadButton,
            Decline = texts.AnimationsDownloadLater,
            Running = texts.AnimationsDownloadRunning,
            Inform = texts.AnimationsDownloadInform,
            Progress = texts.AnimationsDownloadProgress,
            Ready = texts.AnimationsDownloadReady,
            Cancelled = texts.AnimationsDownloadCancelled,
            Failed = texts.AnimationsDownloadFailed,
            Close = texts.AnimationsDownloadClose
        }, (progress, token) => Folder.DownloadAsync(HttpService.Current, progress, token), Notify, cancellationToken)
        {
            DownloadMegabytes = megabytes
        };
        var window = new DownloadWindow(viewModel) { Owner = owner };
        if (owner == null) window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.Closed += (_, _) => _window = null;
        _window = window;
        window.Show();
        _preparing = FinishAsync(viewModel);
        return _preparing;
    }

    private static async Task<bool> FinishAsync(DownloadViewModel viewModel)
    {
        bool downloaded = await viewModel.Completion.ConfigureAwait(true);
        if (!downloaded) return false;
        lock (Lock)
        {
            _failed = false;
        }
        return EnsureLoaded();
    }

    private static void Notify(NotificationKind kind, string message)
    {
        try
        {
            Base.Core.SimpleServiceProvider.Current.GetInstance<INotificationService>(isOptional: true)?.ShowNotification(new Notification(kind, message));
        }
        catch (Exception ex)
        {
            Log.Warn("Couldn't show the notification", ex);
        }
    }
}
