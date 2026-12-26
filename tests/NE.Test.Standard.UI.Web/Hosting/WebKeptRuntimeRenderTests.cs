using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A runtime kept while its session moved to another language hears it before a page render paints it, so the first paint already
/// carries the text its controller composed in the new language — no old words until the attach answer.
/// </summary>
public sealed class WebKeptRuntimeRenderTests
{
    private const string Route = "/kept-greeting";

    [Fact]
    public async Task AKeptRuntimesFirstPaintIsInTheSessionsNewLanguage()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<KeptWebStartup, KeptUIStartup>(services);

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        IUIHost host = provider.GetRequiredService<IUIHost>();
        UIViewResolution first = await ResolveAsync(provider, sessionId: null);

        // The page visited in a tab and left: its runtime is kept, composed in English.
        RuntimeResolution visited = await host.AttachRuntimeAsync(first, "tab-1", cancellationToken);

        Assert.Equal("Hello", Assert.IsType<KeptGreetingController>(visited.Runtime!.Controller).Greeting);
        Assert.True(host.DetachRuntime(visited.Handle));

        _ = await provider.GetRequiredService<IUserSessionStore>().SetLanguageAsync(first.Session.SessionId, "ru", cancellationToken);

        UIViewResolution again = await ResolveAsync(provider, first.Session.SessionId);
        WebHydration kept = await HydrateAsync(provider, again);

        Assert.Equal("ru", again.Session.Language);
        Assert.Contains("Privet", kept.Json, StringComparison.Ordinal);
        Assert.DoesNotContain("Hello", kept.Json, StringComparison.Ordinal);

        // Heard once: a render after it runs no hook.
        _ = await HydrateAsync(provider, await ResolveAsync(provider, first.Session.SessionId));

        Assert.Equal(1, KeptGreetingController.LanguageChanges);
    }

    /// <summary>A page with a controller is rendered again with its values, so its cached shape keeps only the init bindings.</summary>
    [Fact]
    public async Task AViewWithAControllerKeepsOnlyItsInitBindings()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<KeptWebStartup, KeptUIStartup>(services);

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        UIViewResolution resolution = await ResolveAsync(provider, sessionId: null);
        IWebViewRenderCache cache = provider.GetRequiredService<IWebViewRenderCache>();

        WebCachedViewRender render = await WebEndpointRouteBuilderExtensions.GetOrRenderViewAsync(resolution, provider.GetRequiredService<IWebViewRenderer>(), cache, cancellationToken);
        WebCachedViewRender? held = await cache.GetRenderAsync(WebViewCacheKeys.Create(resolution), cancellationToken);

        Assert.False(render.HasPage);
        Assert.NotEmpty(render.InitBindingIds);
        Assert.NotNull(held);
        Assert.False(held.HasPage);
        Assert.Equal(render.InitBindingIds, held.InitBindingIds);
    }

    private static Task<UIViewResolution> ResolveAsync(ServiceProvider provider, string? sessionId)
        => provider.GetRequiredService<IUIHost>().ResolveViewAsync(
            new UINavigationRequest { Route = Route },
            new UserSessionInitData { SessionId = sessionId, ConnectionId = Guid.NewGuid().ToString("N"), ClientWindowId = "tab-1" },
            UIViewRequestPhase.Open,
            TestContext.Current.CancellationToken
        );

    private static async Task<WebHydration> HydrateAsync(ServiceProvider provider, UIViewResolution resolution)
    {
        WebCachedViewRender render = await WebEndpointRouteBuilderExtensions.GetOrRenderViewAsync(resolution, provider.GetRequiredService<IWebViewRenderer>(), provider.GetRequiredService<IWebViewRenderCache>(), TestContext.Current.CancellationToken).ConfigureAwait(false);
        WebPageWords words = WebPageWords.For(provider.GetRequiredService<UIApplication>(), resolution, provider.GetServices<IUIStringsSource>());

        return await WebHydration.PrepareAsync(provider.GetRequiredService<IUIHost>(), resolution, render, words, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private sealed class KeptUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["en"] = new Dictionary<string, string> { ["greeting"] = "Hello" },
                ["ru"] = new Dictionary<string, string> { ["greeting"] = "Privet" }
            });

            _ = application.Route<KeptGreetingView, KeptGreetingController>(Route, static route => route.AllowAnonymous());
        }
    }

    private sealed class KeptWebStartup : WebStartupBase<KeptUIStartup>;

    private sealed class KeptGreetingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.kept-greeting";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindTitle(nameof(KeptGreetingController.Greeting));
    }
}

/// <summary>Composes its greeting through the translator, as an application's summary line is.</summary>
internal sealed partial class KeptGreetingController : UIControllerBase
{
    private static int _languageChanges;

    public static int LanguageChanges => Volatile.Read(ref _languageChanges);

    [RecursiveMember]
    public partial string? Greeting { get; set; }

    protected override Task OnInitializeAsync(CancellationToken cancellationToken)
    {
        Greeting = Context.Translate("greeting");

        return Task.CompletedTask;
    }

    protected override Task OnLanguageChangedAsync(string previousLanguage, CancellationToken cancellationToken)
    {
        _ = Interlocked.Increment(ref _languageChanges);
        Greeting = Context.Translate("greeting");

        return Task.CompletedTask;
    }
}
