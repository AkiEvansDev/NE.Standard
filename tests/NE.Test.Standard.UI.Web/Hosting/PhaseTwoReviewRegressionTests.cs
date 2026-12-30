using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Files;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Server.Startup;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>Regression tests covering Phase 2 Server/Web transport extraction, outgoing raw collection JSON, render caches, and window-scoped snapshots.</summary>
public sealed partial class PhaseTwoReviewRegressionTests
{
    [Fact]
    public void ServerAndWebOwnTheirNamespacesWithNoTypeForwarders()
    {
        Assembly serverAssembly = typeof(UIServerStartupBuilder).Assembly;
        var referencedNames = serverAssembly.GetReferencedAssemblies().Select(static name => name.Name ?? string.Empty).ToArray();

        Assert.DoesNotContain(referencedNames, static name => name.StartsWith("NE.Standard.UI.Web", StringComparison.Ordinal));
        Assert.All(
            serverAssembly.GetExportedTypes(),
            static exported => Assert.StartsWith("NE.Standard.UI.Server.", exported.Namespace ?? string.Empty, StringComparison.Ordinal));

        Assembly webAssembly = typeof(WebStartupBuilder).Assembly;
        Assert.Empty(webAssembly.GetForwardedTypes());
        Assert.Equal(webAssembly, typeof(WebEndpointOptions).Assembly);
        Assert.Equal(webAssembly, typeof(WebManifestOptions).Assembly);
        Assert.Equal(webAssembly, typeof(WebManifestDisplay).Assembly);
        Assert.Equal(webAssembly, typeof(WebManifestIcon).Assembly);
        Assert.Equal(webAssembly, typeof(WebServiceWorkerMode).Assembly);

        Assert.Empty(typeof(WebRenderMetadata).Assembly.GetForwardedTypes());
        Assert.Equal("NE.Standard.UI.Shell.Localization", typeof(UINumberCulturePack).Namespace);
        Assert.Equal("NE.Standard.UI.Shell.Localization", typeof(UITemporalCulturePack).Namespace);
        Assert.Equal("NE.Standard.UI.Shell.Localization", typeof(UITemporalPatterns).Namespace);
    }

    [Fact]
    public void WebRenderMetadataDeduplicatesRepeatedValidationTargets()
    {
        WebRenderMetadata metadata = new();
        UIComponentId fieldId = new(1);
        UIComponentId targetId = new(2);
        UIPropertyAddress messageAddress = new(new UIComponentAddress(targetId), TextComponent.DescriptionProperty);

        var propertyId = metadata.RegisterProperty(TextComponent.ComponentTypeKey, TextComponent.DescriptionProperty, WebDomOperation.Text());
        metadata.RegisterRenderedProperty(messageAddress, propertyId);
        metadata.AddValidationTarget(fieldId, messageAddress);
        metadata.AddValidationTarget(fieldId, messageAddress);
        metadata.Validate();

        _ = Assert.Single(metadata.ValidationTargets);
    }

