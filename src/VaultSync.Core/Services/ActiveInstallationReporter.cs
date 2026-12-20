using System.Globalization;
using System.Net;
using System.Text;

namespace VaultSync.Core.Services;

public sealed class ActiveInstallationReporter : IDisposable
{
    private const string Endpoint = "https://fglabs.dev/api/vaultsync/activity";
    private readonly object gate = new();
    private readonly string directory;
    private readonly string choicePath;
    private readonly string tokenPath;
    private readonly HttpClient http;
    private readonly TimeProvider clock;
    private readonly ITimer timer;
    private CancellationTokenSource? consent;
    private DateOnly? activityDay;
    private DateOnly? sentDay;
    private DateTimeOffset nextAttempt;
    private bool needsNotice;
    private bool sending;
    private bool disposed;

    public ActiveInstallationReporter(string directory) : this(directory,
        new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        { Timeout = TimeSpan.FromSeconds(10) }, TimeProvider.System) { }

    internal ActiveInstallationReporter(string directory, HttpClient http, TimeProvider clock)
    {
        this.directory = directory;
        this.http = http;
        this.clock = clock;
        choicePath = Path.Combine(directory, "consent-v1");
        tokenPath = Path.Combine(directory, "daily-token");
        try
        {
            string? choice = ReadSmallFile(choicePath, 1);
            needsNotice = choice is null;
            if (choice == "1") consent = new();
            ReadCurrentToken(Day(clock.GetUtcNow()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        timer = clock.CreateTimer(_ => { _ = FlushAsync(); }, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public bool Enabled { get { lock (gate) return consent is not null; } }
    public bool NeedsNotice { get { lock (gate) return needsNotice; } }

    public bool SetConsent(bool enabled)
    {
        lock (gate)
        {
            if (disposed) return false;
            // Revoke the in-memory choice before touching the filesystem.
            consent?.Cancel();
            consent?.Dispose();
            consent = null;
            activityDay = null;
            try
            {
                WritePrivate(choicePath, enabled ? "1" : "0");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
            needsNotice = false;
            if (enabled)
            {
                consent = new();
                nextAttempt = default;
                MarkActive();
            }
            return true;
        }
    }

    public void MarkActive()
    {
        lock (gate)
        {
            if (consent is null) return;
            DateOnly today = Day(clock.GetUtcNow());
            if (activityDay == today || sentDay == today) return;
            activityDay = today;
            timer.Change(TimeSpan.Zero, TimeSpan.FromMinutes(1));
        }
    }

    internal async Task FlushAsync()
    {
        HttpRequestMessage? message = null;
        try
        {
            Task<HttpResponseMessage> request;
            DateOnly today;
            CancellationToken permission;
            lock (gate)
            {
                if (disposed || sending) return;
                DateTimeOffset now = clock.GetUtcNow();
                today = Day(now);
                string? packet = ReadCurrentToken(today);
                if (consent is null || activityDay != today || sentDay == today || now < nextAttempt) return;
                if (packet is null)
                {
                    packet = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " " + Guid.NewGuid().ToString("D");
                    WritePrivate(tokenPath, packet);
                }
                permission = consent.Token;
                nextAttempt = now.AddMinutes(1);
                message = new HttpRequestMessage(HttpMethod.Post, Endpoint)
                {
                    Content = new StringContent(packet, Encoding.ASCII, "text/plain")
                };
                request = http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, permission);
                sending = true;
            }
            try
            {
                using HttpResponseMessage response = await request.ConfigureAwait(false);
                lock (gate)
                {
                    if (permission.IsCancellationRequested) return;
                    if (response.StatusCode == HttpStatusCode.NoContent)
                        sentDay = today;
                    else if (response.StatusCode == HttpStatusCode.TooManyRequests)
                        nextAttempt = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
                }
            }
            finally { lock (gate) sending = false; }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException) { }
        finally { message?.Dispose(); }
    }

    private string? ReadCurrentToken(DateOnly today)
    {
        string? packet = ReadSmallFile(tokenPath, 47);
        if (packet is null) return null;
        if (packet.Length != 47 || packet[10] != ' ' ||
            !DateOnly.TryParseExact(packet[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ||
            !Guid.TryParseExact(packet[11..], "D", out Guid token) || token.Version != 4 || day > today)
            throw new IOException("Invalid activity token.");
        if (day == today) return packet;
        File.Delete(tokenPath);
        return null;
    }

    private string? ReadSmallFile(string path, int maximum)
    {
        try
        {
            EnsureUnlinked(directory);
            EnsureUnlinked(path);
            using var stream = File.OpenRead(path);
            var bytes = new byte[maximum + 1];
            int count = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            if (count > maximum) throw new IOException("Invalid activity state.");
            return Encoding.ASCII.GetString(bytes, 0, count);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private void WritePrivate(string path, string value)
    {
        if (Directory.Exists(directory)) EnsureUnlinked(directory);
        PrivateDataPermissions.EnsureDirectory(directory);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            using (var stream = new FileStream(temporary, options))
            {
                stream.Write(Encoding.ASCII.GetBytes(value));
                stream.Flush(true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    private static void EnsureUnlinked(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked activity state.");
    }

    private static DateOnly Day(DateTimeOffset value) => DateOnly.FromDateTime(value.UtcDateTime);

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            timer.Dispose();
            consent?.Cancel();
            consent?.Dispose();
            consent = null;
        }
        http.Dispose();
    }
}
