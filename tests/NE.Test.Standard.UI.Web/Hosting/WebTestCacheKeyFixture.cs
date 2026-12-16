using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Startup;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>A controller-less view, so the shared render is all a request touches.</summary>
internal sealed class WebTestCacheKeyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.cache-key";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent().AddChild(new TextComponent().SetTitle("Cache Key View"));
}

internal sealed class WebTestCacheKeyUIStartup : UIStartupBase
{
    protected override void ConfigureApplication(UIApplicationBuilder application)
        => application.Route<WebTestCacheKeyView>("/cache-key-view", route => route.AllowAnonymous());
}

internal sealed class WebTestCacheKeyWebStartup : WebStartupBase<WebTestCacheKeyUIStartup>;
