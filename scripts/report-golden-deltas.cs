#:package Magick.NET-Q16-AnyCPU@15.1.1
#:property PublishAot=false
#:property SelfContained=false

using ImageMagick;
using ImageMagick.Formats;
using System.Text.Json;

if (args.Length == 2 && args[0] == "--self-test")
{
    return SelfTest(args[1]);
}

if (args.Length == 4 && args[0] == "--enforce")
{
    return CompareManifest(args[1], args[2], args[3], reportOnly: false, cropsDirectory: null);
}

if (args.Length == 5 && args[0] == "--report-deltas")
{
    return CompareManifest(args[1], args[2], args[3], reportOnly: true, cropsDirectory: args[4]);
}

if (args.Length != 2)
{
    Console.Error.WriteLine(
        "Usage: dotnet run --file scripts/report-golden-deltas.cs -- " +
        "<before> <after> | --enforce <before> <after> <manifest.json> | " +
        "--report-deltas <before> <after> <manifest.json> <new-crops-dir> | " +
        "--self-test <new-scratch-directory>");
    return 1;
}

foreach (var beforePath in Directory.GetFiles(Path.GetFullPath(args[0]), "*.png"))
{
    var name = Path.GetFileName(beforePath);
    var afterPath = Path.Combine(Path.GetFullPath(args[1]), name);
    if (!File.Exists(afterPath) || File.ReadAllBytes(beforePath).SequenceEqual(File.ReadAllBytes(afterPath)))
        continue;

    using var before = new MagickImage(beforePath);
    using var after = new MagickImage(afterPath);
    var deltas = Compare(before, after);
    Console.WriteLine($"{name}: mean ΔE {deltas.Mean:F3}; p99 ΔE {deltas.P99:F3}");
}

return 0;

static (double Mean, double P99) Compare(MagickImage before, MagickImage after)
{
    if (before.Width != after.Width || before.Height != after.Height)
        throw new InvalidOperationException("Golden dimensions changed.");

    Normalize(before);
    Normalize(after);
    using var beforePixels = before.GetPixels();
    using var afterPixels = after.GetPixels();
    var left = beforePixels.ToByteArray(PixelMapping.RGB)!;
    var right = afterPixels.ToByteArray(PixelMapping.RGB)!;
    var values = new double[checked((int)(before.Width * before.Height))];

    for (var pixel = 0; pixel < values.Length; pixel++)
    {
        var offset = pixel * 3;
        var first = Lab(left, offset);
        var second = Lab(right, offset);
        values[pixel] = Math.Sqrt(
            Math.Pow(first.L - second.L, 2) +
            Math.Pow(first.A - second.A, 2) +
            Math.Pow(first.B - second.B, 2));
    }

    Array.Sort(values);

    return (values.Average(), values[Math.Max(0, (int)Math.Ceiling(values.Length * .99) - 1)]);
}

static void Normalize(MagickImage image)
{
    if (image.GetColorProfile() is { } profile)
        image.TransformColorSpace(profile, ColorProfiles.SRGB);
    else if (image.ColorSpace != ColorSpace.sRGB)
        image.ColorSpace = ColorSpace.sRGB;
}

static (double L, double A, double B) Lab(byte[] pixels, int index)
{
    var r = Linear(pixels[index] / 255d);
    var g = Linear(pixels[index + 1] / 255d);
    var b = Linear(pixels[index + 2] / 255d);
    var x = Transform((.4124564 * r + .3575761 * g + .1804375 * b) / .95047);
    var y = Transform(.2126729 * r + .7151522 * g + .0721750 * b);
    var z = Transform((.0193339 * r + .1191920 * g + .9503041 * b) / 1.08883);

    return (116 * y - 16, 500 * (x - y), 200 * (y - z));
}

static double Linear(double value) => value <= .04045
    ? value / 12.92
    : Math.Pow((value + .055) / 1.055, 2.4);

static double Transform(double value) => value > 216d / 24389d
    ? Math.Cbrt(value)
    : ((24389d / 27d) * value + 16) / 116;

