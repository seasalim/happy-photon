using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;

namespace HappyPhoton.Tests;

// The "catalog image -> Develop -> wait" steps shared by view-model and headless tests. Each step does exactly
// what the inline copies it replaces did; callers pick the waits they need.
internal static partial class DevelopScene
{
    // A catalog row for a file at any path, with its edit document (default: the image's own) saved.
    public static async Task<ImageFile> SeedAsync(CatalogService catalog, string path, EditSettings? settings = null)
    {
        var image = new ImageFile(path);
        if (settings != null) image.EditSettings = settings;
        image.CatalogId = await catalog.GetOrCreateImageAsync(path);
        await catalog.SaveEditSettingsAsync(image.CatalogId, image.EditSettings);

        return image;
    }

    // Shows one image in Browse, enters Develop on it and waits for its preview and history.
    public static async Task EnterAsync(MainWindowViewModel vm, ImageFile image)
    {
        vm.Browse.SetImages([image]);
        vm.IsDevelopMode = true;
        vm.SelectedImage = image;
        await TestWaits.UntilAsync(() => vm.PreviewImage != null && vm.IsHistoryLoaded);
    }

    // Waits out a pending preview debounce and any background preview work.
    public static async Task WaitPreviewIdleAsync(MainWindowViewModel vm)
    {
        if (vm.PendingPreviewDebounceTask is { } pending)
            await pending.WaitAsync(TestWaits.Condition);

        await TestWaits.UntilAsync(() => vm.CaptureBackgroundActivitySnapshot().PreviewCount == 0
            && !vm.IsBackgroundActivityStatusVisible);
    }
}
