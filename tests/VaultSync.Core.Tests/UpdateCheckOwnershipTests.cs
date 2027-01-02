#nullable enable

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.UI.Services;
using VaultSync.UI.ViewModels;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class UpdateCheckOwnershipTests
{
    [Fact]
    public void OlderCheckCannotReleaseReplacementOwnership()
    {
        using var older = new CancellationTokenSource();
        using var replacement = new CancellationTokenSource();
        CancellationTokenSource? active = replacement;

        bool released = AppViewModel.TryReleaseUpdateCheckOwnership(ref active, older);

        Assert.False(released);
        Assert.Same(replacement, active);
    }

    [Fact]
    public void CurrentCheckReleasesOnlyItsOwnSlot()
    {
        using var owner = new CancellationTokenSource();
        CancellationTokenSource? active = owner;

        bool released = AppViewModel.TryReleaseUpdateCheckOwnership(ref active, owner);

        Assert.True(released);
        Assert.Null(active);
    }

    [Fact]
    public async Task CancellingAnActiveReleaseRequestDoesNotReturnAnEmptyPage()
    {
        using var owner = new CancellationTokenSource();
        using var handler = new PendingReleaseRequest();
        using var client = new HttpClient(handler);
        Task<GitHubUpdateService.ReleasePageResult> releasePage = GitHubUpdateService.FetchReleasePageAsync(
            client, "https://example.test/releases", owner.Token);
        await handler.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        owner.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => releasePage);
    }

    private sealed class PendingReleaseRequest : HttpMessageHandler
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage();
        }
    }
}
