using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Debugging;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Server.Startup;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// End-to-end verification of <see cref="RemoteUIClientSession"/> and <see cref="RemoteUIClientTransport"/> against both
/// Mode 1 (<c>NE.Standard.UI.Web</c>) and Mode 2 (<c>NE.Standard.UI.Server</c>, API-only).
/// </summary>
public sealed partial class RemoteUIClientTests
{
    private const string NameInputId = "name-input";
    private const string CounterTextId = "counter-text";
    private const string UserTextId = "user-text";
    private const string IncrementButtonId = "increment-button";
    private const string EchoLargeButtonId = "echo-large-button";
    private const string SwitchLanguageButtonId = "switch-language-button";
    private const string SwitchThemeButtonId = "switch-theme-button";
    private const string SignInButtonId = "sign-in-button";
    private const string DownloadButtonId = "download-button";
    private const string FocusButtonId = "focus-button";
    private const string ClientInfoTextId = "client-info-text";
    private const string BreadcrumbsId = "breadcrumbs";
    private const string FilesId = "files";
    private const string KeyValuesId = "key-values";

    [Fact]
    public async Task WebHostServesRemoteClientAcrossBindingsCommandsSettingsStagingAndFiles()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                Assert.Equal("/", page.Route);
                Assert.Equal("en", page.Language);
                Assert.Equal("Workbench", page.Words("page.title"));
                Assert.Equal("Alpha", page.Component(NameInputId).Value);
                Assert.Equal("Count: 2", page.Component(CounterTextId).Title);

                _ = await page.Component(NameInputId).SetValueAsync("Beta", ct);
                Assert.Equal("Beta", page.Component(NameInputId).Value);

                UIClientCommandResult click = await page.Component(IncrementButtonId).ClickAsync(ct);
                Assert.True(click.Succeeded);
                Assert.Equal("Count: 4", page.Component(CounterTextId).Title);
                ShowNotificationEffect toast = Assert.Single(page.EffectsOf<ShowNotificationEffect>());
                Assert.Equal("Saved Beta (4)", page.Words(toast.Message));

                var largeText = new string('X', 12000);
                _ = await page.Component(NameInputId).SetValueAsync(largeText, ct);
                UIClientCommandResult echoLarge = await page.Component(EchoLargeButtonId).ClickAsync(ct);
                Assert.True(echoLarge.Succeeded);
                Assert.Equal(largeText + "!", page.Component(NameInputId).Value);

                _ = await page.Component(NameInputId).SetValueAsync("Beta", ct);

                UIClientCommandResult switchLang = await page.Component(SwitchLanguageButtonId).ClickAsync(ct);
                Assert.True(switchLang.Succeeded);
                Assert.Equal("ru", page.Language);
                Assert.Equal("Рабочая область", page.Words("page.title"));

                UIClientCommandResult switchTheme = await page.Component(SwitchThemeButtonId).ClickAsync(ct);
                Assert.True(switchTheme.Succeeded);
                Assert.Equal(UIThemeMode.Dark, page.ThemeMode);
                Assert.NotNull(page.ThemeColors);

                UIClientCommandResult signIn = await page.Component(SignInButtonId).ClickAsync(ct);
                Assert.True(signIn.Succeeded);
                Assert.Equal("user-42", page.Component(UserTextId).Title);

                RemoteUIClientTransport remote = Assert.IsType<RemoteUIClientTransport>(page.Transport);
                UIClientUploadSelection uploaded = await remote.UploadFilesAsync(
                    [new UIClientUploadFile("note.txt", Encoding.UTF8.GetBytes("hello remote"), "text/plain")],
                    ct
                );
                _ = Assert.Single(uploaded.Files);
                Assert.Equal("note.txt", uploaded.Files[0].FileName);

