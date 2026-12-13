using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class CopyCameraSettingsMenuTests : IDisposable
{
    private static readonly ImageMetadata FullExposure = new()
    {
        FileSize = 29_464_371,
        PixelWidth = 6048,
        PixelHeight = 4024,
        DateTaken = new DateTime(2026, 12, 6, 15, 42, 0),
        CameraMake = "NIKON CORPORATION",
        CameraModel = "NIKON Z 6_2",
        LensModel = "NIKKOR Z 85mm f/1.8 S",
        FocalLength = 85,
        FNumber = 1.8,
        ExposureTime = "1/500",
        Iso = 200,
        ExposureBias = 0.3
    };

    private readonly CatalogVmFixture _fx = new("copy-camera-settings-menu");

    [AvaloniaFact]
    public async Task EnabledExactlyWhileThePaneShowsTheExposureLine()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        var loading = new ImageFile(_fx.Path("loading.nef"));
        var unavailable = new ImageFile(_fx.Path("unknown.jpg"));
        var onlineOnly = new ImageFile(_fx.Path("online-only.dng"));
        var onlineWithDetails = new ImageFile(_fx.Path("online-details.dng"));
        var noParts = new ImageFile(_fx.Path("scan.tif"));
        onlineWithDetails.ApplyMetadata(FullExposure);
        noParts.ApplyMetadata(new ImageMetadata
        {
            FileSize = 2_048,
            PixelWidth = 6000,
            PixelHeight = 4000,
            CameraMake = "Epson"
        });
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var vm = _fx.CreateViewModel(
            catalog,
            new NullBaseLoader(),
            image => ReferenceEquals(image, loading) ? release.Task : Task.CompletedTask,
            OnlineOnlyByName());
        vm.Browse.SetImages([loading, unavailable, onlineOnly, onlineWithDetails, noParts]);
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        var window = new MainWindow();
        using var windowScope = TestUiScope.ForMainWindow(window, vm);
        var pane = BindPane(window);

        try
        {
            vm.SelectedImage = loading;
            Dispatcher.UIThread.RunJobs();

            Assert.True(vm.IsSelectedMetadataLoading);
            pane.Menu.Open(pane.Panel);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(["Copy details", "Copy camera settings"], pane.Menu.Items.Cast<MenuItem>().Select(item => item.Header));
            Assert.False(pane.Exposure.IsEffectivelyVisible);
            Assert.False(pane.Item.IsEffectivelyEnabled);

            // The details arrive while the menu is open and the load has not yet returned.
            loading.ApplyMetadata(FullExposure);
            Dispatcher.UIThread.RunJobs();

            Assert.True(pane.Exposure.IsEffectivelyVisible);
            Assert.True(pane.Item.IsEffectivelyEnabled);
            pane.Menu.Close();
        }
        finally
        {
            // Disposal waits for the load, so a held one would hang and hide a failed assertion.
            release.TrySetResult();
        }

        var states = new (ImageFile Image, Func<bool> IsInState, bool Shown)[]
        {
            (unavailable, () => vm.IsSelectedMetadataUnavailable, false),
            (onlineOnly, () => onlineOnly.SourceRequiresHydration && !onlineOnly.MetadataLoaded, false),
            (noParts, () => noParts.MetadataLoaded && noParts.ExposureDisplay == null, false),
            (onlineWithDetails, () => onlineWithDetails.SourceRequiresHydration, true)
        };

        foreach (var (image, isInState, shown) in states)
        {
            vm.SelectedImage = image;
            Dispatcher.UIThread.RunJobs();
            pane.Menu.Open(pane.Panel);
            Dispatcher.UIThread.RunJobs();

            Assert.True(isInState(), image.FileName);
            Assert.Equal(shown, pane.Exposure.IsEffectivelyVisible);
            Assert.Equal(shown, pane.Item.IsEffectivelyEnabled);
            pane.Menu.Close();
            Dispatcher.UIThread.RunJobs();
        }

        windowScope.Dispose();
    }

    [AvaloniaFact]
    public async Task OpeningTheMenuAndCopyingStartNoReadOrLoad()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        var local = new ImageFile(_fx.Path("local.nef"));
        var online = new ImageFile(_fx.Path("online-details.dng"));
        local.ApplyMetadata(FullExposure);
        online.ApplyMetadata(FullExposure with { ExposureBias = -0.7 });
        var availability = OnlineOnlyByName();
        var baseLoader = new NullBaseLoader();
        var metadataLoads = 0;
        var reads = 0;
        await using var vm = _fx.CreateViewModel(
            catalog,
            baseLoader,
            _ =>
            {
                Interlocked.Increment(ref metadataLoads);

                return Task.CompletedTask;
            },
            availability);

        foreach (var image in new[] { local, online })
        {
            image.MetadataReadObserved = _ => Interlocked.Increment(ref reads);
        }

        vm.Browse.SetImages([local, online]);
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        var window = new MainWindow();
        using var windowScope = TestUiScope.ForMainWindow(window, vm);
        var pane = BindPane(window);

        // Binding installs the window's own clipboard hook; capture replaces it.
        var copied = new List<string>();
        vm.CopyToClipboardAsync = text =>
        {
            copied.Add(text);

            return Task.CompletedTask;
        };

        foreach (var image in new[] { local, online })
        {
            vm.SelectedImage = image;
            Dispatcher.UIThread.RunJobs();
            var before = (metadataLoads, availability.CallCount, reads, baseLoader.LoadCount);

            pane.Menu.Open(pane.Panel);
            Dispatcher.UIThread.RunJobs();
            var expected = copied.Count + 1;
            pane.Item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));

            // The copy is the later signal: a read or load the menu started would precede it.
            await TestWaits.UntilAsync(() => copied.Count == expected);
            pane.Menu.Close();
            Dispatcher.UIThread.RunJobs();

            Assert.Equal(before, (metadataLoads, availability.CallCount, reads, baseLoader.LoadCount));
        }

        Assert.Equal([local.CameraSettingsText!, online.CameraSettingsText!], copied);
        Assert.True(online.SourceRequiresHydration);
        Assert.False(File.Exists(local.FilePath));
        Assert.False(File.Exists(online.FilePath));
        windowScope.Dispose();
    }

    [AvaloniaFact]
    public async Task ReviewDetailsMenu_RendersShowcase()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = _fx.CreateQuietViewModel(
            catalog,
            new NullBaseLoader(),
            new TestSourceAvailabilityService(SourceAvailability.AvailableLocally));
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        var image = new ImageFile(_fx.Path("DSC_0412.NEF"));
        image.ApplyMetadata(FullExposure);
        vm.Browse.SetImages([image]);
        vm.SelectedImage = image;
        var view = new BrowseReviewPane
        {
            DataContext = vm,
            Width = 250,
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var window = new Window { Content = view };
        ContextMenu? menu = null;

        try
        {
            ShowcaseTestHelper.Capture("review-details-menu", window, new PixelSize(420, 520),
                ThemeVariant.Dark, _ =>
                {
                    var panel = view.FindControl<StackPanel>("ReviewMetadataPanel")!;
                    menu = panel.ContextMenu!;
                    menu.PlacementTarget = view.FindControl<TextBlock>("ReviewExposureText");
                    menu.Placement = PlacementMode.BottomEdgeAlignedLeft;
                    menu.Open();
                    Dispatcher.UIThread.RunJobs();

                    Assert.True(menu.IsOpen);
                    Assert.All(menu.Items.Cast<MenuItem>(), item => Assert.True(item.IsEffectivelyEnabled));
                });
        }
        finally
        {
            menu?.Close();
        }
    }

    private static TestSourceAvailabilityService OnlineOnlyByName() =>
        new(SourceAvailability.AvailableLocally)
        {
            Resolver = path => Path.GetFileName(path).StartsWith("online", StringComparison.Ordinal)
                ? SourceAvailability.RequiresHydration
                : SourceAvailability.AvailableLocally
        };

    private static ReviewMenu BindPane(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();
        var review = window.FindControl<BrowseReviewPane>("BrowseReviewPane")!;
        var panel = review.FindControl<StackPanel>("ReviewMetadataPanel")!;
        var menu = panel.ContextMenu!;

        return new ReviewMenu(
            panel,
            menu,
            menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Copy camera settings")),
            review.FindControl<TextBlock>("ReviewExposureText")!);
    }

    public void Dispose() => _fx.Dispose();

    private sealed record ReviewMenu(StackPanel Panel, ContextMenu Menu, MenuItem Item, TextBlock Exposure);
}