    [Fact]
    public void WebOutgoingValuesSerializesInlineCollectionItemsOnceViaRawJson()
    {
        CountingItemConverter converter = new();
        JsonHubProtocolOptions hubProtocol = new();
        WebHubProtocol.Configure(hubProtocol);
        hubProtocol.PayloadSerializerOptions.Converters.Add(converter);

        WebValueStagingStore store = new(Options.Create(new UIValueOptions()), Options.Create(hubProtocol), TimeProvider.System);
        WebOutgoingValues outgoing = new(store, Options.Create(hubProtocol));

        CountingItem item = new("row-1", "Alpha");
        ServerChangeSet changes = new()
        {
            Updates =
            [
                new ServerCollectionChangeUIUpdate
                {
                    Action = CollectionUpdateAction.Insert,
                    Component = new UIComponentAddress(new UIComponentId(1)),
                    Items = [new ServerCollectionItemChange { Index = 0, Key = "row-1", Item = item }]
                }
            ]
        };

        ServerChangeSet prepared = outgoing.Stage(changes, "session-1", ["conn-1"]);
        ServerChangeSet secondTab = outgoing.Stage(changes, "session-1", ["conn-2"]);

        Assert.Equal(1, converter.WriteCount);

        var wireJson = JsonSerializer.Serialize(prepared, hubProtocol.PayloadSerializerOptions);
        var secondWireJson = JsonSerializer.Serialize(secondTab, hubProtocol.PayloadSerializerOptions);

        Assert.Equal(1, converter.WriteCount);
        Assert.Equal(wireJson, secondWireJson);
        Assert.Contains("\"Alpha\"", wireJson, StringComparison.Ordinal);

        ServerChangeSet? roundTripped = JsonSerializer.Deserialize<ServerChangeSet>(wireJson, hubProtocol.PayloadSerializerOptions);

        Assert.NotNull(roundTripped);
        ServerCollectionChangeUIUpdate collection = Assert.IsType<ServerCollectionChangeUIUpdate>(Assert.Single(roundTripped.Updates));
        Assert.Equal("row-1", Assert.Single(collection.Items).Key);
    }

    [Fact]
    public async Task FileSystemRenderCacheHoldsControllerInitBindingsInMemoryAfterDiskRead()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        using TempDirectory temp = new("phase2-cache");

        IOptions<WebViewRenderCacheOptions> options = Options.Create(new WebViewRenderCacheOptions
        {
            DirectoryPath = temp.Path,
            MaxHeldRenders = 16,
            MaxHeldBytes = 1024 * 1024
        });

        FileSystemWebViewRenderCache writer = new(options);
        await writer.SetRenderAsync("editor:v1", WebCachedViewRender.InitBindingsOnly([2, 4, 8]), ct);

        FileSystemWebViewRenderCache reader = new(options);
        Assert.Equal(0, reader.HeldCount);

        IReadOnlyList<int>? first = await reader.GetInitBindingIdsAsync("editor:v1", ct);

        Assert.NotNull(first);
        Assert.Equal([2, 4, 8], first);
        Assert.Equal(1, reader.HeldCount);

        Directory.Delete(Path.Combine(temp.Path, FileSystemWebViewRenderCache.OwnFolderName), recursive: true);

        IReadOnlyList<int>? cached = await reader.GetInitBindingIdsAsync("editor:v1", ct);

