using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>Verifies <see cref="TabsComponent"/> per-tab and strip-wide visual actions (such as <see cref="ButtonGroupComponent"/>) in <see cref="UITestPage"/>.</summary>
public sealed class UITestPageTabsActionsTests
{
    private const string Route = "/test-tabs-actions";

    [Fact]
    public async Task TabScopedButtonGroupTogglesVisibilityWithActiveTabAndDrivesBoundAndClientOnlyState()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        UITestTabsActionsController controller = page.Controller<UITestTabsActionsController>();

        UIClientComponent tabs = page.Component("statistics-tabs");
        UIClientComponent scopeSwitch = page.Component("scope-switch");
        UIClientComponent detailSwitch = page.Component("detail-switch");
        UIClientComponent tokensSummary = page.Component("tokens-summary");
        UIClientComponent tokensBreakdown = page.Component("tokens-breakdown");
        UIClientComponent timingSummary = page.Component("timing-summary");

        Assert.True(scopeSwitch.IsVisible);
        Assert.True(detailSwitch.IsVisible);
        Assert.Equal(2, detailSwitch.Rows.Count);
        Assert.Equal("compact", detailSwitch.Get<string>(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.True(tokensSummary.IsVisible);
        Assert.False(tokensBreakdown.IsVisible);
        Assert.False(timingSummary.IsVisible);

        UIClientCommandResult switchedDetail = await detailSwitch.Row("detailed").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(switchedDetail.Succeeded);
        Assert.Equal("detailed", controller.DetailMode);
        Assert.Equal("detailed", detailSwitch.Get<string>(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.True(tokensBreakdown.IsVisible);

        UIClientCommandResult toTiming = await tabs.ComponentNamed("Speed and time").ClickAsync(TestContext.Current.CancellationToken);
        Assert.True(toTiming.Succeeded);
        Assert.Equal("timing", tabs.Get<string>(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.True(scopeSwitch.IsVisible);
        Assert.False(detailSwitch.IsVisible);
        Assert.False(tokensSummary.IsVisible);
        Assert.False(tokensBreakdown.IsVisible);
        Assert.True(timingSummary.IsVisible);

        InvalidOperationException hiddenSwitch = await Assert.ThrowsAsync<InvalidOperationException>(
            () => detailSwitch.Row("compact").ChooseAsync(TestContext.Current.CancellationToken)
        );
        Assert.Contains("not shown", hiddenSwitch.Message, StringComparison.Ordinal);

        UIClientCommandResult switchedScope = await scopeSwitch.Row("turn").ChooseAsync(TestContext.Current.CancellationToken);
        Assert.True(switchedScope.Succeeded);
        Assert.Equal("turn", scopeSwitch.Get<string>(ISelectedKeyComponent.SelectedKeyProperty));

        UIClientCommandResult backToTokens = await tabs.SetAsync(ISelectedKeyComponent.SelectedKeyProperty, "tokens", TestContext.Current.CancellationToken);
        Assert.True(backToTokens.Succeeded);
        Assert.True(detailSwitch.IsVisible);
        Assert.Equal("detailed", detailSwitch.Get<string>(ISelectedKeyComponent.SelectedKeyProperty));
        Assert.True(tokensSummary.IsVisible);
        Assert.True(tokensBreakdown.IsVisible);
        Assert.False(timingSummary.IsVisible);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            configureServices: static services => _ = services.AddTransient<UITestTabsActionsController>(),
            configureApplication: static application => _ = application.Route<UITestTabsActionsView, UITestTabsActionsController>(Route)
        );
}

internal sealed partial class UITestTabsActionsController : UIControllerBase
{
    [RecursiveMember]
    public partial string DetailMode { get; set; } = "compact";
}

internal sealed class UITestTabsActionsView : UIViewBase, IUIViewDefinition
{
    private const string TokensTab = "tokens";
    private const string TimingTab = "timing";

    public static string ViewKey => "test.tabs-actions-page";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new TabsComponent("statistics-tabs")
                .AddTab(TokensTab, "Context and tokens", new StackPanelComponent()
                    .AddChild(new TextComponent("tokens-summary").SetTitle("14 280 tokens"))
                    .AddChild(new TextComponent("tokens-breakdown")
                        .SetTitle("System 1 840 · History 11 920 · Output 520")
                        .Interact("detail-switch", ISelectedKeyComponent.SelectedKeyProperty, IVisualComponent.VisibilityProperty, UIComparisonOperator.Equal, "detailed", UIVisibility.Visible, UIVisibility.Collapsed)
                    )
                )
                .AddTab(TimingTab, "Speed and time", new TextComponent("timing-summary").SetTitle("84.6 tok/s"))
                .AddTabAction(TokensTab, new ButtonGroupComponent("detail-switch")
                    .SetSize(UISize.Small)
                    .BindSelectedKey(nameof(UITestTabsActionsController.DetailMode), mode: UIBindingMode.TwoWay)
                    .SetItems(
                    [
                        new ButtonItem { Id = "compact", Title = "Compact" },
                        new ButtonItem { Id = "detailed", Title = "Detailed" }
                    ])
                )
                .AddAction(new ButtonGroupComponent("scope-switch")
                    .SetSize(UISize.Small)
                    .SetSelectedKey("overview")
                    .SetItems(
                    [
                        new ButtonItem { Id = "overview", Title = "Overview" },
                        new ButtonItem { Id = "turn", Title = "Per turn" }
                    ])
                )
            );
}
