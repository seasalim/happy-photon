using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class CopyFilenameTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("copy-filename");

    [Fact]
    public async Task CopiesCopyPathTargetsAsNamesInGridOrderElseTheActivePhoto()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog);
        var images = new[]
        {
            new ImageFile(_fx.Path("Été à Zürich 01.jpg")),
            new ImageFile(_fx.Path("gap.jpg")),
            new ImageFile(_fx.Path("IMG_0042.JPG")),
            new ImageFile(_fx.Path("active.nef"))
        };
        vm.Browse.SetImages(images);
        vm.SelectedImage = images[3];
        vm.Browse.ToggleSelection(images[2]);
        vm.Browse.ToggleSelection(images[0]);
        var copied = CaptureClipboard(vm);

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);
        await vm.CopyImagePathsCommand.ExecuteAsync(null);

        Assert.Equal(Lines("Été à Zürich 01.jpg", "IMG_0042.JPG"), copied[0]);
        Assert.Equal(
            copied[0].Split(Environment.NewLine),
            copied[1].Split(Environment.NewLine).Select(Path.GetFileName));

        vm.Browse.DeselectAllVisible();
        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        Assert.Equal("active.nef", copied[2]);
        Assert.Null(vm.StatusMessage);
    }

    [Fact]
    public async Task VersionsOfOneFileGiveItsNameOnceAtItsFirstPosition()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog);
        var before = new ImageFile(_fx.Path("before.jpg"));
        var primary = new ImageFile(_fx.Path("versioned.jpg")) { VersionCount = 3 };
        var second = new ImageFile(primary.FilePath) { Version = 2, VersionCount = 3 };
        var third = new ImageFile(primary.FilePath) { Version = 3, VersionCount = 3 };
        var middle = new ImageFile(_fx.Path("middle.jpg"));
        var after = new ImageFile(_fx.Path("after.jpg"));
        vm.Browse.SetImages([before, primary, middle, second, third, after]);

        foreach (var image in new[] { third, after, middle, primary, before })
        {
            vm.Browse.ToggleSelection(image);
        }

        var copied = CaptureClipboard(vm);

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);
        await vm.CopyImagePathsCommand.ExecuteAsync(null);

        Assert.Equal(Lines("before.jpg", "versioned.jpg", "middle.jpg", "after.jpg"), copied[0]);
        Assert.Equal(
            Lines(before.FilePath, primary.FilePath, middle.FilePath, primary.FilePath, after.FilePath),
            copied[1]);
    }

    [Fact]
    public async Task CapturePairsCopyTheJpegTileNameAfterPairingMovesTheSelection()
    {
        var folder = _fx.Path("pairs");
        Directory.CreateDirectory(folder);

        foreach (var name in new[] { "pair.jpg", "pair.dng", "single.dng" })
        {
            TestImages.WriteJpeg(Path.Combine(folder, name));
        }

        using var catalog = await _fx.CreateUniqueCatalogAsync();
        await using var vm = _fx.CreateViewModel(
            catalog,
            loadMetadataAsync: _ => Task.CompletedTask,
            availabilityService: new TestSourceAvailabilityService(
                SourceAvailability.AvailableLocally),
            postSelection: action => action());
        await vm.LoadFolderAsync(folder);
        var raw = vm.Browse.AllImages.Single(image => image.FileName == "pair.dng");
        var single = vm.Browse.AllImages.Single(image => image.FileName == "single.dng");
        raw.IsSelected = true;
        single.IsSelected = true;
        vm.SelectedImage = single;
        vm.RefreshSelectedCount();
        var copied = CaptureClipboard(vm);

        vm.ShowCapturePairs = true;
        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        var gridOrder = vm.Browse.VisibleImages
            .Where(image => image.IsSelected)
            .Select(image => image.FileName)
            .ToArray();
        Assert.Equal(["pair.jpg", "single.dng"], gridOrder.Order(StringComparer.Ordinal));
        Assert.Equal(string.Join(Environment.NewLine, gridOrder), Assert.Single(copied));
    }

    [Theory]
    [InlineData("compare")]
    [InlineData("fullscreen")]
    [InlineData("export")]
    public async Task CopiesNothingWhereCopyPathCopiesNothing(string mode)
    {
        using var catalog = await _fx.CreateUniqueCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog, new NullBaseLoader());
        var images = new[]
        {
            new ImageFile(_fx.Path("first.jpg")),
            new ImageFile(_fx.Path("second.jpg"))
        };
        vm.Browse.SetImages(images);
        vm.SelectedImage = images[0];

        foreach (var image in images)
        {
            vm.ToggleImageSelection(image);
        }

        switch (mode)
        {
            case "compare":
                vm.EnterCompareCommand.Execute(null);
                Assert.True(vm.IsCompareMode);
                break;

            case "fullscreen":
                vm.IsFullScreenMode = true;
                break;

            default:
                vm.WorkspaceMode = WorkspaceMode.Export;
                break;
        }

        var copied = CaptureClipboard(vm);

        await vm.CopyImagePathsCommand.ExecuteAsync(null);
        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        Assert.Empty(copied);
        Assert.Null(vm.ClipboardFailureStatus);
    }

    [Fact]
    public async Task CopyingReadsNoFileAndHydratesNoOnlineOnlyTarget()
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
        var online = new ImageFile(_fx.Path("online-only.dng")) { SourceRequiresHydration = true };
        var local = new ImageFile(_fx.Path("local.jpg"));
        var reads = 0;

        foreach (var image in new[] { online, local })
        {
            image.MetadataReadObserved = _ => Interlocked.Increment(ref reads);
        }

        vm.Browse.SetImages([online, local]);
        vm.Browse.SelectAllVisible();
        var copied = CaptureClipboard(vm);

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        Assert.Equal(Lines("online-only.dng", "local.jpg"), Assert.Single(copied));
        Assert.Equal(0, availability.CallCount);
        Assert.Equal(0, metadataLoads);
        Assert.Equal(0, reads);
        Assert.True(online.SourceRequiresHydration);
        Assert.False(File.Exists(online.FilePath));
        Assert.False(File.Exists(local.FilePath));
    }

    [AvaloniaFact]
    public async Task RightClickTargetsFollowTheExistingSelectionRule()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(catalog);
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        var images = new[]
        {
            new ImageFile(_fx.Path("first.jpg")),
            new ImageFile(_fx.Path("second.jpg")),
            new ImageFile(_fx.Path("third.jpg")),
            new ImageFile(_fx.Path("fourth.jpg"))
        };
        vm.Browse.SetImages(images);
        vm.Browse.ToggleSelection(images[0]);
        vm.Browse.ToggleSelection(images[2]);
        vm.SelectedImage = images[0];
        var window = new MainWindow();
        using var windowScope = TestUiScope.ForMainWindow(window, vm);
        Dispatcher.UIThread.RunJobs();

        // Binding installs the window's own clipboard hook; capture replaces it.
        var copied = CaptureClipboard(vm);

        RightClickAndCopyFilename(window, images[2]);

        Assert.Same(images[2], vm.SelectedImage);
        Assert.Equal([true, false, true, false], images.Select(image => image.IsSelected));
        Assert.Equal(Lines("first.jpg", "third.jpg"), Assert.Single(copied));

        RightClickAndCopyFilename(window, images[3]);

        Assert.Same(images[3], vm.SelectedImage);
        Assert.Equal([false, false, false, true], images.Select(image => image.IsSelected));
        Assert.Equal("fourth.jpg", copied[1]);
        windowScope.Dispose();
    }

    private static void RightClickAndCopyFilename(MainWindow window, ImageFile image)
    {
        var tile = window.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Name == "ThumbnailTile" &&
                              ReferenceEquals(border.DataContext, image));
        var point = tile.TranslatePoint(new Point(20, 20), window)!.Value;

        window.MouseDown(point, MouseButton.Right, RawInputModifiers.None);
        window.MouseUp(point, MouseButton.Right, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        var menu = tile.ContextMenu!;
        Assert.True(menu.IsOpen);

        menu.Items.OfType<MenuItem>()
            .Single(item => Equals(item.Header, "Copy filename"))
            .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        menu.Close();
        Dispatcher.UIThread.RunJobs();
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

    private static string Lines(params string[] lines) =>
        string.Join(Environment.NewLine, lines);

    public void Dispose() => _fx.Dispose();
}
