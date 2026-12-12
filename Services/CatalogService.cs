using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using HappyPhoton.Models;

namespace HappyPhoton.Services;

/// <summary>
/// SQLite-based catalog service for centralized storage of edit settings,
/// thumbnails, previews, and application settings.
/// </summary>
public partial class CatalogService : IDisposable
{
    private const string CatalogFolderName = "Happy Photon Catalog";
    private const string DatabaseFileName = "catalog.db";
    private static readonly string DefaultEditSettingsJson =
        EditSettingsJson.Serialize(new EditSettings());

    private string? _catalogPath;
    private string? _cachePath;
    private string? _databasePath;
    private AppDataLocations? _locations;
    private CatalogIdentity? _identity;
    private long _lastStampedMaxImageId;
    private readonly bool _explicitPath;
    private readonly SemaphoreSlim _connectionGate = new(1, 1);
    private readonly HashSet<long> _editSettingsWarnings = new();
    private SqliteConnection? _connection;
    private bool _initialized;

    /// <summary>Gets the catalog root directory path.</summary>
    public string CatalogPath => _catalogPath ?? GetDefaultCatalogPath();
    public string CachePath => _cachePath ?? CatalogPath;
    public string TemporaryAssetsPath =>
        Path.Combine(CachePath, "assets", "tmp");
    internal bool HasExplicitPath => _explicitPath;

    public CatalogService()
    {
    }

    public CatalogService(string catalogPath)
    {
        var normalized = Path.GetFullPath(catalogPath);
        _catalogPath = normalized;
        _cachePath = normalized;
        _databasePath = Path.Combine(normalized, DatabaseFileName);
        _locations = new AppDataLocations(
            normalized,
            normalized,
            AppDataLocationOrigin.Persisted,
            AppDataLocationOrigin.Persisted,
            AppDataLocationTopology.LegacyCoLocated);
        _explicitPath = true;
    }

    private static string GetDefaultCatalogPath()
    {
        var picturesPath = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (string.IsNullOrEmpty(picturesPath))
        {
            picturesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
        }
        return Path.Combine(picturesPath, CatalogFolderName);
    }

    /// <summary>Initializes the catalog database and directory structure.</summary>
    public async Task InitializeAsync()
    {
        var locations = _locations ?? new AppDataLocations(
            GetDefaultCatalogPath(),
            GetDefaultCatalogPath(),
            AppDataLocationOrigin.AdoptedDefault,
            AppDataLocationOrigin.AdoptedDefault,
            AppDataLocationTopology.LegacyCoLocated);
        await InitializeAsync(locations);
    }

    public async Task InitializeAsync(AppDataLocations locations)
    {
        ArgumentNullException.ThrowIfNull(locations);
        await _connectionGate.WaitAsync();
        try
        {
            if (_initialized) return;

            if (_explicitPath)
            {
                AppDataRootOwnership.Claim(locations.CatalogRoot);
            }
            else if (!Directory.Exists(locations.CatalogRoot))
            {
                throw new DirectoryNotFoundException(
                    $"The catalog location '{locations.CatalogRoot}' is missing.");
            }
            else if (File.Exists(Path.Combine(
                         locations.CatalogRoot, AppDataRootOwnership.MarkerFileName)) ||
                     File.Exists(locations.DatabasePath))
            {
                // Opening is non-destructive and the pointer is the record of the
                // claim: a marker lost to a backup restore or a downgraded-build run
                // is re-written here. The catalog signature gates the re-mark so a
                // hand-edited pointer cannot claim an arbitrary folder, and a marker
                // with foreign contents still refuses. Destructive operations keep
                // their own AssertAppOwned.
                AppDataRootOwnership.Claim(locations.CatalogRoot);
            }
            else
            {
                AppDataRootOwnership.AssertAppOwned(locations.CatalogRoot);
            }
            if (!Directory.Exists(locations.CacheRoot))
            {
                AppDataRootOwnership.ClaimFresh(locations.CacheRoot);
            }
            else if (File.Exists(Path.Combine(
                         locations.CacheRoot, AppDataRootOwnership.MarkerFileName)) ||
                     Directory.Exists(locations.AssetsRoot) ||
                     !Directory.EnumerateFileSystemEntries(locations.CacheRoot).Any())
            {
                AppDataRootOwnership.Claim(locations.CacheRoot);
            }
            else
            {
                AppDataRootOwnership.AssertAppOwned(locations.CacheRoot);
            }

            _locations = locations;
            _catalogPath = locations.CatalogRoot;
            _cachePath = locations.CacheRoot;
            _databasePath = locations.DatabasePath;
            _identity = CatalogCacheStamp.EnsureIdentity(
                locations.CatalogRoot,
                out var identityCreated);
            Directory.CreateDirectory(Path.Combine(locations.AssetsRoot, "thumbs"));
            Directory.CreateDirectory(Path.Combine(locations.AssetsRoot, "previews"));
            Directory.CreateDirectory(Path.Combine(locations.AssetsRoot, "rendered-thumbs"));
            var temporaryAssetsPath = locations.TemporaryAssetsRoot;
            Directory.CreateDirectory(temporaryAssetsPath);
            foreach (var orphan in Directory.EnumerateFiles(temporaryAssetsPath))
            {
                try
                {
                    AppDataRootOwnership.AssertAppOwned(locations.CacheRoot);
                    File.Delete(orphan);
                }
                catch
                {
                }
            }

            if (!SkipSnapshotSweep)
            {
                LightroomCatalogReader.SweepOrphanedSnapshots();
            }

            if (!UpgradeWithoutBackup && !SkipUpgradeBackupForTests &&
                await CatalogUpgradeProbe.NeedsUpgradeAsync(_databasePath))
            {
                var backup = new CatalogBackupService(this);
                ConfigureUpgradeBackup?.Invoke(backup);
                backup.BeforeUpgrade();
            }

            _connection = new SqliteConnection($"Data Source={_databasePath}");
            try
            {
                await _connection.OpenAsync();
                await ApplyTestDurabilityAsync();
                await CatalogSchema.InitializeAsync(_connection);
                _lastStampedMaxImageId = await CatalogCacheStamp.CheckAndRefreshAsync(
                    _connection,
                    locations,
                    _identity,
                    identityCreated &&
                    locations.Topology == AppDataLocationTopology.LegacyCoLocated);
                _initialized = true;
            }
            catch
            {
                _connection.Close();
                SqliteConnection.ClearPool(_connection);
                _connection.Dispose();
                _connection = null;
                throw;
            }
        }
        finally
        {
            _connectionGate.Release();
        }
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
            throw new InvalidOperationException("CatalogService not initialized. Call InitializeAsync() first.");
    }

