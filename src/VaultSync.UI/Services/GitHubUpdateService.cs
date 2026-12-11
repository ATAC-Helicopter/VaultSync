using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using VaultSync.Core.Config;

namespace VaultSync.UI.Services
{
    public sealed class UpdateCheckResult
    {
        public UpdateCheckResult(
            UpdateReleaseDetails release,
            PatchUpdateDetails patch,
            InstallerUpdateDetails installer,
            UpdateCheckDiagnostics diagnostics)
        {
            TagName = release.TagName;
            ReleaseName = release.ReleaseName;
            ReleaseNotes = release.ReleaseNotes;
            ReleaseUrl = release.ReleaseUrl;
            PublishedAt = release.PublishedAt;
            PatchManifestUrl = patch.ManifestUrl;
            PatchManifestSha256 = patch.ManifestSha256;
            PatchManifestSize = patch.ManifestSize;
            PatchArchiveUrl = patch.ArchiveUrl;
            PatchArchiveName = patch.ArchiveName;
            PatchArchiveSha256 = patch.ArchiveSha256;
            PatchArchiveSize = patch.ArchiveSize;
            InstallerUrl = installer.Url;
            InstallerName = installer.Name;
            InstallerSha256 = installer.Sha256;
            InstallerSize = installer.Size;
            Diagnostics      = diagnostics;
        }

        public string TagName { get; }
        public string ReleaseName { get; }
        public string ReleaseNotes { get; }
        public Uri ReleaseUrl { get; }
        public DateTime PublishedAt { get; }
        public string? PatchManifestUrl { get; }
        public string? PatchManifestSha256 { get; }
        public long PatchManifestSize { get; }
        public Uri? PatchArchiveUrl { get; }
        public string? PatchArchiveName { get; }
        public string? PatchArchiveSha256 { get; }
        public long PatchArchiveSize { get; }
        public Uri? InstallerUrl { get; }
        public string? InstallerName { get; }
        public string? InstallerSha256 { get; }
        public long InstallerSize { get; }
        public bool HasPatch => !string.IsNullOrWhiteSpace(PatchManifestUrl) && PatchArchiveUrl != null;
        public bool HasVerifiedPatch => HasPatch &&
                                        PatchManifestSize > 0 &&
                                        PatchArchiveSize > 0 &&
                                        IsSha256(PatchManifestSha256) &&
                                        IsSha256(PatchArchiveSha256);
        public bool HasInstaller => InstallerUrl != null;
        public bool HasVerifiedInstaller => HasInstaller &&
                                            InstallerSize > 0 &&
                                            InstallerSha256 is { Length: 64 } &&
                                            InstallerSha256.All(Uri.IsHexDigit);
        private static bool IsSha256(string? value) =>
            value is { Length: 64 } && value.All(Uri.IsHexDigit);
        public UpdateCheckDiagnostics Diagnostics { get; }
    }

    public sealed record UpdateReleaseDetails(
        string TagName,
        string ReleaseName,
        string ReleaseNotes,
        Uri ReleaseUrl,
        DateTime PublishedAt);

    public sealed record PatchUpdateDetails(
        string? ManifestUrl,
        string? ManifestSha256,
        long ManifestSize,
        Uri? ArchiveUrl,
        string? ArchiveName,
        string? ArchiveSha256,
        long ArchiveSize);

    public sealed record InstallerUpdateDetails(
        Uri? Url,
        string? Name,
        string? Sha256,
        long Size);

    public sealed class UpdateCheckEvaluation
    {
        public UpdateCheckEvaluation(UpdateCheckResult? update, UpdateCheckDiagnostics diagnostics)
        {
            Update = update;
            Diagnostics = diagnostics;
        }

        public UpdateCheckResult? Update { get; }
        public UpdateCheckDiagnostics Diagnostics { get; }
    }

    public enum GitHubReleaseChannel
    {
        Stable,
        Beta
    }

    public sealed class GitHubUpdateService
    {
        private const string ReleasesEndpointBase = "repos/ATAC-Helicopter/VaultSync/releases";
        private const int ReleasesPerPage = 10;
        private const int MaxReleasePages = 1;
        private const string DevBranchName = "dev";
        private const int MaxReleaseManifestBytes = 1024 * 1024;

