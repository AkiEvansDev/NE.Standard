using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// Content and downloads opened directly are inert: a policy that runs nothing, a type the browser would render as a document sent to
/// be saved, and one a page could run sent as bytes. A picture stays inline, since an image is what an <c>&lt;img&gt;</c> embeds.
/// </summary>
public sealed class WebInertContentTests : IDisposable
{
    private const string SessionSecret = "inert-content-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);
    private const string Policy = "default-src 'none'; img-src 'self' data:; style-src 'unsafe-inline'; sandbox";

    private static readonly string StorageRoot = Path.Combine(Path.GetTempPath(), $"ne.test.inert-content.{Guid.NewGuid():N}");

    [Theory]
    [InlineData("picture.svg", true)]
    [InlineData("page.html", true)]
    [InlineData("feed.xml", true)]
    [InlineData("picture.png", false)]
    [InlineData("notes.txt", false)]
    public async Task ContentCarriesThePolicyAndADocumentIsAnAttachment(string key, bool attachment)
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, $"/_ne/content/{key}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
            Assert.Equal(attachment, response.Content.Headers.ContentDisposition?.DispositionType == "attachment");
        }
    }

    [Fact]
    public async Task DownloadCarriesThePolicy()
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            IUIFileStore store = app.Services.GetRequiredService<IUIFileStore>();
            using MemoryStream content = new(Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"));
            var token = await store.StageDownloadAsync(SessionId, "picture.svg", "image/svg+xml", content, TestContext.Current.CancellationToken);

            using HttpResponseMessage response = await GetAsync(app, $"/_ne/files/{token}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        }
    }

    /// <summary>
    /// A type a page could run — a script, a module, a stylesheet, WebAssembly — goes out as bytes to save: under <c>nosniff</c> no page
    /// runs it, so content declared as JavaScript is never a <c>&lt;script src&gt;</c> a host's <c>script-src 'self'</c> lets through.
    /// </summary>
    [Theory]
    [InlineData("upload.js")]
    [InlineData("module.mjs")]
    [InlineData("theme.css")]
    [InlineData("module.wasm")]
    public async Task ContentAPageCouldRunGoesOutAsBytesToSave(string key)
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, $"/_ne/content/{key}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        }
    }

    /// <summary>What an <c>&lt;img&gt;</c> embeds keeps its type, or the picture would not draw.</summary>
    [Theory]
    [InlineData("picture.svg", "image/svg+xml")]
    [InlineData("picture.png", "image/png")]
    public async Task ContentAPageEmbedsKeepsItsType(string key, string type)
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, $"/_ne/content/{key}");

            Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        }
    }

    /// <summary>An upload declared as JavaScript, served back to the session that sent it, is no script either.</summary>
    [Fact]
    public async Task AnUploadDeclaredAsScriptIsServedBackAsBytesToSave()
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            IUIFileStore store = app.Services.GetRequiredService<IUIFileStore>();
            using MemoryStream content = new(Encoding.UTF8.GetBytes("alert(document.cookie)"));
            UIUploadFile upload = await store.SaveUploadAsync(SessionId, Guid.NewGuid().ToString("N"), "evil.js", "text/javascript", content, TestContext.Current.CancellationToken);

            using HttpResponseMessage response = await GetAsync(app, $"/_ne/files/upload/{upload.FileId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        }
    }

    /// <summary>
    /// A type that does not parse cannot be vouched for, and goes out as bytes to save: a browser reads the script in it all the same —
    /// the last type of a list, a type before a stray separator or an unclosed quote.
    /// </summary>
    [Theory]
    [InlineData("text/plain, text/javascript")]
    [InlineData("text/javascript;;")]
    [InlineData("text/javascript;charset=\"x")]
    public async Task AnUploadOfATypeThatDoesNotParseIsServedBackAsBytesToSave(string contentType)
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            IUIFileStore store = app.Services.GetRequiredService<IUIFileStore>();
            using MemoryStream content = new(Encoding.UTF8.GetBytes("alert(document.cookie)"));
            UIUploadFile upload = await store.SaveUploadAsync(SessionId, Guid.NewGuid().ToString("N"), "evil.js", contentType, content, TestContext.Current.CancellationToken);

            using HttpResponseMessage response = await GetAsync(app, $"/_ne/files/upload/{upload.FileId}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/octet-stream", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        }
    }

    /// <summary>Shown inline, a type that runs nothing goes out as it is: Chromium opens no PDF viewer in a sandboxed response.</summary>
    [Theory]
    [InlineData("report.pdf")]
    [InlineData("picture.png")]
    [InlineData("notes.txt")]
    public async Task InlinePassiveContentIsServedUnsandboxed(string key)
    {
        WebApplication app = await StartAsync(inlinePassive: true);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, $"/_ne/content/{key}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Null(Header(response, "Content-Security-Policy"));
            Assert.Null(response.Content.Headers.ContentDisposition);
        }
    }

    /// <summary>The inline option relaxes nothing for a document or a script: either would run in the page's origin.</summary>
    [Theory]
    [InlineData("picture.svg", "image/svg+xml")]
    [InlineData("page.html", "text/html")]
    [InlineData("upload.js", "application/octet-stream")]
    public async Task InlinePassiveContentStillSandboxesWhatRuns(string key, string type)
    {
        WebApplication app = await StartAsync(inlinePassive: true);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, $"/_ne/content/{key}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal(type, response.Content.Headers.ContentType?.MediaType);
        }
    }

    /// <summary>Another reader's HTML upload, staged as a download, is sandboxed whatever the inline option says.</summary>
    [Fact]
    public async Task AStagedDocumentIsSandboxedWithInlinePassiveContent()
    {
        WebApplication app = await StartAsync(inlinePassive: true);

        await using (app.ConfigureAwait(false))
        {
            IUIFileStore store = app.Services.GetRequiredService<IUIFileStore>();
            using MemoryStream content = new(Encoding.UTF8.GetBytes("<script>alert(document.cookie)</script>"));
            var token = await store.StageDownloadAsync(SessionId, "page.html", "text/html", content, TestContext.Current.CancellationToken);

            using HttpResponseMessage response = await GetAsync(app, $"/_ne/files/{token}");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        }
    }

    /// <summary>Content is the session's own, so another site's page may not embed it with the reader's cookie.</summary>
    [Fact]
    public async Task ContentAskedForFromAnotherSiteIsRefused()
    {
        WebApplication app = await StartAsync(inlinePassive: false);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage response = await GetAsync(app, "/_ne/content/picture.png", crossSite: true);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task ContentWithMatchingEntityTagAnswersNotModified()
    {
        WebApplication app = await StartAsync(inlinePassive: true);

        await using (app.ConfigureAwait(false))
        {
            using HttpResponseMessage first = await GetAsync(app, "/_ne/content/picture.png");
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal("\"v1\"", first.Headers.ETag?.Tag);

            using HttpClient client = app.GetTestClient();
            client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(app)}={SessionSecret}");
            client.DefaultRequestHeaders.Add("If-None-Match", "\"v1\"");

            using HttpResponseMessage revalidated = await client.GetAsync(new Uri("/_ne/content/picture.png", UriKind.Relative), CancellationToken.None);
            Assert.Equal(HttpStatusCode.NotModified, revalidated.StatusCode);
        }
    }

    private static async Task<WebApplication> StartAsync(bool inlinePassive)
    {
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            services: collection =>
            {
                _ = collection.Configure<WebEndpointOptions>(options => options.InlinePassiveContent = inlinePassive);
                _ = collection.AddSingleton<IUIContentProvider, TestContentProvider>();
            }
        );

        await WebTestHostStart.StartAsync(app, SessionSecret).ConfigureAwait(false);

        return app;
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplication app, string path, bool crossSite = false)
    {
        using HttpClient client = app.GetTestClient();

        client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(app)}={SessionSecret}");

        if (crossSite)
            client.DefaultRequestHeaders.Add("Sec-Fetch-Site", "cross-site");

        return await client.GetAsync(new Uri(path, UriKind.Relative), CancellationToken.None).ConfigureAwait(false);
    }

    private static string? Header(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out IEnumerable<string>? values) ? values.Single() : null;

    public void Dispose()
    {
        if (Directory.Exists(StorageRoot))
            Directory.Delete(StorageRoot, recursive: true);
    }

    private sealed class TestContentProvider : IUIContentProvider
    {
        public Task<UIContent?> ResolveAsync(UIContentRequest request, CancellationToken cancellationToken = default)
        {
            var contentType = Path.GetExtension(request.Key) switch
            {
                ".svg" => "image/svg+xml",
                ".html" => "text/html; charset=utf-8",
                ".xml" => "application/rss+xml",
                ".png" => "image/png",
                ".pdf" => "application/pdf",
                ".js" => "text/javascript",
                ".mjs" => "application/javascript; charset=utf-8",
                ".css" => "text/css",
                ".wasm" => "application/wasm",
                _ => "text/plain"
            };

            return Task.FromResult<UIContent?>(new UIContent
            {
                Content = new MemoryStream(Encoding.UTF8.GetBytes(request.Key)),
                ContentType = contentType,
                ETag = "v1"
            });
        }
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => application.ConfigureFiles(options => options.StorageRoot = StorageRoot);
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>;
}
