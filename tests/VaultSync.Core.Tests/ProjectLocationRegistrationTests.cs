using System;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using VaultSync.Core.Models;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ProjectLocationRegistrationTests
{
    [Fact]
    public void DifferentMountFingerprintsDoNotPermitDuplicatePhysicalRegistration()
    {
        if (!OperatingSystem.IsLinux())
            return; // Linux fingerprints include mount topology.

        using var temp = new TempDirectory();
        string db = Path.Combine(temp.Path, "history.db");
        string source = Directory.CreateDirectory(Path.Combine(temp.Path, "source")).FullName;
        string distinct = Directory.CreateDirectory(Path.Combine(temp.Path, "distinct")).FullName;
        var repo = TestRepository.Create(db);
        int first = repo.RegisterProject(new Project { Name = "First", RootPath = source, Preset = "generic" });
        var registered = repo.GetProjectById(first)!;
        Assert.Equal(SourceState.Available, SourceAvailabilityService.Inspect(source, null, out string? current));
        Assert.NotNull(current);
        // Simulate the stored topology changing without changing the underlying
        // directory observation. The live native bind fixture verifies this
        // independently with two genuine mount paths.
        string[] parts = current.Split(':');
        Assert.Equal(3, parts.Length);
        string alternate = parts[0] + ":" + parts[1] + ":" + new string('0', 64);
        Assert.NotEqual(current, alternate);
        using (var connection = new SqliteConnection("Data Source=" + db))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE project_sources SET identity=$identity WHERE project_id=$id";
            command.Parameters.AddWithValue("$identity", alternate);
            command.Parameters.AddWithValue("$id", first);
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        Assert.Throws<InvalidOperationException>(() =>
            repo.RegisterProject(new Project { Name = "Alias", RootPath = source, Preset = "generic" }));
        Assert.Equal(registered, Assert.Single(repo.GetAllProjects()));
        int other = repo.RegisterProject(new Project { Name = "Distinct", RootPath = distinct, Preset = "generic" });
        Assert.NotEqual(first, other);
        Assert.Equal(2, repo.GetAllProjects().Count());
        Assert.Equal(registered, repo.GetProjectById(first));
    }
}
