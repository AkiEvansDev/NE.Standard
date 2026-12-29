using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Files;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>Exercises the real upload endpoint, so a body over the limit is refused by <c>LimitedStream</c> itself.</summary>
public sealed class WebFileEndpointsUploadLimitTests : IAsyncDisposable
{
    // WebFileEndpoints.Prefix is internal; this mirrors it rather than reaching for it.
    private const string UploadRoute = "/_ne/files/upload";

    private const long MaxFileSize = 1024;

    // What each file counts beyond its bytes: the store's fixed entry and its name, "part-0.bin", as held in memory.
    private const long FileEntry = UIAllowanceCharge.EntryBytes + (10 * sizeof(char));

    // Two whole files, then room for one of half the size.
    private const long MaxSessionBytes = (2 * (MaxFileSize + FileEntry)) + FileEntry + (MaxFileSize / 2);
    private const long MaxTotalBytes = MaxFileSize + FileEntry + FileEntry + (MaxFileSize / 2);
    private const int MaxFilesPerSelection = 2;
    private const string SessionSecret = "upload-limit-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);
    private const string OtherSessionSecret = "upload-limit-other-session";

    private static readonly string StorageRoot = Path.Combine(Path.GetTempPath(), $"ne.test.upload-limit.{Guid.NewGuid():N}");

    private readonly WebApplication _app;

    public WebFileEndpointsUploadLimitTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    [Fact]
    public async Task RejectsABodyLongerThanTheLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await UploadAsync(new byte[MaxFileSize + 1]);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task AcceptsABodyAtTheLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await UploadAsync(new byte[MaxFileSize]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>What a session already holds counts: the upload that would cross its limit is refused, the ones before it kept.</summary>
    [Fact]
    public async Task RefusesAnUploadPastTheSessionsLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage first = await UploadAsync(new byte[MaxFileSize]);
        using HttpResponseMessage second = await UploadAsync(new byte[MaxFileSize]);
        using HttpResponseMessage crossing = await UploadAsync(new byte[MaxFileSize]);
        using HttpResponseMessage fitting = await UploadAsync(new byte[MaxSessionBytes - (2 * (MaxFileSize + FileEntry)) - FileEntry]);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, crossing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    /// <summary>A selection refused part-way leaves nothing behind: the files saved before the failure go with it.</summary>
    [Fact]
    public async Task SelectionThatFailsPartWayKeepsNoFiles()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage crossing = await UploadAsync(new byte[MaxFileSize], new byte[MaxFileSize + 1]);
        using HttpResponseMessage tooMany = await UploadAsync(new byte[1], new byte[1], new byte[1]);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, crossing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(0, await _app.Services.GetRequiredService<IUIFileStore>().GetUploadedBytesAsync(SessionId, TestContext.Current.CancellationToken));
    }

    /// <summary>
    /// Bytes still arriving count against the session: an upload beside one in flight gets what is left, not the whole allowance.
    /// </summary>
    [Fact]
    public async Task ParallelUploadsShareTheSessionsAllowance()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage held = await UploadAsync(new byte[MaxFileSize]);

        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<HttpResponseMessage> inFlight = UploadAsync(new GatedContent(new byte[MaxFileSize - 1], new byte[1], gate.Task));

        // The multipart reader holds back what could be the start of a boundary, so not every byte sent is read yet.
        await WaitUntilReservedAsync(FileEntry + (MaxFileSize / 2));

        using HttpResponseMessage beside = await UploadAsync(new byte[MaxFileSize]);

        gate.SetResult();

        using HttpResponseMessage finished = await inFlight.WaitAsync(TestContext.Current.CancellationToken);
        using HttpResponseMessage fitting = await UploadAsync(new byte[MaxSessionBytes - (2 * (MaxFileSize + FileEntry)) - FileEntry]);

        Assert.Equal(HttpStatusCode.OK, held.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, beside.StatusCode);
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    /// <summary>Every session's uploads share one process-wide limit: a second client meets what the first one stored.</summary>
    [Fact]
    public async Task RefusesAnUploadPastTheProcessWideLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        // Set on the built application's own options: the test startup's copy is what a host configures, this is what it reads.
        _app.Services.GetRequiredService<UIApplication>().Files.MaxUploadBytesTotal = MaxTotalBytes;

