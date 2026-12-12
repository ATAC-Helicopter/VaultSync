using System;
using VaultSync.UI.Services;
using Xunit;
using Release = VaultSync.UI.Services.GitHubUpdateService.GitHubRelease;

namespace VaultSync.Core.Tests;

public sealed class GitHubReleaseSelectionTests
{
    [Fact]
    public void StableUpdateFindsNewerReleasePublishedFromAnExactCommit()
    {
        Release older = new() { TagName = "v1.8.10", TargetCommitish = "Stable", PublishedAt = new DateTime(2026, 12, 11) };
        Release newer = new() { TagName = "v1.8.11", TargetCommitish = "3012f37941de28c19fa9a42061b1630134fa5450" };
        Release draft = new() { TagName = "v1.8.12", TargetCommitish = "Stable", Draft = true };
        Release beta = new() { TagName = "v1.9.0-beta.3", TargetCommitish = "Dev", Prerelease = true };
        Release mislabeledBeta = new() { TagName = "v1.9.0-beta.4", TargetCommitish = "Stable" };
        Release invalid = new() { TagName = "latest", TargetCommitish = "Stable" };

        Assert.Same(newer, GitHubUpdateService.SelectStableCandidate([older, beta, draft, newer, mislabeledBeta, invalid]));
        Assert.Null(GitHubUpdateService.SelectStableCandidate([beta, draft, mislabeledBeta, invalid]));
    }
}
