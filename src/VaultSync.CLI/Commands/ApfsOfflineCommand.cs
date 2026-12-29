using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using VaultSync.Core.Services;

namespace VaultSync.CLI.Commands;

// Isolated lab entry point. Never dispatch to the raw-device worker or authorize a boot.
internal static class ApfsOfflineCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        try
        {
            if (args is not [_, "capture" or "restore", var source, var target, var disk, var digest, ..] ||
                !(args is [.., "--dry-run"] && args.Length == 7 ||
                  args is [.., "--confirm", _] && args.Length == 8) ||
                !(OperatingSystem.IsMacOS() || OperatingSystem.IsLinux()))
                return Refuse("apfs.arguments");

            var capture = args[1] == "capture";
            if (!ValidPath(source, capture ? ".raw" : ".vsapfs") ||
                !ValidPath(target, capture ? ".vsapfs" : ".raw") ||
                Path.GetDirectoryName(source) != Path.GetDirectoryName(target) ||
                File.Exists(target) || Directory.Exists(target) || new FileInfo(target).LinkTarget != null ||
                !RegularFile(source))
                return Refuse("apfs.paths");

            await using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            var length = input.Length;
            var inspection = await DiskImageGptInspectionService.InspectAsync(input, (ulong)length, 512);
            if (inspection.Layout is not { } layout || layout.DiskId.ToString("D") != disk ||
                layout.Partitions is not [var efi, var container] ||
                efi.TypeId != new Guid("c12a7328-f81f-11d2-ba4b-00a0c93ec93b") ||
                container.TypeId != new Guid("7c3457ef-0000-11aa-aa11-00306543ecac") ||
                container.Length < 4096)
                return Refuse("apfs.layout");

            input.Position = (long)container.Offset + 32;
            byte[] magic = new byte[4];
            await input.ReadExactlyAsync(magic);
            if (!magic.AsSpan().SequenceEqual("NXSB"u8) || !await MatchesAsync(input, length, digest))
                return Refuse("apfs.source");

            var plan = new { operation = args[1], source, target, disk, length, sha256 = digest };
            var token = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(plan)));
            if (args.Length == 7)
            {
                Console.WriteLine(JsonSerializer.Serialize(new { plan, confirm = token }));
                return 0;
            }
            if (args[7] != token)
                return Refuse("apfs.confirmation");

            var stage = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
            await using (var output = new FileStream(stage, new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.ReadWrite, Share = FileShare.None,
                UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
            }))
            {
                bool published = false;
                try
                {
                    input.Position = 0;
                    await input.CopyToAsync(output);
                    output.Flush(flushToDisk: true);
                    if (!await MatchesAsync(output, length, digest))
                        return Refuse("apfs.readback");
                    File.Move(stage, target, overwrite: false);
                    published = true;
                }
                finally
                {
                    if (!published)
                        File.Delete(stage);
                }
            }
            Console.WriteLine(JsonSerializer.Serialize(new { plan, readBack = true }));
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                   or System.ComponentModel.Win32Exception)
        {
            return Refuse("apfs.io");
        }
    }

    private static bool ValidPath(string path, string suffix)
    {
        if (OperatingSystem.IsWindows() || !Path.IsPathFullyQualified(path) || Path.GetFullPath(path) != path ||
            !path.EndsWith(suffix, StringComparison.Ordinal) || path.Any(char.IsControl))
            return false;
        var directory = Directory.GetParent(path)!;
        if ((File.GetUnixFileMode(directory.FullName) & (UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) != 0)
            return false;
        for (var current = directory; current != null; current = current.Parent)
            if (current.LinkTarget != null)
                return false;
        return true;
    }

    private static bool RegularFile(string path)
    {
        if (new FileInfo(path).LinkTarget != null)
            return false;
        using var test = Process.Start(new ProcessStartInfo("/bin/test")
        {
            UseShellExecute = false, ArgumentList = { "-f", path }
        });
        test?.WaitForExit();
        return test?.ExitCode == 0;
    }

    private static async Task<bool> MatchesAsync(FileStream file, long length, string digest)
    {
        file.Position = 0;
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file)) == digest && file.Length == length;
    }

    private static int Refuse(string reason)
    {
        Console.Error.WriteLine(JsonSerializer.Serialize(new { reason }));
        return 1;
    }
}
