using System;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// In Development a page carries what its view's compile warned of, for its console to say where the author is looking; elsewhere it
/// carries nothing, the server's log being the place.
/// </summary>
/// <remarks>Each case has a view of its own: a render is held per view, and a held one would answer for the other environment.</remarks>
public sealed partial class WebCompileWarningsTests : IAsyncDisposable
{
    private const string SessionSecret = "warnings-session";

    private readonly TempDirectory _folder = new("ne.test.compile-warnings");
    private WebApplication? _app;

    [Fact]
    public async Task APageInDevelopmentCarriesItsViewsCompileWarnings()
    {
        var json = await ReadMetadataAsync<DevelopmentUIStartup>("Development");

        Assert.Contains("\"compileWarnings\":[", json, StringComparison.Ordinal);
        Assert.Contains("no public property", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APageElsewhereCarriesNone()
    {
        var json = await ReadMetadataAsync<ProductionUIStartup>("Production");

        Assert.DoesNotContain("no public property", json, StringComparison.Ordinal);
    }

    private async Task<string> ReadMetadataAsync<TUIStartup>(string environment)
        where TUIStartup : UIStartupBase, new()
    {
        _app = WebTestHostStart.Build<WarningsWebStartup<TUIStartup>, TUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = environment },
            services: collection => collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
        await WebTestHostStart.StartAsync(_app, SessionSecret, "en").ConfigureAwait(true);

        using HttpClient client = _app.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri("/warned", UriKind.Relative));

        request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        using HttpResponseMessage response = await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        Match external = MetadataRefRegex().Match(html);

        if (external.Success)
        {
            using HttpResponseMessage metadataResponse = await client.GetAsync(new Uri(external.Groups["href"].Value, UriKind.Relative), CancellationToken.None).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, metadataResponse.StatusCode);
            return await metadataResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Match metadata = MetadataRegex().Match(html);

        Assert.True(metadata.Success, "The page carries no metadata block.");

        return metadata.Groups["json"].Value;
    }

    public async ValueTask DisposeAsync()
    {
        if (_app is not null)
            await _app.DisposeAsync().ConfigureAwait(false);

        _folder.Dispose();
    }

    [GeneratedRegex("<script type=\"application/json\" data-ui-metadata data-ui-metadata-ref=\"(?<href>[^\"]+)\">(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex MetadataRefRegex();

    [GeneratedRegex("<script type=\"application/json\" data-ui-metadata>(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex MetadataRegex();

    private sealed class DevelopmentUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<DevelopmentView, WarnedController>("/warned");
    }

    private sealed class ProductionUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<ProductionView, WarnedController>("/warned");
    }

    private sealed class WarningsWebStartup<TUIStartup> : WebStartupBase<TUIStartup>
        where TUIStartup : UIStartupBase, new()
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class DevelopmentView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.compile-warnings.development";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindTitle("Missing");
    }

    private sealed class ProductionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.compile-warnings.production";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindTitle("Absent");
    }

    private sealed partial class WarnedController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Title { get; set; }
    }
}
