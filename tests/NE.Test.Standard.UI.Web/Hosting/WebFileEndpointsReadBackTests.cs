using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A selection read back for the page that names it again — a shelf after a reload or a switch: what it holds and each file's
/// content, to its own session alone, and no files once the store holds it no more, which the page takes as gone.
/// </summary>
public sealed class WebFileEndpointsReadBackTests : IAsyncDisposable
{
    // WebFileEndpoints.Prefix is internal; these mirror it rather than reaching for it.
    private const string UploadRoute = "/_ne/files/upload";
    private const string SelectionRoute = "/_ne/files/selection/";
    private const string UploadedRoute = "/_ne/files/upload/";

    private const string SessionSecret = "read-back-session";
    private const string OtherSessionSecret = "read-back-other-session";

    private static readonly string StorageRoot = Path.Combine(Path.GetTempPath(), $"ne.test.read-back.{Guid.NewGuid():N}");

    private readonly WebApplication _app;

    public WebFileEndpointsReadBackTests()
    {
        _app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
    }

    [Fact]
    public async Task ASelectionReadsBackAsTheUploadAnsweredIt()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        Uploaded uploaded = await UploadAsync("cat.png", "image/png", [1, 2, 3]);

        using HttpResponseMessage response = await GetAsync(SessionSecret, SelectionRoute + uploaded.SelectionId);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement file = body.RootElement.GetProperty("files")[0];

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(uploaded.SelectionId, body.RootElement.GetProperty("selectionId").GetString());
        Assert.Equal(uploaded.FileId, file.GetProperty("fileId").GetString());
        Assert.Equal("cat.png", file.GetProperty("fileName").GetString());
        Assert.Equal("image/png", file.GetProperty("contentType").GetString());
        Assert.Equal(3, file.GetProperty("size").GetInt64());
    }

    /// <summary>The picture a shelf draws again: read as often as asked, unlike a staged download, which one fetch takes.</summary>
    [Fact]
    public async Task AnUploadReadsBackAsOftenAsAsked()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        Uploaded uploaded = await UploadAsync("cat.png", "image/png", [1, 2, 3]);

        using HttpResponseMessage first = await GetAsync(SessionSecret, UploadedRoute + uploaded.FileId);
        using HttpResponseMessage second = await GetAsync(SessionSecret, UploadedRoute + uploaded.FileId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("image/png", first.Content.Headers.ContentType?.MediaType);
        Assert.True(first.Headers.CacheControl?.Private);
        Assert.Equal(TimeSpan.FromMinutes(5), first.Headers.CacheControl?.MaxAge);
        Assert.Equal([1, 2, 3], await first.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    /// <summary>A file the browser would render as a document is sent to be saved, as a download is.</summary>
    [Fact]
    public async Task AnUploadedDocumentReadsBackInert()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        Uploaded uploaded = await UploadAsync("page.html", "text/html", [60, 98, 62]);

        using HttpResponseMessage response = await GetAsync(SessionSecret, UploadedRoute + uploaded.FileId);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
    }

    /// <summary>
    /// Gone, unknown and another session's look alike — no files, answered without a failure the browser would print — so whether
    /// an id exists is not told to a session that does not hold it.
    /// </summary>
    [Fact]
    public async Task ASelectionTheSessionDoesNotHoldAnswersNoFiles()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        Uploaded uploaded = await UploadAsync("cat.png", "image/png", [1, 2, 3]);

        using HttpResponseMessage unknown = await GetAsync(SessionSecret, SelectionRoute + Guid.NewGuid().ToString("N"));
        using HttpResponseMessage othersSelection = await GetAsync(OtherSessionSecret, SelectionRoute + uploaded.SelectionId);

        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.OK, othersSelection.StatusCode);
        Assert.Equal(0, await FileCountAsync(unknown));
        Assert.Equal(0, await FileCountAsync(othersSelection));
    }

    /// <summary>A file the session does not hold is not found: the page asks only for one its selection's answer just listed.</summary>
    [Fact]
    public async Task AnUploadTheSessionDoesNotHoldIsNotFound()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);
        await WebTestHostStart.SeedSessionAsync(_app, OtherSessionSecret);

        Uploaded uploaded = await UploadAsync("cat.png", "image/png", [1, 2, 3]);

        using HttpResponseMessage othersFile = await GetAsync(OtherSessionSecret, UploadedRoute + uploaded.FileId);

        Assert.Equal(HttpStatusCode.NotFound, othersFile.StatusCode);
    }

    [Fact]
    public async Task AReadBackWithoutASessionOrFromAnotherSiteIsRefused()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        Uploaded uploaded = await UploadAsync("cat.png", "image/png", [1, 2, 3]);

        using HttpResponseMessage anonymous = await GetAsync(sessionSecret: null, SelectionRoute + uploaded.SelectionId);
        using HttpResponseMessage crossSite = await GetAsync(SessionSecret, SelectionRoute + uploaded.SelectionId, crossSite: true);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, crossSite.StatusCode);
    }

    /// <summary>A file name is the client's text: only its last segment is kept, so a path in it names nothing on the server.</summary>
    [Fact]
    public async Task AnUploadKeepsOnlyTheLastSegmentOfItsName()
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        Uploaded uploaded = await UploadAsync(@"..\..\appsettings.json", "application/json", [1]);

        using HttpResponseMessage response = await GetAsync(SessionSecret, SelectionRoute + uploaded.SelectionId);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal("appsettings.json", body.RootElement.GetProperty("files")[0].GetProperty("fileName").GetString());
    }

    [Theory]
    [InlineData("../../etc/passwd", "passwd")]
    [InlineData(@"C:\Windows\win.ini", "win.ini")]
    [InlineData("re\u0000port\u001b.pdf\u0085", "report.pdf")]
    [InlineData("..", null)]
    [InlineData("dir/", null)]
    [InlineData("\u0001\u0002", null)]
    public void AFileNameIsCutToANameAlone(string given, string? kept)
        => Assert.Equal(kept, WebFileEndpoints.ReduceFileName(given));

    [Fact]
    public void ALongFileNameIsCutWithoutSplittingACharacter()
    {
        Assert.Equal(255, WebFileEndpoints.ReduceFileName(new string('a', 300))!.Length);
        Assert.Equal(new string('a', 254), WebFileEndpoints.ReduceFileName(new string('a', 254) + "\U0001F600" + "tail"));
    }

    private async Task<Uploaded> UploadAsync(string fileName, string contentType, byte[] content)
    {
        using HttpClient client = CreateClient(SessionSecret);
        using MultipartFormDataContent form = new("test-boundary");
        using ByteArrayContent part = new(content);

        part.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(part, "files", fileName);

        using HttpResponseMessage response = await client.PostAsync(new Uri(UploadRoute, UriKind.Relative), form, CancellationToken.None).ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return new Uploaded(body.RootElement.GetProperty("selectionId").GetString()!, body.RootElement.GetProperty("files")[0].GetProperty("fileId").GetString()!);
    }

    private static async Task<int> FileCountAsync(HttpResponseMessage response)
    {
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(CancellationToken.None).ConfigureAwait(false));

        return body.RootElement.GetProperty("files").GetArrayLength();
    }

    private async Task<HttpResponseMessage> GetAsync(string? sessionSecret, string route, bool crossSite = false)
    {
        using HttpClient client = CreateClient(sessionSecret);

        if (crossSite)
            client.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");

        return await client.GetAsync(new Uri(route, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }

    private HttpClient CreateClient(string? sessionSecret)
    {
        HttpClient client = _app.GetTestClient();

        if (sessionSecret is not null)
            client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={sessionSecret}");

        return client;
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
            => application.ConfigureFiles(options => options.StorageRoot = StorageRoot);
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>;

    private sealed record Uploaded(string SelectionId, string FileId);
}
