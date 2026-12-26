using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>
/// A test page presses a surface as the browser does: one with a click of its own is pressable with no <c>SetClickable</c>, and one
/// whose <c>Clickable</c> its author set false lets the press go by, so the test cannot run what no reader could.
/// </summary>
public sealed class UITestPageClickableTests
{
    private const string Route = "/clickable";

    [Fact]
    public async Task ASurfaceWithAClickOfItsOwnIsPressed()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult press = await page.Component("card").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(press.Succeeded);
        Assert.Equal(1, page.Controller<UITestClickableController>().Opened);
    }

    [Fact]
    public async Task ASurfaceItsAuthorMadeInertIsNoPress()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => page.Component("inert").ClickAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, page.Controller<UITestClickableController>().Opened);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestClickableController()),
            application => application.Route<UITestClickableView, UITestClickableController>(Route)
        );
}

internal sealed class UITestClickableView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.clickable";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new SurfaceComponent("card").OnClick(nameof(UITestClickableController.Open)))
            .AddChild(new SurfaceComponent("inert").SetClickable(false).OnClick(nameof(UITestClickableController.Open)));
}

internal sealed partial class UITestClickableController : UIControllerBase
{
    [RecursiveMember]
    public partial int Opened { get; set; }

    [UICommand]
    public void Open()
        => Opened++;
}
