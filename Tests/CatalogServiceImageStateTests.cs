using HappyPhoton.Models;
using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class CatalogServiceImageStateTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("image-state");

    [Fact]
    public async Task LoadImageStatesAsync_ReturnsSavedStateForRequestedPaths()
    {
        using var service = await _fx.CreateCatalogAsync();

        var firstPath = _fx.Path("first.jpg");
        var secondPath = _fx.Path("second.jpg");
        var firstId = await service.GetOrCreateImageAsync(firstPath);
        var secondId = await service.GetOrCreateImageAsync(secondPath);

        await service.SaveEditSettingsAsync(firstId, new EditSettings
        {
            Exposure = 1.25,
            Contrast = 20
        });
        await service.SaveFlagStateAsync(firstId, ImageFlag.Picked);
        await service.SaveRatingAsync(firstId, 4);
        await service.SaveColorLabelAsync([firstId], ColorLabel.Blue);

        var states = await service.LoadImageStatesAsync(new[]
        {
            firstPath,
            secondPath,
            _fx.Path("missing.jpg")
        });

        Assert.Equal(2, states.Count);
        Assert.Equal(firstId, states[firstPath].Single().CatalogId);
        Assert.Equal(1.25, states[firstPath].Single().EditSettings.Exposure);
        Assert.Equal(20, states[firstPath].Single().EditSettings.Contrast);
        Assert.Equal(ImageFlag.Picked, states[firstPath].Single().Flag);
        Assert.Equal(4, states[firstPath].Single().Rating);
        Assert.Equal(ColorLabel.Blue, states[firstPath].Single().ColorLabel);
        Assert.Equal(secondId, states[secondPath].Single().CatalogId);
        Assert.Equal(
            WbMode.AsShot,
            states[secondPath].Single().EditSettings.Wb.Mode);
        Assert.Equal(
            EditSettings.CurrentVersion,
            states[secondPath].Single().EditSettings.Version);
    }

    [Fact]
    public async Task LoadOrCreateImageStatesAsync_CreatesMissingRecordsAndPreservesState()
    {
        using var service = await _fx.CreateCatalogAsync();

        var existingPath = _fx.Path("existing.jpg");
        var newPath = _fx.Path("new.jpg");
        var existingId = await service.GetOrCreateImageAsync(existingPath);
        await service.SaveRatingAsync(existingId, 5);

        var states = await service.LoadOrCreateImageStatesAsync(new[] { existingPath, newPath });

        Assert.Equal(2, states.Count);
        Assert.Equal(existingId, states[existingPath].Single().CatalogId);
        Assert.Equal(5, states[existingPath].Single().Rating);
        Assert.True(states[newPath].Single().CatalogId > 0);
        Assert.Equal(WbMode.AsShot, states[newPath].Single().EditSettings.Wb.Mode);
        Assert.Equal(
            EditSettings.CurrentVersion,
            states[newPath].Single().EditSettings.Version);
    }

    [Fact]
    public async Task LoadOrCreateImageStatesAsync_HandlesMultipleBatchesAndDuplicatePaths()
    {
        using var service = await _fx.CreateCatalogAsync();

        var paths = Enumerable.Range(0, 350)
            .Select(index => _fx.Path($"image-{index}.jpg"))
            .ToArray();
        var requestedPaths = paths.Concat(new[] { paths[0], paths[349] }).ToArray();

        var states = await service.LoadOrCreateImageStatesAsync(requestedPaths);

        Assert.Equal(paths.Length, states.Count);
        Assert.Equal(paths.Length, states.Values.SelectMany(versions => versions)
            .Select(state => state.CatalogId).Distinct().Count());
    }

    [Fact]
    public async Task CatalogPathLookups_PreserveStateAcrossPathCasingChanges()
    {
        using var service = await _fx.CreateCatalogAsync();

        var originalPath = _fx.Path("IMAGE.JPG");
        var changedCasePath = _fx.Path("image.jpg");
        var originalId = await service.GetOrCreateImageAsync(originalPath);
        await service.SaveRatingAsync(originalId, 3);

        var states = await service.LoadOrCreateImageStatesAsync(new[] { changedCasePath });
        var lookupId = await service.GetOrCreateImageAsync(changedCasePath);

        Assert.Single(states);
        Assert.Equal(originalId, states[changedCasePath].Single().CatalogId);
        Assert.Equal(3, states[changedCasePath].Single().Rating);
        Assert.Equal(originalId, lookupId);
    }

    [Fact]
    public async Task InitializeAsync_ClearsTemporaryThumbnailAssets()
    {
        var temporaryAssets = Path.Combine(_fx.Root, "assets", "tmp");
        Directory.CreateDirectory(temporaryAssets);
        File.WriteAllText(Path.Combine(temporaryAssets, "orphan.jpg"), "orphan");
        using var service = _fx.CreateCatalog();

        await service.InitializeAsync();

        Assert.True(Directory.Exists(temporaryAssets));
        Assert.Empty(Directory.GetFiles(temporaryAssets));
    }

    public void Dispose() => _fx.Dispose();
}
