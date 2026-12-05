using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class ThumbnailResidentStateTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("thumbnail-resident");

    [WindowsFact]
    public async Task ResidentBitmap_RecordsUpgradeDeferralWithoutCloudState()
    {
        using var catalog = await _fx.CreateCatalogAsync("upgrade-vm");
        await using var viewModel = _fx.CreateViewModel(catalog);
        var image = new ImageFile("resident.jpg")
        {
            Thumbnail = CreateBitmap()
        };
        viewModel.Browse.SetImages([image]);
        var request = ThumbnailSizeRequest.For(BrowseThumbnailSize.Large);
        using var result = ThumbnailLoadResult.Deferred(request);

        viewModel.ApplyThumbnailLoadResult(image, result);

        Assert.Equal(request, result.Request);
        Assert.Equal(512, image.ThumbnailUpgradeDeferredDimension);
        Assert.False(image.ThumbnailDeferredForHydration);
        Assert.False(image.SourceRequiresHydration);
        Assert.Equal(0, viewModel.OnlineOnlyPhotoCount);
    }

    [WindowsFact]
    public async Task ResidentBitmap_KeepsPixelsAndShowsUpgradeFailure()
    {
        using var catalog = await _fx.CreateCatalogAsync("failure-vm");
        await using var viewModel = _fx.CreateViewModel(catalog);
        var image = new ImageFile("resident.jpg")
        {
            Thumbnail = CreateBitmap()
        };
        viewModel.Browse.SetImages([image]);
        var request = ThumbnailSizeRequest.For(BrowseThumbnailSize.Large);
        using var result = ThumbnailLoadResult.Failed(request);

        viewModel.ApplyThumbnailLoadResult(image, result);

        Assert.Equal(request, result.Request);
        Assert.Equal(512, image.ThumbnailUpgradeFailedDimension);
        Assert.True(image.ThumbnailLoadFailed);
        Assert.True(image.HasVisibleLoadFailure);
        Assert.NotNull(image.Thumbnail);
    }

    [WindowsFact]
    public async Task DeferredPrefetch_DoesNotEvictLocalResidents()
    {
        using var catalog = await _fx.CreateCatalogAsync("resident-catalog");
        await using var viewModel = _fx.CreateViewModel(catalog);
        var residents = Enumerable.Range(0, 512)
            .Select(index => new ImageFile($"resident-{index}.jpg")
            {
                Thumbnail = CreateBitmap()
            })
            .ToList();
        var deferred = Enumerable.Range(0, 100)
            .Select(index => new ImageFile($"cloud-{index}.jpg")
            {
                ThumbnailDeferredForHydration = true
            })
            .ToList();
        viewModel.Browse.SetImages(residents.Concat(deferred));

        viewModel.ReserveThumbnailResidency(deferred);

        Assert.Equal(512, residents.Count(image => image.Thumbnail != null));
    }

    private static WriteableBitmap CreateBitmap() => new(
        new PixelSize(1, 1),
        new Vector(96, 96),
        PixelFormat.Bgra8888,
        AlphaFormat.Premul);

    public void Dispose() => _fx.Dispose();
}