        private static readonly HttpClient s_httpClient = CreateHttpClient();
        private static readonly object s_releaseCacheLock = new();
        private static string? s_releaseEtag;
        private static List<GitHubRelease>? s_releaseCache;
        private static DateTimeOffset? s_releaseCacheTimestamp;
        private static readonly TimeSpan s_releaseCacheTtl = TimeSpan.FromMinutes(5);

        public static async Task<UpdateCheckEvaluation> CheckForUpdateAsync(
            string? currentVersion,
            GitHubReleaseChannel channel,
            CancellationToken cancellationToken)
        {
            Console.WriteLine($"[Update] Fetching GitHub releases (channel={channel}, current={currentVersion}).");
            var diagnostics = new UpdateCheckDiagnostics
            {
                CheckedUtc = DateTimeOffset.UtcNow.ToString("O"),
                Channel = channel.ToString(),
                CurrentVersion = currentVersion?.Trim() ?? string.Empty
            };
            List<GitHubRelease> releases = await FetchReleasesAsync(cancellationToken).ConfigureAwait(false);
            if (releases == null || releases.Count == 0)
            {
                Console.WriteLine("[Update] No releases returned from GitHub.");
                diagnostics.Decision = "no-releases";
                return new UpdateCheckEvaluation(null, diagnostics);
            }

            GitHubRelease? betaCandidate = SelectBetaCandidate(releases);
            GitHubRelease? stableCandidate = SelectStableCandidate(releases);
            diagnostics.BetaCandidate = ToDiagnostics(betaCandidate);
            diagnostics.StableCandidate = ToDiagnostics(stableCandidate);

            if (channel == GitHubReleaseChannel.Beta)
            {
                Console.WriteLine($"[Update] Beta candidate: {DescribeRelease(betaCandidate)}");
                Console.WriteLine($"[Update] Stable candidate: {DescribeRelease(stableCandidate)}");
            }
            else
            {
                Console.WriteLine($"[Update] Stable candidate: {DescribeRelease(stableCandidate)}");
            }

            GitHubRelease? candidate = channel == GitHubReleaseChannel.Beta
                ? SelectBestBetaOrStableCandidate(releases)
                : SelectStableCandidate(releases);
            diagnostics.SelectedCandidate = ToDiagnostics(candidate);

            if (candidate == null)
            {
                Console.WriteLine("[Update] No suitable release candidate found.");
                diagnostics.Decision = "no-suitable-candidate";
                return new UpdateCheckEvaluation(null, diagnostics);
            }

            string releaseTag = (candidate.TagName ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(releaseTag))
            {
                diagnostics.Decision = "candidate-missing-tag";
                return new UpdateCheckEvaluation(null, diagnostics);
            }

            Console.WriteLine($"[Update] Candidate release: tag={releaseTag}, prerelease={candidate.Prerelease}, published={candidate.PublishedAt:O}, target={candidate.TargetCommitish}.");

            if (!IsReleaseNewer(releaseTag, currentVersion ?? string.Empty))
            {
                Console.WriteLine("[Update] Candidate is not newer than current version.");
                diagnostics.Decision = "candidate-not-newer";
                return new UpdateCheckEvaluation(null, diagnostics);
            }

            if (!Uri.TryCreate(candidate.HtmlUrl, UriKind.Absolute, out Uri? releaseUri))
                releaseUri = BuildReleasesPageUri();

            string releaseName = string.IsNullOrWhiteSpace(candidate.Name) ? releaseTag : candidate.Name;
            string releaseNotes = candidate.Body ?? string.Empty;
            DateTime publishedAt = candidate.PublishedAt ?? DateTime.MinValue;

            IReadOnlyCollection<ReleaseManifestAsset>? verifiedAssets = await GetVerifiedReleaseAssetsAsync(
                candidate,
                releaseTag,
                cancellationToken).ConfigureAwait(false);
            if (verifiedAssets is null)
            {
                Console.WriteLine("[Update] Candidate release manifest is missing or inconsistent with GitHub assets.");
                diagnostics.Decision = "candidate-release-manifest-invalid";
                return new UpdateCheckEvaluation(null, diagnostics);
            }

            (string? manifestUrl, string? manifestSha256, long manifestSize, Uri? archiveUrl, string? archiveName, string? archiveSha256, long archiveSize) = GetPatchAssets(verifiedAssets);
            (Uri? installerUrl, string? installerName, string? installerSha256, long installerSize) = GetInstallerAsset(verifiedAssets);
            diagnostics.SelectedCandidate = ToDiagnostics(candidate, !string.IsNullOrWhiteSpace(manifestUrl) && archiveUrl != null, installerUrl != null);
            diagnostics.Decision = channel == GitHubReleaseChannel.Beta
                ? "beta-or-stable-candidate-selected"
                : "stable-candidate-selected";

            return new UpdateCheckEvaluation(
                new UpdateCheckResult(
                    new UpdateReleaseDetails(
                        releaseTag,
                        releaseName,
                        releaseNotes,
                        releaseUri,
                        publishedAt),
                    new PatchUpdateDetails(
                        manifestUrl,
                        manifestSha256,
                        manifestSize,
                        archiveUrl,
                        archiveName,
                        archiveSha256,
                        archiveSize),
                    new InstallerUpdateDetails(
                        installerUrl,
                        installerName,
                        installerSha256,
                        installerSize),
                    diagnostics),
                diagnostics);
        }

