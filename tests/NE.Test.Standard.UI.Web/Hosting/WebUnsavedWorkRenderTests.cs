using System;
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
/// A reader coming back to a page whose kept runtime still holds unsaved work is guarded again from the first paint: the page's
/// state is in the values the render hands the page, before any attach.
/// </summary>
public sealed class WebUnsavedWorkRenderTests
{
    private const string Route = "/unsaved-note";
    private const string HeldState = "\"holdsUnsavedWork\":true";

    [Fact]
    public async Task APageRenderedFromAKeptRuntimeHoldingUnsavedWorkCarriesItAndAFreshOneDoesNot()
    {
        ServiceCollection services = new();

        _ = services.AddLogging();
        _ = services.AddStandardRenderers();

        WebStartupBuilder.Configure<UnsavedWebStartup, UnsavedUIStartup>(services);

        await using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);

        IUIHost host = provider.GetRequiredService<IUIHost>();
        UIViewResolution first = await ResolveAsync(provider, sessionId: null);

        WebHydration fresh = await HydrateAsync(provider, first);

        Assert.DoesNotContain("holdsUnsavedWork", fresh.Json, StringComparison.Ordinal);

        // The reader typed and went elsewhere: the runtime is kept, the work still in it.
        RuntimeResolution visited = await host.AttachRuntimeAsync(first, "tab-1", TestContext.Current.CancellationToken);
        UnsavedNoteController controller = Assert.IsType<UnsavedNoteController>(visited.Runtime!.Controller);

        await visited.Runtime.InvokeAsync(controller.Type, TestContext.Current.CancellationToken);
        Assert.True(host.DetachRuntime(visited.Handle));

        WebHydration back = await HydrateAsync(provider, await ResolveAsync(provider, first.Session.SessionId));

        Assert.Contains(HeldState, back.Json, StringComparison.Ordinal);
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

    private sealed class UnsavedUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<UnsavedNoteView, UnsavedNoteController>(Route, static route => route.AllowAnonymous());
    }

    private sealed class UnsavedWebStartup : WebStartupBase<UnsavedUIStartup>;

    private sealed class UnsavedNoteView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.unsaved-note";

        protected override IVisualComponent CreateContent()
            => new TextComponent().BindTitle(nameof(UnsavedNoteController.Text));
    }
}

/// <summary>A note whose typing the test stands in for: the page holds unsaved work from then on.</summary>
internal sealed partial class UnsavedNoteController : UIControllerBase
{
    [RecursiveMember]
    public partial string? Text { get; set; } = "Draft";

    public void Type()
    {
        Text = "Draft, typed on";
        HoldsUnsavedWork = true;
    }
}
