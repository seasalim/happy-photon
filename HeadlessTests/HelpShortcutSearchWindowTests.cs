using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Reactive;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HappyPhoton.Models;
using HappyPhoton.Services;
using HappyPhoton.ViewModels;
using HappyPhoton.Views;
using Xunit;

namespace HappyPhoton.Tests;

// Help opened the ways the app opens it, over a main window with photos.
public sealed class HelpShortcutSearchWindowTests
{
    // The keys the spec names: each would run a photo or workspace command in the main window.
    private static readonly (Key Key, string? Text, RawInputModifiers Modifiers)[] PhotoKeys =
    [
        (Key.P, "p", RawInputModifiers.None),
        (Key.X, "x", RawInputModifiers.None),
        (Key.U, "u", RawInputModifiers.None),
        (Key.D1, "1", RawInputModifiers.None),
        (Key.D6, "6", RawInputModifiers.None),
        (Key.D0, "0", RawInputModifiers.None),
        (Key.E, "e", RawInputModifiers.None),
        (Key.G, "g", RawInputModifiers.None),
        (Key.D, "d", RawInputModifiers.None),
        (Key.Space, " ", RawInputModifiers.None),
        (Key.Delete, null, RawInputModifiers.None),
        (Key.A, null, RawInputModifiers.Control)
    ];

    [AvaloniaFact]
    public async Task TitleBarAndTips_OpenHelpOnShortcutsWithTheFieldFocused()
    {
        await WithWindow(async (window, vm, _) =>
        {
            ClickHelp(window);
            var fromTitleBar = OpenedHelp(window);

            Assert.Equal(0, Tabs(fromTitleBar).SelectedIndex);
            Assert.Same(Field(fromTitleBar), fromTitleBar.FocusManager!.GetFocusedElement());
            await CloseAsync(window, fromTitleBar);

            vm.OpenKeyboardShortcutsCommand.Execute(null);
            var fromTips = OpenedHelp(window);

            Assert.NotSame(fromTitleBar, fromTips);
            Assert.Equal(0, Tabs(fromTips).SelectedIndex);
            Assert.Same(Field(fromTips), fromTips.FocusManager!.GetFocusedElement());
            Assert.True(string.IsNullOrEmpty(Field(fromTips).Text));
            await CloseAsync(window, fromTips);
        });
    }

    [AvaloniaFact]
    public async Task TitleBarWithAnUpdate_OpensOnAboutWithoutFocusingTheField_AndEscapeClosesHelp()
    {
        await WithWindow((window, _, _) =>
        {
            ClickHelp(window);
            var help = OpenedHelp(window);

            Assert.Equal(1, Tabs(help).SelectedIndex);
            Assert.False(Field(help).IsFocused);
            Assert.NotSame(Field(help), help.FocusManager!.GetFocusedElement());

            Type(help, Key.Escape, null);

            Assert.False(help.IsVisible);
            Assert.Empty(window.OwnedWindows);

            return Task.CompletedTask;
        }, updateTag: "v2.0.0");
    }

    [AvaloniaFact]
    public async Task KeysTypedIntoTheField_RunNoPhotoOrWorkspaceCommand()
    {
        await WithWindow(async (window, vm, images) =>
        {
            ClickHelp(window);
            var help = OpenedHelp(window);
            var field = Field(help);
            var before = Snapshot(vm, images);

            foreach (var (key, text, modifiers) in PhotoKeys)
            {
                Type(help, key, text, modifiers);

                Assert.Equal(before, Snapshot(vm, images));
                Assert.Same(help, Assert.Single(window.OwnedWindows));
            }

            Assert.Equal("pxu160egd ", field.Text);
            Assert.Equal(field.Text, field.SelectedText);
            Assert.True(help.IsVisible);

            // A later signal that must arrive: the same P on the main window picks the selection.
            // The keys typed into Help came first, so had any reached the main window, its
            // label, workspace or selection change would show here too.
            await CloseAsync(window, help);
            Type(window, Key.P, "p");
            await TestWaits.UntilAsync(() => images[0].Flag == ImageFlag.Picked);

            Assert.All(images, image => Assert.Equal(ColorLabel.None, image.ColorLabel));
            Assert.All(images, image => Assert.Equal(0, image.Rating));
            Assert.Equal(WorkspaceMode.Browse, vm.WorkspaceMode);
            Assert.False(vm.IsLoupeMode);
            Assert.Equal([true, true, false], images.Select(image => image.IsSelected));
            Assert.Same(images[0], vm.SelectedImage);
            Assert.Equal(ImageFlag.Unflagged, images[2].Flag);
        });
    }

