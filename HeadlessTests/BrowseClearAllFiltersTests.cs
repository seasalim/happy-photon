using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Models;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// POLISH-WP2: Clear all in the Browse filter bar, outside the scrolling strip.
public sealed class BrowseClearAllFiltersTests
{
    [AvaloniaFact]
    public async Task ClearAll_ShowsExactlyWhileAnyFilterIsSet_AndTakesNoSpaceWhenHidden()
    {
        await using var scene = await Scene.CreateAsync(1200, [
            new ImageFile("match.jpg") { Flag = ImageFlag.Picked, Rating = 3, ColorLabel = ColorLabel.Red },
            new ImageFile("plain.jpg")
        ]);
        var browse = scene.Vm.Browse;
        (string Name, Action Set)[] filters =
        [
            ("JPEG, with matches", () => browse.FileTypeFilter = ImageFileTypeFilter.Jpeg),
            ("RAW, no match", () => browse.FileTypeFilter = ImageFileTypeFilter.Raw),
            ("Picked, with matches", () => browse.FlagFilter = FlagFilter.Picked),
            ("Rejected, no match", () => browse.FlagFilter = FlagFilter.Rejected),
            ("3 stars, with matches", () => browse.MinimumRating = 3),
            ("5 stars, no match", () => browse.MinimumRating = 5),
            ("Red, with matches", () => browse.ColorLabelFilter = ColorLabelFilter.Red),
            ("Purple, no match", () => browse.ColorLabelFilter = ColorLabelFilter.Purple),
            ("Picked and 3 stars", () =>
            {
                browse.FlagFilter = FlagFilter.Picked;
                browse.MinimumRating = 3;
            }),
            ("all four, no match", () =>
            {
                browse.FileTypeFilter = ImageFileTypeFilter.Raw;
                browse.FlagFilter = FlagFilter.Picked;
                browse.MinimumRating = 3;
                browse.ColorLabelFilter = ColorLabelFilter.Red;
            })
        ];
        AssertHidden(scene);

        foreach (var (name, set) in filters)
        {
            set();
            Dispatcher.UIThread.RunJobs();
            Assert.True(scene.ClearAll.IsEffectivelyVisible, name);
            Assert.True(browse.HasActiveFilters, name);
            Assert.Equal(
                scene.ClearAll.Bounds.Width + scene.ActionsPanel.Spacing + scene.ActionsButton.Bounds.Width,
                scene.ActionsPanel.Bounds.Width,
                3);

            browse.ClearFilters();
            Dispatcher.UIThread.RunJobs();
            AssertHidden(scene);
        }
    }

    [AvaloniaTheory]
    [InlineData(1200)]
    [InlineData(1000)]
    public async Task ClearAll_AppearingAndHiding_MovesNoFilterControlAtTheStripsLeftEdge(int width)
    {
        await using var scene = await Scene.CreateAsync(width, NewImages(6));
        var before = scene.FilterControlPositions();
        Assert.NotEmpty(before);
        Assert.Equal(0, scene.Strip.Offset.X);

        scene.Vm.Browse.FlagFilter = FlagFilter.Rejected;
        Dispatcher.UIThread.RunJobs();
        Assert.True(scene.ClearAll.IsEffectivelyVisible);
        Assert.Equal(before, scene.FilterControlPositions());

        scene.Click(scene.ClearAll);
        Assert.False(scene.ClearAll.IsVisible);
        Assert.Equal(before, scene.FilterControlPositions());
    }