static int CompareManifest(
    string baseDirectory,
    string candidateDirectory,
    string manifestPath,
    bool reportOnly,
    string? cropsDirectory)
{
    using var manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
    var root = manifest.RootElement;
    if (root.GetProperty("SchemaVersion").GetInt32() != 1)
        throw new InvalidDataException("Unsupported G1 manifest version.");

    string? cropsRoot = null;

    if (reportOnly)
    {
        cropsRoot = Path.GetFullPath(cropsDirectory!);
        if (Directory.Exists(cropsRoot))
            throw new InvalidOperationException("Report-deltas crop directory must be a new directory.");

        Directory.CreateDirectory(cropsRoot);
    }

    var failed = root.GetProperty("Errors").GetArrayLength() != 0;
    var outputs = root.GetProperty("Outputs").EnumerateArray().ToArray();
    if (outputs.Length == 0)
        throw new InvalidDataException("G1 manifest has no expected outputs.");

    var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    foreach (var output in outputs)
    {
        var file = output.GetProperty("File").GetString()!;
        var kind = output.GetProperty("Kind").GetString();
        var depth = output.GetProperty("NativeDepth").GetInt32();
        var expectedChannels = output.TryGetProperty("Channels", out var channelsProp)
            ? (uint?)channelsProp.GetUInt32()
            : null;
        if (Path.GetFileName(file) != file || !seen.Add(file) ||
            kind is not ("decode" or "export") || depth is not (8 or 16))
            throw new InvalidDataException("Invalid G1 output entry.");

        var beforePath = Path.Combine(baseDirectory, file);
        var afterPath = Path.Combine(candidateDirectory, file);

        if (!File.Exists(beforePath) || !File.Exists(afterPath))
        {
            Console.WriteLine($"FAIL {file}: missing base={!File.Exists(beforePath)}, candidate={!File.Exists(afterPath)}");
            failed = true;
            continue;
        }

        using var before = new MagickImage(beforePath);
        using var after = new MagickImage(afterPath);

        if (before.Width != after.Width || before.Height != after.Height)
        {
            Console.WriteLine($"FAIL {file}: dimensions differ ({before.Width}x{before.Height} vs {after.Width}x{after.Height})");
            failed = true;
            continue;
        }

        if (before.ChannelCount != after.ChannelCount ||
            (expectedChannels.HasValue && before.ChannelCount != expectedChannels.Value))
        {
            Console.WriteLine(
                $"FAIL {file}: channels differ (base={before.ChannelCount}, candidate={after.ChannelCount}, " +
                $"expected={expectedChannels?.ToString() ?? "any"})");
            failed = true;
            continue;
        }

        if (!TryGetPixelMapping(before.ChannelCount, out var mapping, out var channels))
        {
            Console.WriteLine($"FAIL {file}: unsupported channel count {before.ChannelCount}");
            failed = true;
            continue;
        }

        using var beforePixels = before.GetPixels();
        using var afterPixels = after.GetPixels();
        var left = beforePixels.ToShortArray(mapping)!;
        var right = afterPixels.ToShortArray(mapping)!;
        var width = checked((int)before.Width);
        var height = checked((int)before.Height);
        long differingPixels = 0;
        var maximum = 0;
        var maxX = width / 2;
        var maxY = height / 2;

        for (var pixel = 0; pixel < width * height; pixel++)
        {
            var offset = pixel * channels;
            var pixelMaximum = 0;

            for (var channel = 0; channel < channels; channel++)
            {
                pixelMaximum = Math.Max(pixelMaximum, Math.Abs((int)left[offset + channel] - right[offset + channel]));
            }

            if (pixelMaximum != 0) differingPixels++;

            if (pixelMaximum > maximum)
            {
                maximum = pixelMaximum;
                maxX = pixel % width;
                maxY = pixel / width;
            }
        }

        if (reportOnly)
        {
            var crop = WriteDeltaCrops(
                cropsRoot!,
                Path.GetFileNameWithoutExtension(file),
                before,
                after,
                left,
                right,
                width,
                height,
                channels,
                maxX,
                maxY,
                maximum);
            Console.WriteLine(
                $"REPORT {file}: differingPixels={differingPixels}; max16={maximum}; " +
                $"max8Equivalent={maximum / 257d:F6}; channels={channels}; " +
                $"maxAt=({maxX},{maxY}); crop=({crop.X},{crop.Y},{crop.Width}x{crop.Height}); diffGain={crop.Gain}");
            continue;
        }

        var limit = kind == "decode" ? 0 : depth == 8 ? 257 : 1;
        var pass = maximum <= limit;
        failed |= !pass;
        Console.WriteLine(
            $"{(pass ? "PASS" : "FAIL")} {file}: differingPixels={differingPixels}; " +
            $"max16={maximum}; max8Equivalent={maximum / 257d:F6}; nativeDepth={depth}; " +
            $"channels={channels}; limit16={limit}");
    }

    return failed ? 1 : 0;
}