    private static void ClickHelp(MainWindow window)
    {
        var titleBar = window.GetVisualDescendants().OfType<HappyPhotonTitleBar>().Single();
        titleBar.FindControl<Button>("HelpAboutButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }

    private static HelpAboutDialog OpenedHelp(MainWindow window)
    {
        Dispatcher.UIThread.RunJobs();

        return Assert.IsType<HelpAboutDialog>(Assert.Single(window.OwnedWindows));
    }

    private static async Task CloseAsync(MainWindow window, HelpAboutDialog help)
    {
        help.Close();
        await TestWaits.UntilAsync(() => window.OwnedWindows.Count == 0);
    }

    private static TextBox Field(HelpAboutDialog help) => help.FindControl<TextBox>("ShortcutSearchBox")!;

    private static TabControl Tabs(HelpAboutDialog help) => help.FindControl<TabControl>("HelpAboutTabs")!;

    // A key press as the platform delivers it: text follows only a key the route left unhandled.
    private static void Type(Window window, Key key, string? text, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        KeyEventArgs? down = null;
        using var subscription = InputElement.KeyDownEvent.RouteFinished.Subscribe(
            new AnonymousObserver<RoutedEventArgs>(input =>
            {
                if (input is KeyEventArgs { Route: RoutingStrategies.Bubble } args) down = args;
            }));

        window.KeyPress(key, modifiers, PhysicalKey.None, text);
        if (text != null && down is { Handled: false }) window.KeyTextInput(text);

        if (window.IsVisible) window.KeyRelease(key, modifiers, PhysicalKey.None, text);

        Dispatcher.UIThread.RunJobs();
    }

    private static string Snapshot(MainWindowViewModel vm, ImageFile[] images) =>
        string.Join("; ", images.Select(image =>
            $"{image.FileName} {image.Flag} {image.Rating} {image.ColorLabel} selected={image.IsSelected}"))
        + $"; active={vm.SelectedImage?.FileName}; workspace={vm.WorkspaceMode}; loupe={vm.IsLoupeMode}"
        + $"; compare={vm.IsCompareMode}; fullscreen={vm.IsFullScreenMode}";

    private static async Task WithWindow(
        Func<MainWindow, MainWindowViewModel, ImageFile[], Task> run, string? updateTag = null)
    {
        using var fixture = new CatalogVmFixture("help-shortcut-search");
        using var catalog = await fixture.CreateCatalogAsync();
        await using var vm = new MainWindowViewModel(
            catalog,
            baseLoader: null,
            loadMetadataAsync: _ => Task.CompletedTask,
            updateCheckService: updateTag == null ? null : UpdateService(updateTag));
        if (updateTag != null) await vm.CheckForUpdatesCommand.ExecuteAsync(null);

        var images = new[] { "first.jpg", "second.jpg", "third.jpg" }
            .Select(name => new ImageFile(fixture.Path(name)))
            .ToArray();
        foreach (var image in images) image.CatalogId = await catalog.GetOrCreateImageAsync(image.FilePath);

        vm.Browse.SetImages(images);
        vm.SelectedImage = images[0];
        vm.Browse.ReplaceSelection(new HashSet<ImageFile> { images[0], images[1] });
        vm.ShowWorkspaceReady(MainWindowViewModel.CurrentFirstRunExperienceVersion);

        var window = new MainWindow { Width = 1400, Height = 900 };
        using var scope = TestUiScope.ForMainWindow(window, vm);
        HeadlessSettle.Layout(window);

        try
        {
            await run(window, vm, images);
        }
        finally
        {
            foreach (var owned in window.OwnedWindows.ToArray()) owned.Close();

            Dispatcher.UIThread.RunJobs();
        }
    }

    private static UpdateCheckService UpdateService(string tag) =>
        new(
            "1.0.0-beta.1+revision",
            "https://github.com/seasalim/happy-photon",
            (_, _) => Task.FromResult(
                $$"""{"tag_name":"{{tag}}","html_url":"https://github.com/seasalim/happy-photon/releases/tag/{{tag}}"}"""));
}
