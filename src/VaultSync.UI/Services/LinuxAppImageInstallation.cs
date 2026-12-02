using System;
using System.IO;
using System.Runtime.Versioning;
using System.Text;

namespace VaultSync.UI.Services;

internal static class LinuxAppImageInstallation
{
    private const string DesktopId = "io.github.atachelicopter.vaultsync";

    internal static string? CurrentImage() => ResolveImage(
        Environment.GetEnvironmentVariable("APPIMAGE"),
        Environment.GetEnvironmentVariable("APPDIR"),
        AppContext.BaseDirectory);

    internal static string? ResolveImage(string? image, string? mount, string runtime)
    {
        if (string.IsNullOrEmpty(image) || !Path.IsPathFullyQualified(image) ||
            string.IsNullOrEmpty(mount) || !Path.IsPathFullyQualified(mount) || !IsWithin(runtime, mount))
            return null;

        string path = Path.GetFullPath(image);
        if (!File.Exists(path) || IsTemporary(path))
            return null;

        string backingFile = File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? path;
        if (IsTemporary(backingFile))
            return null;
        using var stream = File.OpenRead(backingFile);
        Span<byte> header = stackalloc byte[11];
        return stream.ReadAtLeast(header, header.Length, false) == header.Length &&
            header[..4].SequenceEqual("\u007fELF"u8) && header[8..].SequenceEqual("AI\u0002"u8)
            ? backingFile : null;
    }

    // Reject temporary and session-scoped roots. These paths are used only for comparison.
    internal static bool IsTemporary(string path) =>
        IsWithin(path, Path.GetTempPath()) || IsWithin(path, "/tmp") || // NOSONAR
        IsWithin(path, "/var/tmp") || IsWithin(path, "/dev/shm") || IsWithin(path, "/run/user"); // NOSONAR

    private static bool IsWithin(string path, string directory)
    {
        string relative = Path.GetRelativePath(directory, path);
        return relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal) &&
            !Path.IsPathRooted(relative);
    }

    [SupportedOSPlatform("linux")]
    internal static string Install(string source, long size, string digest, string? currentImage, string dataHome, string home)
    {
        if (!Path.IsPathFullyQualified(dataHome) || !Path.IsPathFullyQualified(home))
            throw new IOException("No persistent user installation directory is available.");

        string applicationDirectory = Path.Combine(dataHome, DesktopId);
        string installed = currentImage ?? Path.Combine(applicationDirectory, "VaultSync.AppImage");
        Directory.CreateDirectory(Path.GetDirectoryName(installed)!);

        // Stage beside the target so even a cross-filesystem download is published with one rename.
        string staging = installed + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.Copy(source, staging, overwrite: false);
            if (!InstallerIntegrityVerifier.Verify(staging, size, digest))
                throw new InvalidDataException("AppImage failed its SHA-256 integrity check.");
            File.SetUnixFileMode(staging, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
            File.Move(staging, installed, overwrite: true);
        }
        finally { File.Delete(staging); }

        if (currentImage is null)
        {
            WriteDesktopLauncher(dataHome, installed);
            string alias = Path.Combine(home, ".local", "bin", "vaultsync");
            if (File.Exists(alias) && File.ResolveLinkTarget(alias, returnFinalTarget: false)?.FullName ==
                Path.Combine(applicationDirectory, "VaultSync.UI"))
            {
                string temporaryLink = alias + "." + Guid.NewGuid().ToString("N");
                try
                {
                    File.CreateSymbolicLink(temporaryLink, installed);
                    File.Move(temporaryLink, alias, overwrite: true);
                }
                finally { File.Delete(temporaryLink); }
            }
        }

        return installed;
    }

    private static void WriteDesktopLauncher(string dataHome, string image)
    {
        string directory = Path.Combine(dataHome, "applications");
        Directory.CreateDirectory(directory);
        string desktopPath = Path.Combine(directory, DesktopId + ".desktop");
        string temporary = desktopPath + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temporary, $"""
                [Desktop Entry]
                Type=Application
                Name=VaultSync
                Comment=Backup and synchronization tool
                Exec={DesktopExecutable(image)} %U
                Icon={DesktopId}
                Categories=Utility;Archiving;
                Terminal=false
                StartupNotify=true
                StartupWMClass={DesktopId}
                X-GNOME-WMClass={DesktopId}

                """);
            File.Move(temporary, desktopPath, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    internal static string DesktopExecutable(string path, bool forAutostart = false)
    {
        if (path.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("AppImage path cannot contain a line break.", nameof(path));

        if (path.IndexOfAny(['%', '\\', '=', '$', '\x60', '"', '\'']) < 0)
            return QuoteDesktopArgument(path);

        // The systemd generator can preserve desktop escapes that a shell would reinterpret.
        // Its login entry has no file arguments, so decode the complete command inside the shell.
        if (forAutostart)
        {
            string script = "exec '" + path.Replace("'", "'\\''") + "'\n";
            string encodedScript = Convert.ToBase64String(Encoding.UTF8.GetBytes(script));
            return $"/bin/sh -c {QuoteDesktopArgument($"echo {encodedScript} | /usr/bin/base64 -d | /bin/sh")}";
        }

        // GIO probes the executable before expanding field codes in its arguments.
        const string launch = """
            image=$(printf '%s' "$1" | /usr/bin/base64 -d) || exit; shift; exec "$image" "$@"
            """;
        string encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(path));
        return $"/bin/sh -c {QuoteDesktopArgument(launch)} sh {encoded}";
    }

    private static string QuoteDesktopArgument(string value)
    {
        string escaped = value.Replace("\\", @"\\\\").Replace("\"", @"\\" + '"')
            .Replace("$", @"\\$").Replace("`", @"\\`").Replace("%", "%%");
        return $"\"{escaped}\"";
    }
}
