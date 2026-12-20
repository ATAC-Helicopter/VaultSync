using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;

namespace VaultSync.Core.Services
{
    /// <summary>
    /// Lightweight representation of a discovered project.
    /// For now we only expose what the UI/CLI need to list and select.
    /// Later we can enrich this with snapshot stats from the DB.
    /// </summary>
    public sealed record DiscoveredProject(
        string Name,
        string Path,
        DateTime? LastSnapshotTime,
        long? LastSnapshotSizeBytes)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public int RegisteredId { get; init; }
        public string? RootId { get; init; }
        [System.Text.Json.Serialization.JsonIgnore]
        public DirectoryIdentity? Identity { get; init; }
    }

    public enum RootScanState { Available, Offline, AccessDenied, Invalid, Partial, TimedOut, Unknown }
    public sealed record RootScan(string RootId, RootScanState State, string? Error = null);
    public sealed record DiscoveryResult(IReadOnlyList<DiscoveredProject> Projects, IReadOnlyList<RootScan> Roots);

    public interface IProjectDiscoveryService
    {
        /// <summary>
        /// Discover projects based on the configured ProjectsRoot.
        /// This is intentionally fast and side-effect free.
        /// </summary>
        Task<IReadOnlyList<DiscoveredProject>> DiscoverAsync(
            AppConfig config,
            CancellationToken cancellationToken = default);
    }

    public sealed class ProjectDiscoveryService : IProjectDiscoveryService
    {
        // Timed-out kernel calls keep their slot until they actually return.
        private static readonly SemaphoreSlim Workers = new(4, 4);
        private readonly IFilesystemIdentityService _identity;
        private readonly TimeSpan _timeout;

        public ProjectDiscoveryService() : this(new FilesystemIdentityService(), TimeSpan.FromSeconds(10)) { }

        public ProjectDiscoveryService(IFilesystemIdentityService identity, TimeSpan timeout)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);
            _identity = identity;
            _timeout = timeout;
        }

        public async Task<IReadOnlyList<DiscoveredProject>> DiscoverAsync(
            AppConfig config, CancellationToken cancellationToken = default)
        {
            var result = await ScanAsync(config, cancellationToken).ConfigureAwait(false);
            return result.Projects;
        }

        public async Task<DiscoveryResult> ScanAsync(AppConfig config, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var roots = config.GetProjectRoots();
            if (config.ProjectRoots is null && roots.Count == 0)
                roots = [ProjectRootConfig.Legacy(GetDefaultRoot())];

            var scans = await Task.WhenAll(roots.Where(r => r.Enabled)
                .Select(r => ScanBoundedAsync(r, cancellationToken))).ConfigureAwait(false);
            var seen = new HashSet<DirectoryIdentity>();
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var projects = new List<DiscoveredProject>();
            foreach (var scan in scans)
            {
                foreach (var project in scan.Projects)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (paths.Add(project.Path) && (project.Identity is not { } id || seen.Add(id)))
                        projects.Add(project);
                }
            }
            return new(projects, scans.Select(s => s.Status).ToArray());
        }

        private sealed record ScanResult(RootScan Status, List<DiscoveredProject> Projects);

        private async Task<ScanResult> ScanBoundedAsync(ProjectRootConfig root, CancellationToken ct)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(_timeout);
            var token = deadline.Token;
            try
            {
                await Workers.WaitAsync(token).ConfigureAwait(false);
                var worker = Task.Run(() =>
                {
                    try { return Scan(root, token); }
                    finally { Workers.Release(); }
                }, CancellationToken.None);
                return await worker.WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return new(new(root.Id, RootScanState.TimedOut), []);
            }
        }

        private ScanResult Scan(ProjectRootConfig root, CancellationToken ct)
        {
            var projects = new List<DiscoveredProject>();
            try
            {
                ct.ThrowIfCancellationRequested();
                foreach (var path in Directory.EnumerateDirectories(root.Path))
                {
                    ct.ThrowIfCancellationRequested();
                    projects.Add(new(Path.GetFileName(path), path, null, null)
                    {
                        RootId = root.Id, Identity = _identity.Observe(path)
                    });
                }
                return new(new(root.Id, RootScanState.Available), projects);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                var state = projects.Count > 0 ? RootScanState.Partial : ex switch
                {
                    UnauthorizedAccessException => RootScanState.AccessDenied,
                    DirectoryNotFoundException or DriveNotFoundException => RootScanState.Offline,
                    ArgumentException or NotSupportedException => RootScanState.Invalid,
                    _ => RootScanState.Unknown
                };
                return new(new(root.Id, state, ex.Message), projects);
            }
        }

        public static IEnumerable<ProjectRootConfig> DistinctMetadataRoots(AppConfig config)
        {
            var identity = new FilesystemIdentityService();
            var seen = new HashSet<DirectoryIdentity>();
            foreach (var root in config.GetProjectRoots().Where(r => r.Enabled))
            {
                if (identity.Observe(root.Path) is { } id && seen.Add(id))
                    yield return root;
            }
        }

        private static string GetDefaultRoot()
        {
#if WINDOWS
            var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return Path.Combine(docs, "Projects");
#else
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            return Path.Combine(home, "Projects");
#endif
        }
    }
}