static bool TryGetPixelMapping(uint channelCount, out string mapping, out int channels)
{
    switch (channelCount)
    {
        case 1:
            mapping = "I";
            channels = 1;
            return true;

        case 3:
            mapping = "RGB";
            channels = 3;
            return true;

        case 4:
            mapping = "RGBA";
            channels = 4;
            return true;

        default:
            mapping = "RGBA";
            channels = 0;
            return false;
    }
}

static (int X, int Y, int Width, int Height, int Gain) WriteDeltaCrops(
    string cropsRoot,
    string stem,
    MagickImage before,
    MagickImage after,
    ushort[] left,
    ushort[] right,
    int imageWidth,
    int imageHeight,
    int channels,
    int centerX,
    int centerY,
    int maximum)
{
    const int TargetCropSize = 256;
    var cropWidth = Math.Min(TargetCropSize, imageWidth);
    var cropHeight = Math.Min(TargetCropSize, imageHeight);
    var cropX = Math.Clamp(centerX - cropWidth / 2, 0, imageWidth - cropWidth);
    var cropY = Math.Clamp(centerY - cropHeight / 2, 0, imageHeight - cropHeight);
    var geometry = new MagickGeometry(cropX, cropY, (uint)cropWidth, (uint)cropHeight);
    var colorType = channels == 1 ? ColorType.Grayscale : channels == 3 ? ColorType.TrueColor : ColorType.TrueColorAlpha;
    var defines = new PngWriteDefines { BitDepth = 16, ColorType = colorType, CompressionLevel = 1 };

    using (var baseCrop = before.CloneArea(geometry))
    {
        baseCrop.Write(Path.Combine(cropsRoot, $"{stem}__base_crop.png"), defines);
    }

    using (var candidateCrop = after.CloneArea(geometry))
    {
        candidateCrop.Write(Path.Combine(cropsRoot, $"{stem}__candidate_crop.png"), defines);
    }

    var gain = maximum == 0 ? 1 : Math.Max(1, ushort.MaxValue / maximum);
    var diffSamples = new ushort[checked(cropWidth * cropHeight * channels)];

    for (var y = 0; y < cropHeight; y++)
    {
        var sourceRow = (cropY + y) * imageWidth + cropX;
        var destRow = y * cropWidth;

        for (var x = 0; x < cropWidth; x++)
        {
            var sourceOffset = (sourceRow + x) * channels;
            var destOffset = (destRow + x) * channels;

            for (var c = 0; c < channels; c++)
            {
                var diff = Math.Abs((int)left[sourceOffset + c] - right[sourceOffset + c]);
                diffSamples[destOffset + c] = (ushort)Math.Min(ushort.MaxValue, diff * gain);
            }
        }
    }

    var mapping = channels == 1 ? "I" : channels == 3 ? "RGB" : "RGBA";
    using var diffImage = new MagickImage(MagickColors.Black, (uint)cropWidth, (uint)cropHeight);
    diffImage.ColorSpace = channels == 1 ? ColorSpace.Gray : ColorSpace.RGB;
    diffImage.ImportPixels(
        diffSamples,
        new PixelImportSettings((uint)cropWidth, (uint)cropHeight, StorageType.Quantum, mapping));
    diffImage.Write(Path.Combine(cropsRoot, $"{stem}__diff_crop.png"), defines);

    return (cropX, cropY, cropWidth, cropHeight, gain);
}

