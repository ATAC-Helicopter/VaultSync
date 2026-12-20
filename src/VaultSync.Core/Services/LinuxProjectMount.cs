namespace VaultSync.Core.Services;

// /proc/self/mountinfo supplies the filesystem-relative prefix of each bind.
// Mapping the non-existing suffix too catches binds rooted below the source.
internal sealed record LinuxProjectMount(string Device, string Root, string Point, string FileSystem, string Source)
{
    internal static LinuxProjectMount[] Read() => Parse(File.ReadLines("/proc/self/mountinfo"));

    internal static LinuxProjectMount[] Parse(IEnumerable<string> lines)
    {
        var mounts = new List<LinuxProjectMount>();
        foreach (var line in lines)
        {
            var fields = line.Split(' ');
            int separator = Array.IndexOf(fields, "-");
            if (separator < 6 || separator + 3 >= fields.Length)
                throw new InvalidDataException("Invalid mount information.");
            mounts.Add(new(fields[2], Decode(fields[3]), Decode(fields[4]), fields[separator + 1], fields[separator + 2]));
        }
        return mounts.OrderByDescending(m => m.Point.Length).ToArray();
    }

    private static string Decode(string path) => path.Replace(@"\040", " ").Replace(@"\011", "\t")
        .Replace(@"\012", "\n").Replace(@"\134", "\\");

    private static bool Contains(string root, string path)
    {
        // Mount points and filesystem-relative paths are POSIX paths, even
        // when the pure topology checks run on another OS. Callers may supply
        // a trailing separator; it must not hide an equal or nested mount.
        root = TrimSeparators(root);
        path = TrimSeparators(path);
        return root == "/" || path == root || path.StartsWith(root + "/", StringComparison.Ordinal);
    }

    private static string TrimSeparators(string path) =>
        path.Length > 1 ? path.TrimEnd('/') : path;

    internal static LinuxProjectMount For(string path, LinuxProjectMount[] mounts) =>
        mounts.FirstOrDefault(m => Contains(m.Point, path)) ?? throw new IOException("Missing mount information.");

    private string Map(string path)
    {
        // mountinfo always uses POSIX separators, including in cross-platform tests.
        string suffix = path[Point.Length..].TrimStart('/');
        return suffix.Length == 0 ? Root : Root.TrimEnd('/') + "/" + suffix;
    }

    internal static bool Overlaps(string source, string destination, LinuxProjectMount[] mounts)
    {
        IEnumerable<(string Device, string Path)> Segments(string path)
        {
            var mount = For(path, mounts);
            yield return (mount.Device, mount.Map(path));
            foreach (var child in mounts.Where(m => Contains(path, m.Point)))
                yield return (child.Device, child.Root);
        }

        var targets = Segments(destination).ToArray();
        return Segments(source).Any(s => targets.Any(t => s.Device == t.Device &&
            (Contains(s.Path, t.Path) || Contains(t.Path, s.Path))));
    }

    internal static string Fingerprint(string path)
    {
        var mounts = Read();
        var parent = For(path, mounts);
        var entries = mounts.Where(m => m == parent || Contains(path, m.Point))
            .Select(m => $"{m.Device} {m.Root} {m.Point} {m.FileSystem} {m.Source}").Order(StringComparer.Ordinal);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(string.Join("\n", entries))));
    }
}
