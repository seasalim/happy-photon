using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// POLISH-WP2 captures: the browse-grid-rest scene with filters set, so Clear all shows.
public sealed class BrowseClearAllShowcaseTests
{
    [AvaloniaTheory]
    [InlineData("browse-clear-all-dark", false)]
    [InlineData("browse-clear-all-gray", true)]
    public async Task PickedAndThreeStars_RendersShowcase(string scene, bool gray)
    {
        await CaptureAsync(
            scene,
            new PixelSize(1200, 700),
            gray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark,
            browse =>
            {
                browse.FlagFilter = FlagFilter.Picked;
                browse.MinimumRating = 3;
            },
            "11 of 60 photos");
    }

    [AvaloniaFact]
    public async Task LabelFilterInNarrowWindow_RendersShowcase()
    {
        await CaptureAsync(
            "browse-clear-all-narrow",
            new PixelSize(1000, 700),
            ThemeVariant.Dark,
            browse => browse.ColorLabelFilter = ColorLabelFilter.Red,
            "10 of 60 photos",
            narrow: true);
    }

    private static async Task CaptureAsync(
        string scene, PixelSize size, ThemeVariant theme, Action<BrowseImageState> filter,
        string countText, bool narrow = false)
    {
        using var root = new TemporaryDirectory();
        using var catalog = new CatalogService(Path.Combine(root.Path, "catalog"));
        await catalog.InitializeAsync();
        await using var viewModel = new MainWindowViewModel(
            catalog,
            new NullBaseLoader(),
            _ => Task.CompletedTask);
        viewModel.Browse.SetImages(Enumerable.Range(0, 60).Select(Tile).ToArray());
        viewModel.ShowWorkspaceReady(
            MainWindowViewModel.CurrentFirstRunExperienceVersion);
        filter(viewModel.Browse);
        var window = new MainWindow();
        using var windowScope = TestUiScope.ForMainWindow(window, viewModel, show: false);

        try
        {
            ShowcaseTestHelper.Capture(
                scene,
                windowScope,
                size,
                theme,
                staged =>
                {
                    var browse = staged.FindControl<BrowseGridView>("BrowseGridView")!;
                    var strip = browse.FindControl<ScrollViewer>("FilterScrollViewer")!;
                    Assert.True(browse.FindControl<Button>("ClearAllFiltersButton")!.IsEffectivelyVisible);
                    Assert.Equal(countText, viewModel.Browse.PhotoCountText);
                    Assert.Equal(0, strip.Offset.X);
                    if (narrow) Assert.True(browse.FindControl<Border>("FilterRightFade")!.IsVisible);
                });
        }
        finally
        {
            windowScope.Dispose();
        }
    }

    // Every fifth tile is picked, rated three or more except the last; every sixth from
    // the second carries a red label.
    private static ImageFile Tile(int index) => new($"browse-grid-{index:D2}.jpg")
    {
        Flag = index % 5 == 0 ? ImageFlag.Picked : ImageFlag.Unflagged,
        Rating = index % 5 == 0 ? index == 55 ? 2 : 3 + index % 3 : index % 3,
        ColorLabel = index % 6 == 1 ? ColorLabel.Red : ColorLabel.None
    };
}
