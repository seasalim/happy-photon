using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using ImageMagick;
using Xunit;

namespace HappyPhoton.Tests;

[Collection(AvaloniaTestCollection.Name)]
public sealed class ThumbnailHydrationTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("thumbnail-hydration");

    [WindowsFact]
    public async Task WarmCache_LoadsWithoutAvailabilityOrSourceRead()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(availability);
        context.WriteWarmCache();

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);

        Assert.Equal(ThumbnailLoadStatus.Loaded, result.Status);
        Assert.NotNull(result.Bitmap);
        Assert.Equal(0, availability.CallCount);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public async Task WarmUndersizedCacheDefersOnlyLargeQualityUpgrade()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(availability);
        context.WriteWarmCache();
        using var catalog = await _fx.CreateCatalogAsync("view-model");
        await using var viewModel = _fx.CreateViewModel(catalog);
        viewModel.Browse.SetImages([context.Image]);

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image,
            ThumbnailSizeRequest.For(BrowseThumbnailSize.Large));
        viewModel.ApplyThumbnailLoadResult(context.Image, result);
        viewModel.Browse.ReplaceThumbnail(
            context.Image,
            result.DetachBitmap());

        Assert.Equal(ThumbnailLoadStatus.Loaded, result.Status);
        Assert.True(result.BetterResultDeferredForHydration);
        Assert.False(result.SatisfiesMinimumDimension);
        Assert.Equal(512, context.Image.ThumbnailUpgradeDeferredDimension);
        Assert.False(context.Image.SourceRequiresHydration);
        Assert.False(context.Image.ShowCloudPlaceholder);
        Assert.Equal(0, viewModel.OnlineOnlyPhotoCount);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public async Task KnownCloudImageKeepsBadgeCountWhileWarmBitmapHidesPlaceholder()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(
            availability,
            SourceAvailability.RequiresHydration);
        context.WriteWarmCache();
        using var catalog = await _fx.CreateCatalogAsync("known-cloud-vm");
        await using var viewModel = _fx.CreateViewModel(catalog);
        viewModel.Browse.SetImages([context.Image]);

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image,
            ThumbnailSizeRequest.For(BrowseThumbnailSize.Large));
        viewModel.ApplyThumbnailLoadResult(context.Image, result);
        viewModel.Browse.ReplaceThumbnail(
            context.Image,
            result.DetachBitmap());

        Assert.True(context.Image.SourceRequiresHydration);
        Assert.False(context.Image.ShowCloudPlaceholder);
        Assert.Equal(1, viewModel.OnlineOnlyPhotoCount);
    }

    [WindowsFact]
    public async Task CacheMiss_DefersWithoutSourceRead()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(availability);

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);

        Assert.Equal(ThumbnailLoadStatus.DeferredForHydration, result.Status);
        Assert.Equal(
            ThumbnailSizeRequest.For(BrowseThumbnailSize.Medium),
            result.Request);
        Assert.Null(result.Bitmap);
        Assert.Equal(1, availability.CallCount);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public async Task EditedThumbnail_PreservesDeferralStatus()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(availability);
        context.Image.EditSettings = new EditSettings { Exposure = 1 };

        using var result = await context.Service.LoadThumbnailAsync(context.Image);

        Assert.Equal(ThumbnailLoadStatus.DeferredForHydration, result.Status);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public async Task UnavailableSource_FailsWithoutSourceRead()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.Unavailable);
        await using var context = await CreateContextAsync(availability);

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);

        Assert.Equal(ThumbnailLoadStatus.Failed, result.Status);
        Assert.Equal(
            ThumbnailSizeRequest.For(BrowseThumbnailSize.Medium),
            result.Request);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public async Task DeferredImage_RetriesOnceAfterBecomingLocal()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(availability);

        using var deferred = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);
        availability.Availability = SourceAvailability.AvailableLocally;
        using var loaded = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);

        Assert.Equal(
            ThumbnailLoadStatus.DeferredForHydration,
            deferred.Status);
        Assert.Equal(ThumbnailLoadStatus.Loaded, loaded.Status);
        Assert.Equal(1, context.SourceCalls);
    }

    [WindowsFact]
    public async Task LiveGate_DoesNotTrustLocalEnumerationHint()
    {
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        await using var context = await CreateContextAsync(
            availability,
            SourceAvailability.AvailableLocally);

        using var result = await context.Service.LoadUneditedThumbnailAsync(
            context.Image);

        Assert.Equal(ThumbnailLoadStatus.DeferredForHydration, result.Status);
        Assert.Equal(0, context.SourceCalls);
    }

    [WindowsFact]
    public void ViewModel_DeferralIsNotAThumbnailFailure()
    {
        WriteJpeg(_fx.Path("photo.jpg"));
        using var catalog = _fx.CreateCatalog("vm-catalog");
        Complete(catalog.InitializeAsync());
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.RequiresHydration);
        var metadataStarted = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseMetadata = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var viewModel = _fx.CreateViewModel(
            catalog,
            new NullBaseLoader(),
            loadMetadataAsync: async _ =>
            {
                metadataStarted.TrySetResult();
                await releaseMetadata.Task;
            },
            availabilityService: availability);
        var disposed = false;
        try
        {
            Complete(viewModel.LoadFolderAsync(_fx.Root));
            var image = Assert.Single(viewModel.Browse.AllImages);
            TestWaits.Until(() => image.ThumbnailDeferredForHydration);

            Assert.False(image.ThumbnailLoadFailed);
            Assert.Null(image.Thumbnail);

            PumpFor(TimeSpan.FromMilliseconds(100));
            var callsAfterDeferral = availability.CallCount;
            for (var index = 0; index < 5; index++)
            {
                viewModel.RequestThumbnailRange(0, 1);
            }
            // Settles before asserting an absence: a slow runner only widens
            // the window in which an extra availability call would show up.
            PumpFor(TimeSpan.FromMilliseconds(100));
            Assert.Equal(callsAfterDeferral, availability.CallCount);

            availability.Availability = SourceAvailability.AvailableLocally;
            viewModel.SelectedImage = null;
            viewModel.SelectedImage = image;
            TestWaits.Until(() => image.Thumbnail != null);
            TestWaits.Until(() => metadataStarted.Task.IsCompleted);
            Assert.False(image.ThumbnailDeferredForHydration);

            var disposeTask = viewModel.DisposeAsync().AsTask();
            Assert.False(disposeTask.IsCompleted);
            releaseMetadata.TrySetResult();
            Complete(disposeTask);
            disposed = true;
        }
        finally
        {
            releaseMetadata.TrySetResult();
            if (!disposed)
            {
                Complete(viewModel.DisposeAsync().AsTask());
            }
        }
    }

    [WindowsFact]
    public async Task LoadedThumbnail_ClearsStaleCloudHintAndFolderCount()
    {
        var sourcePath = _fx.Path("stale-hint.jpg");
        WriteJpeg(sourcePath);
        using var catalog = await _fx.CreateCatalogAsync("stale-catalog");
        var availability = new TestSourceAvailabilityService(
            SourceAvailability.AvailableLocally);
        var viewModel = _fx.CreateQuietViewModel(
            catalog,
            new NullBaseLoader(),
            availability);
        var image = new ImageFile(
            sourcePath,
            SourceAvailability.RequiresHydration);
        await image.EnsureCatalogIdAsync(catalog);
        await using var imageService = new ImageService(
            catalog,
            new NullBaseLoader(),
            availability,
            LibRawNativeSupport.Health);
        try
        {
            viewModel.Browse.SetImages([image]);

            Assert.True(image.ShowCloudPlaceholder);
            Assert.Equal(1, viewModel.OnlineOnlyPhotoCount);

            using var result = await imageService.LoadThumbnailAsync(
                image,
                CancellationToken.None);
            Assert.Equal(ThumbnailLoadStatus.Loaded, result.Status);
            viewModel.ApplyThumbnailLoadStatus(image, result.Status);

            Assert.False(image.SourceRequiresHydration);
            Assert.False(image.ShowCloudPlaceholder);
            Assert.Equal(0, viewModel.OnlineOnlyPhotoCount);
        }
        finally
        {
            await viewModel.DisposeAsync();
        }
    }

    [WindowsFact]
    public void AvailabilityTransitionClearsCachedPreview()
    {
        var sourcePath = _fx.Path("preview-source.jpg");
        WriteJpeg(sourcePath);
        File.SetLastWriteTimeUtc(sourcePath, DateTime.UtcNow.AddMinutes(-2));
        using var catalog = _fx.CreateCatalog("preview-catalog");
        Complete(catalog.InitializeAsync());
        var image = new ImageFile(sourcePath);
        Complete(image.EnsureCatalogIdAsync(catalog));
        var cachePath = catalog.GetPreviewPath(image.CatalogId);
        Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
        WriteJpeg(cachePath);
        File.SetLastWriteTimeUtc(cachePath, DateTime.UtcNow);
        var viewModel = _fx.CreateQuietViewModel(
            catalog,
            new NullBaseLoader(),
            new TestSourceAvailabilityService(
                SourceAvailability.RequiresHydration));
        try
        {
            viewModel.Browse.SetImages([image]);
            viewModel.IsDevelopMode = true;
            viewModel.Histogram = new HistogramData();

            viewModel.SelectedImage = image;
            TestWaits.Until(() =>
                image.SourceRequiresHydration);

            Assert.Null(viewModel.PreviewImage);
            Assert.True(image.SourceRequiresHydration);
            Assert.Equal(1, viewModel.OnlineOnlyPhotoCount);
            Assert.False(viewModel.CanEditSelectedImage);
            Assert.Null(viewModel.Histogram);

            viewModel.RotateRightCommand.Execute(null);

            Assert.Equal(0, image.EditSettings.Rotation);
        }
        finally
        {
            Complete(viewModel.DisposeAsync().AsTask());
        }
    }

    private async Task<ThumbnailContext> CreateContextAsync(
        TestSourceAvailabilityService availability,
        SourceAvailability hint = SourceAvailability.Unknown)
    {
        var sourcePath = _fx.Path($"{Guid.NewGuid():N}.jpg");
        WriteJpeg(sourcePath);
        File.SetLastWriteTimeUtc(sourcePath, DateTime.UtcNow.AddMinutes(-2));
        return await ThumbnailContext.CreateAsync(
            _fx.Path(Guid.NewGuid().ToString("N")),
            sourcePath,
            hint,
            availability);
    }

    private static WriteableBitmap CreateBitmap() => new(
        new PixelSize(1, 1),
        new Vector(96, 96),
        PixelFormat.Bgra8888,
        AlphaFormat.Premul);

    private static void WriteJpeg(string path) =>
        TestImages.WriteJpeg(path, width: 150, height: 100);

    private static void PumpFor(TimeSpan duration)
    {
        var timeout = DateTime.UtcNow + duration;
        while (DateTime.UtcNow < timeout)
        {
            Thread.Sleep(10);
        }
    }

    private static void Complete(Task task) => task.GetAwaiter().GetResult();

    private static T Complete<T>(Task<T> task) => task.GetAwaiter().GetResult();

    public void Dispose() => _fx.Dispose();

    private sealed class ThumbnailContext : IAsyncDisposable
    {
        private readonly string _sourcePath;
        private int _sourceCalls;

        private ThumbnailContext(
            CatalogService catalog,
            RenderedThumbnailCacheService renderedCache,
            ThumbnailService service,
            ImageFile image,
            string sourcePath)
        {
            Catalog = catalog;
            RenderedCache = renderedCache;
            Service = service;
            Image = image;
            _sourcePath = sourcePath;
        }

        internal CatalogService Catalog { get; }
        internal RenderedThumbnailCacheService RenderedCache { get; }
        internal ThumbnailService Service { get; }
        internal ImageFile Image { get; }
        internal int SourceCalls => Volatile.Read(ref _sourceCalls);

        internal static async Task<ThumbnailContext> CreateAsync(
            string catalogPath,
            string sourcePath,
            SourceAvailability hint,
            ISourceAvailabilityService availability)
        {
            var catalog = new CatalogService(catalogPath);
            await catalog.InitializeAsync();
            var image = new ImageFile(sourcePath, hint);
            await image.EnsureCatalogIdAsync(catalog);
            var renderedCache = new RenderedThumbnailCacheService(catalog);
            ThumbnailContext? context = null;
            var service = new ThumbnailService(
                catalog,
                new LibRawProcessingService(),
                new RenderPipeline(),
                renderedCache,
                availability,
                (_, _) =>
                {
                    Interlocked.Increment(ref context!._sourceCalls);
                    return new Bitmap(sourcePath);
                });
            context = new ThumbnailContext(
                catalog,
                renderedCache,
                service,
                image,
                sourcePath);
            return context;
        }

        internal void WriteWarmCache()
        {
            var path = Catalog.GetThumbnailPath(Image.CatalogId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(_sourcePath, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }

        public async ValueTask DisposeAsync()
        {
            await Service.DisposeAsync();
            await RenderedCache.DisposeAsync();
            Catalog.Dispose();
        }
    }
}
