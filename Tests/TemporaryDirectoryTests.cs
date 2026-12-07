using Xunit;

namespace HappyPhoton.Tests;

public sealed class TemporaryDirectoryTests
{
    [Fact]
    public void SweepStale_DeletesARootOnlyOnceItIsADayOld()
    {
        using var scratch = new TemporaryDirectory("sweep");
        var root = Directory.CreateDirectory(Path.Combine(scratch.Path, "left-by-a-killed-run"));
        File.WriteAllText(Path.Combine(root.FullName, "catalog.db"), "stale");
        root.Refresh();
        var staleAt = root.CreationTimeUtc + TemporaryDirectory.StaleAge;

        var early = TemporaryDirectory.SweepStale(scratch.Path, staleAt - TimeSpan.FromMinutes(1));

        Assert.Equal(0, early);
        Assert.True(Directory.Exists(root.FullName));

        var due = TemporaryDirectory.SweepStale(scratch.Path, staleAt);

        Assert.Equal(1, due);
        Assert.False(Directory.Exists(root.FullName));
    }

    [Fact]
    public void SweepStale_IgnoresAMissingParent()
    {
        using var scratch = new TemporaryDirectory("sweep");

        Assert.Equal(0, TemporaryDirectory.SweepStale(Path.Combine(scratch.Path, "missing"), DateTime.UtcNow));
    }

    [Fact]
    public void SweepStale_NeverFollowsALinkedParent()
    {
        using var scratch = new TemporaryDirectory("sweep");
        var outside = Directory.CreateDirectory(Path.Combine(scratch.Path, "outside"));
        var kept = Directory.CreateDirectory(Path.Combine(outside.FullName, "kept"));
        var link = Path.Combine(scratch.Path, "linked-parent");

        try
        {
            Directory.CreateSymbolicLink(link, outside.FullName);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or
                PlatformNotSupportedException)
        {
            Assert.Skip("This environment cannot create a directory symbolic link.");
        }

        var deleted = TemporaryDirectory.SweepStale(link, DateTime.UtcNow + TimeSpan.FromDays(365));

        Assert.Equal(0, deleted);
        Assert.True(Directory.Exists(kept.FullName));
    }

    [Fact]
    public void NewRoots_LiveUnderTheSweptParent()
    {
        using var root = new TemporaryDirectory("parent");

        Assert.Equal(TemporaryDirectory.ParentName, new DirectoryInfo(root.Path).Parent!.Name);
        Assert.StartsWith("parent-", Path.GetFileName(root.Path), StringComparison.Ordinal);
    }
}
