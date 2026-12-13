using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class ClipboardFailureStatusTests : IDisposable
{
    private readonly TestTimeProvider _clock = new();

    private readonly CatalogVmFixture _fx = new("clipboard-failure");

    [Theory]
    [InlineData("filenames", "throws")]
    [InlineData("filenames", "no clipboard")]
    [InlineData("filenames", "no hook")]
    [InlineData("paths", "throws")]
    [InlineData("paths", "no clipboard")]
    [InlineData("paths", "no hook")]
    [InlineData("camera settings", "throws")]
    [InlineData("camera settings", "no clipboard")]
    [InlineData("camera settings", "no hook")]
    public async Task FailureShowsOverAnOnlineOnlyPhotoForThreeSeconds(string action, string clipboard)
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = CreateViewModel(catalog, SourceAvailability.RequiresHydration);
        var image = new ImageFile(_fx.Path("online.jpg"));

        // Details known from before it went online-only, so the review pane shows its exposure line.
        image.ApplyMetadata(new ImageMetadata { FocalLength = 85, Iso = 200 });
        vm.Browse.SetImages([image]);
        vm.SelectedImage = image;
        vm.ApplyThumbnailLoadStatus(image, ThumbnailLoadStatus.DeferredForHydration);
        var onlineOnly = vm.StatusMessage;
        Assert.Contains("online-only", onlineOnly);
        vm.CopyToClipboardAsync = clipboard switch
        {
            "throws" => _ => throw new InvalidOperationException("Clipboard is busy"),
            "no clipboard" => text => MainWindow.SetClipboardTextAsync(null, text),
            _ => null
        };
        var (command, expected) = action switch
        {
            "paths" => (vm.CopyImagePathsCommand, "Unable to copy file paths"),
            "camera settings" => (vm.CopyCameraSettingsCommand, "Unable to copy camera settings"),
            _ => (vm.CopyImageFileNamesCommand, "Unable to copy filenames")
        };

        await command.ExecuteAsync(null);

        Assert.Equal(expected, vm.StatusMessage);

        // Short of three seconds nothing is due, however long the runner takes.
        _clock.Advance(TimeSpan.FromMilliseconds(2900));
        Assert.Equal(expected, vm.StatusMessage);

        _clock.Advance(TimeSpan.FromMilliseconds(100));
        await TestWaits.UntilAsync(() => vm.ClipboardFailureStatus == null);
        Assert.Equal(onlineOnly, vm.StatusMessage);
    }

    [Fact]
    public async Task FailureTierSitsAboveEveryTierAndLeavesThemAsTheyWere()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = CreateViewModel(catalog, SourceAvailability.AvailableLocally);
        var image = new ImageFile(_fx.Path("local.jpg"));
        vm.Browse.SetImages([image]);
        vm.SelectedImage = image;
        vm.PinnedStatus = "Downloading local.jpg";
        vm.TransientStatus = "Copied settings from local.jpg";
        vm.CopyToClipboardAsync = _ => throw new InvalidOperationException("Clipboard is busy");

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        Assert.Equal("Unable to copy filenames", vm.StatusMessage);
        Assert.Equal("Downloading local.jpg", vm.PinnedStatus);
        Assert.Equal("Copied settings from local.jpg", vm.TransientStatus);

        // A repeat restarts the three seconds.
        _clock.Advance(TimeSpan.FromSeconds(2));
        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);
        _clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal("Unable to copy filenames", vm.StatusMessage);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await TestWaits.UntilAsync(() => vm.ClipboardFailureStatus == null);
        Assert.Equal("Downloading local.jpg", vm.StatusMessage);
    }

    [Fact]
    public async Task AnExpiryQueuedBehindANewerFailureLeavesThatFailureShowing()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = CreateViewModel(catalog, SourceAvailability.AvailableLocally);
        var image = new ImageFile(_fx.Path("local.jpg"));
        vm.Browse.SetImages([image]);
        vm.SelectedImage = image;
        vm.CopyToClipboardAsync = _ => throw new InvalidOperationException("Clipboard is busy");
        var context = new QueuedContext();
        var previous = SynchronizationContext.Current;

        // The first failure's expiry is due but waits behind other UI work.
        try
        {
            SynchronizationContext.SetSynchronizationContext(context);
            await vm.CopyImageFileNamesCommand.ExecuteAsync(null);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        _clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Single(context.Pending);

        await vm.CopyImagePathsCommand.ExecuteAsync(null);
        context.Drain();

        Assert.Equal("Unable to copy file paths", vm.StatusMessage);

        _clock.Advance(TimeSpan.FromSeconds(3));
        await TestWaits.UntilAsync(() => vm.ClipboardFailureStatus == null);
    }

    [Fact]
    public async Task SuccessShowsNoMessage()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        await using var vm = CreateViewModel(catalog, SourceAvailability.AvailableLocally);
        var image = new ImageFile(_fx.Path("local.jpg"));
        vm.Browse.SetImages([image]);
        vm.SelectedImage = image;
        string? copied = null;
        vm.CopyToClipboardAsync = text =>
        {
            copied = text;

            return Task.CompletedTask;
        };

        await vm.CopyImageFileNamesCommand.ExecuteAsync(null);

        Assert.Equal("local.jpg", copied);
        Assert.Null(vm.ClipboardFailureStatus);
        Assert.Null(vm.StatusMessage);
    }

    private MainWindowViewModel CreateViewModel(
        CatalogService catalog,
        SourceAvailability availability) =>
        _fx.CreateViewModel(
            catalog,
            new NullBaseLoader(),
            _ => Task.CompletedTask,
            new TestSourceAvailabilityService(availability),
            timeProvider: _clock);

    public void Dispose() => _fx.Dispose();

    private sealed class QueuedContext : SynchronizationContext
    {
        internal Queue<(SendOrPostCallback Callback, object? State)> Pending { get; } = new();

        public override void Post(SendOrPostCallback d, object? state) => Pending.Enqueue((d, state));

        internal void Drain()
        {
            while (Pending.TryDequeue(out var work))
            {
                work.Callback(work.State);
            }
        }
    }
}
