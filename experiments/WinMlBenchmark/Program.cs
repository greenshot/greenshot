// EXPERIMENT (not for merge): how fast the RapidOCR models run on .NET 10 with Windows ML, per execution provider.
// Usage: WinMlBenchmark <models folder with det.onnx + rec.onnx> <screen.png> [modes, e.g. cpu,cpu6,dml,gpu,npu]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Greenshot.Plugin.RapidOcr.Recognition;
using Microsoft.ML.OnnxRuntime;
using Microsoft.Windows.AI.MachineLearning;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        string models = args[0], sample = args[1];
        var modes = (args.Length > 2 ? args[2] : "cpu,cpu6,dml,gpu,npu").Split(',');
        Console.WriteLine($".NET {Environment.Version}, {Environment.ProcessorCount} logical processors, OS {Environment.OSVersion.Version}");

        // Windows ML: download and register the certified execution providers of this PC
        var catalogWatch = Stopwatch.StartNew();
        var catalog = ExecutionProviderCatalog.GetDefault();
        foreach (var provider in catalog.FindAllProviders())
        {
            Console.WriteLine($"Catalog provider: {provider.Name}, ready state {provider.ReadyState}");
        }
        await catalog.EnsureAndRegisterCertifiedAsync();
        Console.WriteLine($"Providers ensured and registered in {catalogWatch.ElapsedMilliseconds} ms");
        foreach (var device in OrtEnv.Instance().GetEpDevices())
        {
            Console.WriteLine($"EP device: {device.EpName} on {device.HardwareDevice.Type} {device.HardwareDevice.Vendor} (vendor {device.EpVendor})");
        }

        using var bitmap = new Bitmap(sample);
        using var image = FromBitmap(bitmap);
        // A capture of another size: the first read of a new size shows the compile cost of a provider
        using var other = image.Crop(new PointD(0, 0), new PointD(image.Width - 160, 0), new PointD(0, image.Height - 96), image.Width - 160, image.Height - 96);
        Console.WriteLine($"{image.Width}x{image.Height}");

        foreach (string mode in modes)
        {
            try
            {
                Run(mode, models, image, other);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{mode}: failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
        return 0;
    }

    private static SessionOptions Options(string mode)
    {
        var options = new SessionOptions { GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL, EnableMemoryPattern = false };
        switch (mode)
        {
            case "cpu":
                break;
            case "cpu6":
                options.IntraOpNumThreads = 6;
                break;
            case "dml":
                options.ExecutionMode = ExecutionMode.ORT_SEQUENTIAL;
                options.AppendExecutionProvider_DML(0);
                break;
            case "gpu":
                options.SetEpSelectionPolicy(ExecutionProviderDevicePolicy.PREFER_GPU);
                break;
            case "npu":
                options.SetEpSelectionPolicy(ExecutionProviderDevicePolicy.PREFER_NPU);
                break;
            default:
                // An execution provider of the catalog by name, e.g. VitisAIExecutionProvider or OpenVINOExecutionProvider
                var devices = OrtEnv.Instance().GetEpDevices().Where(device => device.EpName == mode).ToList();
                if (devices.Count == 0) throw new InvalidOperationException($"No device for {mode}");
                options.AppendExecutionProvider(OrtEnv.Instance(), devices, new Dictionary<string, string>());
                break;
        }
        return options;
    }

    private static void Run(string mode, string models, BgrImage image, BgrImage other)
    {
        TextModels.ShrinkCpuArena = mode.StartsWith("cpu", StringComparison.Ordinal);
        var load = Stopwatch.StartNew();
        using var options = Options(mode);
        using var detector = new TextDetector(new InferenceSession(Path.Combine(models, "det.onnx"), options));
        using var recognizer = new TextRecognizer(new InferenceSession(Path.Combine(models, "rec.onnx"), options));
        Console.WriteLine($"{mode}: models loaded in {load.ElapsedMilliseconds} ms");
        Read(mode, "first read", detector, recognizer, image);
        // Providers that compile per input shape (MIGraphX, AMD GPU) take many minutes for each new size: WINML_SAME_SIZE_ONLY=1 skips this read
        if (Environment.GetEnvironmentVariable("WINML_SAME_SIZE_ONLY") != "1")
        {
            Read(mode, "first read of another size", detector, recognizer, other);
        }
        for (int run = 1; run <= 3; run++)
        {
            Read(mode, $"run {run}", detector, recognizer, image);
        }
    }

    private static void Read(string mode, string label, TextDetector detector, TextRecognizer recognizer, BgrImage original)
    {
        var watch = Stopwatch.StartNew();
        // As the plug-in: the detection on at most 2000 pixels per side, the lines cut from the capture itself
        double ratio = Math.Min(1, 2000d / Math.Max(original.Width, original.Height));
        int width = Math.Max(32, (int)Math.Round((int)(original.Width * ratio) / 32.0) * 32);
        int height = Math.Max(32, (int)Math.Round((int)(original.Height * ratio) / 32.0) * 32);
        using var resized = original.Resize(width, height);
        double rx = (double)original.Width / width, ry = (double)original.Height / height;
        var boxes = detector.Detect(resized);
        long detection = watch.ElapsedMilliseconds;

        var crops = new List<BgrImage>();
        foreach (var box in boxes)
        {
            PointD Scale(PointD p) => new PointD(p.X * rx, p.Y * ry);
            PointD topLeft = Scale(box.TopLeft), topRight = Scale(box.TopRight), bottomLeft = Scale(box.BottomLeft), bottomRight = Scale(box.BottomRight);
            int w = Math.Max(1, (int)Math.Max(topLeft.DistanceTo(topRight), bottomRight.DistanceTo(bottomLeft)));
            int h = Math.Max(1, (int)Math.Max(topLeft.DistanceTo(bottomLeft), topRight.DistanceTo(bottomRight)));
            crops.Add(original.Crop(topLeft, topRight, bottomLeft, w, h));
        }
        var lines = recognizer.Recognize(crops, out var times);
        foreach (var crop in crops) crop.Dispose();
        int read = lines.Count(line => !string.IsNullOrWhiteSpace(line.Text) && line.Score >= 0.5);
        Console.WriteLine($"{mode}, {label}: {watch.ElapsedMilliseconds} ms ({original.Width}x{original.Height}: {boxes.Count} boxes in {detection} ms, {read} lines read in " +
            $"{watch.ElapsedMilliseconds - detection} ms: preparing {times.Preparing}, model {times.Model} in {times.Batches} batches, decoding {times.Decoding})");
    }

    private static BgrImage FromBitmap(Bitmap bitmap)
    {
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
        try
        {
            var bgr = new byte[bitmap.Width * bitmap.Height * 3];
            for (int y = 0; y < bitmap.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, bgr, y * bitmap.Width * 3, bitmap.Width * 3);
            }
            return new BgrImage(bitmap.Width, bitmap.Height, bgr);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
