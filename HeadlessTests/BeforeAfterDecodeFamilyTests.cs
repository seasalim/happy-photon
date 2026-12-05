using Avalonia.Headless.XUnit;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using ImageMagick;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class BeforeAfterDecodeFamilyTests : IDisposable
{
    private readonly TemporaryDirectory _root = new();

    [AvaloniaFact]
    public async Task BeforeAfterKeepsDecodeFamilyAndDoesNotQueueReplacementRefresh()
    {
        using var catalog = new CatalogService(_root.Path);
        await catalog.InitializeAsync();
        var loader = new SolidBaseLoader(MagickColors.Gray, 64, 48, previewOnly: true);
        await using var vm = new MainWindowViewModel(
            catalog,
            loader,
            _ => Task.CompletedTask,
            new TestSourceAvailabilityService(SourceAvailability.AvailableLocally))
        {
            IsDevelopMode = true
        };
        vm.SelectedImage = new ImageFile(Path.Combine(_root.Path, "original.png"))
        {
            EditSettings = new EditSettings
            {
                Exposure = 1,
                HlReconstruction = HlReconstructionMode.Blend
            },
            HasEdits = true
        };

        await TestWaits.UntilAsync(() => vm.PreviewImage != null);
        await vm.ToggleBeforeAfterCommand.ExecuteAsync(null);

        Assert.True(vm.IsShowingOriginal);
        Assert.Equal(1, loader.LoadCount);
    }

    public void Dispose() => _root.Dispose();
}
