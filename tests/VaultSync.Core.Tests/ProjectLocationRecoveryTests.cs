#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Services;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ProjectLocationRecoveryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BackupAndRestoreMountedProject(bool archive)
    {
        using var scope = new TestAppConfigScope();
        using var temp = new TempDirectory();
        byte[] expected = Encoding.UTF8.GetBytes("VaultSync disposable project locations fixture v1\n");
        string? source = Environment.GetEnvironmentVariable("VAULTSYNC_LOCATION_FIXTURE");
        if (source is null)
        {
            source = Directory.CreateDirectory(Path.Combine(temp.Path, "local")).FullName;
            await File.WriteAllBytesAsync(Path.Combine(source, "source.txt"), expected);
        }
        Assert.Equal(expected, await File.ReadAllBytesAsync(Path.Combine(source, "source.txt")));
        string destination = Directory.CreateDirectory(Path.Combine(temp.Path, "copies")).FullName;
        string restored = Directory.CreateDirectory(Path.Combine(temp.Path, "restored")).FullName;
        var repo = TestRepository.Create(Path.Combine(temp.Path, "history.db"));
        var project = repo.GetProjectById(TestRepository.AddProject(repo, "Game", source, "generic"))!;
        var result = await new BackupService(repo).RunBackupAsync(project, destination, isAuto: true, useArchiveMode: archive);
        var backup = Assert.Single(repo.GetBackupsForProject(project.Id));
        Assert.Equal(backup.Id, result.BackupId);
        await RestoreExecutionService.RestoreAsync(Path.Combine(destination, backup.Path), restored,
            null, null, null, CancellationToken.None);
        byte[] actual = await File.ReadAllBytesAsync(Path.Combine(restored, "source.txt"));
        Assert.Equal(SHA256.HashData(expected), SHA256.HashData(actual));
        Assert.Equal(expected, await File.ReadAllBytesAsync(Path.Combine(source, "source.txt")));
    }
}
