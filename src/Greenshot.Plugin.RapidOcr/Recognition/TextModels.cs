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

/*
 * Parts of this file are ported from RapidOCR (https://github.com/RapidAI/RapidOCR),
 * Copyright (c) 2021 RapidOCR Authors, licensed under the Apache License, Version 2.0
 * (see Licenses/RapidOCR-LICENSE.txt and Licenses/NOTICE.txt of this plug-in).
 * Changed by the Greenshot developers: the TextDetector and TextRecognizer of RapidOCR 3.10: ported to C#, word boxes from the CTC decoding.
 */

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace Greenshot.Plugin.RapidOcr.Recognition;

/// <summary>
/// The text of a cut out line and where its words are, in pixels of the cut out line
/// </summary>
internal sealed class RecognizedLine
{
    public RecognizedLine(string text, double score, IReadOnlyList<(string Text, double Start, double End, double Score)> words)
    {
        Text = text;
        Score = score;
        Words = words;
    }

    public string Text { get; }

    /// <summary>The mean probability of the characters</summary>
    public double Score { get; }

    /// <summary>The words, where they start and end along the line and the mean probability of their characters</summary>
    public IReadOnlyList<(string Text, double Start, double End, double Score)> Words { get; }
}

/// <summary>
/// Where the time of the recognition went, in milliseconds: the model inputs, the model, the decoding of its output
/// </summary>
internal readonly struct RecognitionTimes
{
    public RecognitionTimes(long preparing, long model, long decoding, int batches)
    {
        Preparing = preparing;
        Model = model;
        Decoding = decoding;
        Batches = batches;
    }

    public long Preparing { get; }
    public long Model { get; }
    public long Decoding { get; }
    public int Batches { get; }
}

/// <summary>
/// One run of a model
/// </summary>
internal static class TextModels
{
    /// <summary>
    /// The model on one input. The memory arena gives its memory back at the end of the run ("memory.enable_memory_arena_shrinkage"),
    /// else it keeps the largest working memory of every run until Greenshot exits; within the run it still reuses its memory
    /// </summary>
    public static IDisposableReadOnlyCollection<OrtValue> Run(InferenceSession session, string inputName, OrtValue input)
    {
        using var runOptions = new RunOptions();
        runOptions.AddRunConfigEntry("memory.enable_memory_arena_shrinkage", "cpu:0");
        return session.Run(runOptions, new[] { inputName }, new[] { input }, session.OutputNames);
    }
}

/// <summary>
/// The text detection model: a probability map of text pixels, as the TextDetector of RapidOCR (Apache 2.0)
/// </summary>
internal sealed class TextDetector : IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _inputName;

    public TextDetector(InferenceSession session)
    {
        _session = session;
        _inputName = session.InputMetadata.Keys.First();
    }

    public List<TextBox> Detect(BgrImage image)
    {
        // Both sides multiples of 32. RapidOCR enlarges the shorter side to 736 pixels (limit_type min), made for photos: a capture
        // has the text in its real size, enlarging found the same lines on the samples but took up to 40 times longer (a line of
        // text 831 x 121 became 5056 x 736: 2 s instead of 50 ms)
        int width = Math.Max(32, (int)Math.Round(image.Width / 32.0) * 32);
        int height = Math.Max(32, (int)Math.Round(image.Height / 32.0) * 32);
        // The input and the output stay outside the managed heap (OrtValue in native memory, read as spans): a capture of the screen
        // is millions of floats
        using var input = OrtValue.CreateAllocatedTensorValue(OrtAllocator.DefaultInstance, TensorElementType.Float, new long[] { 1, 3, height, width });
        image.WriteNormalized(input.GetTensorMutableDataAsSpan<float>(), 0, width * height, width, width, height);
        using var outputs = TextModels.Run(_session, _inputName, input);
        var output = outputs.First();
        var shape = output.GetTensorTypeAndShape().Shape;
        int mapHeight = (int)shape[2], mapWidth = (int)shape[3];
        return TextBoxFinder.Find(output.GetTensorDataAsSpan<float>(), mapWidth, mapHeight, image.Width, image.Height);
    }

    public void Dispose() => _session.Dispose();
}

