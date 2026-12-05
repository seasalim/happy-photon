using HappyPhoton.Models;
using HappyPhoton.Services;
using ImageMagick;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class PreviewServiceIntegrationTests : IDisposable, IClassFixture<AvaloniaTestFixture>
{
    private readonly AvaloniaTestFixture _fixture;
    // Created on first use, after the Windows gate, as the root always was.
    private CatalogVmFixture? _fx;

    public PreviewServiceIntegrationTests(AvaloniaTestFixture fixture)
    {
        _fixture = fixture;
    }

    [WindowsFact]
    public async Task RenderedCache_WritesOnLeaveAndReportsHashMatch()
    {
        _fixture.RequireWindows();
        var first = WriteSource("first.jpg", MagickColors.Orange);
        var second = WriteSource("second.jpg", MagickColors.Blue);
        using var catalog = await Fx.CreateCatalogAsync("catalog");
        var firstFile = new ImageFile(first);
        var secondFile = new ImageFile(second);
        var settings = new EditSettings { Exposure = 0.25 };

        await using (var service = CreateService(catalog))
        {
            var (preview, _) = await service.LoadPreviewWithHistogramAsync(
                firstFile,
                settings,
                skipHistogram: true);
            Assert.False(File.Exists(catalog.GetPreviewPath(firstFile.CatalogId)));

            var (nextPreview, _) = await service.LoadPreviewWithHistogramAsync(
                secondFile,
                new EditSettings(),
                skipHistogram: true);
            preview?.Dispose();
            nextPreview?.Dispose();
        }

        await using var reader = CreateService(catalog);
        using var matching = await reader.LoadCachedPreviewAsync(
            firstFile,
            settings);
        using var stale = await reader.LoadCachedPreviewAsync(
            firstFile,
            new EditSettings { Exposure = 1.0 });

        Assert.NotNull(matching);
        Assert.True(matching!.SettingsMatch);
        Assert.Equal(
            new Avalonia.PixelSize(64, 48),
            matching.OriginalViewPixelSize);
        Assert.Equal(
            new Avalonia.PixelSize(64, 48),
            matching.OriginalImagePixelSize);
        Assert.NotNull(matching.Histogram);
        Assert.NotNull(matching.Histogram!.Waveform);
        Assert.NotNull(matching.Clipping);
        Assert.False(matching.Clipping!.IsHighAvailable);
        Assert.NotNull(stale);
        Assert.False(stale!.SettingsMatch);
        Assert.Null(stale.Histogram);
        Assert.Null(stale.Clipping);
    }

    [WindowsFact]
    public async Task PreviewPixels_ComeFromSharedRenderPipeline()
    {
        _fixture.RequireWindows();
        var path = WriteSource("shared-render.jpg", MagickColors.Orange);
        using var catalog = await Fx.CreateCatalogAsync("shared-render-catalog");
        var file = new ImageFile(path);
        var settings = new EditSettings
        {
            Exposure = 0.5,
            Contrast = 20,
            Saturation = 15
        };

        await using var service = CreateService(catalog);
        var (preview, _) = await service.LoadPreviewWithHistogramAsync(
            file,
            settings,
            skipHistogram: true);
        using var actual = preview;

        var loader = new StandardBaseLoader();
        using var baseImage = loader.LoadPreviewBase(
            file,
            BaseDecodeSettings.Default,
            CancellationToken.None);
        Assert.NotNull(baseImage);
        using var rendered = new RenderPipeline().Render(new RenderRequest(
            baseImage!,
            settings,
            RenderIntent.Preview,
            BaseImage.InteractivePreviewMaxDimension,
            new RenderOptions(false, false)));
        using var expected = BitmapConversionService.ConvertToBitmap(rendered.Image);

        Assert.NotNull(actual);
        Assert.NotNull(expected);
        Assert.Equal(
            BitmapConversionService.CopyBgraPixels(expected!),
            BitmapConversionService.CopyBgraPixels(actual!));
    }

    private string WriteSource(string name, MagickColor color) =>
        TestImages.WriteJpeg(Fx.Path(name), color, 64, 48);

    private static PreviewService CreateService(CatalogService catalog) =>
        new(
            catalog,
            new StandardBaseLoader(),
            new RenderPipeline());

    private CatalogVmFixture Fx => _fx ??= new("preview-integration");

    public void Dispose() => _fx?.Dispose();
}