    [AvaloniaFact]
    public async Task ClearAll_FromTheStripsRightEnd_ClampsTheOffsetToTheNewEnd()
    {
        await using var scene = await Scene.CreateAsync(1000, NewImages(6));
        scene.Vm.Browse.ColorLabelFilter = ColorLabelFilter.Red;
        Dispatcher.UIThread.RunJobs();
        var strip = scene.Strip;
        var filteredEnd = strip.Extent.Width - strip.Viewport.Width;
        Assert.True(filteredEnd > 0.5, $"The strip does not overflow: {strip.Extent.Width} in {strip.Viewport.Width}.");
        strip.Offset = new Vector(filteredEnd, 0);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(filteredEnd, strip.Offset.X, 3);
        Assert.True(scene.Fade("FilterLeftFade").IsVisible);
        Assert.False(scene.Fade("FilterRightFade").IsVisible);

        scene.Click(scene.ClearAll);

        var newEnd = Math.Max(0, strip.Extent.Width - strip.Viewport.Width);
        Assert.True(newEnd < filteredEnd, $"The strip did not grow: end {filteredEnd} -> {newEnd}.");
        Assert.Equal(newEnd, strip.Offset.X, 3);
        Assert.InRange(strip.Offset.X + strip.Viewport.Width, strip.Viewport.Width, strip.Extent.Width + 0.5);
        Assert.Equal(newEnd > 0.5, scene.Fade("FilterLeftFade").IsVisible);
        Assert.False(scene.Fade("FilterRightFade").IsVisible);
        var lastSwatch = scene.Strip.GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible)
            .MaxBy(button => button.TranslatePoint(default, scene.Strip)!.Value.X)!;
        var swatchRight = lastSwatch.TranslatePoint(new Point(lastSwatch.Bounds.Width, 0), scene.Strip)!.Value.X;
        Assert.InRange(swatchRight, 0, strip.Viewport.Width + 0.5);
    }

    [AvaloniaFact]
    public async Task ClearAll_ResetsFiltersInOneBatch_KeepsSelectionAndActivePhoto_AndFocusesTheGrid()
    {
        var images = new[]
        {
            new ImageFile("a.jpg") { Flag = ImageFlag.Picked, Rating = 3 },
            new ImageFile("b.jpg") { Flag = ImageFlag.Picked, Rating = 4 },
            new ImageFile("c.jpg") { Rating = 5 },
            new ImageFile("d.jpg") { Flag = ImageFlag.Picked, Rating = 1 },
            new ImageFile("e.jpg") { Flag = ImageFlag.Picked, Rating = 3 },
            new ImageFile("f.jpg")
        };
        await using var scene = await Scene.CreateAsync(1200, images);
        var vm = scene.Vm;
        vm.RestoreShowCapturePairs(true);
        vm.RestoreBrowseThumbnailSize(BrowseThumbnailSize.Large);
        vm.Browse.ReplaceSelection(new HashSet<ImageFile>([images[0], images[2], images[4]]));
        vm.SelectedImage = images[4];
        vm.Browse.FlagFilter = FlagFilter.Picked;
        vm.Browse.MinimumRating = 3;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal([images[0], images[1], images[4]], vm.Browse.VisibleImages);
        Assert.False(images[2].IsSelected);
        Assert.Equal("3 of 6 photos", vm.Browse.PhotoCountText);
        var filterChanges = 0;
        vm.Browse.FilterChanged += (_, _) => filterChanges++;

        scene.Click(scene.ClearAll);

        Assert.Equal(1, filterChanges);
        Assert.False(vm.Browse.HasActiveFilters);
        Assert.Equal(ImageFileTypeFilter.All, vm.Browse.FileTypeFilter);
        Assert.Equal(FlagFilter.All, vm.Browse.FlagFilter);
        Assert.Equal(0, vm.Browse.MinimumRating);
        Assert.Equal(ColorLabelFilter.All, vm.Browse.ColorLabelFilter);
        Assert.True(vm.ShowCapturePairs);
        Assert.False(vm.ShowBurstGroups);
        Assert.Equal(BrowseThumbnailSize.Large, vm.BrowseThumbnailSize);
        Assert.Equal([images[0], images[4]], vm.Browse.GetSelectedImages());
        Assert.Same(images[4], vm.SelectedImage);
        Assert.Equal("6 photos", vm.Browse.PhotoCountText);
        Assert.False(scene.ClearAll.IsVisible);
        Assert.Same(scene.Grid, scene.Window.FocusManager!.GetFocusedElement());

        scene.Press(Key.Right, PhysicalKey.ArrowRight);
        Assert.Same(images[5], vm.SelectedImage);
    }

    [AvaloniaFact]
    public async Task ClearAll_FromAnEmptyResult_ActivatesTheFirstPhoto()
    {
        var images = NewImages(3);
        await using var scene = await Scene.CreateAsync(1200, images);
        var vm = scene.Vm;
        vm.Browse.SelectAllVisible();
        vm.SelectedImage = images[1];
        vm.Browse.FlagFilter = FlagFilter.Picked;
        Dispatcher.UIThread.RunJobs();
        Assert.Empty(vm.Browse.VisibleImages);
        Assert.Null(vm.SelectedImage);
        Assert.True(scene.Grid.FindControl<StackPanel>("FilteredEmptyState")!.IsVisible);
        Assert.True(scene.ClearAll.IsEffectivelyVisible);

        scene.Click(scene.ClearAll);

        Assert.Equal(images, vm.Browse.VisibleImages);
        Assert.Same(images[0], vm.SelectedImage);
        Assert.Empty(vm.Browse.GetSelectedImages());
        Assert.Equal("3 photos", vm.Browse.PhotoCountText);
        Assert.False(scene.Grid.FindControl<StackPanel>("FilteredEmptyState")!.IsVisible);
        Assert.Same(scene.Grid, scene.Window.FocusManager!.GetFocusedElement());
    }

    [AvaloniaFact]
    public async Task ClearAll_IsNamedAndFollowsTheFilterStripInTabOrder()
    {
        await using var scene = await Scene.CreateAsync(1200, NewImages(3));
        scene.Vm.Browse.MinimumRating = 2;
        Dispatcher.UIThread.RunJobs();
        var clearAll = scene.ClearAll;
        Assert.Equal("Clear all", clearAll.Content);
        Assert.Contains("filter-clear", clearAll.Classes);
        Assert.Equal("Clear all filters", AutomationProperties.GetName(clearAll));
        Assert.Equal("Clear all filters", ToolTip.GetTip(clearAll));

        Assert.True(scene.Grid.FindControl<Button>("FilterRawButton")!.Focus(NavigationMethod.Tab));
        var focused = scene.Window.FocusManager!.GetFocusedElement();

        for (var presses = 0; presses < 40 && focused is Visual visual &&
             (visual == scene.Strip || visual.GetVisualAncestors().Contains(scene.Strip)); presses++)
        {
            scene.Press(Key.Tab, PhysicalKey.Tab);
            focused = scene.Window.FocusManager.GetFocusedElement();
        }

        Assert.Same(clearAll, focused);
        scene.Press(Key.Space, PhysicalKey.Space);
        Assert.Equal(0, scene.Vm.Browse.MinimumRating);
        Assert.Same(scene.Grid, scene.Window.FocusManager.GetFocusedElement());
    }

    [AvaloniaTheory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task ClearAll_Enter_ClearsAndStaysInTheGrid(int minimumRating)
    {
        var images = Enumerable.Range(0, 3)
            .Select(index => new ImageFile($"clear-all-enter-{index}.jpg") { Rating = 3 })
            .ToArray();
        await using var scene = await Scene.CreateAsync(1200, images);
        scene.Vm.Browse.MinimumRating = minimumRating;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(minimumRating <= 3 ? 3 : 0, scene.Vm.Browse.VisibleCount);
        Assert.True(scene.ClearAll.Focus(NavigationMethod.Tab));

        scene.Press(Key.Enter, PhysicalKey.Enter);

        Assert.Equal(0, scene.Vm.Browse.MinimumRating);
        Assert.False(scene.Vm.IsLoupeMode);
        Assert.True(scene.Vm.IsBrowseGridVisible);
        Assert.Same(images[0], scene.Vm.SelectedImage);
        Assert.Same(scene.Grid, scene.Window.FocusManager!.GetFocusedElement());
    }

    private static void AssertHidden(Scene scene)
    {
        Assert.False(scene.ClearAll.IsVisible);
        Assert.False(scene.Vm.Browse.HasActiveFilters);
        Assert.Equal(scene.ActionsButton.Bounds.Width, scene.ActionsPanel.Bounds.Width, 3);
    }

    private static ImageFile[] NewImages(int count) =>
        Enumerable.Range(0, count).Select(index => new ImageFile($"clear-all-{index:D2}.jpg")).ToArray();

    private sealed class Scene : IAsyncDisposable
    {
        private readonly CatalogVmFixture _fixture;
        private readonly Services.CatalogService _catalog;
        private readonly TestUiScope _windowScope;

        private Scene(CatalogVmFixture fixture, Services.CatalogService catalog,
            MainWindowViewModel vm, MainWindow window, TestUiScope windowScope)
        {
            _fixture = fixture;
            _catalog = catalog;
            Vm = vm;
            Window = window;
            _windowScope = windowScope;

            Grid = window.FindControl<BrowseGridView>("BrowseGridView")!;
            ClearAll = Grid.FindControl<Button>("ClearAllFiltersButton")!;
            ActionsPanel = Grid.FindControl<StackPanel>("BrowseActionsPanel")!;
            ActionsButton = Grid.FindControl<Button>("BrowseActionsButton")!;
            Strip = Grid.FindControl<ScrollViewer>("FilterScrollViewer")!;
        }

        public MainWindowViewModel Vm { get; }

        public MainWindow Window { get; }

        public BrowseGridView Grid { get; }

        public Button ClearAll { get; }

        public StackPanel ActionsPanel { get; }

        public Button ActionsButton { get; }

        public ScrollViewer Strip { get; }

        public static async Task<Scene> CreateAsync(int width, ImageFile[] images)
        {
            var fixture = new CatalogVmFixture("clear-all");
            var catalog = await fixture.CreateCatalogAsync();
            var vm = fixture.CreateViewModel(catalog, new NullBaseLoader(), _ => Task.CompletedTask);
            vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
            vm.Browse.SetImages(images);
            var window = new MainWindow { Width = width, Height = 700 };
            var windowScope = TestUiScope.ForMainWindow(window, vm);
            Dispatcher.UIThread.RunJobs();

            return new Scene(fixture, catalog, vm, window, windowScope);
        }

        public Border Fade(string name) => Grid.FindControl<Border>(name)!;

        public Dictionary<string, Point> FilterControlPositions() =>
            Strip.GetVisualDescendants().OfType<Control>()
                .Where(control => control is Button or TextBlock && control.IsEffectivelyVisible)
                .Select((control, index) => (Key: $"{index}:{control.GetType().Name}:{control.Name}", control))
                .ToDictionary(item => item.Key, item => item.control.TranslatePoint(default, Window)!.Value);

        public void Click(Control target)
        {
            var point = target.TranslatePoint(
                new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), Window)!.Value;
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        public void Press(Key key, PhysicalKey physicalKey)
        {
            Window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
            Window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
            Dispatcher.UIThread.RunJobs();
        }

        public async ValueTask DisposeAsync()
        {
            _windowScope.Dispose();
            await Vm.DisposeAsync();
            _catalog.Dispose();
            _fixture.Dispose();
        }
    }
}