static int SelfTest(string directory)
{
    if (Directory.Exists(directory))
        throw new InvalidOperationException("Self-test requires a new scratch directory.");

    var baseline = Path.Combine(directory, "base");
    var candidate = Path.Combine(directory, "candidate");
    Directory.CreateDirectory(baseline);
    Directory.CreateDirectory(candidate);
    var manifestPath = Path.Combine(directory, "manifest.json");
    var cases = new[]
    {
        (Kind: "decode", Depth: 16, Delta: 0, Expected: 0),
        (Kind: "decode", Depth: 16, Delta: 1, Expected: 1),
        (Kind: "export", Depth: 16, Delta: 1, Expected: 0),
        (Kind: "export", Depth: 16, Delta: 2, Expected: 1),
        (Kind: "export", Depth: 8, Delta: 257, Expected: 0),
        (Kind: "export", Depth: 8, Delta: 258, Expected: 1)
    };

    foreach (var test in cases)
    {
        File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
        {
            SchemaVersion = 1,
            Errors = Array.Empty<string>(),
            Outputs = new[] { new { File = "pixel.png", Kind = test.Kind, NativeDepth = test.Depth } }
        }));
        WriteRgbaPixel(Path.Combine(baseline, "pixel.png"), 10000);
        WriteRgbaPixel(Path.Combine(candidate, "pixel.png"), (ushort)(10000 + test.Delta));
        if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != test.Expected)
            throw new InvalidOperationException($"Comparator boundary failed: {test}");
    }

    File.Delete(Path.Combine(candidate, "pixel.png"));
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 1)
        throw new InvalidOperationException("Missing candidate passed --enforce.");

    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: true, Path.Combine(directory, "crops-missing")) != 1)
        throw new InvalidOperationException("Missing candidate passed --report-deltas.");

    WriteRgbaPixel(Path.Combine(candidate, "pixel.png"), 10000);
    File.Delete(Path.Combine(baseline, "pixel.png"));
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 1)
        throw new InvalidOperationException("Missing base passed --enforce.");

    // Grayscale 16-bit exact and 1-unit delta checks.
    File.WriteAllText(manifestPath, JsonSerializer.Serialize(new
    {
        SchemaVersion = 1,
        Errors = Array.Empty<string>(),
        Outputs = new[] { new { File = "gray.png", Kind = "decode", NativeDepth = 16, Channels = 1 } }
    }));
    WriteGrayPixel(Path.Combine(baseline, "gray.png"), 20000);
    WriteGrayPixel(Path.Combine(candidate, "gray.png"), 20000);
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 0)
        throw new InvalidOperationException("Identical 16-bit grayscale failed --enforce.");

    WriteGrayPixel(Path.Combine(candidate, "gray.png"), 20001);
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 1)
        throw new InvalidOperationException("Differing 16-bit grayscale passed --enforce.");

    // Report-only mode with crops succeeds on differing pixels.
    var cropsDir = Path.Combine(directory, "crops-ok");
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: true, cropsDir) != 0)
        throw new InvalidOperationException("Differing pixels failed --report-deltas.");

    foreach (var suffix in new[] { "base_crop", "candidate_crop", "diff_crop" })
    {
        if (!File.Exists(Path.Combine(cropsDir, $"gray__{suffix}.png")))
            throw new InvalidOperationException($"Missing report crop: gray__{suffix}.png");
    }

    // Channel mismatch stays fatal in both modes.
    WriteRgbaPixel(Path.Combine(candidate, "gray.png"), 20000);
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 1)
        throw new InvalidOperationException("Channel mismatch passed --enforce.");

    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: true, Path.Combine(directory, "crops-chan")) != 1)
        throw new InvalidOperationException("Channel mismatch passed --report-deltas.");

    // Dimension mismatch stays fatal in both modes.
    WriteGrayPixel(Path.Combine(candidate, "gray.png"), 20000, width: 2, height: 1);
    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: false, cropsDirectory: null) != 1)
        throw new InvalidOperationException("Dimension mismatch passed --enforce.");

    if (CompareManifest(baseline, candidate, manifestPath, reportOnly: true, Path.Combine(directory, "crops-dim")) != 1)
        throw new InvalidOperationException("Dimension mismatch passed --report-deltas.");

    Console.WriteLine("Comparator self-test: 16 checks passed.");
    return 0;
}

static void WriteRgbaPixel(string path, ushort red)
{
    using var image = new MagickImage(new MagickColor(red, (ushort)12000, (ushort)14000), 1, 1);
    image.Write(path, new PngWriteDefines
    {
        BitDepth = 16,
        ColorType = ColorType.TrueColorAlpha
    });
}

static void WriteGrayPixel(string path, ushort gray, uint width = 1, uint height = 1)
{
    using var image = new MagickImage(MagickColors.Black, width, height);
    image.ColorSpace = ColorSpace.Gray;
    var samples = new ushort[checked((int)(width * height))];
    Array.Fill(samples, gray);
    image.ImportPixels(samples, new PixelImportSettings(width, height, StorageType.Quantum, "I"));
    image.Write(path, new PngWriteDefines
    {
        BitDepth = 16,
        ColorType = ColorType.Grayscale
    });
}
