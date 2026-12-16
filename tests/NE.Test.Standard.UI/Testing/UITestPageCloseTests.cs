using System.Threading.Tasks;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A test page closes as a tab does: its connection leaves the runtime, and the controller hears it go.</summary>
public sealed class UITestPageCloseTests
{
    [Fact]
    public async Task AClosedPageDetachesAndItsControllerHearsIt()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);
        UITestLifecycleController controller = page.Controller<UITestLifecycleController>();

        Assert.True(controller.HasViewers);

        await page.CloseAsync(TestContext.Current.CancellationToken);

        // The detach's hook is posted; the close returns once it has run.
        Assert.Equal([false], controller.ViewersAtDetach);
        Assert.False(controller.HasViewers);
    }
}