                UIClientCommandResult download = await page.Component(DownloadButtonId).ClickAsync(ct);
                Assert.True(download.Succeeded);
                await page.FlushAsync(ct);
                Assert.Empty(page.Downloads);
                DownloadFileEffect downloadEffect = Assert.Single(page.EffectsOf<DownloadFileEffect>());
                UIClientDownload file = await remote.DownloadFileAsync(downloadEffect, ct);
                Assert.Same(file, Assert.Single(page.Downloads));
                Assert.Equal("report.txt", file.FileName);
                Assert.Equal("Beta:4", Encoding.UTF8.GetString(file.Content));
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task ViewEndpointAndRemoteSessionEnforceOriginFetchAndSessionIdBoundaries()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);

            TestServer server = app.GetTestServer();
            using HttpClient rawHttp = server.CreateClient();

            using (HttpRequestMessage crossSite = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                crossSite.Headers.Add("Sec-Fetch-Site", "cross-site");
                using HttpResponseMessage response = await rawHttp.SendAsync(crossSite, ct);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            using (HttpRequestMessage sameSite = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                sameSite.Headers.Add("Sec-Fetch-Site", "same-site");
                using HttpResponseMessage response = await rawHttp.SendAsync(sameSite, ct);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            using (HttpRequestMessage foreignOrigin = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                foreignOrigin.Headers.Add("Origin", "https://evil.example");
                using HttpResponseMessage response = await rawHttp.SendAsync(foreignOrigin, ct);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }

            using (HttpRequestMessage documentDest = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                documentDest.Headers.Add("Sec-Fetch-Site", "same-origin");
                documentDest.Headers.Add("Sec-Fetch-Dest", "document");
                using HttpResponseMessage response = await rawHttp.SendAsync(documentDest, ct);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (HttpRequestMessage iframeDest = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                iframeDest.Headers.Add("Sec-Fetch-Site", "same-origin");
                iframeDest.Headers.Add("Sec-Fetch-Dest", "iframe");
                using HttpResponseMessage response = await rawHttp.SendAsync(iframeDest, ct);
                Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            }

            using (HttpRequestMessage validFetch = new(HttpMethod.Get, "/_ne/view?address=%2F"))
            {
                validFetch.Headers.Add("Sec-Fetch-Site", "same-origin");
                validFetch.Headers.Add("Sec-Fetch-Dest", "empty");
                using HttpResponseMessage response = await rawHttp.SendAsync(validFetch, ct);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);

                var bytes = await response.Content.ReadAsByteArrayAsync(ct);
                using JsonDocument doc = JsonDocument.Parse(bytes);
                Assert.False(doc.RootElement.TryGetProperty("sessionId", out _));
            }

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);
                RemoteUIClientTransport remote = Assert.IsType<RemoteUIClientTransport>(page.Transport);

                _ = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => session.HttpClient.GetAsync(new Uri("https://evil.example/_ne/view"), ct)
                );
                _ = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => session.HttpClient.GetAsync(new Uri("//evil.example/_ne/view", UriKind.Relative), ct)
                );
                _ = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => remote.DownloadFileAsync(new DownloadFileEffect("https://evil.example/file.txt", "file.txt"), ct)
                );
                _ = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => remote.DownloadFileAsync(new DownloadFileEffect("/other/file.txt", "file.txt"), ct)
                );
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task ApiOnlyServerHostRefusesHtmlRoutesAndServesRemoteClient()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = BuildApiOnlyServerApp();
        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            using HttpClient rawHttp = server.CreateClient();
            using HttpResponseMessage htmlResponse = await rawHttp.GetAsync(new Uri("/", UriKind.Relative), ct);
            Assert.Equal(HttpStatusCode.NotFound, htmlResponse.StatusCode);

            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                Assert.Equal("/", page.Route);
                Assert.Equal("Alpha", page.Component(NameInputId).Value);
                Assert.Equal("Count: 2", page.Component(CounterTextId).Title);

                _ = await page.Component(NameInputId).SetValueAsync("ServerMode", ct);
                UIClientCommandResult click = await page.Component(IncrementButtonId).ClickAsync(ct);
                Assert.True(click.Succeeded);
                Assert.Equal("Count: 4", page.Component(CounterTextId).Title);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task WebHostRefusesClientViewEndpointUnlessEnabledAndOmitsDiagnosticsInProduction()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication defaultApp = WebTestHostStart.Build<DefaultWebStartup, TestUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(defaultApp);
            using HttpClient rawDefault = defaultApp.GetTestServer().CreateClient();
            using HttpRequestMessage fetchDefault = new(HttpMethod.Get, "/_ne/view?address=%2F");
            fetchDefault.Headers.Add("Sec-Fetch-Site", "same-origin");
            fetchDefault.Headers.Add("Sec-Fetch-Dest", "empty");
            using HttpResponseMessage defaultResponse = await rawDefault.SendAsync(fetchDefault, ct);
            Assert.Equal(HttpStatusCode.NotFound, defaultResponse.StatusCode);

            RemoteUIClientSession disabledSession = new(
                new Uri("http://localhost"),
                defaultApp.GetTestServer().CreateHandler,
                HttpTransportType.LongPolling
            );
            try
            {
                _ = await Assert.ThrowsAsync<HttpRequestException>(() => disabledSession.OpenPageAsync("/", cancellationToken: ct));
            }
            finally
            {
                await disabledSession.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(defaultApp);
        }

        WebApplication prodApp = WebTestHostStart.Build<TestWebStartup, TestUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" }
        );
        try
        {
            await WebTestHostStart.StartAsync(prodApp);
            using HttpClient rawProd = prodApp.GetTestServer().CreateClient();
            using HttpRequestMessage fetchProd = new(HttpMethod.Get, "/_ne/view?address=%2F");
            fetchProd.Headers.Add("Sec-Fetch-Site", "same-origin");
            fetchProd.Headers.Add("Sec-Fetch-Dest", "empty");
            using HttpResponseMessage prodResponse = await rawProd.SendAsync(fetchProd, ct);
            Assert.Equal(HttpStatusCode.OK, prodResponse.StatusCode);

            var prodBytes = await prodResponse.Content.ReadAsByteArrayAsync(ct);
            using JsonDocument prodDoc = JsonDocument.Parse(prodBytes);
            JsonElement viewElement = prodDoc.RootElement.GetProperty("view");
            Assert.False(viewElement.TryGetProperty("warnings", out _));
            Assert.False(viewElement.TryGetProperty("itemProjections", out _));
            Assert.True(viewElement.TryGetProperty("contexts", out _));

            RemoteUIClientSession prodSession = new(
                new Uri("http://localhost"),
                prodApp.GetTestServer().CreateHandler,
                HttpTransportType.LongPolling
            );
            try
            {
                UIClientPage prodPage = await prodSession.OpenPageAsync("/", cancellationToken: ct);
                Assert.NotEmpty(prodPage.View.Contexts.All);
                Assert.Contains("Contexts:", new CompiledViewDebugRenderer().Render(prodPage.View), StringComparison.Ordinal);
            }
            finally
            {
                await prodSession.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(prodApp);
        }
    }

    [Fact]
    public async Task RemoteClientPreservesContextsItemModelsEffectsTimeZoneAndNotificationPermission()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                server.CreateHandler,
                HttpTransportType.LongPolling
            )
            {
                TimeZone = "Europe/Berlin",
                NotificationPermission = UINotificationPermission.Granted
            };

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                Assert.NotEmpty(page.View.Contexts.All);
                var debugDump = new CompiledViewDebugRenderer().Render(page.View);
                Assert.Contains("Contexts:", debugDump, StringComparison.Ordinal);
                Assert.Contains("context=", debugDump, StringComparison.Ordinal);

                Assert.Equal("Europe/Berlin:Granted", page.Component(ClientInfoTextId).Title);

                IBreadcrumbItemModel crumb = page.Component(BreadcrumbsId).Row("docs").ItemAs<IBreadcrumbItemModel>();
                Assert.Equal("Docs", crumb.Title?.Key);
                Assert.Equal("/docs", crumb.Url);

                IFileModel file = page.Component(FilesId).Row("f1").ItemAs<IFileModel>();
                Assert.Equal("spec.pdf", file.FileName);
                Assert.Equal(2048L, file.FileSize);

                IKeyValueActionModel kv = page.Component(KeyValuesId).Row("kv1").ItemAs<IKeyValueActionModel>();
                Assert.Equal("Mode", kv.Key?.Title?.Key);
                Assert.Equal("Enabled", kv.Value?.Title?.Key);

                UIClientCommandResult focusResult = await page.Component(FocusButtonId).ClickAsync(ct);
                Assert.True(focusResult.Succeeded);
                FocusEffect focus = Assert.Single(page.EffectsOf<FocusEffect>());
                _ = Assert.NotNull(focus.ResolvedTarget);
                Assert.Equal(NameInputId, page.View.Graph.GetRequired(focus.ResolvedTarget.Value.Id).AuthoringId);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    [Fact]
    public async Task SessionCachesCompiledViewsAndWordsAcrossPagesAndOmitsRedundantWirePayloads()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<TestWebStartup, TestUIStartup>();
        try
        {
            await WebTestHostStart.StartAsync(app);

            TestServer server = app.GetTestServer();
            List<(string Path, bool SentKnownViews, bool SentKnownWords, bool ReturnedView, bool ReturnedWords)> viewCalls = [];
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new InspectingViewHandler(server.CreateHandler(), viewCalls),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage first = await session.OpenPageAsync("/", cancellationToken: ct);
                Assert.Same(first.View, first.Transport.View);
                Assert.Equal("Workbench", first.Words("page.title"));
                await first.CloseAsync(ct);

                UIClientPage second = await session.OpenPageAsync("/", cancellationToken: ct);
                Assert.Same(first.View, second.View);
                Assert.Equal("Workbench", second.Words("page.title"));
                Assert.Equal("Alpha", second.Component(NameInputId).Value);

                Assert.Equal(2, viewCalls.Count);
                Assert.False(viewCalls[0].SentKnownViews);
                Assert.False(viewCalls[0].SentKnownWords);
                Assert.True(viewCalls[0].ReturnedView);
                Assert.True(viewCalls[0].ReturnedWords);

                Assert.True(viewCalls[1].SentKnownViews);
                Assert.True(viewCalls[1].SentKnownWords);
                Assert.False(viewCalls[1].ReturnedView);
                Assert.False(viewCalls[1].ReturnedWords);
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    private sealed class InspectingViewHandler(
        HttpMessageHandler inner,
        List<(string Path, bool SentKnownViews, bool SentKnownWords, bool ReturnedView, bool ReturnedWords)> recorded) : DelegatingHandler(inner)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            var path = request.RequestUri?.PathAndQuery ?? string.Empty;
            if (path.StartsWith("/_ne/view?", StringComparison.Ordinal))
            {
                var sentViews = request.Headers.Contains("X-NE-Known-Views");
                var sentWords = request.Headers.Contains("X-NE-Known-Words");
                var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(bytes);
                var hasView = doc.RootElement.TryGetProperty("view", out _);
                var hasWords = doc.RootElement.TryGetProperty("words", out _);
                lock (recorded)
                    recorded.Add((path, sentViews, sentWords, hasView, hasWords));
            }

            return response;
        }
    }

    private static WebApplication BuildApiOnlyServerApp()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.UseTestServer();
        _ = builder.Services.Configure<ConnectionOptions>(static connections => connections.DisconnectTimeout = TimeSpan.FromMinutes(2));
        WebTestHostStart.TrackHubConnections(builder.Services);

        UIServerStartupBuilder.Configure<TestServerStartup, TestUIStartup>(builder.Services);

        WebApplication app = builder.Build();
        _ = app.UseRouting();
        return app;
    }

    internal sealed partial class TestController : UIControllerBase
    {
        private int _count = 2;

        [RecursiveMember]
        public partial string? Name { get; set; } = "Alpha";

        [RecursiveMember]
        public partial string CounterLabel { get; set; } = "Count: 2";

        [RecursiveMember]
        public partial string UserDisplay { get; set; } = "anonymous";

        [RecursiveMember]
        public partial string ClientInfo { get; set; } = "unset";

        [RecursiveMember(false)]
        public RecursiveCollection<BreadcrumbItem> Breadcrumbs { get; } =
        [
            new BreadcrumbItem { Id = "docs", Title = "Docs", Url = "/docs" }
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<FileItem> Files { get; } =
        [
            new FileItem { Id = "f1", FileName = "spec.pdf", FileSize = 2048L, ContentType = "application/pdf" }
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<KeyValueActionItem> Settings { get; } =
        [
            new KeyValueActionItem
            {
                Id = "kv1",
                Key = new TextItem { Id = "k1", Title = "Mode" },
                Value = new TextItem { Id = "v1", Title = "Enabled" }
            }
        ];

        protected override Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            _ = navigation;
            _ = cancellationToken;
            ClientInfo = $"{Context.TimeZone?.Id ?? "null"}:{Context.NotificationPermission}";
            return Task.CompletedTask;
        }

        [UICommand]
        public UICommandResult FocusName()
            => UICommandResult.Ok([new FocusEffect(NameInputId)]);

        [UICommand]
        public UICommandResult Increment()
        {
            _count += 2;
            CounterLabel = string.Create(CultureInfo.InvariantCulture, $"Count: {_count}");
            return UICommandResult.Ok([new ShowNotificationEffect($"Saved {Name} ({_count})")]);
        }

        [UICommand]
        public void EchoLarge()
            => Name = (Name ?? string.Empty) + "!";

        [UICommand]
        public async Task SwitchLanguageAsync()
            => await Context.UpdateSessionAsync(static session => session with { Language = "ru" }).ConfigureAwait(false);

        [UICommand]
        public UICommandResult SwitchTheme()
        {
            UIThemeColors colors = UIThemeColors.Create(new ColorVariant(ColorName.Photon));
            return UICommandResult.Ok([new SetThemeEffect(UIThemeMode.Dark), new SetThemeColorsEffect(colors)]);
        }

        [UICommand]
        public async Task SignInUserAsync(CancellationToken cancellationToken)
        {
            await Context.SignInAsync("user-42", new HashSet<string> { "operator" }, new HashSet<string> { "read" }, cancellationToken).ConfigureAwait(false);
            UserDisplay = Context.Handle.Session.UserId ?? "none";
        }

        [UICommand]
        public async Task DownloadReportAsync(CancellationToken cancellationToken)
        {
            var bytes = Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{Name}:{_count}"));
            _ = await Context.Downloads
                .DownloadAsync(Context.Handle, "report.txt", "text/plain", bytes, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    internal sealed class TestView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.remote.client";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent(NameInputId)
                    .BindValue<TestController>(static x => x.Name)
                )
                .AddChild(new TextComponent(CounterTextId)
                    .BindTitle<TestController>(static x => x.CounterLabel)
                )
                .AddChild(new TextComponent(UserTextId)
                    .BindTitle<TestController>(static x => x.UserDisplay)
                )
                .AddChild(new ButtonComponent(IncrementButtonId)
                    .SetTitle("Increment")
                    .OnClick(nameof(TestController.Increment))
                )
                .AddChild(new ButtonComponent(EchoLargeButtonId)
                    .SetTitle("EchoLarge")
                    .OnClick(nameof(TestController.EchoLarge))
                )
                .AddChild(new ButtonComponent(SwitchLanguageButtonId)
                    .SetTitle("Language")
                    .OnClick(nameof(TestController.SwitchLanguageAsync))
                )
                .AddChild(new ButtonComponent(SwitchThemeButtonId)
                    .SetTitle("Theme")
                    .OnClick(nameof(TestController.SwitchTheme))
                )
                .AddChild(new ButtonComponent(SignInButtonId)
                    .SetTitle("SignIn")
                    .OnClick(nameof(TestController.SignInUserAsync))
                )
                .AddChild(new ButtonComponent(DownloadButtonId)
                    .SetTitle("Download")
                    .OnClick(nameof(TestController.DownloadReportAsync))
                )
                .AddChild(new ButtonComponent(FocusButtonId)
                    .SetTitle("Focus")
                    .OnClick(nameof(TestController.FocusName))
                )
                .AddChild(new TextComponent(ClientInfoTextId)
                    .BindTitle<TestController>(static x => x.ClientInfo)
                )
                .AddChild(new BreadcrumbsComponent(BreadcrumbsId)
                    .BindItems<TestController>(static x => x.Breadcrumbs)
                )
                .AddChild(new ItemsViewComponent(FilesId)
                    .BindItems<TestController>(static x => x.Files)
                    .SetTemplate(new FileTileComponent()
                        .BindFileName(nameof(FileItem.FileName), UIBindingScope.Relative)
                        .BindFileSize(nameof(FileItem.FileSize), UIBindingScope.Relative)
                    )
                )
                .AddChild(new KeyValueActionComponent(KeyValuesId)
                    .SetAccessibleName("Settings")
                    .BindItems<TestController>(static x => x.Settings)
                );
    }

    private sealed class TestUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application
                .Route<TestView, TestController>("/")
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["page.title"] = "Workbench" },
                    ["ru"] = new Dictionary<string, string> { ["page.title"] = "Рабочая область" }
                });
    }

    private sealed class DefaultWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class TestWebStartup : WebStartupBase<TestUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services
                .AddStandardRenderers()
                .Configure<WebEndpointOptions>(static options => options.EnableClientViewEndpoint = true);
    }

    private sealed class TestServerStartup : UIServerStartupBase<TestUIStartup>;
}
