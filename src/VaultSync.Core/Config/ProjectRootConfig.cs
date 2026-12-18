namespace VaultSync.Core.Config;

public sealed record ProjectRootConfig
{
    [System.Text.Json.Serialization.JsonRequired]
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string Name { get; init; }
    public required string Path { get; init; }
    public bool Enabled { get; init; } = true;
    public bool IsDefault { get; init; }
    public int SortOrder { get; init; }

    internal static ProjectRootConfig Legacy(string path) =>
        new() { Id = "legacy", Name = "Projects", Path = path, IsDefault = true };

    internal static List<ProjectRootConfig> Validate(IEnumerable<ProjectRootConfig> roots)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<ProjectRootConfig>();
        bool hasDefault = false;
        foreach (var root in roots)
        {
            if (root is null || string.IsNullOrWhiteSpace(root.Id) || !ids.Add(root.Id))
                throw new InvalidDataException("Missing or duplicate project root ID.");
            if (string.IsNullOrWhiteSpace(root.Name) || string.IsNullOrWhiteSpace(root.Path) ||
                !System.IO.Path.IsPathFullyQualified(root.Path) || root.SortOrder < 0)
                throw new InvalidDataException($"Invalid project root {root.Id}.");
            if (root.IsDefault && (!root.Enabled || hasDefault))
                throw new InvalidDataException($"Invalid default project root {root.Id}.");
            hasDefault |= root.IsDefault;
            result.Add(root with { Path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(root.Path)) });
        }
        return result.OrderBy(r => r.SortOrder).Select((r, i) => r with { SortOrder = i }).ToList();
    }
}
