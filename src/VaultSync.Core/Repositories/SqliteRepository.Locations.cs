using Dapper;
using VaultSync.Core.Models;
using VaultSync.Core.Services;

namespace VaultSync.Core.Repositories;

public partial class SqliteRepository
{
    internal FileStream OpenSourceLease(int id, bool exclusive) =>
        File.Open($"{_dbPath}.project-{id}.lock", FileMode.OpenOrCreate,
            exclusive ? FileAccess.ReadWrite : FileAccess.Read, exclusive ? FileShare.None : FileShare.Read);

    public IDisposable AcquireSource(Project project)
    {
        var lease = OpenSourceLease(project.Id, exclusive: false);
        try
        {
            VerifySource(project);
            return lease;
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public bool IsExpectedSource(Project project)
    {
        using var c = Open();
        var expected = c.QuerySingleOrDefault<string>("SELECT identity FROM project_sources WHERE project_id=@Id", new { project.Id });
        return SourceAvailabilityService.Inspect(project.RootPath, expected, out _) == SourceState.Available;
    }

    public void VerifySource(Project project)
    {
        var registered = GetProjectById(project.Id);
        if (registered is null || registered.RootPath != project.RootPath ||
            (!string.IsNullOrEmpty(project.ExternalId) && project.ExternalId != registered.ExternalId))
            throw new InvalidOperationException("Project registration changed. Reload the project.");

        using var connection = Open();
        const string query = "SELECT identity FROM project_sources WHERE project_id=@Id";
        string? stored = connection.QuerySingleOrDefault<string>(query, new { project.Id });
        string actual = SourceAvailabilityService.Require(project.RootPath, stored);
        if (stored is not null) return;

        // A legacy registration has no volume evidence. Do not silently adopt
        // an empty mount point in place of a previously populated project.
        if (GetLatestLocalSnapshotForProject(project.Id) is { FileCount: > 0 } &&
            !Directory.EnumerateFileSystemEntries(project.RootPath).Any())
            throw new IOException("Empty source without a verified location. Confirm its path first.");
        connection.Execute("INSERT OR IGNORE INTO project_sources(project_id, identity) VALUES (@Id,@actual)",
            new { project.Id, actual });
        if (connection.QuerySingle<string>(query, new { project.Id }) != actual)
            throw new IOException("Concurrent project source change.");
    }

    internal void CommitLocation(Project project, string path, string identity)
    {
        using var c = Open();
        using var tx = c.BeginTransaction();
        if (c.Execute("""
            UPDATE projects SET root_path=@path
            WHERE id=@Id AND external_id=@ExternalId AND root_path=@RootPath
            """, new { path, project.Id, project.ExternalId, project.RootPath }, tx) != 1)
            throw new InvalidOperationException("Project registration changed. Reload before relocating.");
        c.Execute("""
            INSERT INTO project_sources(project_id,identity,rehash) VALUES (@Id,@identity,1)
            ON CONFLICT(project_id) DO UPDATE SET identity=excluded.identity, rehash=1
            """, new { project.Id, identity }, tx);
        tx.Commit();
    }

    internal void DiscardUncommittedSnapshot(int projectId, int id)
    {
        using var c = Open();
        c.Execute("""
            DELETE FROM snapshots WHERE id=@id AND project_id=@projectId
            AND NOT EXISTS (SELECT 1 FROM backups WHERE snapshot_id=@id)
            """, new { id, projectId });
    }

    internal bool RequiresRehash(int id)
    {
        using var c = Open();
        return c.ExecuteScalar<int>("SELECT rehash FROM project_sources WHERE project_id=@id", new { id }) != 0;
    }

    internal void CompleteRehash(int id)
    {
        using var c = Open();
        c.Execute("UPDATE project_sources SET rehash=0 WHERE project_id=@id", new { id });
    }
}
