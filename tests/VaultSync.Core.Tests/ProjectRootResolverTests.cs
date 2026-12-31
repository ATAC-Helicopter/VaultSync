using System;
using System.IO;
using VaultSync.Core.Services;
using VaultSync.Core.Tests.TestSupport;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class ProjectRootResolverTests : IDisposable
{
    private readonly TempDirectory _tempRoot = new();

    [Fact]
    public void TryResolveExistingProjectRoot_NeverBindsByWindowsLeaf()
    {
        string projectsRoot = Directory.CreateDirectory(Path.Combine(_tempRoot.Path, "Projects")).FullName;
        string projectRoot = Directory.CreateDirectory(Path.Combine(projectsRoot, "real-folder")).FullName;

        bool resolved = ProjectRootResolver.TryResolveExistingProjectRoot(
            projectsRoot,
            "Display Name",
            @"D:\Dev\real-folder",
            out string resolvedRoot);

        Assert.False(resolved);
        Assert.Empty(resolvedRoot);
    }

    [Fact]
    public void TryResolveExistingProjectRoot_NeverBindsByNameIgnoringCase()
    {
        string projectsRoot = Directory.CreateDirectory(Path.Combine(_tempRoot.Path, "Projects")).FullName;
        string projectRoot = Directory.CreateDirectory(Path.Combine(projectsRoot, "Blueprints")).FullName;

        bool resolved = ProjectRootResolver.TryResolveExistingProjectRoot(
            projectsRoot,
            "blueprints",
            null,
            out string resolvedRoot);

        Assert.False(resolved);
        Assert.Empty(resolvedRoot);
    }

    [Fact]
    public void SameNamesAreSuggestionsOnly()
    {
        var a = new DiscoveredProject("app", "/a/app", null, null);
        var b = a with { Path = "/b/app" };
        Assert.Equal(ResolutionState.RequiresConfirmation,
            ProjectRootResolver.Resolve("app", null, new([a], [])).State);
        var result = ProjectRootResolver.Resolve("app", null, new([a, b], []));
        Assert.Equal(ResolutionState.Ambiguous, result.State);
        Assert.Null(result.Path);
        Assert.Equal(2, result.Suggestions.Count);
    }

    public void Dispose()
    {
        _tempRoot.Dispose();
    }
}
