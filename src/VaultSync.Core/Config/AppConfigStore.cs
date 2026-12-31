using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Text.Json;
using System.Threading.Tasks;
using VaultSync.Core.Services;


namespace VaultSync.Core.Config
{
    public static class AppConfigStore
    {
        private const int ConfigWriteMaxAttempts = 5;
        private const int ConfigWriteInitialDelayMs = 40;
        private const int ConfigReadMaxAttempts = 5;
        private const int ConfigReadInitialDelayMs = 25;

        private static readonly SemaphoreSlim SaveGate = new(1, 1);
        private static readonly object LastKnownGoodGate = new();
        private static readonly object ConfigPathGate = new();
        private static string? TestConfigDirOverride;
        private static int _firstLoadState; // 0=unknown, 1=missing config, 2=existing config

        private static string ConfigDir
        {
            get
            {
                lock (ConfigPathGate)
                {
                    return TestConfigDirOverride ?? ResolveConfigDir();
                }
            }
        }

        private static string ConfigFilePath =>
            Path.Combine(ConfigDir, "appsettings.json");

        private static string ConfigBackupFilePath =>
            Path.Combine(ConfigDir, "appsettings.bak.json");

        private static AppConfig? LastKnownGoodConfig;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public static bool WasConfigMissingOnFirstLoad => Volatile.Read(ref _firstLoadState) == 1;

        public static IDisposable UseDirectoryForTests(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("Config directory is required.", nameof(directory));

            string fullPath = Path.GetFullPath(directory);
            PrivateDataPermissions.EnsureDirectory(fullPath);

            string? previousOverride;
            lock (ConfigPathGate)
            {
                previousOverride = TestConfigDirOverride;
                TestConfigDirOverride = fullPath;
            }

            ResetRuntimeStateForTests();
            return new TestConfigDirectoryScope(previousOverride);
        }

        public static AppConfig GetSnapshot()
        {
            return GetLastKnownGoodClone() ?? Load();
        }

        public static AppConfig Load()
        {
            try
            {
                AppConfig cfg;

                // If config file does not exist, create a new default config
                if (!File.Exists(ConfigFilePath))
                {
                    TrySetFirstLoadState(missingConfig: true);
                    cfg = new AppConfig();
                }
                else
                {
                    TrySetFirstLoadState(missingConfig: false);
                    cfg = LoadBestAvailableConfig();
                }

                // ----- Ensure DbPath is always set -----
                if (string.IsNullOrWhiteSpace(cfg.DbPath))
                {
                    cfg.DbPath = GetDefaultDbPath();

                    // Save updated config with the new DbPath (best-effort; ignore failures so app can still run)
                    try
                    {
                        Save(cfg);
                    }
                    catch (Exception ex)
                    {
                        RecordConfigDiagnostic("Failed to persist default DbPath", ex);
                    }
                }

                RememberLastKnownGood(cfg);
                RuntimeLog.UpdateFromConfig(cfg);
                return cfg;
            }
            catch (Exception ex)
            {
                // On any error, fall back to defaults instead of crashing the app.
                RecordConfigDiagnostic("Load failed; using fallback config", ex);
                AppConfig fallback = GetLastKnownGoodClone() ?? new AppConfig();

                // Ensure fallback also receives a default DbPath
                fallback.DbPath = GetDefaultDbPath();

                RuntimeLog.UpdateFromConfig(fallback);
                return fallback;
            }
        }

        /// <summary>Read configuration for an inspection command without persisting defaults or emitting diagnostics to stdout.</summary>
        public static AppConfig ReadForInspection()
        {
            if (!File.Exists(ConfigFilePath) && !File.Exists(ConfigBackupFilePath))
                return new AppConfig();

            try
            {
                return JsonSerializer.Deserialize<AppConfig>(ReadConfigWithRetry(ConfigFilePath), JsonOptions)
                    ?? throw new InvalidDataException("Configuration is empty.");
            }
            catch (Exception primaryError) when (primaryError is IOException or JsonException or InvalidDataException)
            {
                if (!File.Exists(ConfigBackupFilePath))
                    throw new InvalidDataException("Configuration cannot be read for inspection.", primaryError);
                try
                {
                    return JsonSerializer.Deserialize<AppConfig>(ReadConfigWithRetry(ConfigBackupFilePath), JsonOptions)
                        ?? throw new InvalidDataException("Backup configuration is empty.");
                }
                catch (Exception backupError) when (backupError is IOException or JsonException or InvalidDataException)
                {
                    throw new InvalidDataException("Configuration and its backup cannot be read for inspection.", backupError);
                }
            }
        }

