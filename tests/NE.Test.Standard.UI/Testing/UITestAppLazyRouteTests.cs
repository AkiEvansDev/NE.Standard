using System.Threading.Tasks;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A lazily compiled view is compiled on first open through the test host's own container, which is still alive then.</summary>
public sealed class UITestAppLazyRouteTests
{
    [Fact]
    public async Task ALazyRouteOpensInATestHost()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(configureApplication: static application => application.Route<UITestLoginView>("/lazy-login", static route => route.AllowAnonymous().CompilationMode(UIViewCompilationMode.Lazy)));
        UITestPage page = await app.OpenAsync("/lazy-login", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/lazy-login", page.Route);
    }
}
