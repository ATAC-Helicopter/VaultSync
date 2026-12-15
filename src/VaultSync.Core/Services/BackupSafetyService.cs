using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VaultSync.Core.Models;

namespace VaultSync.Core.Services;

/// <summary>
/// Centralized guardrails for backup source/destination separation and VaultSync-owned backup artifacts.
/// These checks intentionally fail closed: a backup destination must never be inside the project tree.
/// </summary>
public static class BackupSafetyService
{
    public const string LegacyProjectTempBackupDirectoryName = ".vaultsync-temp-backups";
    public const string OfflineStagingDirectoryName = "pending-backups";

    private static readonly string[] ReservedDirectoryNames =
    {
        ".vaultsync",
        LegacyProjectTempBackupDirectoryName,
        "Backup",
        "Backups"
    };

    private static readonly string[] ReservedFileNames =
    {
        ".vaultsync_inprogress",
        ".vaultsync_complete",
        ".vaultsync_resume.json"
    };

    public static IReadOnlyList<string> ReservedIgnorePatterns { get; } =
    [
        ".vaultsync/**",
        $"{LegacyProjectTempBackupDirectoryName}/**",
        "Backup/**",
        "Backups/**",
        ".vaultsync_inprogress",
        ".vaultsync_complete",
        ".vaultsync_resume.json"
    ];

    public static IEnumerable<string> AddReservedIgnorePatterns(IEnumerable<string> patterns)
    {
        foreach (var pattern in patterns.Where(pattern => !string.IsNullOrWhiteSpace(pattern)))
            yield return pattern;

        foreach (var pattern in ReservedIgnorePatterns)
            yield return pattern;
    }

    public static string GetOfflineStagingRoot(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var projectKey = project.Id > 0 ? project.Id.ToString() : Slugify(project.Name);
        return Path.Combine(GetVaultSyncHomeDirectory(), OfflineStagingDirectoryName, projectKey);
    }

