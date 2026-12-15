using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace VaultSync.Core.Services;

public enum ResolutionState { Resolved, Missing, Offline, Ambiguous, RequiresConfirmation }

public sealed record ProjectResolution(ResolutionState State, string? Path, IReadOnlyList<DiscoveredProject> Suggestions);

public static class ProjectRootResolver
{
    public static ProjectResolution Resolve(string? name, string? registered, DiscoveryResult scan)
    {
        if (!string.IsNullOrWhiteSpace(registered) && Path.IsPathFullyQualified(registered) &&
            !IsVaultSyncTransientTempPath(registered) && Directory.Exists(registered))
            return new(ResolutionState.Resolved, Path.GetFullPath(registered), []);

        var names = GetCandidateFolderNames(name, registered);
        var suggestions = scan.Projects.Where(p => names.Contains(p.Name, StringComparer.OrdinalIgnoreCase)
            && !IsVaultSyncTransientTempPath(p.Path)).ToList();
        var state = suggestions.Count switch
        {
            > 1 => ResolutionState.Ambiguous,
            1 => ResolutionState.RequiresConfirmation,
            _ when scan.Roots.Any(r => r.State != RootScanState.Available) => ResolutionState.Offline,
            _ => ResolutionState.Missing
        };
        return new(state, null, suggestions);
    }

    public static bool TryResolveExistingProjectRoot(string? projectsRoot, string? projectName,
        string? currentRoot, out string resolvedRoot)
    {
        var result = Resolve(projectName, currentRoot, new DiscoveryResult([], []));
        resolvedRoot = result.Path ?? string.Empty;
        return result.State == ResolutionState.Resolved;
    }

    public static string GetCrossPlatformLeafName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        string trimmed = path.Trim().TrimEnd('/', '\\');
        if (string.IsNullOrWhiteSpace(trimmed))
            return string.Empty;

        int slash = trimmed.LastIndexOf('/');
        int backslash = trimmed.LastIndexOf('\\');
        int index = Math.Max(slash, backslash);
        return index >= 0 && index + 1 < trimmed.Length
            ? trimmed[(index + 1)..]
            : trimmed;
    }

    private static IReadOnlyList<string> GetCandidateFolderNames(string? projectName, string? currentRoot)
    {
        var names = new List<string>();
        Add(projectName);
        Add(GetCrossPlatformLeafName(currentRoot));
        return names;

        void Add(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;

            string name = value.Trim();
            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return;

            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
                names.Add(name);
        }
    }

    private static bool IsVaultSyncTransientTempPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return false;

        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/vaultsync-meta-import/", StringComparison.OrdinalIgnoreCase) ||
               normalized.EndsWith("/vaultsync-meta-import", StringComparison.OrdinalIgnoreCase);
    }
}
