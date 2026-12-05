using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// Phase 0 (2026-08-12) measured hidden indeterminate ProgressBars as the
// entire idle CPU/GPU cost (B1 ~0.3 % CPU / ~2.9 % GPU, B2 ~2.2 % / ~13.4 %,
// both exactly floor with the bars disabled). These tests pin the selected
// remediation: a bar is indeterminate only while its represented work runs,
// Develop has no local progress bar, and browse tiles use a static placeholder.
public sealed class IdleAnimationQuiescenceTests
{
    [AvaloniaFact]
    public async Task ChromeBars_AreIndeterminateOnlyWhileTheirWorkRuns()
    {
        using var fx = new CatalogVmFixture("idle-quiescence");
        using var catalog = fx.CreateCatalog();
        var clock = new TestTimeProvider();
        var vm = fx.CreateViewModel(catalog, timeProvider: clock);
        var gate = new StartupGateView { DataContext = vm };
        var develop = new DevelopEditPanel { DataContext = vm };
        var window = new Window
        {
            Content = new StackPanel { Children = { gate, develop } }
        };
        using var windowScope = new TestUiScope(window);
        Dispatcher.UIThread.RunJobs();

        var startupBar = GetBar(gate, "StartupProgressBar");
        var firstRunBar = GetBar(gate, "FirstRunProgressBar");

        Assert.True(vm.IsStartupInitializing);
        Assert.False(startupBar.IsIndeterminate);
        Assert.False(firstRunBar.IsIndeterminate);
        Assert.Empty(develop.GetLogicalDescendants().OfType<ProgressBar>());

        vm.MarkFirstFramePainted();
        clock.Advance(TimeSpan.FromMilliseconds(499));
        Dispatcher.UIThread.RunJobs();
        Assert.False(startupBar.IsIndeterminate);
        Assert.False(Assert.IsType<StackPanel>(startupBar.Parent).IsVisible);
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Dispatcher.UIThread.RunJobs();
        Assert.True(startupBar.IsIndeterminate);
        Assert.True(Assert.IsType<StackPanel>(startupBar.Parent).IsVisible);

        vm.ShowFirstRunWelcome(null);
        vm.IsFirstRunBusy = true;
        Dispatcher.UIThread.RunJobs();
        Assert.False(startupBar.IsIndeterminate);
        Assert.True(firstRunBar.IsIndeterminate);

        vm.IsFirstRunBusy = false;
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        Dispatcher.UIThread.RunJobs();
        Assert.False(startupBar.IsIndeterminate);
        Assert.False(firstRunBar.IsIndeterminate);

        window.Close();
        await vm.DisposeAsync();
    }

    [AvaloniaFact]
    public async Task BrowseTiles_UseStaticLoadingPlaceholderWithoutProgressBars()
    {
        using var fx = new CatalogVmFixture("idle-quiescence");
        using var catalog = fx.CreateCatalog();
        var vm = fx.CreateQuietViewModel(catalog);
        var image = new ImageFile(fx.Path("a.jpg")) { IsLoading = true };
        vm.Browse.SetImages([image]);
        var grid = new BrowseGridView
        {
            DataContext = vm,
            Images = vm.Browse.VisibleImages
        };
        var window = new Window { Content = grid };
        using var windowScope = new TestUiScope(window);
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(grid.GetVisualDescendants().OfType<ProgressBar>());
        var placeholder = grid.GetVisualDescendants().OfType<Border>()
            .Single(border => border.Name == "TileLoadingPlaceholder");
        Assert.True(placeholder.IsVisible);

        image.IsLoading = false;
        Dispatcher.UIThread.RunJobs();
        Assert.False(placeholder.IsVisible);

        window.Close();
        await vm.DisposeAsync();
    }

    // Logical tree: a hidden view's ScrollViewer never templates, so its
    // children may not be visual-tree members until first shown.
    private static ProgressBar GetBar(Control view, string name) =>
        view.GetLogicalDescendants().OfType<ProgressBar>()
            .Single(bar => bar.Name == name);
}
