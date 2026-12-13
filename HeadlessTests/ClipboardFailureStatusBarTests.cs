using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class ClipboardFailureStatusBarTests
{
    [AvaloniaFact]
    public async Task FailureTakesTheFileNameRoomAt800PxAndGivesItBack()
    {
        using var files = new CatalogVmFixture("clipboard-failure-bar");
        using var catalog = await files.CreateCatalogAsync();
        var clock = new TestTimeProvider();
        await using var vm = DcpHintTestScene.Create(catalog, clock);
        vm.ShowWorkspaceReady(1);
        await vm.BackupNoticeLoad;
        vm.ImageService.DcpDiscovery.EnumerateAdobeDirectory = _ => [];
        await DcpHintTestScene.StageUndoAsync(vm, files);
        var started = DateTimeOffset.UtcNow;
        using var export = vm.BeginExportActivity(4);
        export.Report(1);
        vm.PumpBackgroundActivity(started);
        vm.PumpBackgroundActivity(started + TimeSpan.FromSeconds(1));
        var status = new StatusBarView { DataContext = vm };
        var window = new Window { Width = 800, Height = 500, Content = status };
        using var scope = new TestUiScope(window);
        DcpHintTestScene.Render(window);
        var fileName = status.FindControl<TextBlock>("ActiveFileNameText")!;
        var text = status.FindControl<TextBlock>("StatusText")!;
        Assert.True(status.FindControl<Button>("UndoSyncButton")!.IsEffectivelyVisible);
        Assert.True(status.FindControl<StackPanel>("BackgroundActivitySegment")!.IsEffectivelyVisible);
        Assert.True(fileName.IsEffectivelyVisible);
        Assert.Contains(fileName.TextLayout.TextLines, line => line.HasCollapsed);
        vm.CopyToClipboardAsync = _ => throw new InvalidOperationException("Clipboard is busy");

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);
        DcpHintTestScene.Render(window);

        Assert.Equal("Unable to copy filenames", text.Text);
        Assert.True(ShowsWholeText(text));
        Assert.False(fileName.IsVisible);

        clock.Advance(TimeSpan.FromSeconds(3));
        await TestWaits.UntilAsync(() => vm.ClipboardFailureStatus == null);
        DcpHintTestScene.Render(window);

        Assert.True(fileName.IsEffectivelyVisible);
        Assert.Equal(vm.ActiveFileName, fileName.Text);
        Assert.NotEqual("Unable to copy filenames", text.Text);
    }

    // An empty arranged width reports no collapsed line, so compare the whole text's
    // width with the room it was given, as StatusBarView does for notices.
    private static bool ShowsWholeText(TextBlock text)
    {
        var whole = new FormattedText(
            text.Text ?? "",
            CultureInfo.CurrentCulture,
            text.FlowDirection,
            new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
            text.FontSize,
            text.Foreground);

        return text.IsEffectivelyVisible &&
            whole.WidthIncludingTrailingWhitespace <= text.Bounds.Width;
    }
}
