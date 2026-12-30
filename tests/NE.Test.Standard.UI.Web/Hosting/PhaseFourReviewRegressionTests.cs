using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.BuiltIns.Models;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Serialization;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Server.Startup;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

public sealed partial class PhaseFourReviewRegressionTests
{
    [Fact]
    public async Task WireSerializerRoundTripsUrisCustomMenuItemsAndZeroCopySpan()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = BuildServerApp<WireSerializerProbeUIStartup>();

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(new Uri("http://localhost"), server.CreateHandler, HttpTransportType.LongPolling);
            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);
                var utf8 = CompiledViewWireSerializer.SerializeToUtf8Bytes(page.View);
                CompiledView restored = CompiledViewWireSerializer.Deserialize(utf8.AsSpan());
                var reserialized = CompiledViewWireSerializer.SerializeToUtf8Bytes(restored);
                Assert.True(utf8.AsSpan().SequenceEqual(reserialized));

                UIComponentId probeId = restored.Graph.GetRequiredComponentId("uri-probe");
                Assert.True(restored.State.TryGetValue(probeId, PhaseFourUriProbeComponent.CustomUriProperty, out CompiledUIPropertyValue? uriSlot));
                Uri relative = Assert.IsType<Uri>(uriSlot.Value);
                Assert.False(relative.IsAbsoluteUri);
                Assert.Equal("/docs/getting-started?tab=api", relative.OriginalString);

                Uri coercedRelative = Assert.IsType<Uri>(CompiledViewWireSerializer.CoerceWireValue(typeof(Uri), "/local/path"));
                Assert.Equal("/local/path", coercedRelative.OriginalString);

                UIComponentId menuId = restored.Graph.GetRequiredComponentId("custom-menu");
                Assert.True(restored.State.TryGetValue(menuId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? menuSlot));
                IMenuItemModel[] menuItems = Assert.IsType<IMenuItemModel[]>(menuSlot.Value);
                IMenuItemModel rootEntry = Assert.Single(menuItems);
                Assert.Equal("open", rootEntry.Id);
                Assert.Equal("Open", rootEntry.Title?.Key);
                IMenuItemModel subEntry = Assert.Single(rootEntry.Items);
                Assert.Equal("open-recent", subEntry.Id);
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
    public async Task RemoteBackgroundCommandDetachesWithoutBlockingConcurrentActionsOrEndingLoadingEarly()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        BackgroundGate gate = new();
        WebApplication app = BuildServerApp<PhaseFourUIStartup>(services => _ = services.AddSingleton(gate));

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(new Uri("http://localhost"), server.CreateHandler, HttpTransportType.LongPolling);
            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                UIClientComponent bgButton = page.Component("bg-run");
                Task<UIClientCommandResult> bgTask = bgButton.ClickAsync(ct);

                await gate.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
                Assert.False(bgTask.IsCompleted);
                Assert.True(bgButton.Get<bool>(IVisualComponent.LoadingProperty));

                _ = await page.Component("note-input").SetValueAsync("edited-while-bg-runs", ct);
                UIClientCommandResult sideResult = await page.Component("fg-ping").ClickAsync(ct);
                Assert.True(sideResult.Succeeded);
                _ = Assert.Single(sideResult.Effects.OfType<AnnounceEffect>());
                Assert.True(bgButton.Get<bool>(IVisualComponent.LoadingProperty));

                _ = gate.Release.TrySetResult();
                UIClientCommandResult bgResult = await bgTask.WaitAsync(TimeSpan.FromSeconds(5), ct);

                Assert.True(bgResult.Succeeded);
                Assert.False(bgButton.Get<bool>(IVisualComponent.LoadingProperty));
                ShowNotificationEffect bgToast = Assert.Single(bgResult.Effects.OfType<ShowNotificationEffect>());
                Assert.Equal("bg-done", page.Words(bgToast.Message));
                Assert.Empty(bgResult.Effects.OfType<AnnounceEffect>());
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
    public async Task SignInWithLargeStagedUpdatesRotatesSessionCookieBeforeFetchingStagedValues()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = BuildServerApp<PhaseFourUIStartup>();

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            List<string> stagedGetPaths = [];
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new StagedValueProbeHandler(server.CreateHandler(), path =>
                {
                    lock (stagedGetPaths)
                        stagedGetPaths.Add(path);
                }),
                HttpTransportType.LongPolling
            );
            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                UIClientCommandResult signIn = await page.Component("sign-in-large").ClickAsync(ct);
                Assert.True(signIn.Succeeded);
                var resolved = Assert.IsType<string>(page.Component("note-input").Value);
                Assert.Equal(80000, resolved.Length);
                Assert.StartsWith("signed:user-99:", resolved, StringComparison.Ordinal);
                lock (stagedGetPaths)
                    Assert.NotEmpty(stagedGetPaths);

                RemoteUIClientTransport remote = Assert.IsType<RemoteUIClientTransport>(page.Transport);
                UIClientUploadSelection uploaded = await remote.UploadFilesAsync(
                    [new UIClientUploadFile("after-signin.txt", Encoding.UTF8.GetBytes("ok"), "text/plain")],
                    ct
                );
                Assert.Equal("after-signin.txt", Assert.Single(uploaded.Files).FileName);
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
    public async Task RemoteTranslatorHonorsDefaultLanguageUnlistedWordsPrefixesContentFlagsAndNonFrameworkDownloads()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        UnlistedTestTranslator unlisted = new();
        WebApplication app = BuildServerApp<UnlistedTranslatorUIStartup>(services => _ = services.AddSingleton(unlisted));

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new AcceptLanguageHandler("de", server.CreateHandler()),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                Assert.Equal("de", page.Language);
                Assert.Equal("en", page.Transport.Translator.DefaultLanguage);
                Assert.Equal(["en", "de"], page.Transport.Translator.Languages);

                Assert.Equal("Willkommen", page.Component("translatable-label").Title);
                Assert.Equal("app.welcome", page.Component("content-label").Title);
                Assert.Equal("Plain Untouched", page.Component("plain-label").Title);
                Assert.DoesNotContain("Plain Untouched", unlisted.TranslatedKeys);

                Assert.Equal("app.welcome", page.Component("content-rows").Row("c1").Component("row-title").Title);
                Assert.Equal("Willkommen", page.Component("content-rows").Row("c2").Component("row-title").Title);

                UIClientComponent records = page.Component("search-rows");
                _ = await records.SetAsync(IItemsComponent.QueryProperty, new UIItemsQuery([], [], search: "Rechnungen"), ct);
                Assert.Equal(["r1"], records.Rows.Select(static r => r.Key));

                _ = await records.SetAsync(IItemsComponent.QueryProperty, new UIItemsQuery([], [], search: "app.untranslated"), ct);
                Assert.Empty(records.Rows);

                _ = await records.SetAsync(IItemsComponent.QueryProperty, new UIItemsQuery([], [], search: "in_review"), ct);
                Assert.Equal(["r2"], records.Rows.Select(static r => r.Key));

                UIClientCommandResult refillNaN = await page.Component("refill-nan").ClickAsync(ct);
                Assert.True(refillNaN.Succeeded);
                Assert.Equal(2, page.Component("nan-rows").Rows.Count);

                UIClientCommandResult externalDownload = await page.Component("external-download").ClickAsync(ct);
                Assert.True(externalDownload.Succeeded);
                DownloadFileEffect effect = Assert.Single(externalDownload.Effects.OfType<DownloadFileEffect>());
                Assert.Equal("https://cdn.example.com/manual.pdf", effect.RequestPath);
                Assert.Empty(page.Downloads);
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
    public async Task FreshRuntimeReplacementClearsOpenDialogsHeldEditsValidationAndUnsavedWork()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = BuildServerApp<PhaseFourUIStartup>();

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(new Uri("http://localhost"), server.CreateHandler, HttpTransportType.LongPolling);
            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                _ = await page.Component("mark-dirty").ClickAsync(ct);
                Assert.True(page.HoldsUnsavedWork);

                _ = await page.Component("open-dlg").ClickAsync(ct);
                Assert.True(page.IsDialogOpen("edit-dlg"));

                UIClientComponent formInput = page.Component("form-input");
                _ = await formInput.SetValueAsync("", ct);
                UIClientCommandResult blocked = await page.Component("submit-form").ClickAsync(ct);
                Assert.False(blocked.Sent);
                Assert.NotNull(formInput.ValidationMessage);

                _ = await formInput.SetValueAsync("unsent-draft", ct);
                Assert.Equal("unsent-draft", formInput.Value);

                IUIHost uiHost = app.Services.GetRequiredService<IUIHost>();
                Assert.True(uiHost.DetachRuntime(page.Transport.InstanceId));
                await Task.Delay(80, ct);

                page.Receive(new ServerChangeSet { Updates = [new ServerFullResyncUIUpdate()] });
                await page.FlushAsync(ct);

                Assert.False(page.HoldsUnsavedWork);
                Assert.False(page.IsDialogOpen("edit-dlg"));
                Assert.Null(formInput.ValidationMessage);
                Assert.Equal("initial-draft", formInput.Value);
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
    public async Task ExpiredOutgoingStagedValueTriggersFullResyncInsteadOfFatalFault()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        AdvanceableTimeProvider clock = new();
        WebApplication app = BuildServerApp<PhaseFourUIStartup>(services => _ = services.AddSingleton<TimeProvider>(clock));

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            var expiredFirstFetch = false;
            RemoteUIClientSession session = new(
                new Uri("http://localhost"),
                () => new StagedValueProbeHandler(server.CreateHandler(), _ =>
                {
                    if (!expiredFirstFetch)
                    {
                        expiredFirstFetch = true;
                        clock.Advance(TimeSpan.FromMinutes(3));
                    }
                }),
                HttpTransportType.LongPolling
            );

            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                UIClientCommandResult largeUpdate = await page.Component("stage-large").ClickAsync(ct);
                Assert.True(largeUpdate.Succeeded);
                Assert.True(expiredFirstFetch);

                await page.FlushAsync(ct);
                var resolved = Assert.IsType<string>(page.Component("note-input").Value);
                Assert.Equal(80000, resolved.Length);
                Assert.StartsWith("staged:", resolved, StringComparison.Ordinal);

                UIClientCommandResult pingAfter = await page.Component("fg-ping").ClickAsync(ct);
                Assert.True(pingAfter.Succeeded);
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
    public async Task ServerDrivenLanguageSwitchRaisesLanguageOrThemeChangedAndRetranslatesRedirectedValidation()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = BuildServerApp<PhaseFourUIStartup>();

        try
        {
            _ = app.MapStandardUIServer();
            await app.StartAsync(ct);

            TestServer server = app.GetTestServer();
            RemoteUIClientSession session = new(new Uri("http://localhost"), server.CreateHandler, HttpTransportType.LongPolling);
            try
            {
                UIClientPage page = await session.OpenPageAsync("/", cancellationToken: ct);

                UIClientComponent redirectedInput = page.Component("redirected-input");
                _ = await redirectedInput.SetValueAsync("", ct);
                UIClientCommandResult blocked = await page.Component("submit-redirected").ClickAsync(ct);
                Assert.False(blocked.Sent);
                Assert.Equal("Draft is required.", page.Component("form-error").Title);

                var languageChangeNotified = false;
                page.Changed += change =>
                {
                    if (change.LanguageOrThemeChanged)
                        languageChangeNotified = true;
                };

                UIClientCommandResult switched = await page.Component("switch-lang-ru").ClickAsync(ct);
                Assert.True(switched.Succeeded);
                Assert.Equal("ru", page.Language);
                Assert.True(languageChangeNotified);
                Assert.Equal("Черновик обязателен.", page.Component("form-error").Title);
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

    private static WebApplication BuildServerApp<TUIStartup>(Action<IServiceCollection>? configure = null)
        where TUIStartup : UIStartupBase, new()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.UseTestServer();
        _ = builder.Services.Configure<ConnectionOptions>(static connections => connections.DisconnectTimeout = TimeSpan.FromMinutes(2));
        WebTestHostStart.TrackHubConnections(builder.Services);
        UIServerStartupBuilder.Configure<PlainServerStartup<TUIStartup>, TUIStartup>(builder.Services);
        configure?.Invoke(builder.Services);

        WebApplication app = builder.Build();
        _ = app.UseRouting();
        return app;
    }

    private sealed class PlainServerStartup<TUIStartup> : UIServerStartupBase<TUIStartup>
        where TUIStartup : UIStartupBase, new();

    private sealed class AcceptLanguageHandler(string language, HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (!request.Headers.Contains("Accept-Language"))
                _ = request.Headers.TryAddWithoutValidation("Accept-Language", language);

            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class StagedValueProbeHandler(HttpMessageHandler inner, Action<string> onStagedGet) : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Get
                && request.RequestUri?.AbsolutePath is string path
                && path.StartsWith("/_ne/values/", StringComparison.Ordinal))
            {
                onStagedGet(path);
            }

            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class AdvanceableTimeProvider : TimeProvider
    {
        private long _utcTicks = DateTimeOffset.UtcNow.UtcTicks;

        public override DateTimeOffset GetUtcNow()
            => new(Interlocked.Read(ref _utcTicks), TimeSpan.Zero);

        public void Advance(TimeSpan delta)
            => _ = Interlocked.Add(ref _utcTicks, delta.Ticks);
    }

    internal sealed class BackgroundGate
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    internal sealed partial class PhaseFourUriProbeComponent(string? id = null) : VisualComponentBase<PhaseFourUriProbeComponent>(id), IUIComponentDefinition
    {
        public static string ComponentTypeKey => "test.uri.probe";

        [UIComponentProperty]
        public Uri? CustomUri { get; set; }
    }

    private sealed class CustomMenuItemModel : TextItem, IMenuItemModel
    {
        public UIMenuItemKind? Kind => UIMenuItemKind.Item;

        public string? Url => null;

        public bool? Selected => null;

        public bool? Expanded => null;

        public string? Shortcut => null;

        public bool? Checked => null;

        public UIPhrase? Value => null;

        public bool? InActionBar => null;

        public IReadOnlyList<IMenuItemModel> Items { get; init; } = [];

        IEnumerable<IMenuItemModel> IMenuItemModel.Items => Items;
    }

    internal sealed partial class WireSerializerProbeController : UIControllerBase
    {
        [RecursiveMember]
        public partial Uri? TargetUri { get; set; }
    }

    private sealed class WireSerializerProbeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase4.wire";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new PhaseFourUriProbeComponent("uri-probe")
                    .SetCustomUri(new Uri("/docs/getting-started?tab=api", UriKind.RelativeOrAbsolute))
                )
                .AddChild(new PhaseFourUriProbeComponent("uri-bound")
                    .BindCustomUri(nameof(WireSerializerProbeController.TargetUri))
                )
                .AddChild(new MenuComponent("custom-menu")
                    .SetItems(
                    [
                        new CustomMenuItemModel
                        {
                            Id = "open",
                            Title = "Open",
                            Items = [new CustomMenuItemModel { Id = "open-recent", Title = "Open Recent" }]
                        }
                    ])
                );
    }

    private sealed class WireSerializerProbeUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<WireSerializerProbeView, WireSerializerProbeController>("/");
    }

    internal sealed partial class PhaseFourController(BackgroundGate? gate = null) : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Note { get; set; } = "initial";

        [RecursiveMember]
        public partial string Draft { get; set; } = "initial-draft";

        [UICommand(ConcurrencyMode = UICommandConcurrencyMode.Background)]
        public async Task<UICommandResult> RunSlowAsync(CancellationToken cancellationToken)
        {
            if (gate is not null)
            {
                _ = gate.Entered.TrySetResult();
                await gate.Release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            }

            return UICommandResult.Ok([new ShowNotificationEffect(UIPhrase.Text("bg-done"))]);
        }

        [UICommand]
        public UICommandResult PingForeground()
            => UICommandResult.Ok([new AnnounceEffect("fg-pong")]);

        [UICommand]
        public async Task SignInAndStageLargeAsync(CancellationToken cancellationToken)
        {
            await Context.SignInAsync("user-99", new HashSet<string> { "member" }, null, cancellationToken).ConfigureAwait(false);
            var prefix = $"signed:{Context.Handle.Session.UserId}:";
            Note = prefix + new string('Z', 80000 - prefix.Length);
        }

        [UICommand]
        public void StageLargeOnly()
        {
            const string Prefix = "staged:";
            Note = Prefix + new string('Y', 80000 - Prefix.Length);
        }

        [UICommand]
        public Task SwitchLanguageToRussianAsync(CancellationToken cancellationToken)
            => Context.UpdateSessionAsync(static s => s with { Language = "ru" }, cancellationToken).AsTask();

        [UICommand]
        public void MarkDirty()
            => HoldsUnsavedWork = true;

        [UICommand]
        public void SaveDraft()
        {
        }
    }

    private sealed class PhaseFourView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase4.main";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("note-input").BindValue<PhaseFourController>(static c => c.Note))
                .AddChild(new ButtonComponent("bg-run")
                    .SetTitle("Run BG")
                    .OnClick(nameof(PhaseFourController.RunSlowAsync))
                    .ShowLoadingDuring(EventNames.Click)
                )
                .AddChild(new ButtonComponent("fg-ping")
                    .SetTitle("Ping FG")
                    .OnClick(nameof(PhaseFourController.PingForeground))
                )
                .AddChild(new ButtonComponent("sign-in-large")
                    .SetTitle("Sign In Large")
                    .OnClick(nameof(PhaseFourController.SignInAndStageLargeAsync))
                )
                .AddChild(new ButtonComponent("stage-large")
                    .SetTitle("Stage Large")
                    .OnClick(nameof(PhaseFourController.StageLargeOnly))
                )
                .AddChild(new ButtonComponent("switch-lang-ru")
                    .SetTitle("Switch RU")
                    .OnClick(nameof(PhaseFourController.SwitchLanguageToRussianAsync))
                )
                .AddChild(new ButtonComponent("mark-dirty")
                    .SetTitle("Mark Dirty")
                    .OnClick(nameof(PhaseFourController.MarkDirty))
                )
                .AddChild(new ButtonComponent("open-dlg")
                    .SetTitle("Open Dialog")
                    .InteractOn(EventNames.Click, new OpenDialogEffect("edit-dlg"))
                )
                .AddChild(new TextInputComponent("form-input")
                    .SetFormId("draft-form")
                    .BindValue<PhaseFourController>(static c => c.Draft, mode: UIBindingMode.OnSubmit)
                    .Required("Draft is required.", UIValidationTrigger.Submit)
                )
                .AddChild(new ButtonComponent("submit-form")
                    .SetTitle("Submit")
                    .OnSubmit("draft-form", nameof(PhaseFourController.SaveDraft))
                )
                .AddChild(new TextComponent("form-error"))
                .AddChild(new TextInputComponent("redirected-input")
                    .SetFormId("redirected-form")
                    .BindValue<PhaseFourController>(static c => c.Draft, mode: UIBindingMode.OnSubmit)
                    .Required("phase4.draft.required", UIValidationTrigger.Submit)
                    .ValidationInto("form-error", ITextBaseComponent.TitleProperty)
                )
                .AddChild(new ButtonComponent("submit-redirected")
                    .SetTitle("Submit Redirected")
                    .OnSubmit("redirected-form", nameof(PhaseFourController.SaveDraft))
                );

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            =>
            [
                new UIDialog
                {
                    Key = "edit-dlg",
                    Content = new TextComponent().SetTitle("Dialog Body")
                }
            ];
    }

    private sealed class PhaseFourUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["phase4.draft.required"] = "Draft is required." },
                    ["ru"] = new Dictionary<string, string> { ["phase4.draft.required"] = "Черновик обязателен." }
                })
                .ConfigurePersistence(static persistence =>
                {
                    persistence.DisconnectedRetention = TimeSpan.Zero;
                    persistence.CleanupInterval = TimeSpan.FromMilliseconds(20);
                })
                .Route<PhaseFourView, PhaseFourController>("/");
    }

    internal enum ReviewWorkflowState
    {
        Draft,

        [JsonStringEnumMemberName("in_review")]
        InReview
    }

    internal sealed partial class ContentRowItem(string id, string title, bool isContent) : RecursiveObservable, IBindableItem, IContentItem
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;

        [RecursiveMember(false)]
        public string Title { get; } = title;

        [RecursiveMember(false)]
        public bool IsContent { get; } = isContent;
    }

    internal sealed partial class SearchRowItem(string id, UIPhrase caption, ReviewWorkflowState state) : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;

        [RecursiveMember(false)]
        public UIPhrase Caption { get; } = caption;

        [RecursiveMember(false)]
        public ReviewWorkflowState State { get; } = state;
    }

    internal sealed partial class MetricRowItem(string id, double score) : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;

        [RecursiveMember(false)]
        public double Score { get; } = score;
    }

    private sealed class UnlistedTestTranslator : ITranslator
    {
        private static readonly Dictionary<string, IReadOnlyDictionary<string, string>> Catalog = new(StringComparer.Ordinal)
        {
            ["en"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["app.welcome"] = "Welcome",
                ["app.billing"] = "Invoices"
            },
            ["de"] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["app.welcome"] = "Willkommen",
                ["app.billing"] = "Rechnungen"
            }
        };

        public List<string> TranslatedKeys { get; } = [];

        public string DefaultLanguage => "en";

        public IReadOnlyList<string> Languages { get; } = ["en", "de"];

        public UIWordTable ListWords(string language)
            => new(new Dictionary<string, string>(StringComparer.Ordinal), complete: false, keyPrefixes: ["app."]);

        public string? Translate(string language, string? key)
        {
            if (string.IsNullOrWhiteSpace(key) || !key.StartsWith("app.", StringComparison.Ordinal))
                return key;

            return TryTranslate(language, key, out var found) ? found : key;
        }

        public string? Translate(string language, string? key, IReadOnlyDictionary<string, object?>? arguments)
            => UIWords.Translate(this, language, key, arguments);

        public bool TryTranslate(string language, string key, [NotNullWhen(true)] out string? words)
        {
            lock (TranslatedKeys)
                TranslatedKeys.Add(key);

            if (Catalog.TryGetValue(language, out IReadOnlyDictionary<string, string>? table) && table.TryGetValue(key, out words))
                return true;

            if (Catalog["en"].TryGetValue(key, out words))
                return true;

            words = null;
            return false;
        }
    }

    internal sealed partial class UnlistedTranslatorController : UIControllerBase
    {
        [RecursiveMember(false)]
        public RecursiveCollection<ContentRowItem> ContentRows { get; } =
        [
            new("c1", "app.welcome", isContent: true),
            new("c2", "app.welcome", isContent: false)
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<SearchRowItem> SearchRows { get; } =
        [
            new("r1", UIPhrase.Of("app.billing"), ReviewWorkflowState.Draft),
            new("r2", UIPhrase.Of("app.untranslated"), ReviewWorkflowState.InReview)
        ];

        [RecursiveMember(false)]
        public RecursiveCollection<MetricRowItem> MetricRows { get; } =
        [
            new("m1", double.NaN),
            new("m2", double.PositiveInfinity)
        ];

        [UICommand]
        public void RefillMetrics()
        {
            MetricRows.Clear();
            MetricRows.Add(new MetricRowItem("m1", double.NaN));
            MetricRows.Add(new MetricRowItem("m2", double.NegativeInfinity));
        }

        [UICommand]
        public UICommandResult SendExternalDownload()
            => UICommandResult.Ok([new DownloadFileEffect("https://cdn.example.com/manual.pdf", "manual.pdf")]);
    }

    private sealed class UnlistedTranslatorView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.phase4.unlisted";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("translatable-label").SetTitle("app.welcome"))
                .AddChild(new TextComponent("content-label").SetTitle("app.welcome").AsContent(ITextBaseComponent.TitleProperty))
                .AddChild(new TextComponent("plain-label").SetTitle("Plain Untouched"))
                .AddChild(new ItemsViewComponent("content-rows")
                    .BindItems<UnlistedTranslatorController>(static c => c.ContentRows)
                    .SetTemplate(new TextComponent("row-title").BindTitle(nameof(ContentRowItem.Title), UIBindingScope.Relative))
                )
                .AddChild(new ItemsViewComponent("search-rows")
                    .BindItems<UnlistedTranslatorController>(static c => c.SearchRows)
                    .AddItemReads<SearchRowItem>(static r => r.State)
                    .SetTemplate(new TextComponent("search-title").BindTitle(nameof(SearchRowItem.Caption), UIBindingScope.Relative))
                )
                .AddChild(new ItemsViewComponent("nan-rows")
                    .BindItems<UnlistedTranslatorController>(static c => c.MetricRows)
                    .SetTemplate(new TextComponent("nan-title").BindTitle(nameof(MetricRowItem.Id), UIBindingScope.Relative))
                )
                .AddChild(new ButtonComponent("refill-nan")
                    .SetTitle("Refill")
                    .OnClick(nameof(UnlistedTranslatorController.RefillMetrics))
                )
                .AddChild(new ButtonComponent("external-download")
                    .SetTitle("External")
                    .OnClick(nameof(UnlistedTranslatorController.SendExternalDownload))
                );
    }

    private sealed class UnlistedTranslatorUIStartup : UIStartupBase
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddSingleton<ITranslator>(sp => sp.GetRequiredService<UnlistedTestTranslator>());

        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<UnlistedTranslatorView, UnlistedTranslatorController>("/");
    }
}
