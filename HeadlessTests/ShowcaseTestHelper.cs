using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Avalonia.Threading;
using Xunit;

namespace HappyPhoton.Tests;

internal static class ShowcaseTestHelper
{
    public static void Capture(
        string scene, TestUiScope scope, PixelSize pixelSize, ThemeVariant theme,
        Action<Window>? stage = null) =>
        Capture(scene, scope.Window!, pixelSize, theme, stage, scope);

    public static void Capture(
        string scene, Window window, PixelSize pixelSize, ThemeVariant theme,
        Action<Window>? stage = null, TestUiScope? mainWindowScope = null)
    {
        ValidateScene(scene);
        var outputDirectory = Environment.GetEnvironmentVariable("HAPPY_PHOTON_MASK_LIST_BASELINE") == "1"
            ? Path.Combine(GoldenTestPaths.RepositoryRoot, "HeadlessTests", "bin", "mask-list-baseline", "base")
            : Path.GetFullPath(Path.Combine(GoldenTestPaths.RepositoryRoot, "artifacts", "shots"));
        var outputPath = Path.GetFullPath(
            Path.Combine(outputDirectory, $"{scene}.png"));
        var pathComparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (!string.Equals(
                Path.GetDirectoryName(outputPath),
                outputDirectory,
                pathComparison))
        {
            throw new ArgumentException(
                "The scene path must be an immediate child of artifacts/shots.",
                nameof(scene));
        }

        window.Width = pixelSize.Width;
        window.Height = pixelSize.Height;
        using var scope = mainWindowScope ?? new TestUiScope(window, theme);
        using var themeScope = new TestUiScope(theme: theme);
        // test-teardown-policy: allow - using scope owns the caller-transferred MainWindow binding.
        if (mainWindowScope is not null) scope.Show();
        Dispatcher.UIThread.RunJobs();
        if (stage is not null)
        {
            stage(window);
            Dispatcher.UIThread.RunJobs();
        }

        CaptureShot(window, $"{scene}.png", pixelSize, outputDirectory);
    }

    // Renders a window the caller has already staged, checks the frame (and its size when
    // given) and saves it with SaveShot. The caller keeps the window and its scope.
    public static void CaptureShot(Window window, string fileName, PixelSize? size = null, string? directory = null)
    {
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (size is { } expected) Assert.Equal(expected, frame.PixelSize);
        SaveShot(frame, fileName, directory);
    }

    // Saves a frame the caller captured from a window it owns, as artifacts/shots/<fileName>
    // unless another directory is given; returns the file's path.
    public static string SaveShot(Bitmap frame, string fileName, string? directory = null)
    {
        directory ??= Path.Combine(GoldenTestPaths.RepositoryRoot, "artifacts", "shots");
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, fileName);
        frame.Save(path, PngBitmapEncoderOptions.Default);

        return path;
    }

    /// <summary>Pumps rendering and dispatcher timers until the observed state settles.</summary>
    public static void Settle(Func<bool> settled, string what)
    {
        var deadline = DateTime.UtcNow + TestWaits.Condition;

        while (DateTime.UtcNow < deadline)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            // RunJobs promotes due timers only after executing a job. A render tick
            // with no visual changes can leave no active jobs, starving MediaContext's
            // animation timer. Always give the dispatcher a job to promote timers from.
            Dispatcher.UIThread.Post(static () => { }, DispatcherPriority.Background);
            Dispatcher.UIThread.RunJobs();
            if (settled()) return;
            Thread.Sleep(10);
        }

        Assert.True(settled(), $"{what} never settled.");
    }

    public static void SettleExpanderChevrons(Control root)
    {
        var chevrons = root.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
            .Where(path => path.Name == "ExpandCollapseChevron" && path.IsEffectivelyVisible).ToArray();
        Assert.NotEmpty(chevrons);
        // Fluent animates newly attached headers too. Capturing the first frame can
        // freeze a partly rotated chevron even when the content layout is settled.
        Settle(() => chevrons.All(path =>
        {
            var rotation = Assert.IsType<RotateTransform>(path.RenderTransform);
            var expander = path.GetVisualAncestors().OfType<Expander>().First();
            var angle = expander.Classes.Contains("compact-chevron")
                ? expander.IsExpanded ? 0 : 90
                : expander.IsExpanded ? 180 : 0;
            return rotation.Angle == angle;
        }), "Expander chevrons");
    }

    private static void ValidateScene(string scene)
    {
        if (string.IsNullOrEmpty(scene) || scene.Any(character =>
                character != '-' &&
                (character < '0' || character > '9') &&
                (character < 'a' || character > 'z')))
        {
            throw new ArgumentException(
                "Scene names may contain only lowercase letters, digits, and hyphens.",
                nameof(scene));
        }
    }
}
