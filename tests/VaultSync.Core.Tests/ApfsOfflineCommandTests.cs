using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

[Collection("CLI console output")]
public sealed class ApfsOfflineCommandTests
{
    [Fact]
    public async Task OnlyConfirmedPinnedImageCanRoundTripToNewFiles()
    {
        if (!OperatingSystem.IsMacOS() && !OperatingSystem.IsLinux())
            return;
        using var root = new TempDirectory(Path.Combine(OperatingSystem.IsMacOS() ? "/private/tmp" : "/tmp",
            $"vaultsync-apfs-{Guid.NewGuid():N}"));
        File.SetUnixFileMode(root.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var source = Path.Combine(root.Path, "source.raw");
        var image = Path.Combine(root.Path, "capture.vsapfs");
        var target = Path.Combine(root.Path, "restored.raw");
        var bytes = DiskImageRawProfileVerificationServiceTests.RawWithSecondPartitionType(
            new Guid("7c3457ef-0000-11aa-aa11-00306543ecac"));
        var layout = (await DiskImageGptInspectionService.InspectAsync(new MemoryStream(bytes),
            (ulong)bytes.Length, 512)).Layout!;
        var disk = layout.DiskId.ToString("D");
        string Digest() => Convert.ToHexStringLower(SHA256.HashData(bytes));
        await File.WriteAllBytesAsync(source, bytes);
        Assert.Equal(1, await CLI.Program.Main(["apfs-offline", "capture", source, image, disk, Digest(), "--dry-run"]));
        "NXSB"u8.CopyTo(bytes.AsSpan((int)layout.Partitions[1].Offset + 32));
        await File.WriteAllBytesAsync(source, bytes);
        var hash = Digest();
        string[] capture = ["apfs-offline", "capture", source, image, disk, hash];
        string[] restore = ["apfs-offline", "restore", image, target, disk, hash];
        Assert.Equal(1, await CLI.Program.Main([.. capture, "--confirm", "invalid"]));
        Assert.Equal(1, await CLI.Program.Main(["apfs-offline", "capture", source, image, "wrong", hash, "--dry-run"]));
        var token = await Plan(capture);
        Assert.False(File.Exists(image));
        Assert.Equal(0, await CLI.Program.Main([.. capture, "--confirm", token]));
        Assert.Equal(bytes, await File.ReadAllBytesAsync(image));
        Assert.Equal(1, await CLI.Program.Main([.. capture, "--confirm", token]));
        var restoreToken = await Plan(restore);
        Assert.Equal(1, await CLI.Program.Main([.. restore, "--confirm", token]));
        bytes[(int)layout.Partitions[1].Offset + 128] ^= 1;
        await File.WriteAllBytesAsync(image, bytes);
        Assert.Equal(1, await CLI.Program.Main([.. restore, "--confirm", restoreToken]));
        Assert.False(File.Exists(target));
        File.Copy(source, image, true);
        File.CreateSymbolicLink(target, source);
        Assert.Equal(1, await CLI.Program.Main([.. restore, "--confirm", restoreToken]));
        File.Delete(target);
        Assert.Equal(0, await CLI.Program.Main([.. restore, "--confirm", restoreToken]));
        Assert.Equal(hash, Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(target))));
        Assert.Equal(await File.ReadAllBytesAsync(source), await File.ReadAllBytesAsync(target));
    }

    private static async Task<string> Plan(string[] args)
    {
        var original = Console.Out;
        using var output = new StringWriter();
        try
        {
            Console.SetOut(output);
            Assert.Equal(0, await CLI.Program.Main([.. args, "--dry-run"]));
            using var json = JsonDocument.Parse(output.ToString());
            return json.RootElement.GetProperty("confirm").GetString()!;
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}
