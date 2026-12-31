using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class FilterMatchingTests
{
    [Fact]
    public async Task SnapshotKeepsFilesThatDoNotMatchRepeatedWildcardRules()
    {
        using var root = new TempDirectory();
        string source = Directory.CreateDirectory(Path.Combine(root.Path, "source")).FullName;
        string logs = Directory.CreateDirectory(Path.Combine(source, "logs")).FullName;
        string prefix = string.Concat(Enumerable.Repeat("*a", 16));
        File.WriteAllText(Path.Combine(source, ".vaultsyncignore"), $"logs/{prefix}*.tmp\n");
        string stem = new string('a', 100);
        File.WriteAllText(Path.Combine(logs, stem + ".TMP"), "excluded");
        File.WriteAllText(Path.Combine(logs, stem + ".txt"), "included");

        var repository = TestRepository.Create(Path.Combine(root.Path, "snapshots.db"));
        int projectId = TestRepository.AddProject(repository, "Filter matching", source, preset: string.Empty);
        var service = new SnapshotService(repository, new HashService());
        int snapshotId = await service.CreateSnapshotAsync(repository.GetProjectById(projectId)!, fullHash: false);

        var files = repository.GetFilesForSnapshot(snapshotId);
        Assert.Contains(files, file => Path.GetFileName(file.RelPath) == stem + ".txt");
        Assert.DoesNotContain(files, file => Path.GetFileName(file.RelPath) == stem + ".TMP");
    }

    [Theory]
    [InlineData("out/", "out/child/deep.txt", true)]
    [InlineData("logs/*.tmp", "logs/child/skip.tmp", false)]
    [InlineData("logs/**.tmp", "logs/child/skip.tmp", true)]
    [InlineData("log?.txt", "log1.TXT", true)]
    [InlineData("readme[1].txt", "readme[1].txt", true)]
    public void PreservesExistingIgnoreRuleSemantics(string pattern, string relativePath, bool expected)
    {
        using var root = new TempDirectory();
        var filter = new FilterService(new[] { pattern });

        Assert.Equal(expected, filter.ShouldExclude(root.Path, Path.Combine(root.Path, relativePath)));
    }

    [Fact]
    public void LargeLegacyRuleCanStillBeLoaded()
    {
        using var root = new TempDirectory();
        string segment = new string('a', 120);
        string directory = string.Join('/', Enumerable.Repeat(segment, 10));
        string rule = directory + "/**.log";
        string candidate = Path.Combine(root.Path, directory, "one.log");
        var filter = new FilterService(new[] { rule });

        Assert.True(filter.ShouldExclude(root.Path, candidate));
    }
}
