using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Hosting;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Navigation;

/// <summary>A view whose first compile fails, as one reading a service not ready yet would; its later ones pass.</summary>
internal sealed class UITestFailsOnceView : UIViewBase, IUIViewDefinition
{
    private static int _failuresLeft = 1;

    public static string ViewKey => "test.fails-once";

    protected override IVisualComponent CreateContent()
        => Interlocked.Decrement(ref _failuresLeft) >= 0 ? throw new InvalidOperationException("Not ready yet.") : new ContainerComponent();
}

/// <summary>A lazily compiled view whose compile failed is compiled again on the next open, not answered with the old failure.</summary>
public sealed class UILazyCompileRetryTests
{
    [Fact]
    public async Task AFailedLazyCompileIsTriedAgainOnTheNextOpen()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestFailsOnceView>("/fails-once", static route => route.AllowAnonymous().CompilationMode(UIViewCompilationMode.Lazy)));

        // The failed open is answered as any failed open is: sent on to the application's error page.
        UIViewResolution failed = await ResolveAsync(testHost);
        UIViewResolution view = await ResolveAsync(testHost);

        Assert.NotEqual("/fails-once", failed.Route.Route);
        Assert.Equal("/fails-once", view.Route.Route);
    }

    private static Task<UIViewResolution> ResolveAsync(UITestHost testHost)
        => testHost.Host.ResolveViewAsync(UITestData.Navigation("/fails-once"), UITestData.AuthenticatedSession(), cancellationToken: TestContext.Current.CancellationToken);
}