/// <summary>
/// The text recognition model: the characters of cut out lines (CTC), as the TextRecognizer of RapidOCR (Apache 2.0)
/// </summary>
internal sealed class TextRecognizer : IDisposable
{
    private const int ImageHeight = 48;
    private const int DefaultImageWidth = 320;
    /// <summary>The lines per model run (as RapidOCR)</summary>
    internal const int DefaultBatchSize = 6;
    private readonly int _batchSize;
    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly string[] _characters;

    public TextRecognizer(InferenceSession session, int batchSize = DefaultBatchSize)
    {
        _session = session;
        _batchSize = batchSize;
        _inputName = session.InputMetadata.Keys.First();
        if (!session.ModelMetadata.CustomMetadataMap.TryGetValue("character", out string characters))
        {
            throw new InvalidOperationException("The recognition model has no character list");
        }

        // CTC: 0 is the blank, the space comes last
        var list = new List<string> { string.Empty };
        list.AddRange(characters.Replace("\r\n", "\n").Split('\n'));
        list.Add(" ");
        _characters = list.ToArray();
    }

    public RecognizedLine[] Recognize(IReadOnlyList<BgrImage> lines) => Recognize(lines, out _);

    /// <summary>
    /// The text of the cut out lines, and where the time went
    /// </summary>
    /// <param name="lines">the cut out lines</param>
    /// <param name="times">where the time went</param>
    /// <param name="needed">asked before each batch for the lines not read yet: false leaves the line out (its result stays null). May be null.</param>
    /// <param name="batchRead">after each batch: the lines it read with their index, and how many lines are done (read or left out). May be null.</param>
    public RecognizedLine[] Recognize(IReadOnlyList<BgrImage> lines, out RecognitionTimes times, Func<int, bool> needed = null,
        Action<IReadOnlyList<(int Index, RecognizedLine Line)>, int> batchRead = null)
    {
        var results = new RecognizedLine[lines.Count];
        var preparing = new Stopwatch();
        var model = new Stopwatch();
        var decoding = new Stopwatch();
        int batches = 0;
        // Similar widths together, the batch is padded to the widest
        var order = new Queue<int>(Enumerable.Range(0, lines.Count).OrderBy(index => (double)lines[index].Width / lines[index].Height));
        int done = 0;
        while (order.Count > 0)
        {
            var batchList = new List<int>(_batchSize);
            while (batchList.Count < _batchSize && order.Count > 0)
            {
                int index = order.Dequeue();
                if (needed == null || needed(index))
                {
                    batchList.Add(index);
                }
                else
                {
                    done++;
                }
            }
            if (batchList.Count == 0)
            {
                break;
            }
            var batch = batchList.ToArray();
            double maxRatio = Math.Max((double)DefaultImageWidth / ImageHeight, batch.Max(index => (double)lines[index].Width / lines[index].Height));
            int imageWidth = (int)(ImageHeight * maxRatio);

            batches++;
            preparing.Start();
            using var input = OrtValue.CreateAllocatedTensorValue(OrtAllocator.DefaultInstance, TensorElementType.Float, new long[] { batch.Length, 3, ImageHeight, imageWidth });
            var buffer = input.GetTensorMutableDataAsSpan<float>();
            // The padding right of the narrower lines of the batch
            buffer.Clear();
            var resizedWidths = new int[batch.Length];
            int plane = ImageHeight * imageWidth;
            for (int b = 0; b < batch.Length; b++)
            {
                var line = lines[batch[b]];
                double ratio = (double)line.Width / line.Height;
                int resizedWidth = (int)Math.Ceiling(ImageHeight * ratio) > imageWidth ? imageWidth : (int)Math.Ceiling(ImageHeight * ratio);
                resizedWidths[b] = resizedWidth;
                line.WriteNormalized(buffer, b * 3 * plane, plane, imageWidth, resizedWidth, ImageHeight);
            }

            preparing.Stop();
            model.Start();
            using var outputs = TextModels.Run(_session, _inputName, input);
            model.Stop();
            decoding.Start();
            var output = outputs.First();
            var shape = output.GetTensorTypeAndShape().Shape;
            int steps = (int)shape[1], classes = (int)shape[2];
            // The output as it is, in native memory (steps x classes values per line, about 18000 classes)
            var values = output.GetTensorDataAsSpan<float>();
            for (int b = 0; b < batch.Length; b++)
            {
                var line = lines[batch[b]];
                // One step of the output covers this many pixels of the cut out line
                double stepWidth = (double)imageWidth / steps * line.Width / resizedWidths[b];
                // The steps right of the line only see the padding of the batch
                int usedSteps = Math.Min(steps, (int)Math.Ceiling((double)resizedWidths[b] * steps / imageWidth) + 1);
                results[batch[b]] = Decode(values.Slice(b * steps * classes, usedSteps * classes), usedSteps, classes, stepWidth);
            }
            decoding.Stop();
            done += batch.Length;
            batchRead?.Invoke(batch.Select(index => (index, results[index])).ToList(), done);
        }

        times = new RecognitionTimes(preparing.ElapsedMilliseconds, model.ElapsedMilliseconds, decoding.ElapsedMilliseconds, batches);
        return results;
    }

