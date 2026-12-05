using Avalonia.Controls;
using Avalonia.Styling;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// Headless-only Develop scenes bound to a MainWindow.
internal static partial class DevelopScene
{
    // The Develop tools scene: the sRGB reference (or sourcePath) with a crop and one
    // local, in the given tool mode, previews idle, bound to an unshown MainWindow.
    public static Task WithToolsAsync(string mode, int width, int height,
        Func<MainWindowViewModel, TestUiScope, Task> measure, string? sourcePath = null) =>
        WithGoldenAsync("develop-tools-baseline", sourcePath, new EditSettings
        {
            Crop = new CropRegion { Left = .1, Top = .1, Right = .9, Bottom = .9 },
            Locals = [new() { Type = mode == "radial" ? "radial" : "linear", Exposure = -1, Temperature = 30, Tint = -20, Saturation = 40 }]
        }, async (vm, _) =>
        {
            if (mode == "crop") await vm.ToggleCropModeCommand.ExecuteAsync(null);
            if (mode is "locals" or "radial") await vm.ToggleLocalsModeCommand.ExecuteAsync(null);
            vm.ShowLocalMask = false;
            vm.IsLocalGeometryExpanded = false;
            await WaitPreviewIdleAsync(vm);
            var window = new MainWindow { Width = width, Height = height };
            using var scope = TestUiScope.ForMainWindow(window, vm, show: false);
            await measure(vm, scope);
        });

    // The sRGB reference with the given edits, previews idle, shown dark at 1200x700 and
    // settled; asserts the edits survived opening before running the test body.
    public static Task WithEditsAsync(EditSettings settings, Func<MainWindowViewModel, Window, Task> run) =>
        WithEditsScopeAsync(settings, (vm, scope) => run(vm, scope.Window!));

    public static Task WithEditsScopeAsync(EditSettings settings, Func<MainWindowViewModel, TestUiScope, Task> run)
    {
        var expected = settings.Clone();
        return WithGoldenAsync("develop-dot-baseline", null, settings, async (vm, image) =>
        {
            await WaitPreviewIdleAsync(vm);
            using var theme = new TestUiScope(theme: ThemeVariant.Dark);
            var window = new MainWindow { Width = 1200, Height = 700 };
            using var scope = TestUiScope.ForMainWindow(window, vm, show: false);
            scope.Show();
            HeadlessSettle.LayoutThenFrame(window);
            Assert.True(image.EditSettings.HasSameEdits(expected));
            await run(vm, scope);
        });
    }

    private static async Task WithGoldenAsync(string prefix, string? sourcePath, EditSettings settings,
        Func<MainWindowViewModel, ImageFile, Task> run)
    {
        using var fixture = new CatalogVmFixture(prefix);
        using var catalog = await fixture.CreateCatalogAsync();
        var path = sourcePath ?? GoldenTestPaths.Asset("srgb-reference.jpg");
        Assert.Equal(0, (int)File.GetAttributes(path) & (0x1000 | 0x40000 | 0x400000));
        await using var vm = fixture.CreateViewModel(catalog, new StandardBaseLoader(), _ => Task.CompletedTask);
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);
        var image = await SeedAsync(catalog, path, settings);
        await EnterAsync(vm, image);
        await run(vm, image);
    }
}
