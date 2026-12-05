using HappyPhoton.LibRaw.Interop;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;

namespace HappyPhoton.Tests;

internal sealed class CatalogVmFixture : IDisposable
{
    private readonly TemporaryDirectory _root;

    public CatalogVmFixture(string prefix = "vm")
    {
        _root = new TemporaryDirectory(prefix);
    }

    public string Root => _root.Path;

    public string Path(string name) => System.IO.Path.Combine(Root, name);

    public CatalogService CreateCatalog(string? subdirectory = null) =>
        new(subdirectory == null ? Root : Path(subdirectory));

    public async Task<CatalogService> CreateCatalogAsync(
        string? subdirectory = null)
    {
        var catalog = CreateCatalog(subdirectory);
        await catalog.InitializeAsync();
        return catalog;
    }

    public Task<CatalogService> CreateUniqueCatalogAsync() =>
        CreateCatalogAsync(Guid.NewGuid().ToString("N"));

    // A catalog row for a file under the root, with its edit document saved.
    public async Task<ImageFile> CreateImageAsync(
        CatalogService catalog,
        string name,
        EditSettings? settings = null)
    {
        var image = new ImageFile(Path(name));
        if (settings != null) image.EditSettings = settings;

        image.CatalogId = await catalog.GetOrCreateImageAsync(image.FilePath);
        await catalog.SaveEditSettingsAsync(image.CatalogId, image.EditSettings);

        return image;
    }

    public MainWindowViewModel CreateViewModel(
        CatalogService catalog,
        IBaseImageLoader? baseLoader = null,
        Func<ImageFile, Task>? loadMetadataAsync = null,
        ISourceAvailabilityService? availabilityService = null,
        Action<Action>? postSelection = null,
        LibRawRuntimeHealth? rawRuntimeHealth = null,
        TimeProvider? timeProvider = null,
        IFileOperationService? fileOperationService = null,
        Func<long, Task<bool>>? deleteCatalogVersionAsync = null) =>
        new(
            catalog,
            baseLoader,
            loadMetadataAsync,
            availabilityService,
            postSelection,
            rawRuntimeHealth: rawRuntimeHealth,
            timeProvider: timeProvider,
            fileOperationService: fileOperationService,
            deleteCatalogVersionAsync: deleteCatalogVersionAsync);

    // A view model that never loads metadata: the usual test default.
    public MainWindowViewModel CreateQuietViewModel(
        CatalogService catalog,
        IBaseImageLoader? baseLoader = null,
        ISourceAvailabilityService? availabilityService = null) =>
        CreateViewModel(
            catalog,
            baseLoader,
            _ => Task.CompletedTask,
            availabilityService);

    // Develop mode over a null loader, with every original available locally.
    public MainWindowViewModel CreateDevelopViewModel(
        CatalogService catalog,
        IBaseImageLoader? baseLoader = null)
    {
        var vm = CreateQuietViewModel(
            catalog,
            baseLoader ?? new NullBaseLoader(),
            new TestSourceAvailabilityService(SourceAvailability.AvailableLocally));
        vm.IsDevelopMode = true;

        return vm;
    }

    public void Dispose() => _root.Dispose();
}