        using HttpResponseMessage first = await UploadAsAsync(SessionSecret, new byte[MaxFileSize]);
        using HttpResponseMessage crossing = await UploadAsAsync(OtherSessionSecret, new byte[MaxFileSize]);
        using HttpResponseMessage fitting = await UploadAsAsync(OtherSessionSecret, new byte[MaxFileSize / 4]);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, crossing.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    /// <summary>A selection refused part-way stored nothing, so it leaves nothing counted against the process-wide limit either.</summary>
    [Fact]
    public async Task SelectionThatFailsPartWayCountsNothingAgainstTheProcessWideLimit()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        _app.Services.GetRequiredService<UIApplication>().Files.MaxUploadBytesTotal = MaxTotalBytes;

        using HttpResponseMessage tooMany = await UploadAsAsync(SessionSecret, new byte[MaxFileSize / 2], new byte[MaxFileSize / 2], new byte[1]);
        using HttpResponseMessage fitting = await UploadAsAsync(OtherSessionSecret, new byte[MaxFileSize]);

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fitting.StatusCode);
    }

    /// <summary>An empty file still holds an entry and a file on disk, so it counts one: bytes alone left empty files free.</summary>
    [Fact]
    public async Task EveryUploadIsChargedItsEntry()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var fits = (int)(MaxSessionBytes / FileEntry);

        for (var i = 0; i < fits; i++)
        {
            using HttpResponseMessage empty = await UploadAsync(Array.Empty<byte>());

            Assert.Equal(HttpStatusCode.OK, empty.StatusCode);
        }

        using HttpResponseMessage crossing = await UploadAsync(Array.Empty<byte>());

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, crossing.StatusCode);
        Assert.Equal(fits * FileEntry, await _app.Services.GetRequiredService<IUIFileStore>().GetUploadedBytesAsync(SessionId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ANegativeProcessWideLimitIsRefused()
        => Assert.Throws<InvalidOperationException>(() => new UIFileOptions { MaxUploadBytesTotal = -1 }.Validate());

    [Fact]
    public async Task RemovingASessionImmediatelyFreesProcessWideUploadHeadroom()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        _app.Services.GetRequiredService<UIApplication>().Files.MaxUploadBytesTotal = MaxTotalBytes;
        IUIFileStore store = _app.Services.GetRequiredService<IUIFileStore>();

        using HttpResponseMessage first = await UploadAsAsync(SessionSecret, new byte[MaxFileSize]);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using HttpResponseMessage refused = await UploadAsAsync(OtherSessionSecret, new byte[MaxFileSize]);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, refused.StatusCode);

        await store.RemoveSessionAsync(SessionId, ct);

        using HttpResponseMessage freed = await UploadAsAsync(OtherSessionSecret, new byte[MaxFileSize]);
        Assert.Equal(HttpStatusCode.OK, freed.StatusCode);
    }

    [Fact]
    public async Task LimitedStreamZeroByteEofAtExactAllowanceDoesNotThrow()
    {
        WebSessionAllowance allowance = new();
        using WebSessionAllowance.Claim claim = allowance.Open("s-eof", 8, 8);
        using MemoryStream inner = new([1, 2, 3, 4, 5, 6, 7, 8]);
        using WebRequestGuards.LimitedStream limited = new(inner, 8, claim);

        var buffer = new byte[8];
        Assert.Equal(8, await limited.ReadAsync(buffer, TestContext.Current.CancellationToken));
        Assert.Equal(0, await limited.ReadAsync(buffer, TestContext.Current.CancellationToken));
        Assert.False(limited.LimitExceeded);
        Assert.False(limited.AllowanceSpent);
    }

    [Fact]
    public async Task RegisterLocalUploadsRejectsMissingOrLockedFilesAndUploadedEndpointReturnsNotFoundWhenDeleted()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        var tempDir = Path.Combine(Path.GetTempPath(), $"ne-endpoint-local-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(tempDir);
        var localFile = Path.Combine(tempDir, "sample.txt");
        await File.WriteAllBytesAsync(localFile, [10, 20, 30], ct);

        try
        {
            WebFileEndpoints.LocalUploadOutcome missing = await WebFileEndpoints.RegisterLocalUploadsAsync(
                _app.Services,
                SessionId,
                [new WebFileEndpoints.LocalUploadCandidate(Path.Combine(tempDir, "missing.txt"), "missing.txt", "text/plain")],
                ct
            );
            Assert.False(missing.Handled);

            if (OperatingSystem.IsWindows())
            {
                using FileStream exclusive = new(localFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                WebFileEndpoints.LocalUploadOutcome locked = await WebFileEndpoints.RegisterLocalUploadsAsync(
                    _app.Services,
                    SessionId,
                    [new WebFileEndpoints.LocalUploadCandidate(localFile, "sample.txt", "text/plain")],
                    ct
                );
                Assert.False(locked.Handled);
            }

            WebFileEndpoints.LocalUploadOutcome ok = await WebFileEndpoints.RegisterLocalUploadsAsync(
                _app.Services,
                SessionId,
                [new WebFileEndpoints.LocalUploadCandidate(localFile, "sample.txt", "text/plain")],
                ct
            );
            Assert.True(ok.Handled);
            Assert.NotNull(ok.SelectionId);

            IUIFileStore store = _app.Services.GetRequiredService<IUIFileStore>();
            UIUploadFile stored = Assert.Single(await store.GetSelectionAsync(SessionId, ok.SelectionId, ct));

            File.Delete(localFile);

            using HttpClient client = _app.GetTestClient();
            client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");
            using HttpResponseMessage goneResponse = await client.GetAsync(new Uri($"/_ne/files/upload/{stored.FileId}", UriKind.Relative), ct);
            Assert.Equal(HttpStatusCode.NotFound, goneResponse.StatusCode);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    /// <summary>Waits until the endpoint has read at least <paramref name="bytes"/> of a body still arriving, by what the allowance has left.</summary>
    private async Task WaitUntilReservedAsync(long bytes)
    {
        WebSessionAllowance allowance = _app.Services.GetRequiredService<WebSessionAllowance>();
        Stopwatch waited = Stopwatch.StartNew();

        while (true)
        {
            using (WebSessionAllowance.Claim probe = allowance.Open(SessionId, MaxSessionBytes))
            {
                if (probe.Remaining <= MaxSessionBytes - bytes)
                    return;
            }

            Assert.True(waited.Elapsed < TimeSpan.FromSeconds(10), "The upload in flight never reached the endpoint.");

            await Task.Delay(10, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private Task<HttpResponseMessage> UploadAsync(params byte[][] contents)
        => UploadAsAsync(SessionSecret, contents);

    private Task<HttpResponseMessage> UploadAsAsync(string sessionSecret, params byte[][] contents)
    {
        HttpContent[] parts = new HttpContent[contents.Length];

        for (var i = 0; i < contents.Length; i++)
            parts[i] = new ByteArrayContent(contents[i]);

        return UploadAsync(sessionSecret, parts);
    }

    private Task<HttpResponseMessage> UploadAsync(params HttpContent[] parts)
        => UploadAsync(SessionSecret, parts);

    private async Task<HttpResponseMessage> UploadAsync(string sessionSecret, params HttpContent[] parts)
    {
        using HttpClient client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={sessionSecret}");

        using MultipartFormDataContent form = new("test-boundary");

        for (var i = 0; i < parts.Length; i++)
        {
            parts[i].Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            form.Add(parts[i], "file", $"part-{i}.bin");
        }

        return await client.PostAsync(new Uri(UploadRoute, UriKind.Relative), form, CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        if (Directory.Exists(StorageRoot))
            Directory.Delete(StorageRoot, recursive: true);
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => application.ConfigureFiles(options =>
            {
                options.MaxFileSize = MaxFileSize;
                options.MaxUploadBytesPerSession = MaxSessionBytes;
                options.MaxFilesPerSelection = MaxFilesPerSelection;
                options.StorageRoot = StorageRoot;
            });
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>;

    /// <summary>A file part that sends its head, then waits on a gate before its tail — an upload held in flight.</summary>
    private sealed class GatedContent(byte[] head, byte[] tail, Task gate) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
        {
            await stream.WriteAsync(head, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            await stream.WriteAsync(tail, cancellationToken).ConfigureAwait(false);
        }

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
