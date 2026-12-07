namespace HappyPhoton.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    private const int CleanupAttempts = 3;

    // Test roots live under one parent so stale ones can be swept without touching the
    // app's own happy-photon-* folders in the temp directory. The name is short because
    // catalog backups nest deeply and Windows paths are limited to 260 characters.
    internal const string ParentName = "hp-tests";

    // Far longer than any test run, which lasts seconds to minutes.
    internal static readonly TimeSpan StaleAge = TimeSpan.FromDays(1);

    private static readonly Lazy<int> StaleSweep = new(() =>
        SweepStale(System.IO.Path.Combine(System.IO.Path.GetTempPath(), ParentName), DateTime.UtcNow));

    internal Action<Exception>? CleanupFailure { get; set; }

    public string Path { get; }

    public TemporaryDirectory(string prefix = "test")
    {
        _ = StaleSweep.Value;

        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            ParentName,
            $"{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    // Deletes the roots under parent that were created at least StaleAge before utcNow,
    // and returns how many it deleted. Age is the only test of ownership: a run paused for
    // longer than StaleAge can lose its root. A linked parent is never followed, and any
    // I/O failure leaves the rest for a later run.
    internal static int SweepStale(string parent, DateTime utcNow)
    {
        var deleted = 0;

        try
        {
            var directory = new DirectoryInfo(parent);
            if (!directory.Exists || directory.LinkTarget != null) return 0;

            foreach (var root in directory.EnumerateDirectories())
            {
                if (TryDeleteStale(root, utcNow)) deleted++;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The parent changed under us; a later run sweeps again.
        }

        return deleted;
    }

    private static bool TryDeleteStale(DirectoryInfo root, DateTime utcNow)
    {
        try
        {
            if (utcNow - root.CreationTimeUtc < StaleAge) return false;

            root.Delete(recursive: true);

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        for (var attempt = 1; attempt <= CleanupAttempts; attempt++)
        {
            try
            {
                Directory.Delete(Path, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException &&
                attempt < CleanupAttempts)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(25 * attempt));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                CleanupFailure?.Invoke(exception);
                throw;
            }
        }
    }
}