        private static Uri BuildReleasesPageUri() => new UriBuilder(
            Uri.UriSchemeHttps,
            "github.com",
            -1,
            "/ATAC-Helicopter/VaultSync/releases").Uri;

        private static bool IsReleaseNewer(string releaseTag, string currentVersion)
        {
            return VersionHelper.CompareReleaseIdentities(releaseTag, currentVersion) > 0;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient
            {
                BaseAddress = new UriBuilder(Uri.UriSchemeHttps, "api.github.com").Uri,
                Timeout     = TimeSpan.FromSeconds(20),
                MaxResponseContentBufferSize = MaxReleaseManifestBytes
            };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("VaultSync-Updater/1.0");
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));

            string? token = Environment.GetEnvironmentVariable("VAULTSYNC_GH_TOKEN")
                        ?? Environment.GetEnvironmentVariable("GITHUB_TOKEN");
            if (!string.IsNullOrWhiteSpace(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            return client;
        }

        private static async Task<List<GitHubRelease>> FetchReleasesAsync(CancellationToken cancellationToken)
        {
            List<GitHubRelease>? cachedReleases = GetFreshCachedReleases();
            if (cachedReleases is not null)
                return cachedReleases;

            var releases = new List<GitHubRelease>();

            for (int page = 1; page <= MaxReleasePages; page++)
            {
                string endpoint = $"{ReleasesEndpointBase}?per_page={ReleasesPerPage}&page={page}";
                ReleasePageResult result = await FetchReleasePageAsync(endpoint, cancellationToken).ConfigureAwait(false);
                if (result.UseCache)
                    return GetCachedReleases();

                if (result.Releases is not { Count: > 0 })
                    break;

                releases.AddRange(result.Releases);
                UpdateReleaseCache(releases, result.ETag);
            }

            if (releases.Count > 0)
                UpdateReleaseCache(releases, etag: null);

            return releases;
        }

        private static List<GitHubRelease>? GetFreshCachedReleases()
        {
            lock (s_releaseCacheLock)
            {
                bool isFresh = s_releaseCache is { Count: > 0 } &&
                    s_releaseCacheTimestamp.HasValue &&
                    DateTimeOffset.UtcNow - s_releaseCacheTimestamp.Value <= s_releaseCacheTtl;
                return isFresh ? [.. s_releaseCache!] : null;
            }
        }

        private static List<GitHubRelease> GetCachedReleases()
        {
            lock (s_releaseCacheLock)
            {
                return s_releaseCache is null ? [] : [.. s_releaseCache];
            }
        }

        private static async Task<ReleasePageResult> FetchReleasePageAsync(
            string endpoint,
            CancellationToken cancellationToken)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
                string? cachedEtag;
                lock (s_releaseCacheLock)
                {
                    cachedEtag = s_releaseEtag;
                }

                if (!string.IsNullOrWhiteSpace(cachedEtag))
                    request.Headers.IfNoneMatch.ParseAdd(cachedEtag);

                using HttpResponseMessage response = await s_httpClient
                    .SendAsync(request, cancellationToken)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotModified)
                    return new ReleasePageResult(null, null, UseCache: true);