    public static string GetLegacyProjectTempRoot(Project project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.RootPath))
            throw new InvalidOperationException("Project.RootPath is not set.");

        return Path.Combine(project.RootPath, LegacyProjectTempBackupDirectoryName);
    }

    public static void EnsureSafeBackupRoot(Project project, string backupRoot)
    {
        ArgumentNullException.ThrowIfNull(project);
        EnsureSafeBackupRoot(project.RootPath, backupRoot);
    }

    public static void EnsureSafeBackupRoot(string projectRoot, string backupRoot)
    {
        if (string.IsNullOrWhiteSpace(projectRoot))
            throw new InvalidOperationException("Project.RootPath is not set.");
        if (string.IsNullOrWhiteSpace(backupRoot))
            throw new InvalidOperationException("Backup root is empty. Configure a backup location in Settings.");

        var source = NormalizeDirectoryPath(projectRoot);
        var target = NormalizeDirectoryPath(backupRoot);
        EnsureSeparatedRoots(source, target);
        source = ResolveDirectoryAliases(source);
        target = ResolveDirectoryAliases(target);
        EnsureSeparatedRoots(source, target);
        EnsurePhysicalSeparation(source, target, new FilesystemIdentityService());
        if (OperatingSystem.IsLinux() && LinuxProjectMount.Overlaps(source, target, LinuxProjectMount.Read()))
            throw new InvalidOperationException("Unsafe backup destination: overlapping mounted directories.");
    }

    internal static void EnsurePhysicalSeparation(string source, string target, IFilesystemIdentityService identity)
    {
        // A bind mount need not be a reparse point. Walk past missing suffixes
        // so an alias is caught before a new backup folder is created.
        if (Contains(source, target) || Contains(target, source))
            throw new InvalidOperationException("Unsafe backup destination: physical project and backup directories overlap.");

        bool Contains(string root, string descendant)
        {
            if (identity.Observe(root) is not { } expected)
                return false;
            for (var current = new DirectoryInfo(descendant); current != null; current = current.Parent)
            {
                if (identity.Observe(current.FullName) == expected)
                    return true;
            }
            return false;
        }
    }

    private static void EnsureSeparatedRoots(string source, string target)
    {
        if (IsSameOrChildPath(source, target))
        {
            throw new InvalidOperationException(
                "Unsafe backup destination: the backup location is inside the project root. " +
                "VaultSync blocked this backup to prevent recursively backing up backups into backups.");
        }

        if (IsSameOrChildPath(target, source))
        {
            throw new InvalidOperationException(
                "Unsafe backup destination: the project root is inside the backup location. " +
                "Choose a backup location outside the project tree.");
        }
    }

    private static string ResolveDirectoryAliases(string path, int linkDepth = 0)
    {
        if (linkDepth > 40)
            throw new InvalidOperationException("Unsafe backup destination: too many directory links.");

        string full = Path.GetFullPath(path);
        string current = Path.GetPathRoot(full)!;
        foreach (string component in full[current.Length..].Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, component);
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(current);
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                continue;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException("Unsafe backup destination: directory could not be resolved.", ex);
            }

            if ((attributes & FileAttributes.ReparsePoint) == 0)
                continue;

            try
            {
                string? target = new DirectoryInfo(current).LinkTarget;
                if (target is null)
                    throw new IOException("Directory link target could not be resolved.");
                current = ResolveDirectoryAliases(
                    Path.IsPathRooted(target) ? target : Path.Combine(Path.GetDirectoryName(current)!, target),
                    linkDepth + 1);
                if (!Directory.Exists(current))
                    throw new IOException("Directory link target is not accessible.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new InvalidOperationException("Unsafe backup destination: directory link could not be resolved.", ex);
            }
        }

        return current;
    }

    public static bool IsReservedPath(string projectRoot, string fullPath)
    {
        if (string.IsNullOrWhiteSpace(projectRoot) || string.IsNullOrWhiteSpace(fullPath))
            return false;

        string relative;
        try
        {
            relative = Path.GetRelativePath(projectRoot, fullPath).Replace('\\', '/');
        }
        catch
        {
            return false;
        }

        if (relative.Length == 0 || relative == "." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative))
            return false;

        var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
            return false;

        if (ReservedDirectoryNames.Any(name => segments.Any(segment => string.Equals(segment, name, StringComparison.OrdinalIgnoreCase))))
            return true;

        var fileName = segments[^1];
        return ReservedFileNames.Any(name => string.Equals(fileName, name, StringComparison.OrdinalIgnoreCase));
    }

    public static bool TryCombinePathUnderRoot(string root, string? relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        if (string.IsNullOrWhiteSpace(root))
            return false;

        try
        {
            if (!string.IsNullOrWhiteSpace(relativePath) && Path.IsPathFullyQualified(relativePath))
                return false;

            string normalizedRoot = NormalizeDirectoryPath(root);
            string candidate = Path.GetFullPath(Path.Combine(normalizedRoot, relativePath ?? string.Empty));
            if (!IsSameOrChildPath(normalizedRoot, candidate))
                return false;

            fullPath = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsPathUnderRoot(string root, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidatePath))
            return false;

        try
        {
            string normalizedRoot = NormalizeDirectoryPath(root);
            string candidate = Path.GetFullPath(candidatePath);
            return IsSameOrChildPath(normalizedRoot, candidate);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsSameOrChildPath(string parentPath, string candidatePath)
    {
        if (string.IsNullOrWhiteSpace(parentPath) || string.IsNullOrWhiteSpace(candidatePath))
            return false;

        try
        {
            string parent = TrimTrailingSeparatorsPreservingRoot(Path.GetFullPath(parentPath));
            string candidate = TrimTrailingSeparatorsPreservingRoot(Path.GetFullPath(candidatePath));
            var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            if (string.Equals(parent, candidate, comparison))
                return true;

            string parentPrefix = Path.EndsInDirectorySeparator(parent)
                ? parent
                : parent + Path.DirectorySeparatorChar;
            return candidate.StartsWith(parentPrefix, comparison);
        }
        catch
        {
            return false;
        }
    }

    public static bool TryResolvePathForWriteUnderRoot(
        string root,
        string? relativePath,
        out string fullPath)
    {
        fullPath = string.Empty;
        if (!TryCombinePathUnderRoot(root, relativePath, out string candidate))
            return false;

        try
        {
            string normalizedRoot = TrimTrailingSeparatorsPreservingRoot(Path.GetFullPath(root));
            string relative = Path.GetRelativePath(normalizedRoot, candidate);
            string current = normalizedRoot;
            foreach (string component in relative.Split(
                         [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                         StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, component);
                try
                {
                    if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                        return false;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    break;
                }
            }

            fullPath = candidate;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryResolveExistingFileUnderRoot(string root, string? relativePath, out string fullPath)
    {
        fullPath = string.Empty;
        if (!TryCombinePathUnderRoot(root, relativePath, out string candidate) || !File.Exists(candidate))
            return false;

        if (ContainsLinkedComponentBelowRoot(root, candidate))
            return false;

        fullPath = candidate;
        return true;
    }

    public static bool IsExistingPathSafeUnderRoot(string root, string candidatePath)
    {
        if (!IsPathUnderRoot(root, candidatePath) ||
            (!File.Exists(candidatePath) && !Directory.Exists(candidatePath)))
        {
            return false;
        }

        return !ContainsLinkedComponentBelowRoot(root, candidatePath);
    }

    private static string NormalizeDirectoryPath(string path)
    {
        string full = TrimTrailingSeparatorsPreservingRoot(Path.GetFullPath(path));

        return Path.EndsInDirectorySeparator(full) ? full : full + Path.DirectorySeparatorChar;
    }

    private static bool ContainsLinkedComponentBelowRoot(string root, string candidate)
    {
        try
        {
            string normalizedRoot = TrimTrailingSeparatorsPreservingRoot(Path.GetFullPath(root));
            string relative = Path.GetRelativePath(normalizedRoot, candidate);
            string current = normalizedRoot;
            foreach (string component in relative.Split(
                         [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                         StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, component);
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    return true;
            }

            return false;
        }
        catch
        {
            return true;
        }
    }

    private static string TrimTrailingSeparatorsPreservingRoot(string path)
    {
        string root = Path.GetPathRoot(path) ?? string.Empty;
        string trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length == 0 || trimmed.Length < root.Length ? root : trimmed;
    }

    private static string GetVaultSyncHomeDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(home))
            home = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(home))
            throw new InvalidOperationException("VaultSync user storage directory could not be resolved.");

        return Path.Combine(home, ".vaultsync");
    }

    private static string Slugify(string? value)
    {
        var input = string.IsNullOrWhiteSpace(value) ? "project" : value.Trim();
        var invalid = Path.GetInvalidFileNameChars();
        var chars = input.Select(ch => invalid.Contains(ch) || char.IsWhiteSpace(ch) ? '-' : char.ToLowerInvariant(ch)).ToArray();
        var slug = new string(chars).Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "project" : slug;
    }
}
