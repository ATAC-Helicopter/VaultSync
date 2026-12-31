using VaultSync.Core.Config;
using VaultSync.Core.Models;
using VaultSync.Core.Repositories;

namespace VaultSync.Core.Services;

public enum SourceState { Available, Missing, Offline, AccessDenied, IdentityChanged, Unknown }

public static class SourceAvailabilityService
{
    private static readonly FilesystemIdentityService Identity = new();

    public static SourceState Inspect(string path, string? expected, out string? observed)
    {
        observed = null;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
            return SourceState.Missing;
        try
        {
            if (Identity.Observe(path) is not { } id)
            {
                _ = File.GetAttributes(path);
                return SourceState.Unknown;
            }
            observed = $"{id.Device:X}:{id.Inode:X}";
            if (OperatingSystem.IsLinux())
                observed += ":" + LinuxProjectMount.Fingerprint(Path.GetFullPath(path));
            if (expected is not null && observed != expected)
                return SourceState.IdentityChanged;
            using var entries = Directory.EnumerateFileSystemEntries(path).GetEnumerator();
            _ = entries.MoveNext();
            return Identity.Observe(path) == id ? SourceState.Available : SourceState.IdentityChanged;
        }
        catch (UnauthorizedAccessException) { return SourceState.AccessDenied; }
        catch (FileNotFoundException) { return SourceState.Missing; }
        catch (DirectoryNotFoundException) { return SourceState.Missing; }
        catch (IOException) { return SourceState.Offline; }
    }

    internal static string Require(string path, string? expected = null)
    {
        var state = Inspect(path, expected, out var actual);
        if (state != SourceState.Available)
            throw new IOException($"Project source unavailable ({state}). Check the volume or confirm the project location.");
        return actual!;
    }

    public static void ValidateTarget(SqliteRepository repo, AppConfig config, int projectId, string target)
    {
        Require(target);
        foreach (var other in repo.GetAllProjects())
        {
            if (other.Id != projectId && !string.IsNullOrWhiteSpace(other.RootPath) &&
                Path.IsPathFullyQualified(other.RootPath))
                BackupSafetyService.EnsureSafeBackupRoot(other.RootPath, target);
        }
        foreach (var destination in config.Backups.Destinations.Select(d => d.Path).Append(config.Backups.BackupLocation))
            if (!string.IsNullOrWhiteSpace(destination) && Path.IsPathFullyQualified(destination))
                BackupSafetyService.EnsureSafeBackupRoot(target, destination);
    }

    public static void Relocate(SqliteRepository repo, AppConfig config, Project project, string target)
    {
        using var lease = repo.OpenSourceLease(project.Id, exclusive: true);
        string expected = Require(target);
        ValidateTarget(repo, config, project.Id, target);
        repo.CommitLocation(project, Path.TrimEndingDirectorySeparator(Path.GetFullPath(target)), Require(target, expected));
    }
}
