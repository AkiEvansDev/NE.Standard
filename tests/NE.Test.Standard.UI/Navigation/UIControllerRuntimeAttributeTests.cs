using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

internal sealed class UITestRuntimeAttributeView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.runtime-attribute";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent();
}

[UIControllerRuntime]
internal sealed class UITestDefaultIntervalController : UIControllerBase;

[UIControllerRuntime(FlushIntervalMilliseconds = 200)]
internal sealed class UITestOwnIntervalController : UIControllerBase;

/// <summary>A controller's runtime attribute names a flush interval only when it says one.</summary>
public sealed class UIControllerRuntimeAttributeTests
{
    [Fact]
    public async Task AnAttributeWithoutAnIntervalKeepsTheApplicationsOne()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestRuntimeAttributeView, UITestDefaultIntervalController>("/runtime-attribute", static route => route.AllowAnonymous()));

        UIViewResolution view = await ResolveAsync(testHost);

        Assert.Null(view.Route.FlushInterval);
    }

    [Fact]
    public async Task AnAttributesOwnIntervalIsTheRoutes()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestRuntimeAttributeView, UITestOwnIntervalController>("/runtime-attribute", static route => route.AllowAnonymous()));

        UIViewResolution view = await ResolveAsync(testHost);

        Assert.Equal(200, view.Route.FlushIntervalMilliseconds);
    }

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost)
        => testHost.Host.ResolveViewAsync(UITestData.Navigation("/runtime-attribute"), UITestData.AuthenticatedSession(), cancellationToken: TestContext.Current.CancellationToken);
}