        private static void TrySetFirstLoadState(bool missingConfig)
        {
            int state = missingConfig ? 1 : 2;
            Interlocked.CompareExchange(ref _firstLoadState, state, 0);
        }

        public static void Save(AppConfig config)
        {
            SaveAsync(config).GetAwaiter().GetResult();
        }

        public static Task SaveAsync(AppConfig config, CancellationToken ct = default) =>
            SaveCoreAsync(config, null, 0, ct);

        // Only explicit edits can replace a committed collection. Ordinary settings
        // saves always take the current collection, including an intentional removal.
        public static Task UpdateProjectRootsAsync(IEnumerable<ProjectRootConfig> roots,
            long expectedRevision, CancellationToken ct = default) =>
            SaveCoreAsync(null, ProjectRootConfig.Validate(roots), expectedRevision, ct);

        private static async Task SaveCoreAsync(AppConfig? config, List<ProjectRootConfig>? edits,
            long expectedRevision, CancellationToken ct)
        {
            PrivateDataPermissions.EnsureDirectory(ConfigDir);
            await SaveGate.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                using var lease = await AcquireWriteLeaseAsync(ct).ConfigureAwait(false);
                var current = TryLoadPersistedConfigForPreservation(ConfigFilePath);
                if (edits is not null)
                {
                    if (current is null && File.Exists(ConfigFilePath))
                        throw new InvalidDataException("Cannot edit roots in an unreadable configuration.");
                    config = current ?? new AppConfig();
                    if (config.ProjectRootsRevision != expectedRevision)
                        throw new InvalidOperationException("Project locations changed. Reload before editing.");
                    if (current is { ProjectRoots: null })
                    {
                        string backup = Path.Combine(ConfigDir, "appsettings.before-project-roots.json");
                        if (!File.Exists(backup))
                        {
                            File.Copy(ConfigFilePath, backup);
                            PrivateDataPermissions.RestrictFile(backup);
                        }
                    }
                    config.ProjectRoots = edits;
                    config.ProjectRootsRevision = checked(expectedRevision + 1);
                }
                else
                {
                    ArgumentNullException.ThrowIfNull(config);
                    var saved = current ?? TryLoadPersistedConfigForPreservation(ConfigBackupFilePath)
                        ?? GetLastKnownGoodClone();
                    if (saved?.ProjectRoots is not null)
                    {
                        config.ProjectRoots = ProjectRootConfig.Validate(saved.ProjectRoots);
                        config.ProjectRootsRevision = saved.ProjectRootsRevision;
                    }
                    else if (config.ProjectRoots is not null)
                    {
                        config.ProjectRoots = ProjectRootConfig.Validate(config.ProjectRoots);
                    }
                    else if (string.IsNullOrWhiteSpace(config.ProjectsRoot))
                        config.ProjectsRoot = saved?.ProjectsRoot?.Trim() ?? string.Empty;
                }
                PreserveMetadataImportCache(config);
                PreserveMetadataMergeBases(config);
                await WriteConfigWithRetryAsync(JsonSerializer.Serialize(config, JsonOptions), ct).ConfigureAwait(false);
                RememberLastKnownGood(config);
                RuntimeLog.UpdateFromConfig(config);
            }
            finally
            {
                SaveGate.Release();
            }
        }

        private static async Task<FileStream> AcquireWriteLeaseAsync(CancellationToken ct)
        {
            for (int attempt = 1; ; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    return File.Open(Path.Combine(ConfigDir, "appsettings.lock"),
                        FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                }
                catch (IOException) when (attempt < ConfigWriteMaxAttempts)
                {
                    await Task.Delay(ConfigWriteInitialDelayMs * attempt, ct).ConfigureAwait(false);
                }
            }
        }

