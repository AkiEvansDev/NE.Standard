using System.Threading.Tasks;
using NE.Standard.UI.Client;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// A test page is told what changed outside a command only at its flush, which the parked scheduler leaves
/// to the test: what a command answered and what waits for the flush are told apart without timing.
/// </summary>
public sealed class UITestPageFlushTests
{
    [Fact]
    public async Task AChangeMadeOutsideACommandReachesThePageAtTheFlush()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-twin", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent title = page.ComponentBoundTo(nameof(UITestController.Title));

        page.Controller<UITestController>().Title = "Pushed";

        Assert.Equal("Initial", title.Value);

        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Pushed", title.Value);
    }

    [Fact]
    public async Task EveryPageOfTheRuntimeIsToldAtTheFlush()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(configureApplication: application => application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient));
        UITestPage first = await app.OpenAsync("/runtime-twin", cancellationToken: TestContext.Current.CancellationToken);
        UITestPage second = await first.OpenAsync("/runtime-twin", TestContext.Current.CancellationToken);

        first.Controller<UITestController>().Title = "Pushed";
        await first.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Same(first.Controller<UITestController>(), second.Controller<UITestController>());
        Assert.Equal("Pushed", second.ComponentBoundTo(nameof(UITestController.Title)).Value);
    }
}
