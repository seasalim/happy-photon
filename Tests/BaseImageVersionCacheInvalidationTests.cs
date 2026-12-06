using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using HappyPhoton.Models;
using HappyPhoton.Services;
using ImageMagick;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class BaseImageVersionCacheInvalidationTests
{
    [AvaloniaFact]
    public async Task PreviousBaseImageVersionCachesAreStaleInDevelopRejectedInBrowseAndRewrittenAfterRender()
    {
        using var fx = new CatalogVmFixture("base-version-cache");
        var rawPath = fx.Path("canon-eos-350d.cr2");
        File.Copy(GoldenTestPaths.Asset("canon-eos-350d.cr2"), rawPath);
        File.SetLastWriteTimeUtc(rawPath, DateTime.UtcNow.AddMinutes(-2));
        var sourceWriteTime = File.GetLastWriteTimeUtc(rawPath);

        using var catalog = await fx.CreateCatalogAsync("catalog");
        var image = new ImageFile(rawPath)
        {
            EditSettings = new EditSettings { Exposure = 0.5 }
        };
        await image.EnsureCatalogIdAsync(catalog);

        var previousHash = RenderSettingsHash.Compute(
            image.EditSettings,
            RenderPipeline.Version,
            BaseImage.Version - 1);
        var currentHash = RenderSettingsHash.Compute(image.EditSettings);
        Assert.NotEqual(previousHash, currentHash);

        await SeedPreviousVersionCachesAsync(
            catalog,
            image,
            previousHash,
            sourceWriteTime);

        await using (var seedPreviewReader = new PreviewCacheService(catalog))
        {
            Assert.True(PreviewCacheMetadata.TryRead(
                seedPreviewReader.GetMetadataPath(image),
                out var seededPreviewMetadata));
            Assert.Equal(previousHash, seededPreviewMetadata.SettingsHash);
        }

        await using (var seedThumbnailReader = new RenderedThumbnailCacheService(catalog))
        {
            using var seededThumbnail = seedThumbnailReader.LoadMatching(
                image,
                previousHash);
            Assert.NotNull(seededThumbnail);
            Assert.True(IsRed(seededThumbnail));
        }

        var loader = new CountingBlueRawLoader();
        var vm = fx.CreateQuietViewModel(
            catalog,
            loader,
            new TestSourceAvailabilityService(SourceAvailability.AvailableLocally));
        var releaseRender = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            using var browseResult = await vm.ImageService.LoadThumbnailAsync(
                image,
                CancellationToken.None);
            await TestWaits.UntilAsync(() =>
                vm.ImageService.CacheWriteActivityCount == 0);
            using var uneditedResult =
                await vm.ImageService.Thumbnails.LoadUneditedThumbnailAsync(
                    image,
                    CancellationToken.None);
            using var warmBrowseResult = await vm.ImageService.LoadThumbnailAsync(
                image,
                CancellationToken.None);

            Assert.Equal(ThumbnailLoadStatus.Loaded, browseResult.Status);
            Assert.NotNull(browseResult.Bitmap);
            Assert.NotNull(uneditedResult.Bitmap);
            Assert.NotNull(warmBrowseResult.Bitmap);
            Assert.True(MeanAbsoluteDifference(
                browseResult.Bitmap!,
                uneditedResult.Bitmap!) < 5);
            Assert.Equal(
                BitmapConversionService.CopyBgraPixels(uneditedResult.Bitmap!),
                BitmapConversionService.CopyBgraPixels(warmBrowseResult.Bitmap!));
            Assert.False(IsRed(browseResult.Bitmap));
            Assert.Equal(0, loader.PreviewLoadCalls);
            Assert.Equal(0, loader.FullLoadCalls);

            vm.ImageService.Previews.RenderGateAsync = () => releaseRender.Task;
            vm.IsDevelopMode = true;
            vm.SelectedImage = image;

            await TestWaits.UntilAsync(() => IsRed(vm.PreviewImage));
            Assert.Null(vm.Histogram);
            Assert.Null(vm.DisplayClippingStats);
            Assert.Null(await vm.ImageService.Previews.TryPromoteRenderedThumbnailAsync(
                image,
                image.EditSettings));

            releaseRender.TrySetResult();

            await TestWaits.UntilAsync(() =>
                IsBlue(vm.PreviewImage) && vm.Histogram != null);
            Assert.Equal(1, loader.PreviewLoadCalls);
            Assert.Equal(0, loader.FullLoadCalls);

            await TestWaits.UntilAsync(() =>
                vm.ImageService.Previews.RenderedThumbnailTaskCount == 0);
            vm.ImageService.Previews.ClearPreviewCache();
            await TestWaits.UntilAsync(() =>
                vm.ImageService.Previews.RenderedThumbnailTaskCount == 0 &&
                vm.ImageService.CacheWriteActivityCount == 0);
        }
        finally
        {
            releaseRender.TrySetResult();
            await vm.DisposeAsync();
        }

        await using var previewReader = new PreviewCacheService(catalog);
        Assert.True(PreviewCacheMetadata.TryRead(
            previewReader.GetMetadataPath(image),
            out var previewMetadata));
        Assert.Equal(currentHash, previewMetadata.SettingsHash);

        using var rewrittenPreview = previewReader.LoadRenderedPreview(image);
        Assert.NotNull(rewrittenPreview);
        Assert.Equal(currentHash, rewrittenPreview!.SettingsHash);

        await using var thumbnailReader = new RenderedThumbnailCacheService(catalog);
        var thumbnailPath = catalog.GetRenderedThumbnailPath(image.CatalogId);
        Assert.True(RenderedThumbnailMetadata.TryRead(
            Path.ChangeExtension(thumbnailPath, ".meta"),
            thumbnailPath,
            out var thumbnailMetadata));
        Assert.Equal(currentHash, thumbnailMetadata.SettingsHash);
        Assert.Null(thumbnailReader.LoadMatching(image, previousHash));

        using var rewrittenThumbnail = thumbnailReader.LoadMatching(image, currentHash);
        Assert.NotNull(rewrittenThumbnail);
        Assert.True(IsBlue(rewrittenThumbnail));
    }

    private static async Task SeedPreviousVersionCachesAsync(
        CatalogService catalog,
        ImageFile image,
        string previousHash,
        DateTime sourceWriteTime)
    {
        var previewCache = new PreviewCacheService(
            catalog,
            8,
            Task.CompletedTask,
            TestWaits.Condition);
        using (var seededPreview = new MagickImage(MagickColors.Red, 160, 120))
        {
            var saved = previewCache.QueueSaveToCache(
                image,
                seededPreview,
                previousHash,
                default);
            Assert.True(await saved.WaitAsync(TestWaits.Condition));
        }

        await previewCache.DisposeAsync();

        var thumbnailCache = new RenderedThumbnailCacheService(
            catalog,
            8,
            Task.CompletedTask,
            TestWaits.Condition);
        using (var seededSource = new MagickImage(MagickColors.Red, 192, 128))
        using (var seededThumb = BitmapConversionService.ConvertToBitmap(seededSource)!)
        {
            thumbnailCache.QueueSaveToCache(
                image,
                seededThumb,
                previousHash,
                sourceWriteTime);
        }

        await thumbnailCache.DisposeAsync();
    }

    private static bool IsRed(Bitmap? bitmap) =>
        DominantRedMinusBlue(bitmap) > 80;

    private static bool IsBlue(Bitmap? bitmap) =>
        DominantRedMinusBlue(bitmap) < -80;

    private static double MeanAbsoluteDifference(Bitmap left, Bitmap right)
    {
        var first = BitmapConversionService.CopyBgraPixels(left);
        var second = BitmapConversionService.CopyBgraPixels(right);

        return first.Zip(second, (a, b) => Math.Abs(a - b)).Average();
    }

    private static int DominantRedMinusBlue(Bitmap? bitmap)
    {
        if (bitmap == null) return 0;

        var pixels = BitmapConversionService.CopyBgraPixels(bitmap);

        return pixels.Length >= 4 ? pixels[2] - pixels[0] : 0;
    }

    private sealed class CountingBlueRawLoader : IBaseImageLoader
    {
        private int _previewLoadCalls;
        private int _fullLoadCalls;

        public int PreviewLoadCalls => Volatile.Read(ref _previewLoadCalls);

        public int FullLoadCalls => Volatile.Read(ref _fullLoadCalls);

        public bool CanLoad(ImageFile file) => file.IsRaw;

        public BaseImageLoadOutcome LoadPreviewBaseWithOutcome(
            ImageFile file,
            BaseDecodeSettings decode,
            CancellationToken cancellationToken) =>
            BaseImageLoadOutcome.Loaded(LoadPreviewBase(
                file,
                decode,
                cancellationToken)!);

        public BaseImage? LoadPreviewBase(
            ImageFile file,
            BaseDecodeSettings decode,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _previewLoadCalls);

            return new BaseImage(
                new MagickImage(MagickColors.Blue, 160, 120)
                {
                    Depth = 16,
                    ColorSpace = ColorSpace.RGB
                },
                new BaseImageInfo(
                    BaseSourceKind.RawLibRaw,
                    IsRawSource: true,
                    decode,
                    CamMul: null,
                    CamToSrgb: null,
                    AsShotKelvin: 5500,
                    AsShotTint: 0,
                    HadIccProfile: false,
                    IccDescription: null,
                    ExifOrientationApplied: 1,
                    FullWidth: 160,
                    FullHeight: 120));
        }

        public BaseImage? LoadFullBase(
            ImageFile file,
            BaseDecodeSettings decode,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _fullLoadCalls);

            throw new NotSupportedException();
        }
    }
}