        public static string GetDefaultDbPath()
        {
            return Path.Combine(GetDefaultDataDir(), "vaultsync.db");
        }

        /// <summary>Resolve the default database location without creating its directory.</summary>
        public static string GetDefaultDbPathForInspection()
        {
            string directory = ResolveIsolatedConfigDir() ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VaultSync");
            return Path.Combine(directory, "vaultsync.db");
        }

        public static string ResolveDbPath(AppConfig? config = null)
        {
            AppConfig cfg = config ?? GetSnapshot();
            return string.IsNullOrWhiteSpace(cfg.DbPath)
                ? GetDefaultDbPath()
                : cfg.DbPath;
        }

        private static async Task WriteConfigWithRetryAsync(string json, CancellationToken ct)
        {
            int delay = ConfigWriteInitialDelayMs;
            for (int attempt = 1; ; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    WriteConfigOnce(json);
                    return;
                }
                catch (IOException) when (attempt < ConfigWriteMaxAttempts)
                {
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                    delay *= 2;
                }
            }
        }

        private static void WriteConfigOnce(string json)
        {
            string tempPath = Path.Combine(ConfigDir, $"appsettings.tmp.{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(tempPath, json);
                if (File.Exists(ConfigFilePath))
                {
                    File.Replace(tempPath, ConfigFilePath, ConfigBackupFilePath, ignoreMetadataErrors: true);
                }
                else
                {
                    File.Move(tempPath, ConfigFilePath);
                }

                PrivateDataPermissions.RestrictFile(ConfigFilePath);
                if (File.Exists(ConfigBackupFilePath))
                    PrivateDataPermissions.RestrictFile(ConfigBackupFilePath);
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }

        private static string ReadConfigWithRetry(string path)
        {
            int delay = ConfigReadInitialDelayMs;

            for (int attempt = 1; attempt <= ConfigReadMaxAttempts; attempt++)
            {
                try
                {
                    using var fs = new FileStream(
                        path,
                        FileMode.Open,
                        FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete);
                    using var reader = new StreamReader(fs);
                    return reader.ReadToEnd();
                }
                catch (IOException) when (attempt < ConfigReadMaxAttempts)
                {
                    Thread.Sleep(delay);
                    delay *= 2;
                }
            }

            return File.ReadAllText(path);
        }

        private static string GetDefaultDataDir()
        {
            string? isolatedConfigDir = ResolveIsolatedConfigDir();
            if (!string.IsNullOrWhiteSpace(isolatedConfigDir))
            {
                PrivateDataPermissions.EnsureDirectory(isolatedConfigDir);
                return isolatedConfigDir;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "VaultSync");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static AppConfig LoadBestAvailableConfig()
        {
            try
            {
                string json = ReadConfigWithRetry(ConfigFilePath);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            }
            catch (Exception primaryEx)
            {
                RecordConfigDiagnostic("Primary config load failed", primaryEx);
                if (File.Exists(ConfigBackupFilePath))
                {
                    try
                    {
                        string backupJson = ReadConfigWithRetry(ConfigBackupFilePath);
                        AppConfig config = JsonSerializer.Deserialize<AppConfig>(backupJson, JsonOptions) ?? new AppConfig();
                        RecordConfigDiagnostic("Loaded backup config after primary config failure");
                        return config;
                    }
                    catch (Exception backupEx)
                    {
                        RecordConfigDiagnostic("Backup config load failed", backupEx);
                        AppConfig? cached = GetLastKnownGoodClone();
                        if (cached is not null)
                        {
                            RecordConfigDiagnostic("Using last-known-good config after backup config failure");
                            return cached;
                        }
                    }
                }

                AppConfig? fallback = GetLastKnownGoodClone();
                if (fallback is not null)
                {
                    RecordConfigDiagnostic("Using last-known-good config after primary config failure");
                    return fallback;
                }

                throw;
            }
        }

        private static void RecordConfigDiagnostic(string message, Exception? ex = null)
        {
            string detail = ex is null
                ? message
                : $"{message}: {ex.GetType().Name} - {ex.Message}";

            Console.WriteLine($"[AppConfigStore] {detail}");
        }

        private static void PreserveMetadataImportCache(AppConfig config)
        {
            config.Advanced ??= new AdvancedConfig();
            config.Advanced.MetadataImportCache ??= new MetadataImportCacheConfig();
            if (config.Advanced.MetadataImportCache.Sources.Count > 0)
                return;

            AppConfig? persisted = TryLoadPersistedConfigForPreservation(ConfigFilePath)
                            ?? TryLoadPersistedConfigForPreservation(ConfigBackupFilePath)
                            ?? GetLastKnownGoodClone();
            List<MetadataImportSourceStamp>? persistedSources = persisted?
                .Advanced?
                .MetadataImportCache?
                .Sources;
            if (persistedSources is not { Count: > 0 })
                return;

            config.Advanced.MetadataImportCache.Sources = CloneMetadataImportSources(persistedSources);
            RuntimeLog.WriteVerbose("[Config] Save preserved metadata import cache because the pending save had no cache entries.");
        }

        private static List<MetadataImportSourceStamp> CloneMetadataImportSources(IEnumerable<MetadataImportSourceStamp> sources)
        {
            return sources
                .Select(source => new MetadataImportSourceStamp
                {
                    SourceKey = source.SourceKey,
                    SourcePath = source.SourcePath,
                    SourceMachineId = source.SourceMachineId,
                    StoreUpdatedUtc = source.StoreUpdatedUtc,
                    StoreSchemaVersion = source.StoreSchemaVersion,
                    StoreFileLengthBytes = source.StoreFileLengthBytes,
                    StoreFileUpdatedUtc = source.StoreFileUpdatedUtc,
                    StoreSidecarStamp = source.StoreSidecarStamp,
                    ImportedUtc = source.ImportedUtc,
                    ProjectCount = source.ProjectCount,
                    SnapshotCount = source.SnapshotCount,
                    BackupCount = source.BackupCount,
                    TombstoneCount = source.TombstoneCount,
                    ProjectExternalIds = [.. source.ProjectExternalIds],
                    SnapshotExternalIds = [.. source.SnapshotExternalIds],
                    BackupExternalIds = [.. source.BackupExternalIds]
                })
                .ToList();
        }

        private static void PreserveMetadataMergeBases(AppConfig config)
        {
            config.Advanced ??= new AdvancedConfig();
            config.Advanced.ProjectMetadataMergeBases ??= [];
            AppConfig? persisted = TryLoadPersistedConfigForPreservation(ConfigFilePath)
                            ?? TryLoadPersistedConfigForPreservation(ConfigBackupFilePath)
                            ?? GetLastKnownGoodClone();
            List<ProjectMetadataMergeBaseRecord>? persistedBases = persisted?.Advanced?.ProjectMetadataMergeBases;
            if (persistedBases is not { Count: > 0 })
                return;

            int preserved = 0;
            foreach (ProjectMetadataMergeBaseRecord item in persistedBases)
            {
                ProjectMetadataMergeBaseRecord? pending = config.Advanced.ProjectMetadataMergeBases.FirstOrDefault(candidate =>
                    string.Equals(candidate.SourceKey, item.SourceKey, StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(candidate.ProjectExternalId, item.ProjectExternalId, StringComparison.OrdinalIgnoreCase));
                if (pending is not null && (pending.Revision > item.Revision ||
                    (pending.Revision == item.Revision && string.CompareOrdinal(pending.UpdatedUtc, item.UpdatedUtc) >= 0)))
                {
                    continue;
                }

                if (pending is not null)
                    config.Advanced.ProjectMetadataMergeBases.Remove(pending);
                config.Advanced.ProjectMetadataMergeBases.Add(CloneMetadataMergeBase(item));
                preserved++;
            }

            if (preserved > 0)
                RuntimeLog.WriteVerbose($"[Config] Save preserved {preserved} newer metadata merge base(s) from durable config.");
        }

        private static ProjectMetadataMergeBaseRecord CloneMetadataMergeBase(ProjectMetadataMergeBaseRecord item) => new()
        {
            SourceKey = item.SourceKey,
            ProjectExternalId = item.ProjectExternalId,
            Revision = item.Revision,
            WriterMachineId = item.WriterMachineId,
            UpdatedUtc = item.UpdatedUtc,
            Values = new ProjectMetadataConflictValues
            {
                AvatarColor = item.Values.AvatarColor,
                EncryptionPolicy = item.Values.EncryptionPolicy,
                PreferredDestinationId = item.Values.PreferredDestinationId,
                RestoreMode = item.Values.RestoreMode,
                VerificationPolicy = item.Values.VerificationPolicy,
                AutoBackupEnabled = item.Values.AutoBackupEnabled,
                Tags = item.Values.Tags
            },
            FieldProvenance = (item.FieldProvenance ?? new Dictionary<string, ProjectMetadataFieldProvenance>())
                .ToDictionary(
                    pair => pair.Key,
                    pair => new ProjectMetadataFieldProvenance
                    {
                        WriterMachineId = pair.Value.WriterMachineId,
                        Revision = pair.Value.Revision,
                        UpdatedUtc = pair.Value.UpdatedUtc
                    },
                    StringComparer.Ordinal)
        };

        private static AppConfig? TryLoadPersistedConfigForPreservation(string path)
        {
            if (!File.Exists(path))
                return null;

            try
            {
                string json = ReadConfigWithRetry(path);
                return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        private static void RememberLastKnownGood(AppConfig config)
        {
            AppConfig clone = CloneConfig(config);
            lock (LastKnownGoodGate)
            {
                LastKnownGoodConfig = clone;
            }
        }

        private static AppConfig? GetLastKnownGoodClone()
        {
            lock (LastKnownGoodGate)
            {
                return LastKnownGoodConfig is null ? null : CloneConfig(LastKnownGoodConfig);
            }
        }

        private static AppConfig CloneConfig(AppConfig config)
        {
            string json = JsonSerializer.Serialize(config, JsonOptions);
            return JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
        }

        private static void ResetRuntimeStateForTests()
        {
            Volatile.Write(ref _firstLoadState, 0);
            lock (LastKnownGoodGate)
            {
                LastKnownGoodConfig = null;
            }
        }

        private sealed class TestConfigDirectoryScope(string? previousOverride) : IDisposable
        {
            private bool _disposed;

            public void Dispose()
            {
                if (_disposed)
                    return;

                RestoreTestConfigDirOverride(previousOverride);
                ResetRuntimeStateForTests();
                _disposed = true;
            }

            private static void RestoreTestConfigDirOverride(string? previousOverride)
            {
                lock (ConfigPathGate)
                {
                    TestConfigDirOverride = previousOverride;
                }
            }
        }

        private static string ResolveConfigDir()
        {
            string? isolatedConfigDir = ResolveIsolatedConfigDir();
            if (!string.IsNullOrWhiteSpace(isolatedConfigDir))
                return isolatedConfigDir;

            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".vaultsync");
        }

        private static string? ResolveIsolatedConfigDir()
        {
            lock (ConfigPathGate)
            {
                if (!string.IsNullOrWhiteSpace(TestConfigDirOverride))
                    return TestConfigDirOverride;
            }

            string? overrideDir = Environment.GetEnvironmentVariable("VAULTSYNC_CONFIG_DIR");
            if (!string.IsNullOrWhiteSpace(overrideDir))
                return Path.GetFullPath(overrideDir);

            if (IsRunningUnderTest())
            {
                return Path.Combine(
                    Path.GetTempPath(),
                    "vaultsync-test-config",
                    Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
            }

            return null;
        }

        private static bool IsRunningUnderTest()
        {
            string entryName = Assembly.GetEntryAssembly()?.GetName().Name ?? string.Empty;
            if (entryName.Contains("test", StringComparison.OrdinalIgnoreCase))
                return true;

            string baseDir = AppContext.BaseDirectory ?? string.Empty;
            return baseDir.Contains("test", StringComparison.OrdinalIgnoreCase);
        }
    }
}
