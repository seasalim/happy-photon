using System.Diagnostics;
using System.Text.Json;
using HappyPhoton.LibRaw.Interop;
using HappyPhoton.Models;
using HappyPhoton.Services;
using ImageMagick;
using ImageMagick.Formats;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class LibRawBaselineTests
{
    private const uint XTransFilterPattern = 9u;

    [Fact]
    public void CaptureLibRawDecodeBaseline()
    {
        var destination = Environment.GetEnvironmentVariable("HAPPY_PHOTON_LIBRAW_G1_OUT");
        Assert.SkipWhen(
            string.IsNullOrWhiteSpace(destination),
            "Set HAPPY_PHOTON_LIBRAW_G1_OUT to capture LibRaw decode baselines.");

        var root = Path.GetFullPath(destination!);
        Assert.False(
            Directory.Exists(root),
            "LibRaw baseline output must be a new directory; baselines are never overwritten.");

        var mode = (Environment.GetEnvironmentVariable("HAPPY_PHOTON_LIBRAW_G1_MODE") ?? "all")
            .Trim()
            .ToLowerInvariant();
        var ompThreads = Environment.GetEnvironmentVariable("OMP_NUM_THREADS");
        var dotnetProcessorCount = Environment.GetEnvironmentVariable("DOTNET_PROCESSOR_COUNT");
        var skipPng = Environment.GetEnvironmentVariable("HAPPY_PHOTON_LIBRAW_G1_SKIP_PNG") == "1";

        ValidateThreadingContract(mode, ompThreads, dotnetProcessorCount);

        var health = LibRawNativeSupport.Health;
        Assert.True(health.IsHealthy, $"LibRaw runtime was rejected: {health.DiagnosticText}");

        var fixturesDirectory = ResolveFixturesDirectory();
        var manifest = CompatibilityFixtureManifest.Load(Path.Combine(
            GoldenTestPaths.RepositoryRoot, "Tests", "compatibility-fixtures.json"));
        var jobs = SelectJobs(mode, manifest.SelectedFixtures, fixturesDirectory);
        Assert.NotEmpty(jobs);

        Directory.CreateDirectory(root);
        var outputs = new List<OutputEntry>();
        var errors = new List<string>();

        foreach (var job in jobs)
        {
            try
            {
                GoldenTestPaths.RequireReadableFixture(job.Path);
                job.FixtureEntry.VerifyFile(job.Path);
                var entry = DecodeAndWrite(job, root, skipPng);
                outputs.Add(entry);
            }
            catch (Exception exception)
            {
                errors.Add($"{job.Fixture} ({job.Mode}): {exception.Message}");
            }
        }

        var outputManifest = new
        {
            SchemaVersion = 1,
            Mode = mode,
            LibRawVersion = health.Observations.LibRawVersion,
            LibRawVersionNumber = health.Observations.LibRawVersionNumber,
            OmpNumThreads = ompThreads,
            DotnetProcessorCount = dotnetProcessorCount,
            EffectiveProcessorCount = Environment.ProcessorCount,
            FixturesDirectory = fixturesDirectory,
            SkipPng = skipPng,
            Outputs = outputs,
            Errors = errors
        };

        File.WriteAllText(
            Path.Combine(root, "manifest.json"),
            JsonSerializer.Serialize(outputManifest, new JsonSerializerOptions { WriteIndented = true }));

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }

    private static void ValidateThreadingContract(
        string mode,
        string? ompThreads,
        string? dotnetProcessorCount)
    {
        if (mode is not ("g1a" or "g1b" or "g3" or "all"))
        {
            throw new InvalidOperationException(
                $"Unsupported HAPPY_PHOTON_LIBRAW_G1_MODE '{mode}'. Expected g1a, g1b, g3, or all.");
        }

        if (mode == "g1b")
        {
            Assert.Equal("1", ompThreads);
        }

        if (mode == "g3")
        {
            // The resolver fills an unset OMP_NUM_THREADS with the production default in-process.
            var productionThreads = NativeLibraryResolver.GetDefaultOpenMpThreadCount(Environment.ProcessorCount)
                .ToString(System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(
                string.IsNullOrWhiteSpace(ompThreads) || ompThreads == productionThreads,
                $"G3 requires production OpenMP threading ({productionThreads}); observed '{ompThreads}'.");
            Assert.True(
                string.IsNullOrWhiteSpace(dotnetProcessorCount),
                $"G3 requires DOTNET_PROCESSOR_COUNT to be unset (use Tests/LibRawG3.runsettings or HAPPY_PHOTON_FULL_CPU=1); observed '{dotnetProcessorCount}'.");
        }
    }

    private static string ResolveFixturesDirectory()
    {
        var configured = Environment.GetEnvironmentVariable("HAPPY_PHOTON_COMPAT_FIXTURES_DIR");
        if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);

        return Path.Combine(GoldenTestPaths.RepositoryRoot, "artifacts", "compatibility-fixtures");
    }

    private static List<DecodeJob> SelectJobs(
        string mode,
        IReadOnlyList<CompatibilityFixture> selectedFixtures,
        string fixturesDirectory)
    {
        var supportedRaws = selectedFixtures
            .Where(fixture =>
                fixture.Expected?.Overall == "supported" &&
                new ImageFile(fixture.FileName).IsRaw)
            .ToArray();
        var jobs = new List<DecodeJob>();

        foreach (var fixture in supportedRaws)
        {
            var isXTrans = IsXTrans(fixture);
            var path = Path.Combine(fixturesDirectory, fixture.FileName);

            switch (mode)
            {
                case "g1a":
                    if (!isXTrans) jobs.Add(new DecodeJob(fixture, path, "full", HalfSize: false));
                    break;

                case "g1b":
                    if (isXTrans)
                    {
                        jobs.Add(new DecodeJob(fixture, path, "full", HalfSize: false));
                        jobs.Add(new DecodeJob(fixture, path, "half", HalfSize: true));
                    }

                    break;

                case "g3":
                    jobs.Add(new DecodeJob(fixture, path, "full", HalfSize: false));
                    break;

                case "all":
                    jobs.Add(new DecodeJob(fixture, path, "full", HalfSize: false));
                    if (isXTrans) jobs.Add(new DecodeJob(fixture, path, "half", HalfSize: true));
                    break;
            }
        }

        return jobs;
    }

    private static bool IsXTrans(CompatibilityFixture fixture)
    {
        var sensor = fixture.Expected?.Sensor ?? fixture.Expected?.CameraFacts?.Sensor;

        return sensor?.Filters == XTransFilterPattern;
    }

    private static OutputEntry DecodeAndWrite(DecodeJob job, string outputDirectory, bool skipPng)
    {
        var stopwatch = Stopwatch.StartNew();
        using var context = LibRawContext.Open(job.Path, CancellationToken.None);
        var sensorIdentity = context.GetSensorIdentity(CancellationToken.None);
        var isMonochrome = RawBaseLoader.IsMonochromeSensor(sensorIdentity);
        context.Unpack(CancellationToken.None);
        var configuration = RawBaseLoader.ConfigureOutput(
            BaseDecodeSettings.Default,
            preview: job.HalfSize,
            isMonochrome: isMonochrome);
        context.ConfigureOutput(configuration, CancellationToken.None);
        context.Process(CancellationToken.None);
        using var processed = context.MakeProcessedImage(CancellationToken.None);
        stopwatch.Stop();

        var description = processed.Description;
        if (description.BitsPerSample != 16 ||
            !RawBaseLoader.HasExpectedProcessedLayout(isMonochrome, description.Channels) ||
            description.Width == 0 ||
            description.Height == 0)
        {
            throw new InvalidDataException(
                $"Unexpected processed image layout: {description.Width}x{description.Height}, " +
                $"bits={description.BitsPerSample}, channels={description.Channels}, mono={isMonochrome}.");
        }

        var fileName = $"{job.Fixture}__{job.Mode}.png";

        if (!skipPng)
        {
            WriteNativePng(
                processed.AsSpan(),
                description.Width,
                description.Height,
                description.Channels,
                Path.Combine(outputDirectory, fileName));
        }

        return new OutputEntry(
            fileName,
            "decode",
            16,
            job.Fixture,
            job.Mode,
            description.Width,
            description.Height,
            description.Channels,
            Math.Round(stopwatch.Elapsed.TotalMilliseconds, 3));
    }

    private static void WriteNativePng(
        ReadOnlySpan<byte> pixels,
        uint width,
        uint height,
        uint channels,
        string outputPath)
    {
        using var image = new MagickImage(MagickColors.Black, width, height);

        if (channels == 1)
        {
            image.ColorSpace = ColorSpace.Gray;
            image.ImportPixels(
                pixels,
                new PixelImportSettings(width, height, StorageType.Short, "I"));
            image.Write(outputPath, new PngWriteDefines
            {
                BitDepth = 16,
                ColorType = ColorType.Grayscale,
                CompressionLevel = 1
            });

            return;
        }

        if (channels == 3)
        {
            image.ColorSpace = ColorSpace.RGB;
            image.ImportPixels(
                pixels,
                new PixelImportSettings(width, height, StorageType.Short, PixelMapping.RGB));
            image.Write(outputPath, new PngWriteDefines
            {
                BitDepth = 16,
                ColorType = ColorType.TrueColor,
                CompressionLevel = 1
            });

            return;
        }

        throw new InvalidDataException($"Unsupported processed channel count: {channels}.");
    }

    private sealed record DecodeJob(
        CompatibilityFixture FixtureEntry,
        string Path,
        string Mode,
        bool HalfSize)
    {
        public string Fixture => FixtureEntry.Slug!;
    }

    private sealed record OutputEntry(
        string File,
        string Kind,
        int NativeDepth,
        string Fixture,
        string Mode,
        uint Width,
        uint Height,
        uint Channels,
        double DecodeMs);
}
