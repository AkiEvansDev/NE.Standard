using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The page's words over HTTP and the hub: the table a page names and fetches — versioned and cached for good, revalidated without
/// a version, compressed, only for a language the translator lists — the title as a key with its arguments, a switch stored on the
/// session and told to the controller, and the words a page asks for that its table lacked.
/// </summary>
public sealed partial class WebWordsTests : IAsyncDisposable
{
    private const string SessionSecret = "words-session";
    private static readonly string SessionId = UISessionSecret.ToSessionId(SessionSecret);

    private static readonly string[] AskedKeys = ["page.cards", "page.files", "page.nowhere"];

    private readonly TempDirectory _folder = new("ne.test.words");
    private readonly List<HubConnection> _connections = [];
    private WebApplication? _app;

    private WebApplication App => _app ?? throw new InvalidOperationException("The host is not started.");

    private string SessionCookie => WebTestHostStart.SessionCookieName(App);

    [Fact]
    public async Task APageNamesItsTableAndItsTitleAsAKeyWithArguments()
    {
        await StartAsync("en");

        var html = await GetPageAsync("/words");
        JsonElement hydration = ReadHydration(html);

        Assert.Equal("Cards · Demo", TitleOf(html));
        Assert.Equal("en", hydration.GetProperty("words").GetProperty("language").GetString());
        Assert.Matches("^/_ne/words/en\\.json\\?v=\\d+$", hydration.GetProperty("words").GetProperty("href").GetString());
        Assert.Equal("page.title", hydration.GetProperty("title").GetProperty("key").GetString());
        Assert.Equal("page.cards", hydration.GetProperty("title").GetProperty("args").GetProperty("page").GetProperty("key").GetString());
    }

    [Fact]
    public async Task APageInAnotherLanguageRendersInItAndNamesItsTable()
    {
        await StartAsync("zh-Hans");

        var html = await GetPageAsync("/words");

        Assert.Equal("卡牌 · 演示", TitleOf(html));
        Assert.Equal("zh-Hans", ReadHydration(html).GetProperty("words").GetProperty("language").GetString());
    }

    [Fact]
    public async Task ASessionLanguageNoSourceListsTranslatesByTheDefaultTable()
    {
        await StartAsync("fr");

        var html = await GetPageAsync("/words");

        Assert.Equal("en", ReadHydration(html).GetProperty("words").GetProperty("language").GetString());
    }

    [Fact]
    public async Task APageWithoutAControllerStillCarriesItsWords()
    {
        await StartAsync("en");

        JsonElement hydration = ReadHydration(await GetPageAsync("/plain"));

        Assert.Equal("en", hydration.GetProperty("words").GetProperty("language").GetString());
        Assert.Equal("page.cards", hydration.GetProperty("title").GetString());
        Assert.False(hydration.TryGetProperty("changes", out _));
    }

