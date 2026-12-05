using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class DevelopToolsBaselineTests
{
    [AvaloniaTheory]
    [InlineData("develop-tools-normal", "normal", false, 1200, 700)]
    [InlineData("develop-tools-crop", "crop", false, 1200, 700)]
    [InlineData("develop-tools-locals-linear", "locals", false, 1200, 700)]
    [InlineData("develop-tools-crop-gray", "crop", true, 800, 500)]
    public async Task RenderScene(string scene, string mode, bool gray, int width, int height)
    {
        await DevelopScene.WithToolsAsync(mode, width, height, async (vm, scope) =>
        {
            ShowcaseTestHelper.Capture(scene, scope, new PixelSize(width, height),
                gray ? HappyPhotonThemes.MidGray : ThemeVariant.Dark, window =>
                {
                    window.GetVisualDescendants().OfType<ScrollViewer>()
                        .Single(control => control.Name == "DevelopControlsScrollViewer").Offset = default;
                    Assert.True(vm.PreviewImage is not null);
                    Assert.True(window.Bounds.Width > 0 && window.Bounds.Height > 0);
                    if (mode == "crop")
                    {
                        var overlay = window.GetVisualDescendants().OfType<CropOverlayControl>().Single();
                        Assert.True(overlay.IsEffectivelyVisible);
                        Assert.True(overlay.Bounds.Width > 0 && overlay.Bounds.Height > 0);
                    }
                    if (mode == "locals")
                    {
                        var overlay = window.GetVisualDescendants().OfType<LocalsOverlayControl>().Single();
                        Assert.True(overlay.IsEffectivelyVisible);
                        Assert.True(overlay.Bounds.Width > 0 && overlay.Bounds.Height > 0);
                        Assert.True(vm.HasSelectedLocal);
                    }
                });
            await Task.CompletedTask;
        });
    }
}
