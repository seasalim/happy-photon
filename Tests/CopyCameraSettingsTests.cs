using System.Globalization;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class CopyCameraSettingsTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("copy-camera-settings");

    [Theory]
    [InlineData(85.0, 1.8, "1/500", 200, 0.3, "85mm · f/1.8 · 1/500s · ISO 200 · +0.3 EV")]
    [InlineData(null, 1.8, "1/500", 200, 0.3, "f/1.8 · 1/500s · ISO 200 · +0.3 EV")]
    [InlineData(85.0, null, "1/500", 200, 0.3, "85mm · 1/500s · ISO 200 · +0.3 EV")]
    [InlineData(85.0, 1.8, null, 200, 0.3, "85mm · f/1.8 · ISO 200 · +0.3 EV")]
    [InlineData(85.0, 1.8, "1/500", null, 0.3, "85mm · f/1.8 · 1/500s · +0.3 EV")]
    [InlineData(85.0, 1.8, "1/500", 200, null, "85mm · f/1.8 · 1/500s · ISO 200")]
    [InlineData(35.0, 4.0, "1/125", 800, 0.04, "35mm · f/4.0 · 1/125s · ISO 800")]
    [InlineData(35.0, 4.0, "1/125", 800, -0.04, "35mm · f/4.0 · 1/125s · ISO 800")]
    [InlineData(50.0, 2.8, "1/1000", 100, -0.7, "50mm · f/2.8 · 1/1000s · ISO 100 · -0.7 EV")]
    [InlineData(4.3, 1.6, "1/60", 64, 0.0, "4mm · f/1.6 · 1/60s · ISO 64")]
    public async Task CopiesThePanesExposurePartsJoinedByMiddleDots(
        double? focalLength,
        double? fNumber,
        string? exposureTime,
        int? iso,
        double? exposureBias,
        string expected)
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog);
        var image = new ImageFile(_fx.Path("photo.nef"));
        image.ApplyMetadata(new ImageMetadata
        {
            CameraMake = "Nikon",
            CameraModel = "Z 6II",
            LensModel = "NIKKOR Z 85mm f/1.8 S",
            FocalLength = focalLength,
            FNumber = fNumber,
            ExposureTime = exposureTime,
            Iso = iso,
            ExposureBias = exposureBias,
            MeteringMode = 3,
            FlashValue = 1
        });
        vm.SelectedImage = image;
        var copied = CaptureClipboard(vm);
        var previous = CultureInfo.CurrentCulture;

        try
        {
            // The pane formats in the current culture; these literals use a decimal point.
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            await vm.CopyCameraSettingsCommand.ExecuteAsync(null);

            Assert.Equal(expected, Assert.Single(copied));

            // The pane's own line, with its two-space separators, carries the same parts.
            Assert.Equal(image.ExposureDisplay!.Replace("  ", " · "), copied[0]);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        Assert.Null(vm.ClipboardFailureStatus);
        Assert.Null(vm.StatusMessage);
    }

    [Fact]
    public async Task CopiesNothingWhileThePaneShowsNoExposureLine()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog);
        var copied = CaptureClipboard(vm);
        var noParts = new ImageFile(_fx.Path("scan.tif"));
        noParts.ApplyMetadata(new ImageMetadata
        {
            FileSize = 2_048,
            PixelWidth = 6000,
            PixelHeight = 4000,
            CameraMake = "Epson"
        });

        // Exposure fields set before details have loaded: the pane shows no line yet.
        var notLoaded = new ImageFile(_fx.Path("loading.nef")) { FocalLength = 85, Iso = 200 };

        foreach (var image in new ImageFile?[] { null, noParts, notLoaded })
        {
            vm.SelectedImage = image;
            await vm.CopyCameraSettingsCommand.ExecuteAsync(null);
        }

        Assert.Empty(copied);
        Assert.Null(vm.ClipboardFailureStatus);
    }

    [Fact]
    public async Task CopyingReadsNoFileAndLoadsNoMetadata()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        var metadataLoads = 0;
        await using var vm = _fx.CreateViewModel(
            catalog,
            new NullBaseLoader(),
            _ =>
            {
                Interlocked.Increment(ref metadataLoads);

                return Task.CompletedTask;
            },
            availability);
        var online = new ImageFile(_fx.Path("online-only.dng"));
        online.ApplyMetadata(new ImageMetadata { FocalLength = 23, FNumber = 2, Iso = 400 });
        var reads = 0;
        online.MetadataReadObserved = _ => Interlocked.Increment(ref reads);
        vm.Browse.SetImages([online]);
        vm.SelectedImage = online;
        Assert.True(online.SourceRequiresHydration);
        var copied = CaptureClipboard(vm);
        var (checks, loads, readsBefore) = (availability.CallCount, metadataLoads, reads);

        await vm.CopyCameraSettingsCommand.ExecuteAsync(null);

        Assert.Equal(online.CameraSettingsText, Assert.Single(copied));
        Assert.Equal(checks, availability.CallCount);
        Assert.Equal(loads, metadataLoads);
        Assert.Equal(0, metadataLoads);
        Assert.Equal(readsBefore, reads);
        Assert.True(online.SourceRequiresHydration);
        Assert.False(File.Exists(online.FilePath));
    }

    private static List<string> CaptureClipboard(MainWindowViewModel vm)
    {
        var copied = new List<string>();
        vm.CopyToClipboardAsync = text =>
        {
            copied.Add(text);

            return Task.CompletedTask;
        };

        return copied;
    }

    public void Dispose() => _fx.Dispose();
}