    [Fact]
    public async Task AVersionedTableIsCachedForGoodAndHoldsTheLanguagesWordsOverTheFrameworks()
    {
        await StartAsync("zh-Hans");

        var href = ReadHydration(await GetPageAsync("/words")).GetProperty("words").GetProperty("href").GetString()!;

        using HttpResponseMessage response = await SendAsync(href);
        using JsonDocument table = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.Public);
        Assert.Contains("immutable", response.Headers.CacheControl!.Extensions.Select(static extension => extension.Name));
        Assert.Equal("zh-Hans", table.RootElement.GetProperty("language").GetString());
        Assert.True(table.RootElement.GetProperty("complete").GetBoolean());
        Assert.Equal(0, table.RootElement.GetProperty("prefixes").GetArrayLength());
        Assert.Equal("卡牌", table.RootElement.GetProperty("words").GetProperty("page.cards").GetString());
        Assert.Equal("Decks", table.RootElement.GetProperty("words").GetProperty("page.decks").GetString());
        Assert.Equal("切换语言", table.RootElement.GetProperty("words").GetProperty("ui.language.switch").GetString());
        Assert.Equal("Switch theme", table.RootElement.GetProperty("words").GetProperty("ui.theme.switch").GetString());
    }

    [Fact]
    public async Task ATableCarriesItsLanguagesTemporalNamesAndPatterns()
    {
        await StartAsync("en");

        using HttpResponseMessage response = await SendAsync("/_ne/words/zh-Hans.json");
        using JsonDocument table = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement temporal = table.RootElement.GetProperty("temporal");

        // What a temporal field in the page's culture is drawn with after a switch, without a render: the language's names in the
        // canonical patterns, the application following no culture.
        Assert.Equal("yyyy-MM-dd", temporal.GetProperty("date").GetString());
        Assert.Equal("HH:mm", temporal.GetProperty("shortTime").GetString());
        Assert.Equal("HH:mm:ss", temporal.GetProperty("longTime").GetString());
        Assert.Equal(12, temporal.GetProperty("monthNames").GetArrayLength());
        Assert.Equal(7, temporal.GetProperty("abbreviatedDayNames").GetArrayLength());
        Assert.Equal("上午", temporal.GetProperty("amDesignator").GetString());
    }

    [Fact]
    public async Task AnUnversionedTableRevalidatesByItsETag()
    {
        await StartAsync("en");

        using HttpResponseMessage fresh = await SendAsync("/_ne/words/zh-Hans.json");

        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode);
        Assert.True(fresh.Headers.CacheControl?.NoCache);
        Assert.NotNull(fresh.Headers.ETag);

        using HttpResponseMessage again = await SendAsync("/_ne/words/zh-Hans.json", request => request.Headers.IfNoneMatch.Add(fresh.Headers.ETag));

        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
    }

    [Fact]
    public async Task ALanguageTheTranslatorDoesNotListHasNoTable()
    {
        await StartAsync("en");

        using HttpResponseMessage response = await SendAsync("/_ne/words/fr.json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ATableGoesOutCompressedAsTheBrowserTakesIt()
    {
        await StartAsync("en");

        using HttpResponseMessage response = await SendAsync("/_ne/words/zh-Hans.json", request => request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br")));

        Assert.Equal(["br"], response.Content.Headers.ContentEncoding);
    }

    [Fact]
    public async Task TwoApplicationsSharingOneTranslatorKeepIndependentPackageWordTables()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        ServiceCollection sharedServices = [];
        UIApplication shared = new UIApplicationBuilder()
            .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["app.title"] = "App" }
            })
            .Build(sharedServices.BuildServiceProvider());

        SharedTranslatorWebStartup.SharedTranslator = shared.Translator;
        SharedTranslatorWebStartup.IncludeExtraPackage = false;
        WebApplication firstApp = WebTestHostStart.Build<SharedTranslatorWebStartup, DefaultWordsStubStartup>();
        try
        {
            await WebTestHostStart.StartAsync(firstApp, "shared-words-1");

            SharedTranslatorWebStartup.IncludeExtraPackage = true;
            WebApplication secondApp = WebTestHostStart.Build<SharedTranslatorWebStartup, DefaultWordsStubStartup>();
            try
            {
                await WebTestHostStart.StartAsync(secondApp, "shared-words-2");

                using HttpClient firstClient = firstApp.GetTestClient();
                using HttpClient secondClient = secondApp.GetTestClient();

                var firstJson = await firstClient.GetStringAsync(new Uri("/_ne/words/en.json", UriKind.Relative), ct);
                var secondJson = await secondClient.GetStringAsync(new Uri("/_ne/words/en.json", UriKind.Relative), ct);

                Assert.DoesNotContain("pkg.extra.word", firstJson, StringComparison.Ordinal);
                Assert.Contains("pkg.extra.word", secondJson, StringComparison.Ordinal);
            }
            finally
            {
                await WebTestHostStart.StopAndDisposeAsync(secondApp);
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(firstApp);
        }
    }

    [Fact]
    public async Task ABoundTranslatableValueTravelsAsItsKey()
    {
        await StartAsync("zh-Hans");

        _ = await GetPageAsync("/words");

        JsonElement attached = await AttachAsync(await ConnectAsync(), "/words");

        Assert.Contains("\"value\":\"page.cards\"", attached.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("卡牌", attached.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASwitchIsStoredOnTheSessionToldToTheControllerAndAnswersTheTable()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();
        _ = await AttachAsync(connection, "/words");

        JsonElement answer = await connection.InvokeAsync<JsonElement>("SetLanguageAsync", new { Language = "zh-Hans" }, CancellationToken.None);
        UserSessionState? stored = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(SessionId, CancellationToken.None);

        Assert.Equal("zh-Hans", answer.GetProperty("language").GetString());
        Assert.StartsWith("/_ne/words/zh-Hans.json?v=", answer.GetProperty("href").GetString(), StringComparison.Ordinal);
        Assert.Equal("zh-Hans", stored?.Language);
        Assert.Equal(["en"], App.Services.GetRequiredService<LanguageProbe>().PreviousLanguages);
    }

    [Fact]
    public async Task ASwitchToALanguageTheTranslatorDoesNotListIsRefused()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();

        _ = await Assert.ThrowsAnyAsync<Exception>(() => connection.InvokeAsync<JsonElement>("SetLanguageAsync", new { Language = "fr" }, CancellationToken.None));

        UserSessionState? stored = await App.Services.GetRequiredService<IUserSessionStore>().TryGetAsync(SessionId, CancellationToken.None);

        Assert.Equal("en", stored?.Language);
    }

    /// <summary>A theme is light, dark or auto — following the system, so stored as none; any other name is refused, as a language is.</summary>
    [Fact]
    public async Task AThemeSwitchIsStoredOnTheSessionAndAnUnknownThemeIsRefused()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();
        IUserSessionStore store = App.Services.GetRequiredService<IUserSessionStore>();

        await connection.InvokeAsync("SetThemeAsync", new { Theme = "dark" }, CancellationToken.None);

        Assert.Equal(UIThemeMode.Dark, (await store.TryGetAsync(SessionId, CancellationToken.None))?.ThemeMode);

        _ = await Assert.ThrowsAnyAsync<Exception>(() => connection.InvokeAsync("SetThemeAsync", new { Theme = "sepia" }, CancellationToken.None));

        Assert.Equal(UIThemeMode.Dark, (await store.TryGetAsync(SessionId, CancellationToken.None))?.ThemeMode);

        await connection.InvokeAsync("SetThemeAsync", new { Theme = "auto" }, CancellationToken.None);

        Assert.Null((await store.TryGetAsync(SessionId, CancellationToken.None))?.ThemeMode);
    }

    /// <summary>
    /// A session no client claimed, idle past its short timeout and not yet swept, is gone to every read: a page's switch neither stores
    /// into it nor claims it, which would measure it against the long timeout.
    /// </summary>
    [Fact]
    public async Task AThemeSwitchDoesNotBringBackASessionGoneIdle()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();
        IUserSessionStore store = App.Services.GetRequiredService<IUserSessionStore>();

        Assert.True(await store.TryUpdateAsync(SessionId, static session => session with { IsUnclaimed = true, ThemeMode = UIThemeMode.Light, LastSeenAtUtc = DateTime.UtcNow - TimeSpan.FromDays(400) }, CancellationToken.None));

        await connection.InvokeAsync("SetThemeAsync", new { Theme = "dark" }, CancellationToken.None);

        UserSessionState? stored = await store.TryGetAsync(SessionId, CancellationToken.None);

        Assert.True(stored?.IsUnclaimed);
        Assert.Equal(UIThemeMode.Light, stored?.ThemeMode);
    }

    [Fact]
    public async Task AskedWordsAreAnsweredWithTheirPluralFormsAndAMissingOneIsLeftOut()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();
        JsonElement answer = await connection.InvokeAsync<JsonElement>("TranslateAsync", new { Language = "zh-Hans", Keys = AskedKeys }, CancellationToken.None);
        JsonElement words = answer.GetProperty("words");

        Assert.Equal("卡牌", words.GetProperty("page.cards").GetString());
        Assert.Equal("{count} 个文件", words.GetProperty("page.files.other").GetString());
        Assert.Equal("{count} file", words.GetProperty("page.files.one").GetString());
        Assert.False(words.TryGetProperty("page.nowhere", out _));
    }

    [Fact]
    public async Task AnAskIsBoundedAndOnlyForAListedLanguage()
    {
        await StartAsync("en");

        _ = await GetPageAsync("/words");

        HubConnection connection = await ConnectAsync();

        _ = await Assert.ThrowsAnyAsync<Exception>(() => connection.InvokeAsync<JsonElement>("TranslateAsync", new { Language = "zh-Hans", Keys = Enumerable.Range(0, 257).Select(static i => $"k{i}").ToArray() }, CancellationToken.None));
        _ = await Assert.ThrowsAnyAsync<Exception>(() => connection.InvokeAsync<JsonElement>("TranslateAsync", new { Language = "fr", Keys = AskedKeys }, CancellationToken.None));
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task MissingWordsAreReportedInDevelopmentUnlessTheApplicationSays(string environment, bool reported)
    {
        await StartAsync("en", environment);

        Assert.Equal(reported, App.Services.GetRequiredService<UIApplication>().MissingWords is not null);
    }

    [Fact]
    public async Task PopulatedPerClientItemsViewPaintsAndHydratesControllerOnlyMomentPhrase()
    {
        await StartPerClientChatsAsync();

        var initialHtml = await GetPageAsync("/chats");
        Assert.DoesNotContain("chatai.chats.at", initialHtml, StringComparison.Ordinal);

        HubConnection firstTab = await ConnectAsync();
        _ = await AttachAsync(firstTab, "/chats");

        IUIHost host = App.Services.GetRequiredService<IUIHost>();
        UIViewResolution resolved = await host.ResolveViewAsync(
            new UINavigationRequest { Route = "/chats" },
            new UserSessionInitData { SessionId = SessionId, ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab-populate" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );
        RuntimeResolution runtime = await host.AttachRuntimeAsync(resolved, "tab-populate", TestContext.Current.CancellationToken);
        ChatsController controller = Assert.IsType<ChatsController>(runtime.Runtime!.Controller);
        await runtime.Runtime.InvokeAsync(controller.Populate, TestContext.Current.CancellationToken);
        Assert.True(host.DetachRuntime(runtime.Handle));

        var reloadHtml = await GetPageAsync("/chats");
        Assert.DoesNotContain(">chatai.chats.at<", reloadHtml, StringComparison.Ordinal);
        Assert.Contains(">2026-09-23 12:00 UTC<", reloadHtml, StringComparison.Ordinal);
        Assert.Contains("data-ui-page-written=\"[{&quot;moment&quot;:&quot;2026-09-23T12:00:00.000Z&quot;,&quot;format&quot;:&quot;relative&quot;}]\"", reloadHtml, StringComparison.Ordinal);

        JsonElement hydration = ReadHydration(reloadHtml);
        var tableHref = hydration.GetProperty("words").GetProperty("href").GetString()!;
        using HttpResponseMessage tableResponse = await SendAsync(tableHref);
        using JsonDocument table = JsonDocument.Parse(await tableResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("{at}", table.RootElement.GetProperty("words").GetProperty("chatai.chats.at").GetString());

        HubConnection secondTab = await ConnectAsync();
        JsonElement secondAttach = await AttachAsync(secondTab, "/chats");
        JsonElement updates = secondAttach.GetProperty("initialChanges").GetProperty("updates");
        JsonElement insert = updates.EnumerateArray().Single(static u => u.GetProperty("kind").GetString() == "CollectionChange" && u.GetProperty("action").GetString() == "Insert");
        JsonElement item = insert.GetProperty("items")[0].GetProperty("item");
        Assert.Equal("chatai.chats.at", item.GetProperty("title").GetProperty("key").GetString());
        Assert.Equal("relative", item.GetProperty("title").GetProperty("args").GetProperty("at").GetProperty("format").GetString());
    }

    private async Task StartPerClientChatsAsync()
    {
        _app = WebTestHostStart.Build<ChatsWebStartup, ChatsUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = "Production" },
            services: collection => _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path)
        );
        await WebTestHostStart.StartAsync(_app, SessionSecret, "en").ConfigureAwait(true);
    }

    private async Task StartAsync(string language, string environment = "Production")
    {
        _app = WebTestHostStart.Build<WordsWebStartup, WordsUIStartup>(
            options: new WebApplicationOptions { EnvironmentName = environment },
            services: collection =>
            {
                _ = collection.AddSingleton<LanguageProbe>();
                _ = collection.Configure<WebViewRenderCacheOptions>(options => options.DirectoryPath = _folder.Path);
            }
        );
        await WebTestHostStart.StartAsync(_app, SessionSecret, language).ConfigureAwait(true);
    }

    private async Task<string> GetPageAsync(string route)
    {
        using HttpResponseMessage response = await SendAsync(route).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    private async Task<HttpResponseMessage> SendAsync(string path, Action<HttpRequestMessage>? configure = null)
    {
        using HttpClient client = App.GetTestClient();
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri(path, UriKind.Relative));

        request.Headers.Add("Cookie", $"{SessionCookie}={SessionSecret}");
        configure?.Invoke(request);

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>The document's title as the browser reads it, entities decoded.</summary>
    private static string TitleOf(string html)
        => WebUtility.HtmlDecode(TitleRegex().Match(html).Groups["title"].Value);

    private static JsonElement ReadHydration(string html)
    {
        Match match = HydrationRegex().Match(html);

        Assert.True(match.Success, "The page carries no hydration block.");

        return JsonElement.Parse(match.Groups["json"].Value);
    }

    private async Task<HubConnection> ConnectAsync()
    {
        HubConnection connection = WebTestHostStart.CreateConnection(App, SessionSecret);

        _connections.Add(connection);

        await connection.StartAsync(CancellationToken.None).ConfigureAwait(true);

        return connection;
    }

    private static async Task<JsonElement> AttachAsync(HubConnection connection, string route)
        => await connection.InvokeAsync<JsonElement>("AttachAsync", new { ClientWindowId = $"tab-{Guid.NewGuid():N}", Route = route }, CancellationToken.None).ConfigureAwait(true);

    public async ValueTask DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
            await connection.DisposeAsync().ConfigureAwait(false);

        await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);

        _folder.Dispose();
    }

    [GeneratedRegex("<script type=\"application/json\" data-ui-hydration>(?<json>.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex HydrationRegex();

    [GeneratedRegex("<title>(?<title>.*?)</title>", RegexOptions.Singleline)]
    private static partial Regex TitleRegex();

    /// <summary>The languages the controller heard it switch from, in order.</summary>
    internal sealed class LanguageProbe
    {
        public List<string> PreviousLanguages { get; } = [];
    }

    private sealed class WordsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string>
                {
                    ["page.cards"] = "Cards",
                    ["page.decks"] = "Decks",
                    ["page.title"] = "{page} · Demo",
                    ["page.files.one"] = "{count} file",
                    ["page.files.other"] = "{count} files"
                },
                ["zh-Hans"] = new Dictionary<string, string>
                {
                    ["page.cards"] = "卡牌",
                    ["page.title"] = "{page} · 演示",
                    ["page.files.other"] = "{count} 个文件",
                    ["ui.language.switch"] = "切换语言"
                }
            });

            _ = application.Route<WordsView, WordsController>("/words");
            _ = application.Route<PlainView>("/plain");
        }
    }

    private sealed class WordsWebStartup : WebStartupBase<WordsUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class WordsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.page";

        public override string Title => "page.title";

        public override IReadOnlyDictionary<string, object?>? TitleArguments
            => new Dictionary<string, object?> { ["page"] = new UIPhrase("page.cards") };

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new LanguageSwitcherComponent())
                .AddChild(new TextComponent().SetTitle("page.cards"))
                .AddChild(new BadgeComponent().BindTitle(nameof(WordsController.Label)));
    }

    private sealed partial class WordsController(LanguageProbe probe) : UIControllerBase
    {
        [RecursiveMember]
        public partial string? Label { get; set; } = "page.cards";

        protected override Task OnLanguageChangedAsync(string previousLanguage, CancellationToken cancellationToken)
        {
            probe.PreviousLanguages.Add(previousLanguage);

            return Task.CompletedTask;
        }
    }

    private sealed class PlainView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.plain";

        public override string Title => "page.cards";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new TextComponent().SetTitle("page.cards"));
    }

    private sealed class ChatsUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application
                .ConfigurePersistence(options => options.Lifetime = UIRuntimeLifetime.PerClient)
                .ConfigureLocalization(options => options.KeyPrefixes.Add("chatai."))
                .AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string>
                    {
                        ["chatai.chats.at"] = "{at}"
                    }
                });

            _ = application.Route<ChatsView, ChatsController>("/chats");
        }
    }

    private sealed class ChatsWebStartup : WebStartupBase<ChatsUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services.AddStandardRenderers();
    }

    private sealed class ChatsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.words.chats";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent("chatai-chat-list")
                .SetVerticalScroll(UIScrollMode.Disabled)
                .SetSelectionMode(UISelectionMode.One)
                .BindItems<ChatsController>(static x => x.ChatEntries)
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent()
                        .BindTitle<MenuItem>(static x => x.Title, UIBindingScope.Relative)
                        .BindDescription<MenuItem>(static x => x.Description, UIBindingScope.Relative)
                    )
                );
    }

    private sealed partial class ChatsController : UIControllerBase
    {
        private static readonly DateTimeOffset LastAt = new(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);

        [RecursiveMember(false)]
        public RecursiveCollection<MenuItem> ChatEntries { get; } = [];

        public void Populate()
        {
            UIPhrase title = UIPhrase.Of("chatai.chats.at", ("at", new UIMoment(LastAt, UITimestampFormat.Relative)));
            ChatEntries.Insert(0, new MenuItem { Id = "chat-1", Title = title, Description = UIPhrase.Text("Preview") });
        }
    }

    private sealed class ExtraPackageStrings : IUIStringsSource
    {
        public IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pkg.extra.word"] = "Extra package word"
        };
    }

    private sealed class DefaultWordsStubStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<PlainView>("/");
    }

    private sealed class SharedTranslatorWebStartup : WebStartupBase<DefaultWordsStubStartup>
    {
        public static ITranslator? SharedTranslator { get; set; }

        public static bool IncludeExtraPackage { get; set; }

        protected override void ConfigureServices(IServiceCollection services)
        {
            _ = services.AddStandardRenderers();

            if (SharedTranslator is not null)
                _ = services.AddSingleton(SharedTranslator);

            if (IncludeExtraPackage)
                _ = services.AddSingleton<IUIStringsSource, ExtraPackageStrings>();
        }
    }
}