    /// <summary>Returns the SQLite engine version reported by the open catalog connection.</summary>
    internal async Task<string> GetSqliteVersionAsync()
    {
        EnsureInitialized();

        return await GatedAsync(async connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT sqlite_version();";
            var version = await cmd.ExecuteScalarAsync() as string;

            if (string.IsNullOrWhiteSpace(version))
            {
                throw new InvalidOperationException("SQLite did not report a version.");
            }

            return version;
        });
    }

    /// <summary>Gets or creates an image record by file path.</summary>
    public async Task<long> GetOrCreateImageAsync(string filePath)
    {
        EnsureInitialized();
        return await GatedAsync(async connection =>
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO images (
                    file_path, version, file_name, edit_settings, edit_version, updated_utc)
                VALUES (@path, 1, @name, @editSettings, @editVersion, @updated)
                ON CONFLICT(file_path, version) DO UPDATE SET file_name = excluded.file_name
                RETURNING id;
            ";
            cmd.Parameters.AddWithValue("@path", filePath);
            cmd.Parameters.AddWithValue("@name", Path.GetFileName(filePath));
            cmd.Parameters.AddWithValue("@editSettings", DefaultEditSettingsJson);
            cmd.Parameters.AddWithValue("@editVersion", EditSettings.CurrentVersion);
            cmd.Parameters.AddWithValue("@updated", DateTime.UtcNow.ToString("O"));

            var result = (long)(await cmd.ExecuteScalarAsync())!;
            await RefreshCacheStampAsync(result);
            return result;
        });
    }

    /// <summary>Loads catalog state for many paths in a small number of queries.</summary>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<CatalogImageState>>> LoadImageStatesAsync(
        IReadOnlyCollection<string> filePaths,
        CancellationToken cancellationToken = default)
    {
        EnsureInitialized();

        var states = new Dictionary<string, IReadOnlyList<CatalogImageState>>(
            StringComparer.OrdinalIgnoreCase);
        const int batchSize = 500;
        var paths = filePaths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        for (var offset = 0; offset < paths.Length; offset += batchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await _connectionGate.WaitAsync(cancellationToken);
            try
            {
                var count = Math.Min(batchSize, paths.Length - offset);
                using var cmd = _connection!.CreateCommand();
                var parameterNames = new string[count];
                for (var index = 0; index < count; index++)
                {
                    var name = $"@path{index}";
                    parameterNames[index] = name;
                    cmd.Parameters.AddWithValue(name, paths[offset + index]);
                }

                cmd.CommandText = $@"
                SELECT images.file_path, images.id, images.version,
                       images.version_label, images.edit_settings,
                       images.edit_version, images.flag_state, images.rating,
                       images.color_label, image_assessments.revision,
                       image_assessments.assessed_utc,
                       image_assessments.pending_axes
                FROM images
                LEFT JOIN image_assessments
                  ON image_assessments.image_id = images.id
                WHERE file_path COLLATE NOCASE IN ({string.Join(", ", parameterNames)})
                ORDER BY images.file_path COLLATE NOCASE, images.version;
            ";

                using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var path = reader.GetString(0);
                    var catalogId = reader.GetInt64(1);
                    var settings = ReadEditSettings(reader, 4, catalogId, path);
                    var flag = ReadEnumColumn(reader, 6, ImageFlag.Unflagged);
                    var rating = ReadRating(reader, 7);
                    var colorLabel = ReadEnumColumn(reader, 8, ColorLabel.None);
                    var revision = reader.IsDBNull(9) ? 0 : reader.GetInt64(9);
                    DateTime? assessedUtc = ReadUtcOrNull(reader, 10);
                    var pendingAxes = reader.IsDBNull(11)
                        ? AssessmentAxes.None
                        : (AssessmentAxes)reader.GetInt32(11);
                    var state = new CatalogImageState(
                        catalogId, reader.GetInt32(2),
                        reader.IsDBNull(3) ? null : reader.GetString(3),
                        settings, flag, rating, colorLabel, revision,
                        assessedUtc, pendingAxes);
                    if (!states.TryGetValue(path, out var existing))
                        states[path] = [state];
                    else
                        states[path] = [.. existing, state];
                }
            }
            finally
            {
                _connectionGate.Release();
            }
        }

        return states;
    }

    /// <summary>
    /// Reads an enum-backed column as a 64-bit value so that an out-of-range integer
    /// degrades to the fallback instead of overflowing, and never rewrites the row.
    /// </summary>
    private static TEnum ReadEnumColumn<TEnum>(
        SqliteDataReader reader,
        int ordinal,
        TEnum fallback)
        where TEnum : struct, Enum
    {
        if (reader.IsDBNull(ordinal)) return fallback;

        var value = reader.GetInt64(ordinal);
        return value is >= 0 and <= int.MaxValue &&
               Enum.IsDefined(typeof(TEnum), (int)value)
            ? (TEnum)Enum.ToObject(typeof(TEnum), (int)value)
            : fallback;
    }

    private EditSettings ReadEditSettings(
        SqliteDataReader reader,
        int offset,
        long catalogId,
        string filePath)
    {
        var editVersion = reader.IsDBNull(offset + 1)
            ? 0
            : reader.GetInt32(offset + 1);
        if (!EditSettingsJson.IsSupportedVersion(editVersion))
        {
            LogEditSettingsWarningOnce(
                catalogId,
                $"Unsupported edit settings version {editVersion} for '{filePath}'.");
            return new EditSettings();
        }

        if (reader.IsDBNull(offset))
        {
            LogEditSettingsWarningOnce(
                catalogId,
                $"Missing edit settings for '{filePath}'.");
            return new EditSettings();
        }

        try
        {
            var json = reader.GetString(offset);
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("version", out var versionElement) ||
                !versionElement.TryGetInt32(out var documentVersion) ||
                documentVersion != editVersion)
            {
                throw new JsonException(
                    "The edit settings document and row version markers do not match.");
            }
            var settings = EditSettingsJson.Deserialize(
                document.RootElement,
                out var wasClamped);
            if (wasClamped)
            {
                LogEditSettingsWarningOnce(
                    catalogId,
                    $"Clamped out-of-range edit settings for '{filePath}'.");
            }
            return settings;
        }
        catch (JsonException exception)
        {
            LogEditSettingsWarningOnce(
                catalogId,
                $"Invalid edit settings for '{filePath}': {exception.Message}");
            return new EditSettings();
        }
    }

    private void LogEditSettingsWarningOnce(long catalogId, string message)
    {
        if (_editSettingsWarnings.Add(catalogId))
        {
            Debug.WriteLine($"[HappyPhoton] {message}");
        }
    }

    /// <summary>Gets the cached thumbnail path for an image.</summary>
    public string GetThumbnailPath(long catalogId) => AssetPath("thumbs", catalogId);

    /// <summary>Gets the cached preview path for an image.</summary>
    public string GetPreviewPath(long catalogId) => AssetPath("previews", catalogId);

    /// <summary>Gets the accurate rendered RAW thumbnail path for an image.</summary>
    public string GetRenderedThumbnailPath(long catalogId) => AssetPath("rendered-thumbs", catalogId);

    // Assets fan out into 256 folders by the low byte of the catalog id.
    private string AssetPath(string kind, long catalogId) =>
        Path.Combine(CachePath, "assets", kind, (catalogId % 256).ToString("x2"), $"{catalogId}.jpg");

    public void Dispose()
    {
        CloseConnection();
    }

    private async Task RefreshCacheStampAsync()
    {
        var maxImageId = await CatalogCacheStamp.ReadMaxImageIdAsync(_connection!);
        await RefreshCacheStampAsync(maxImageId);
    }

    private async Task RefreshCacheStampAsync(long maxImageId)
    {
        if (maxImageId <= _lastStampedMaxImageId) return;
        await CatalogCacheStamp.RefreshAsync(
            _locations!, _identity!, maxImageId);
        _lastStampedMaxImageId = maxImageId;
    }

    private void CloseConnection()
    {
        if (_connection != null)
        {
            _connection.Close();
            SqliteConnection.ClearPool(_connection);
            _connection.Dispose();
        }
        _connection = null;
        _initialized = false;
        _lastStampedMaxImageId = 0;
    }
}