        Assert.NotNull(cached);
        Assert.Equal([2, 4, 8], cached);
    }

    [Fact]
    public async Task WebViewEndpointRespectsClientWindowIdAcrossPerWindowSessions()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        Uri baseUri = new("http://localhost");
        WebApplication app = await StartServerAsync<WindowServerStartup, WindowUIStartup>(sessionSecret: null, ct);

        try
        {
            TestServer server = app.GetTestServer();
            RemoteUIClientSession windowA = new(baseUri, server.CreateHandler, HttpTransportType.LongPolling);
            RemoteUIClientSession windowB = new(baseUri, server.CreateHandler, HttpTransportType.LongPolling);

            try
            {
                UIClientPage pageA = await windowA.OpenPageAsync("/editor", cancellationToken: ct);
                _ = await pageA.Component(MarkDirtyButtonId).ClickAsync(ct);

                Assert.Equal("dirty", pageA.Component(DraftTextId).Title);
                Assert.True(pageA.HoldsUnsavedWork);

                foreach (Cookie cookie in windowA.Cookies.GetCookies(baseUri))
                    windowB.Cookies.Add(baseUri, new Cookie(cookie.Name, cookie.Value));

                UIClientPage pageB = await windowB.OpenPageAsync("/editor", cancellationToken: ct);

                Assert.Equal("clean", pageB.Component(DraftTextId).Title);
                Assert.False(pageB.HoldsUnsavedWork);

                var createdBeforeReload = Volatile.Read(ref WindowEditorController.CreatedCount);

                // Even with two windows attached, fetching /_ne/view with windowA's ClientWindowId reads windowA's live runtime without creating a provisional controller, while issuing a render ticket for delta attach.
                using HttpRequestMessage reloadRequest = new(HttpMethod.Get, $"/_ne/view?address=%2Feditor&windowId={Uri.EscapeDataString(windowA.ClientWindowId)}");
                reloadRequest.Headers.Add("Sec-Fetch-Site", "same-origin");
                reloadRequest.Headers.Add("Sec-Fetch-Dest", "empty");

                using HttpResponseMessage reloadResponse = await windowA.HttpClient.SendAsync(reloadRequest, ct);
                Assert.Equal(HttpStatusCode.OK, reloadResponse.StatusCode);
                Assert.Equal(createdBeforeReload, Volatile.Read(ref WindowEditorController.CreatedCount));

                using JsonDocument reloadDoc = JsonDocument.Parse(await reloadResponse.Content.ReadAsByteArrayAsync(ct));
                Assert.True(reloadDoc.RootElement.TryGetProperty("pageId", out JsonElement pageIdElement) && !string.IsNullOrWhiteSpace(pageIdElement.GetString()));
                Assert.True(reloadDoc.RootElement.TryGetProperty("sequence", out JsonElement sequenceElement) && sequenceElement.ValueKind == JsonValueKind.Number);
                Assert.Contains("dirty", reloadDoc.RootElement.GetProperty("changes").GetRawText(), StringComparison.Ordinal);
            }
            finally
            {
                await windowB.DisposeAsync();
                await windowA.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task WebViewEndpointFallsBackCleanlyToErrorViewWhenSnapshotSerializationThrows()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = await StartServerAsync<WindowServerStartup, WindowUIStartup>(sessionSecret: "snapshot-error-session", ct);

        try
        {
            using HttpClient client = app.GetTestClient();
            using HttpRequestMessage request = new(HttpMethod.Get, "/_ne/view?address=%2Fbroken-snapshot");
            request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(app)}=snapshot-error-session");
            request.Headers.Add("Sec-Fetch-Site", "same-origin");
            request.Headers.Add("Sec-Fetch-Dest", "empty");

            using HttpResponseMessage response = await client.SendAsync(request, ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
            Assert.Equal("/error", doc.RootElement.GetProperty("route").GetString());
            Assert.Equal("/broken-snapshot", doc.RootElement.GetProperty("address").GetString());
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task WebValueEndpointReleasesAllowanceAndBuffersWhenChunkedBodyExceedsLimit()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        const string secret = "chunked-staging-session";
        WebApplication app = await StartServerAsync<ChunkedValueServerStartup, WindowUIStartup>(secret, ct);

        try
        {
            using HttpClient client = app.GetTestClient();
            client.DefaultRequestHeaders.Add("Cookie", $"{WebTestHostStart.SessionCookieName(app)}={secret}");

            using (PushStreamContent oversized = new(static async stream =>
            {
                var chunk = Encoding.UTF8.GetBytes("\"" + new string('a', 90_000) + "\"");
                await stream.WriteAsync(chunk.AsMemory(0, 70_000)).ConfigureAwait(false);
                await stream.FlushAsync().ConfigureAwait(false);
                await stream.WriteAsync(chunk.AsMemory(70_000)).ConfigureAwait(false);
            }))
            {
                oversized.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                using HttpResponseMessage rejected = await client.PostAsync(new Uri("/_ne/values", UriKind.Relative), oversized, ct);
                Assert.Equal(HttpStatusCode.RequestEntityTooLarge, rejected.StatusCode);
            }

            using StringContent valid = new("\"small-ok\"", Encoding.UTF8, "application/json");
            using HttpResponseMessage accepted = await client.PostAsync(new Uri("/_ne/values", UriKind.Relative), valid, ct);

            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    private static async Task<WebApplication> StartServerAsync<TServerStartup, TUIStartup>(string? sessionSecret, CancellationToken cancellationToken)
        where TServerStartup : UIServerStartupBase<TUIStartup>, new()
        where TUIStartup : UIStartupBase, new()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.UseTestServer();
        _ = builder.Services.Configure<ConnectionOptions>(static connections => connections.DisconnectTimeout = TimeSpan.FromMinutes(2));
        WebTestHostStart.TrackHubConnections(builder.Services);

        UIServerStartupBuilder.Configure<TServerStartup, TUIStartup>(builder.Services);

        WebApplication app = builder.Build();
        _ = app.UseRouting();
        _ = app.MapStandardUIServer();
        await app.StartAsync(cancellationToken).ConfigureAwait(false);

        if (sessionSecret is not null)
            await WebTestHostStart.SeedSessionAsync(app, sessionSecret).ConfigureAwait(false);

        return app;
    }

    private const string DraftTextId = "draft-text";
    private const string MarkDirtyButtonId = "mark-dirty";

    private sealed record CountingItem(string Id, string Label);

    private sealed class CountingItemConverter : JsonConverter<CountingItem>
    {
        public int WriteCount { get; private set; }

        public override CountingItem? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            using JsonDocument doc = JsonDocument.ParseValue(ref reader);
            return new CountingItem(doc.RootElement.GetProperty("id").GetString() ?? string.Empty, doc.RootElement.GetProperty("label").GetString() ?? string.Empty);
        }

        public override void Write(Utf8JsonWriter writer, CountingItem value, JsonSerializerOptions options)
        {
            WriteCount++;
            writer.WriteStartObject();
            writer.WriteString("id", value.Id);
            writer.WriteString("label", value.Label);
            writer.WriteEndObject();
        }
    }

    internal sealed partial class WindowEditorController : UIControllerBase
    {
        public static int CreatedCount;

        public WindowEditorController()
        {
            _ = Interlocked.Increment(ref CreatedCount);
        }

        [RecursiveMember]
        public partial string Draft { get; set; } = "clean";

        [UICommand]
        public void MarkDirty()
        {
            Draft = "dirty";
            HoldsUnsavedWork = true;
        }
    }

    internal sealed class WindowEditorView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase2.window.editor";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent(DraftTextId).BindTitle<WindowEditorController>(static x => x.Draft))
                .AddChild(new ButtonComponent(MarkDirtyButtonId).SetTitle("Dirty").OnClick(nameof(WindowEditorController.MarkDirty)));
    }

    private sealed class WindowUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.Route<WindowEditorView, WindowEditorController>("/editor");
            _ = application.Route<BrokenSnapshotView, BrokenSnapshotController>("/broken-snapshot");
        }
    }

    [JsonConverter(typeof(UnserializableValueConverter))]
    internal sealed class UnserializableValue;

    private sealed class UnserializableValueConverter : JsonConverter<UnserializableValue>
    {
        public override UnserializableValue? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => new();

        public override void Write(Utf8JsonWriter writer, UnserializableValue value, JsonSerializerOptions options)
            => throw new JsonException("Snapshot value serialization failed.");
    }

    internal sealed partial class BrokenSnapshotController : UIControllerBase
    {
        [RecursiveMember]
        public partial UnserializableValue Payload { get; set; } = new();
    }

    internal sealed class BrokenSnapshotView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase2.broken.snapshot";

        protected override IVisualComponent CreateContent()
            => new TextComponent().Bind(TextComponent.TitleProperty, nameof(BrokenSnapshotController.Payload));
    }

    private sealed class WindowServerStartup : UIServerStartupBase<WindowUIStartup>;

    private sealed class ChunkedValueServerStartup : UIServerStartupBase<WindowUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.Configure<UIValueOptions>(static options =>
            {
                options.MaxValueSize = 80_000;
                options.MaxStagedBytesPerSession = UIAllowanceCharge.EntryBytes + 80_000;
            });
    }

    private sealed class PushStreamContent(Func<Stream, Task> writeAsync) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
            => writeAsync(stream);

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }
}
