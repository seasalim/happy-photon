using HappyPhoton.Services;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class SqliteEngineVersionTests : IDisposable
{
    private static readonly Version MinimumVersion = new(3, 54, 1);

    private readonly TemporaryDirectory _root = new("sqlite-version");

    [Fact]
    public async Task CatalogEngine_ReportsPinnedMinimumVersionOrLater()
    {
        using var catalog = new CatalogService(_root.Path) { SkipSnapshotSweep = true };
        await catalog.InitializeAsync();
        var reported = await catalog.GetSqliteVersionAsync();
        var parsed = Version.TryParse(reported, out var version);

        Assert.True(parsed, $"Catalog reported an unparseable SQLite version: '{reported}'.");
        Assert.NotNull(version);
        Assert.True(
            version >= MinimumVersion,
            $"Expected SQLite engine {MinimumVersion} or later, but catalog opened {version}.");
    }

    public void Dispose() => _root.Dispose();
}
