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
using Greenshot.Base.Http;

namespace Greenshot.Plugin.RapidOcr.Files;

/// <summary>
/// The files of RapidOCR in their folder (RapidOCR next to greenshot.ini), downloaded and checked by <see cref="DownloadFolder"/>
/// </summary>
internal sealed class RapidOcrFiles : DownloadFolder
{
    internal const string OnnxRuntimeVersion = "1.31.1";
    private const string OnnxRuntimeZip = "https://github.com/microsoft/onnxruntime/releases/download/v" + OnnxRuntimeVersion + "/onnxruntime-win-x64-" + OnnxRuntimeVersion + ".zip";
    // The models RapidOCR 3.10 publishes (PP-OCRv6, Apache 2.0) and the detection model quantized to 8 bit by Greenshot (same text,
    // about 2.5 times faster), with their licenses next to them
    internal const string ModelHost = "github.com/greenshot/greenshot";
    private const string ModelBase = "https://" + ModelHost + "/releases/download/rapidocr-models-1/";

    internal const string OnnxRuntimeFile = "onnxruntime.dll";
    internal const string DetectionFile = "PP-OCRv6_det_small_int8.onnx";
    internal const string AccurateRecognitionFile = "PP-OCRv6_rec_small.onnx";
    internal const string FastRecognitionFile = "PP-OCRv6_rec_tiny.onnx";

    /// <summary>
    /// What was downloaded before and isn't used anymore: removed after a download
    /// </summary>
    private static readonly string[] Unused = { "PP-OCRv6_det_small.onnx" };

    /// <summary>
    /// What every choice of model needs
    /// </summary>
    private static readonly DownloadFile[] Common =
    {
        new(OnnxRuntimeFile, OnnxRuntimeZip, $"onnxruntime-win-x64-{OnnxRuntimeVersion}/lib/onnxruntime.dll", 17253728, 6178062,
            "cb2fa518b18356617f6f9f460c012501da2819ec7e5c1d80bd8f5de20492db0c"),
        new("onnxruntime-LICENSE.txt", OnnxRuntimeZip, $"onnxruntime-win-x64-{OnnxRuntimeVersion}/LICENSE", 1094, 637,
            "c250d6278f0b47a6439fb7592b08b58a55eb9f535aa49a1db63211c3f982b674"),
        // The notices of the libraries built into onnxruntime.dll, they go with it
        new("onnxruntime-ThirdPartyNotices.txt", OnnxRuntimeZip, $"onnxruntime-win-x64-{OnnxRuntimeVersion}/ThirdPartyNotices.txt", 344457, 32416,
            "c53a76501ef60db6f865f20599f220761201ac4057683acefdab37d861b86622"),
        new(DetectionFile, ModelBase + DetectionFile, null, 2850029, 2850029,
            "ef1cc35437cd3038a6909da6b37a6813f9ac513ce1d42b6c9466e3b9e8684239"),
    };

    private static readonly DownloadFile AccurateRecognition = new(AccurateRecognitionFile, ModelBase + AccurateRecognitionFile, null, 21234383, 21234383,
        "6f327246b50388f3c176ae304bd95767ea6dc0c9ae92153ef8cbe210b3c14884");

    private static readonly DownloadFile FastRecognition = new(FastRecognitionFile, ModelBase + FastRecognitionFile, null, FastRecognitionSize, FastRecognitionSize,
        "e16e242de5937ad92609223f19bc2aff3727ee40b095f996907c24749bad251b");

    // PP-OCRv6_rec_tiny.onnx of RapidOCR 3.10
    private const long FastRecognitionSize = 4489813;

    /// <summary>
    /// Every file of every choice of model
    /// </summary>
    internal static readonly IReadOnlyList<DownloadFile> All = Common.Concat(new[] { AccurateRecognition, FastRecognition }).ToList();

    private readonly Func<RapidOcrModels> _models;

    /// <param name="directory">the folder of the files</param>
    /// <param name="models">the chosen models, read each time; null: Accurate</param>
    public RapidOcrFiles(string directory, Func<RapidOcrModels> models = null)
        : base(directory, () => NeededFor(models?.Invoke() ?? RapidOcrModels.Accurate), Unused)
    {
        _models = models;
    }

    /// <summary>The models chosen now</summary>
    public RapidOcrModels Models => _models?.Invoke() ?? RapidOcrModels.Accurate;

    /// <summary>The recognition model of the chosen models</summary>
    public string RecognitionFile => RecognitionOf(Models).Name;

    /// <summary>The files the models need</summary>
    private static IReadOnlyList<DownloadFile> NeededFor(RapidOcrModels models) => Common.Concat(new[] { RecognitionOf(models) }).ToList();

    private static DownloadFile RecognitionOf(RapidOcrModels models) => models == RapidOcrModels.Fast ? FastRecognition : AccurateRecognition;
}
