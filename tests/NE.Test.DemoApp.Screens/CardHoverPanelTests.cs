using System.Threading.Tasks;
using DemoApp;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.DemoApp.Screens;

/// <summary>
/// The card whose buttons show only while the pointer is on it: the panel is authored hidden and shown by an interaction, which the
/// server never hears, so its buttons' commands must not be refused as a hidden component's.
/// </summary>
public sealed class CardHoverPanelTests
{
    [Fact]
    public async Task AButtonShownByAHoverRunsItsCommand()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/layouts/card", cancellationToken: TestContext.Current.CancellationToken);
        UITestComponent card = page.Component("card-hover-host");
        UITestComponent approve = card.ComponentNamed("Approve");

        Assert.False(approve.IsVisible);

        _ = await card.DispatchAsync(EventNames.HoverStart, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(approve.IsVisible);

        UITestCommandResult pressed = await approve.ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(pressed.Sent);
        Assert.True(pressed.Succeeded, pressed.Error);
    }
}