                if (!response.IsSuccessStatusCode)
                    return new ReleasePageResult(null, null, UseCache: false);

                List<GitHubRelease>? releases = await response.Content
                    .ReadFromJsonAsync<List<GitHubRelease>>(cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                return new ReleasePageResult(releases, response.Headers.ETag?.Tag, UseCache: false);
            }
            catch
            {
                return new ReleasePageResult(null, null, UseCache: false);
            }
        }

        private static void UpdateReleaseCache(List<GitHubRelease> releases, string? etag)
        {
            lock (s_releaseCacheLock)
            {
                if (!string.IsNullOrWhiteSpace(etag))
                    s_releaseEtag = etag;

                s_releaseCache = [.. releases];
                s_releaseCacheTimestamp = DateTimeOffset.UtcNow;
            }
        }

        private sealed record ReleasePageResult(List<GitHubRelease>? Releases, string? ETag, bool UseCache);

        internal static GitHubRelease? SelectStableCandidate(List<GitHubRelease> releases) =>
            releases
                .Where(release => !release.Draft && !release.Prerelease &&
                    string.IsNullOrEmpty(VersionHelper.GetPrereleaseLabel(release.TagName)))
                .Select(release => (Release: release, Version: VersionHelper.TryParse(release.TagName)))
                .Where(candidate => candidate.Version is not null)
                .OrderByDescending(candidate => candidate.Version)
                .ThenByDescending(candidate => candidate.Release.PublishedAt)
                .FirstOrDefault().Release;

        private static GitHubRelease? SelectBetaCandidate(List<GitHubRelease> releases)
        {
            GitHubRelease? devBranch = releases
                .Where(r => !r.Draft && string.Equals(r.TargetCommitish, DevBranchName, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => r.PublishedAt ?? DateTime.MinValue)
                .FirstOrDefault();

            return devBranch ?? SelectStableCandidate(releases);
        }

        private static GitHubRelease? SelectBestBetaOrStableCandidate(List<GitHubRelease> releases)
        {
            GitHubRelease? betaCandidate = SelectBetaCandidate(releases);
            GitHubRelease? stableCandidate = SelectStableCandidate(releases);

            if (betaCandidate is null)
                return stableCandidate;
            if (stableCandidate is null)
                return betaCandidate;

            int versionCompare = VersionHelper.CompareReleaseIdentities(betaCandidate.TagName, stableCandidate.TagName);
            if (versionCompare > 0)
                return betaCandidate;
            if (versionCompare < 0)
                return stableCandidate;

            DateTime betaDate = betaCandidate.PublishedAt ?? DateTime.MinValue;
            DateTime stableDate = stableCandidate.PublishedAt ?? DateTime.MinValue;

            if (betaDate > stableDate)
                return betaCandidate;
            if (stableDate > betaDate)
                return stableCandidate;

            return stableCandidate;
        }

        internal sealed class GitHubRelease
        {
            [JsonPropertyName("tag_name")]
            public string? TagName { get; set; }

            [JsonPropertyName("name")]
            public string? Name { get; set; }

            [JsonPropertyName("body")]
            public string? Body { get; set; }

            [JsonPropertyName("html_url")]
            public string? HtmlUrl { get; set; }

            [JsonPropertyName("draft")]
            public bool Draft { get; set; }

            [JsonPropertyName("prerelease")]
            public bool Prerelease { get; set; }

            [JsonPropertyName("published_at")]
            public DateTime? PublishedAt { get; set; }

            [JsonPropertyName("target_commitish")]
            public string? TargetCommitish { get; set; }

            [JsonPropertyName("assets")]
            public List<GitHubAsset>? Assets { get; set; }
        }

        internal sealed class GitHubAsset
        {
            [JsonPropertyName("name")]
            public string? Name { get; set; }

            [JsonPropertyName("browser_download_url")]
            public string? BrowserDownloadUrl { get; set; }

            [JsonPropertyName("size")]
            public long Size { get; set; }

            [JsonPropertyName("digest")]
            public string? Digest { get; set; }
        }

        private static async Task<IReadOnlyCollection<ReleaseManifestAsset>?> GetVerifiedReleaseAssetsAsync(
            GitHubRelease release,
            string releaseTag,
            CancellationToken cancellationToken)
        {
            if (!TryGetReleaseManifestAsset(
                    release.Assets,
                    releaseTag,
                    out GitHubAsset? manifestAsset,
                    out Uri? manifestUri,
                    out string? expectedHash))
                return null;

            try
            {
                bool cacheHit = VerifiedReleaseAssetCache.Default.TryRead(
                    manifestUri!.AbsoluteUri,
                    expectedHash!,
                    manifestAsset!.Size,
                    MaxReleaseManifestBytes,
                    out byte[] bytes);
                if (!cacheHit)
                {
                    bytes = await s_httpClient.GetByteArrayAsync(manifestUri, cancellationToken).ConfigureAwait(false);
                }

                IReadOnlyCollection<ReleaseManifestAsset>? verified = ValidateDownloadedReleaseManifest(
                    bytes,
                    manifestAsset,
                    expectedHash!,
                    releaseTag,
                    release.Prerelease,
                    release.Assets!);
                if (!cacheHit && verified is not null)
                {
                    VerifiedReleaseAssetCache.Default.Write(
                        manifestUri.AbsoluteUri,
                        expectedHash!,
                        manifestAsset.Size,
                        MaxReleaseManifestBytes,
                        bytes);
                }

                return verified;
            }
            catch (HttpRequestException)
            {
                return null;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        internal static bool TryGetReleaseManifestAsset(
            IReadOnlyCollection<GitHubAsset>? releaseAssets,
            string releaseTag,
            out GitHubAsset? manifestAsset,
            out Uri? manifestUri,
            out string? expectedHash)
        {
            manifestAsset = null;
            manifestUri = null;
            expectedHash = null;
            List<GitHubAsset> matches = releaseAssets?
                .Where(asset => string.Equals(asset.Name, ReleaseManifestVerifier.ManifestName, StringComparison.Ordinal))
                .ToList() ?? [];
            if (matches.Count != 1)
                return false;

            manifestAsset = matches[0];
            expectedHash = TryParseSha256Digest(manifestAsset.Digest);
            return manifestAsset.Size is > 0 and <= MaxReleaseManifestBytes &&
                   TryGetTrustedReleaseAssetUri(manifestAsset.BrowserDownloadUrl, out manifestUri) &&
                   manifestUri is not null &&
                   ReleaseManifestVerifier.IsOfficialAssetUrl(manifestUri.AbsoluteUri, releaseTag, ReleaseManifestVerifier.ManifestName) &&
                   expectedHash is not null;
        }

        internal static IReadOnlyCollection<ReleaseManifestAsset>? ValidateDownloadedReleaseManifest(
            byte[] bytes,
            GitHubAsset manifestAsset,
            string expectedHash,
            string releaseTag,
            bool prerelease,
            IReadOnlyCollection<GitHubAsset> releaseAssets)
        {
            if (bytes.LongLength != manifestAsset.Size || bytes.Length > MaxReleaseManifestBytes)
                return null;

            string actualHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!string.Equals(actualHash, expectedHash, StringComparison.Ordinal))
                return null;

            List<PublishedReleaseAsset> publishedAssets = releaseAssets
                .Where(asset => asset.Name is not null)
                .Select(asset => new PublishedReleaseAsset(
                    asset.Name!,
                    asset.BrowserDownloadUrl,
                    asset.Size,
                    asset.Digest))
                .ToList();
            return ReleaseManifestVerifier.TryValidate(
                Encoding.UTF8.GetString(bytes),
                releaseTag,
                prerelease,
                publishedAssets,
                out IReadOnlyDictionary<string, ReleaseManifestAsset> assets)
                ? assets.Values.ToList()
                : null;
        }

        internal static (string? ManifestUrl, string? ManifestSha256, long ManifestSize, Uri? ArchiveUrl, string? ArchiveName, string? ArchiveSha256, long ArchiveSize) GetPatchAssets(IReadOnlyCollection<ReleaseManifestAsset> assets)
        {
            if (assets.Count == 0)
                return (null, null, 0, null, null, null, 0);

            List<string> suffixes = GetPlatformSuffixes();
            if (suffixes.Count == 0)
                return (null, null, 0, null, null, null, 0);

            foreach (string platformSuffix in suffixes)
            {
                string manifestName = $"vaultsync-patch-{platformSuffix}.json";
                string archiveName = $"vaultsync-patch-{platformSuffix}.zip";

                ReleaseManifestAsset? manifest = assets.FirstOrDefault(a => string.Equals(a.Name, manifestName, StringComparison.OrdinalIgnoreCase));
                ReleaseManifestAsset? archive = assets.FirstOrDefault(a => string.Equals(a.Name, archiveName, StringComparison.OrdinalIgnoreCase));

                if (manifest is null || archive is null ||
                    !TryGetTrustedReleaseAssetUri(manifest.DownloadUrl, out Uri? manifestUri))
                    continue;

                if (!TryGetTrustedReleaseAssetUri(archive.DownloadUrl, out Uri? archiveUri))
                    continue;

                return (
                    manifestUri!.AbsoluteUri,
                    manifest.Sha256,
                    manifest.SizeBytes,
                    archiveUri,
                    archive.Name,
                    archive.Sha256,
                    archive.SizeBytes);
            }

            return (null, null, 0, null, null, null, 0);
        }

        internal static (Uri? InstallerUrl, string? InstallerName, string? InstallerSha256, long InstallerSize) GetInstallerAsset(IReadOnlyCollection<ReleaseManifestAsset> assets)
        {
            if (assets.Count == 0)
                return (null, null, null, 0);

            ReleaseManifestAsset? asset = FindInstallerAssetForCurrentPlatform(assets);

            if (asset is null || string.IsNullOrWhiteSpace(asset.DownloadUrl))
                return (null, null, null, 0);

            return TryGetTrustedReleaseAssetUri(asset.DownloadUrl, out Uri? url)
                ? (url, asset.Name, asset.Sha256, asset.SizeBytes)
                : (null, null, null, 0);
        }

        private static ReleaseManifestAsset? FindInstallerAssetForCurrentPlatform(
            IReadOnlyCollection<ReleaseManifestAsset> assets)
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                return assets.FirstOrDefault(a =>
                    a.Name is not null &&
                    a.Name.Contains("setup", StringComparison.OrdinalIgnoreCase) &&
                    a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
                return FindMacInstallerAsset(assets);
            return RuntimeInformation.IsOSPlatform(OSPlatform.Linux)
                ? FindLinuxInstallerAsset(assets)
                : null;
        }

        private static ReleaseManifestAsset? FindMacInstallerAsset(IReadOnlyCollection<ReleaseManifestAsset> assets)
        {
            string architectureMarker = RuntimeInformation.OSArchitecture == Architecture.Arm64
                ? "macos-apple-silicon"
                : "macos-intel";
            return assets.FirstOrDefault(a =>
                       a.Name is not null &&
                       a.Name.Contains(architectureMarker, StringComparison.OrdinalIgnoreCase) &&
                       a.Name.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase))
                   ?? assets.FirstOrDefault(a =>
                       a.Name is not null &&
                       a.Name.EndsWith(".dmg", StringComparison.OrdinalIgnoreCase));
        }

        private static ReleaseManifestAsset? FindLinuxInstallerAsset(IReadOnlyCollection<ReleaseManifestAsset> assets)
        {
            bool preferDebianPackage = ShouldPreferDebianPackage();
            ReleaseManifestAsset? asset = preferDebianPackage ? FindLinuxAsset(assets, ".deb") : null;
            return asset
                   ?? FindLinuxAsset(assets, ".AppImage")
                   ?? FindLinuxAsset(assets, ".tar.gz")
                   ?? (preferDebianPackage ? null : FindLinuxAsset(assets, ".deb"));
        }

        internal static bool TryGetTrustedReleaseAssetUri(string? value, out Uri? uri)
        {
            uri = null;
            if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? parsed) ||
                !string.Equals(parsed.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(parsed.Host, "github.com", StringComparison.OrdinalIgnoreCase) ||
                !parsed.IsDefaultPort ||
                !string.IsNullOrEmpty(parsed.UserInfo) ||
                !string.IsNullOrEmpty(parsed.Query) ||
                !string.IsNullOrEmpty(parsed.Fragment) ||
                !(parsed.AbsolutePath.StartsWith(
                    "/ATAC-Helicopter/VaultSync/releases/download/",
                    StringComparison.OrdinalIgnoreCase) ||
                  parsed.AbsolutePath.StartsWith(
                    "/FGLabs-dev/VaultSync/releases/download/",
                    StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            uri = parsed;
            return true;
        }

        internal static string? TryParseSha256Digest(string? digest)
        {
            const string prefix = "sha256:";
            string normalized = (digest ?? string.Empty).Trim();
            if (!normalized.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return null;

            string hash = normalized[prefix.Length..].Trim();
            return hash.Length == 64 && hash.All(Uri.IsHexDigit)
                ? hash.ToLowerInvariant()
                : null;
        }

        private static ReleaseManifestAsset? FindLinuxAsset(IReadOnlyCollection<ReleaseManifestAsset> assets, string extension)
        {
            foreach (string suffix in GetLinuxAssetSuffixes())
            {
                ReleaseManifestAsset? asset = assets.FirstOrDefault(a =>
                    a.Name is not null &&
                    a.Name.Contains(suffix, StringComparison.OrdinalIgnoreCase) &&
                    a.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
                if (asset != null)
                    return asset;
            }

            return assets.FirstOrDefault(a =>
                a.Name is not null &&
                a.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
        }

        private static bool ShouldPreferDebianPackage()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
                return false;

            if (File.Exists("/usr/bin/dpkg") || File.Exists("/bin/dpkg"))
                return true;

            try
            {
                const string osReleasePath = "/etc/os-release";
                if (!File.Exists(osReleasePath))
                    return false;

                string osRelease = File.ReadAllText(osReleasePath);
                return osRelease.Contains("ID=debian", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID=ubuntu", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID=zorin", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID_LIKE=debian", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID_LIKE=\"debian", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID_LIKE=ubuntu", StringComparison.OrdinalIgnoreCase) ||
                       osRelease.Contains("ID_LIKE=\"ubuntu", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static List<string> GetPlatformSuffixes()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                return ["windows"];
            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                string suffix = RuntimeInformation.ProcessArchitecture == Architecture.Arm64
                    ? "macos-apple-silicon"
                    : "macos-intel";
                return [suffix, "macos"];
            }
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                List<string> suffixes = GetLinuxPatchSuffixes();
                suffixes.Add("linux");
                return suffixes;
            }
            return [];
        }

        private static List<string> GetLinuxPatchSuffixes()
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => ["linux-arm64"],
                _ => ["linux-x64"]
            };
        }

        private static List<string> GetLinuxAssetSuffixes()
        {
            return RuntimeInformation.ProcessArchitecture switch
            {
                Architecture.Arm64 => ["linux-arm64", "arm64", "aarch64"],
                _ => ["linux-x64", "x64", "x86_64", "amd64"]
            };
        }

        private static string DescribeRelease(GitHubRelease? release)
        {
            if (release is null)
                return "none";

            string tag = release.TagName ?? "?";
            string target = string.IsNullOrWhiteSpace(release.TargetCommitish) ? "?" : release.TargetCommitish;
            string published = release.PublishedAt?.ToString("O") ?? "?";
            return $"tag={tag}, prerelease={release.Prerelease}, published={published}, target={target}";
        }

        private static UpdateReleaseCandidateDiagnostics ToDiagnostics(GitHubRelease? release, bool? hasPatch = null, bool? hasInstaller = null)
        {
            if (release is null)
                return new UpdateReleaseCandidateDiagnostics();

            return new UpdateReleaseCandidateDiagnostics
            {
                Tag = (release.TagName ?? string.Empty).Trim(),
                TargetCommitish = (release.TargetCommitish ?? string.Empty).Trim(),
                Prerelease = release.Prerelease,
                PublishedUtc = release.PublishedAt?.ToUniversalTime().ToString("O") ?? string.Empty,
                HasPatch = hasPatch ?? false,
                HasInstaller = hasInstaller ?? false
            };
        }
    }
}
