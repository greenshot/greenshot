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


using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Greenshot.Base.Core;
using Greenshot.Base.Interfaces;
using Greenshot.Base.Languages;
using Greenshot.Plugin.Zxing.Drawing;
using Greenshot.Plugin.Zxing.Processing;
using Greenshot.Plugin.Zxing.Views;
using ZXing;

namespace Greenshot.Plugin.Zxing;

/// <summary>
/// QR codes and barcodes for parts which insert them without the editor, e.g. GreenBoard: the barcode window of the editor
/// asks what to encode, a link or text on the clipboard is filled in.
/// </summary>
public sealed class ZxingInsertProvider : IInsertProvider
{
    private static readonly log4net.ILog Log = log4net.LogManager.GetLogger(typeof(ZxingInsertProvider));

    // A larger quiet zone than in the editor: the code is scanned from a screen share or a beamer
    private const int QuietZone = 2;

    public string Name => Texts.Get<IZxingLanguage>().PanelTitle;

    public string Symbol => "▦";

    public Task<InsertContent> CreateAsync(Window owner, CancellationToken cancellationToken = default)
    {
        var model = new ZxingModel { RawText = ClipboardText(), Margin = QuietZone };
        var window = new ZxingEditorWindow(model) { Title = Texts.Get<IZxingLanguage>().EditorTitleInsert };
        if (owner != null)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        if (cancellationToken.IsCancellationRequested || window.ShowDialog() != true)
        {
            return Task.FromResult<InsertContent>(null);
        }
        return Task.FromResult(CreateContent(model));
    }

    /// <summary>
    /// The barcode of the model, drawn at every size it is asked for
    /// </summary>
    public static InsertContent CreateContent(ZxingModel model)
    {
        string payload = model.GetPayloadString();
        if (string.IsNullOrEmpty(payload))
        {
            return null;
        }
        var format = ZxingBarcodeGenerator.MapFormatIndex(model.FormatIndex);
        BarcodeLayout layout;
        try
        {
            layout = ZxingBarcodeGenerator.CreateLayout(payload, format, model.ForeColor, model.BackColor, model.RoundedDots, null, null, model.Margin);
        }
        catch (System.Exception ex) when (ex is WriterException or System.ArgumentException)
        {
            // e.g. letters for a barcode which only takes digits
            Log.Warn($"Can't encode the {format} barcode", ex);
            return null;
        }
        if (layout == null)
        {
            return null;
        }
        double aspectRatio = (double)layout.Width / layout.Height;
        return new InsertContent(payload, aspectRatio, width =>
        {
            int height = System.Math.Max(1, (int)System.Math.Round(width / aspectRatio));
            using var bitmap = ZxingBarcodeGenerator.Generate(payload, format, model.ForeColor, model.BackColor, model.RoundedDots, width, height, model.Margin);
            return bitmap?.ToBitmapSource();
        });
    }

    /// <summary>
    /// The first line of the text on the clipboard, e.g. a link, empty when there is none
    /// </summary>
    private static string ClipboardText()
    {
        var clipboard = ClipboardHelper.ReadSnapshot(ClipboardHelper.TextReadFormats);
        if (clipboard == null || !ClipboardHelper.ContainsText(clipboard))
        {
            return string.Empty;
        }
        return ClipboardHelper.GetText(clipboard)?.Split('\r', '\n').FirstOrDefault()?.Trim() ?? string.Empty;
    }
}
