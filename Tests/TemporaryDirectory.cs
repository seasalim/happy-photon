namespace HappyPhoton.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    private const int CleanupAttempts = 3;

    internal Action<Exception>? CleanupFailure { get; set; }

    public string Path { get; }

    public TemporaryDirectory(string prefix = "test")
    {
        Path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"happy-photon-{prefix}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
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
