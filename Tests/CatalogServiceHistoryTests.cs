using HappyPhoton.Models;
using HappyPhoton.Services;
using Microsoft.Data.Sqlite;
using Xunit;

namespace HappyPhoton.Tests;

public sealed class CatalogServiceHistoryTests : IDisposable
{
    private readonly CatalogVmFixture _fx = new("history");

    [Fact]
    public async Task VersionThreeCatalogMigratesAdditively()
    {
        using (var catalog = _fx.CreateCatalog())
            await catalog.InitializeAsync();
        await using (var connection = new SqliteConnection(
            $"Data Source={_fx.Path("catalog.db")};Pooling=False"))
        {
            await connection.OpenAsync();
            using var command = connection.CreateCommand();
            command.CommandText = """
                DROP TABLE edit_history;
                ALTER TABLE images DROP COLUMN history_position;
                UPDATE app_settings SET value = '3' WHERE key = 'schema_version';
                """;
            await command.ExecuteNonQueryAsync();
        }

        using (var reopened = _fx.CreateCatalog())
            await reopened.InitializeAsync();

        await using var inspection = new SqliteConnection(
            $"Data Source={_fx.Path("catalog.db")};Pooling=False");
        await inspection.OpenAsync();
        using var probe = inspection.CreateCommand();
        probe.CommandText = """
            SELECT value FROM app_settings WHERE key = 'schema_version';
            SELECT COUNT(*) FROM pragma_table_info('images')
            WHERE name = 'history_position';
            """;
        using var reader = await probe.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("4", reader.GetString(0));
        Assert.True(await reader.NextResultAsync());
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt32(0));
    }

    [Fact]
    public async Task AppendLoadTruncateAndClearRoundTrip()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        var id = await catalog.GetOrCreateImageAsync(_fx.Path("photo.jpg"));
        var original = new EditSettings();
        var first = new EditSettings { Exposure = 1 };
        await catalog.SaveEditSettingsWithHistoryAsync(id, first,
            new CatalogEditHistoryMutation(-1,
            [
                new(0, "Original", original),
                new(1, "Exposure +1.00", first)
            ], 1));

        var loaded = await catalog.LoadEditHistoryAsync(id);
        Assert.Equal(1, loaded.Position);
        Assert.Equal(["Original", "Exposure +1.00"],
            loaded.Entries.Select(entry => entry.Label));

        var replacement = new EditSettings { Contrast = 10 };
        await catalog.SaveEditSettingsWithHistoryAsync(id, replacement,
            new CatalogEditHistoryMutation(0,
                [new(1, "Contrast +10", replacement)], 1));
        loaded = await catalog.LoadEditHistoryAsync(id);
        Assert.Equal(["Original", "Contrast +10"],
            loaded.Entries.Select(entry => entry.Label));

        await catalog.ClearEditHistoryAsync(id);
        loaded = await catalog.LoadEditHistoryAsync(id);
        Assert.Empty(loaded.Entries);
        Assert.Equal(-1, loaded.Position);
    }

    [Fact]
    public async Task EmptyAppendMutationTruncatesAbovePosition()
    {
        using var catalog = await _fx.CreateCatalogAsync();
        var id = await catalog.GetOrCreateImageAsync(_fx.Path("trim.jpg"));
        var states = Enumerable.Range(0, 4)
            .Select(index => new CatalogEditHistoryEntry(
                index,
                index == 0 ? "Original" : $"Edit {index}",
                new EditSettings { Exposure = index }))
            .ToArray();
        await catalog.SaveEditSettingsWithHistoryAsync(id, states[^1].Settings,
            new CatalogEditHistoryMutation(-1, states, 3));

        await catalog.SaveEditSettingsWithHistoryAsync(id, states[1].Settings,
            new CatalogEditHistoryMutation(1, [], 1));

        var loaded = await catalog.LoadEditHistoryAsync(id);
        Assert.Equal(["Original", "Edit 1"],
            loaded.Entries.Select(entry => entry.Label));
        Assert.Equal(1, loaded.Position);
    }

    [Fact]
    public async Task VersionStartsEmptyAndBothDeletePathsRemoveRows()
    {
        using (var catalog = _fx.CreateCatalog())
        {
            await catalog.InitializeAsync();
            var path = _fx.Path("photo.jpg");
            var primary = await catalog.GetOrCreateImageAsync(path);
            var edited = new EditSettings { Exposure = 1 };
            await catalog.SaveEditSettingsWithHistoryAsync(primary, edited,
                new CatalogEditHistoryMutation(-1,
                [new(0, "Original", new EditSettings()), new(1, "Edit", edited)], 1));
            var version = await catalog.CreateVersionAsync(primary);
            Assert.NotNull(version);
            Assert.Empty((await catalog.LoadEditHistoryAsync(version!.CatalogId)).Entries);

            await catalog.SaveEditSettingsWithHistoryAsync(version.CatalogId, edited,
                new CatalogEditHistoryMutation(-1,
                [new(0, "Original", edited)], 0));
            await catalog.DeleteImageAsync(version.CatalogId);
            Assert.Equal(0, await CountRowsAsync(version.CatalogId));

            await catalog.DeleteFileAsync(path);
            Assert.Equal(0, await CountRowsAsync(primary));
        }
    }

    private async Task<long> CountRowsAsync(long id)
    {
        await using var connection = new SqliteConnection(
            $"Data Source={_fx.Path("catalog.db")};Pooling=False");
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM edit_history WHERE image_id = @id;";
        command.Parameters.AddWithValue("@id", id);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    public void Dispose() => _fx.Dispose();
}
