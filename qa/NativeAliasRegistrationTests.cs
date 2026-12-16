using System;
using System.IO;
using System.Linq;
using VaultSync.Core.Models;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class NativeAliasRegistrationTests
{
    [Fact]
    public void SeparateBindPathsCannotRegisterTheSamePhysicalProject()
    {
        Assert.True(OperatingSystem.IsLinux());
        string source = Environment.GetEnvironmentVariable("VS_NATIVE_SOURCE") ?? throw new InvalidOperationException("No source");
        string alias = Environment.GetEnvironmentVariable("VS_NATIVE_ALIAS") ?? throw new InvalidOperationException("No alias");
        var identity = new FilesystemIdentityService();
        Assert.NotNull(identity.Observe(source));
        Assert.Equal(identity.Observe(source), identity.Observe(alias));
        Assert.Equal(SourceState.Available, SourceAvailabilityService.Inspect(source, null, out var firstFingerprint));
        Assert.Equal(SourceState.Available, SourceAvailabilityService.Inspect(alias, null, out var secondFingerprint));
        Assert.NotEqual(firstFingerprint, secondFingerprint);

        using var temp = new TempDirectory();
        var repo = TestRepository.Create(Path.Combine(temp.Path, "history.db"));
        int id = repo.RegisterProject(new Project { Name = "Original", RootPath = source, Preset = "generic" });
        var original = repo.GetProjectById(id)!;
        int snapshot = repo.CreateSnapshot(id, 0, 0);

        Assert.Throws<InvalidOperationException>(() =>
            repo.RegisterProject(new Project { Name = "Other label", RootPath = alias, Preset = "generic" }));
        Assert.Equal(original, Assert.Single(repo.GetAllProjects()));
        Assert.Equal(snapshot, Assert.Single(repo.GetSnapshotsForProject(id)).Id);
        Assert.Equal("witness", File.ReadAllText(Path.Combine(source, "witness.txt")));
        Assert.Equal("witness", File.ReadAllText(Path.Combine(alias, "witness.txt")));
        string other = Directory.CreateDirectory(Path.Combine(temp.Path, "other")).FullName;
        Assert.NotEqual(id, repo.RegisterProject(new Project { Name = "Independent", RootPath = other, Preset = "generic" }));
        Assert.Equal(2, repo.GetAllProjects().Count());
    }
}