    /// <summary>
    /// Greedy CTC: the most likely class per step, repeats and blanks removed; words split at spaces
    /// </summary>
    /// <summary>
    /// The index of the largest value (the first of equal ones) and the value: the most likely of about 18000 characters, for every step
    /// of every line, so the maximum is found with the vector instructions of the processor, then its first index
    /// </summary>
    internal static int ArgMax(ReadOnlySpan<float> row, out float max)
    {
        max = float.MinValue;
        int scalarStart = 0;
        if (Vector.IsHardwareAccelerated && row.Length >= Vector<float>.Count)
        {
            var vectors = MemoryMarshal.Cast<float, Vector<float>>(row);
            var vectorMax = vectors[0];
            for (int i = 1; i < vectors.Length; i++)
            {
                vectorMax = Vector.Max(vectorMax, vectors[i]);
            }
            for (int i = 0; i < Vector<float>.Count; i++)
            {
                if (vectorMax[i] > max) max = vectorMax[i];
            }
            scalarStart = vectors.Length * Vector<float>.Count;
        }
        for (int i = scalarStart; i < row.Length; i++)
        {
            if (row[i] > max) max = row[i];
        }
        for (int i = 0; i < row.Length; i++)
        {
            if (row[i] == max) return i;
        }
        return 0;
    }

    private RecognizedLine Decode(ReadOnlySpan<float> values, int steps, int classes, double stepWidth)
    {
        var text = new System.Text.StringBuilder();
        var words = new List<(string, double, double, double)>();
        var word = new System.Text.StringBuilder();
        int wordStart = -1, wordEnd = -1;
        double sum = 0, wordSum = 0;
        int count = 0, wordCount = 0;
        int previous = -1;
        for (int step = 0; step < steps; step++)
        {
            int best = ArgMax(values.Slice(step * classes, classes), out float bestValue);

            bool selected = best != previous && best != 0;
            previous = best;
            if (!selected || best >= _characters.Length) continue;

            string character = _characters[best];
            text.Append(character);
            sum += bestValue;
            count++;
            if (string.IsNullOrWhiteSpace(character))
            {
                AddWord();
                continue;
            }

            if (wordStart < 0) wordStart = step;
            wordEnd = step;
            word.Append(character);
            wordSum += bestValue;
            wordCount++;
        }

        AddWord();
        return new RecognizedLine(text.ToString(), count == 0 ? 0 : sum / count, words);

        void AddWord()
        {
            if (word.Length == 0) return;
            // A character is seen around its step: from half a step before the first to one and a half after the last
            words.Add((word.ToString(), Math.Max(0, (wordStart - 0.5) * stepWidth), (wordEnd + 1.5) * stepWidth, wordSum / wordCount));
            word.Clear();
            wordSum = 0;
            wordCount = 0;
            wordStart = -1;
        }
    }

    public void Dispose() => _session.Dispose();
}
