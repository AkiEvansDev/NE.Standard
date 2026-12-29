using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The upload endpoint with an application's own store: the size limits are told apart from the store's failures by the stream
/// that enforces them, and a store may read the upload the way older code does.
/// </summary>
public sealed class WebFileEndpointsStoreTests : IAsyncDisposable
{
    private const string UploadRoute = "/_ne/files/upload";
    private const string SessionSecret = "upload-store-session";

    private readonly WebApplication _app;

    public WebFileEndpointsStoreTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    /// <summary>The classic <c>ReadAsync(byte[], int, int)</c> once fell through to a synchronous read the request body refuses.</summary>
    [Fact]
    public async Task AStoreReadingWithTheArrayOverloadStoresTheFile()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage response = await UploadAsync("data.bin", new byte[4096]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(4096, _app.Services.GetRequiredService<ArrayReadingStore>().LastSize);
    }

    /// <summary>A store's own <see cref="InvalidOperationException"/> is its failure, never a "too large" answer.</summary>
    [Fact]
    public async Task AStoreFailureIsNotAnsweredAsTooLarge()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        HttpStatusCode? status = null;

        try
        {
            using HttpResponseMessage response = await UploadAsync(ArrayReadingStore.FailingName, new byte[16]);

            status = response.StatusCode;
        }
        catch (InvalidOperationException)
        {
            // The test server hands the endpoint's unhandled failure to the client as it is.
        }

        Assert.NotEqual(HttpStatusCode.RequestEntityTooLarge, status);
    }

    private async Task<HttpResponseMessage> UploadAsync(string fileName, byte[] content)
    {
        using HttpClient client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        using MultipartFormDataContent form = new("test-boundary");
        using ByteArrayContent part = new(content);

        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(part, "file", fileName);

        return await client.PostAsync(new Uri(UploadRoute, UriKind.Relative), form, CancellationToken.None).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
        => await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

    private sealed class TestUIStartup : UIStartupBase;

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddSingleton<ArrayReadingStore>();
            _ = services.AddSingleton<IUIFileStore>(provider => provider.GetRequiredService<ArrayReadingStore>());
        }
    }

    /// <summary>Reads an upload through the array overload, and fails one named for it the way a store's own bug would.</summary>
    internal sealed class ArrayReadingStore : IUIFileStore
    {
        public const string FailingName = "fail.bin";

        public long LastSize { get; private set; }

        public async Task<UIUploadFile> SaveUploadAsync(string sessionId, string selectionId, string fileName, string? contentType, Stream content, CancellationToken cancellationToken = default)
        {
            if (fileName == FailingName)
                throw new InvalidOperationException("The store failed on its own.");

            var buffer = new byte[1024];
            long size = 0;
            int read;

#pragma warning disable CA1835 // The array overload is the point: older store code reads this way.
            while ((read = await content.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
#pragma warning restore CA1835
                size += read;

            LastSize = size;

            return new UIUploadFile { FileId = Guid.NewGuid().ToString("N"), FileName = fileName, ContentType = contentType, Size = size };
        }

        public Task<IReadOnlyList<UIUploadFile>> GetSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<UIUploadFile>>([]);

        public Task<UIUploadFile?> GetUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
            => Task.FromResult<UIUploadFile?>(null);

        public Task<Stream?> OpenUploadAsync(string sessionId, string fileId, CancellationToken cancellationToken = default)
            => Task.FromResult<Stream?>(null);

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Stream content, CancellationToken cancellationToken = default)
            => Task.FromResult(Guid.NewGuid().ToString("N"));

        public Task<string> StageDownloadAsync(string sessionId, string fileName, string contentType, Func<Stream, CancellationToken, ValueTask> writeAsync, CancellationToken cancellationToken = default)
            => Task.FromResult(Guid.NewGuid().ToString("N"));

        public Task<UIStagedDownload?> TakeDownloadAsync(string sessionId, string token, CancellationToken cancellationToken = default)
            => Task.FromResult<UIStagedDownload?>(null);

        public Task RemoveSelectionAsync(string sessionId, string selectionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task RemoveSessionAsync(string sessionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task MoveSessionAsync(string fromSessionId, string toSessionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task<int> CleanupAsync(DateTime utcNow, TimeSpan uploadRetention, TimeSpan downloadRetention, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
    }
}
