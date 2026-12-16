using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Actions at a tab strip's end stand after the strip in a band of their own, the strip still the tablist; a tab's own are a group
/// hidden as its page is until it is in front, the strip's own after them; a strip with none is drawn as it always was.
/// </summary>
public sealed class TabsActionsRenderTests
{
    [Fact]
    public async Task AStripWithNoActionsIsItsOwnBand()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.DoesNotContain("ui-tabs__band", Tabs(html, "plain"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ActionsStandAfterTheStripATabsOwnFirstHiddenUntilItIsInFront()
    {
        var tabs = Tabs(await RenderedView.RenderAsync<ActionsView>(), "acted");
        var strip = tabs.IndexOf("role=\"tablist\"", StringComparison.Ordinal);
        var group = tabs.IndexOf("data-ui-tab-actions=\"b\" hidden", StringComparison.Ordinal);
        var own = tabs.IndexOf("data-ui-name=\"share\"", StringComparison.Ordinal);
        var shared = tabs.IndexOf("data-ui-name=\"settings\"", StringComparison.Ordinal);

        Assert.Contains("ui-tabs__band", tabs, StringComparison.Ordinal);
        Assert.True(strip >= 0 && group > strip && own > group && shared > own, tabs);
    }

    [Fact]
    public void AnActionNamesATabAlreadyAddedAndAFlyoutOpensFromAButton()
    {
        TabsComponent tabs = new TabsComponent().AddTab("a", "A", new TextComponent());
        IVisualComponent unanchored = new FlyoutComponent();

        _ = Assert.Throws<InvalidOperationException>(() => tabs.AddTabAction("b", new ButtonComponent()));
        _ = Assert.Throws<ArgumentException>(() => tabs.AddAction(new FlyoutComponent()));
        _ = Assert.Throws<ArgumentException>(() => tabs.AddAction(unanchored));
        _ = Assert.Throws<ArgumentException>(() => tabs.AddTabAction("a", unanchored));
        _ = tabs.AddAction(new FlyoutComponent().SetAnchor(new ButtonComponent()));
    }

    [Fact]
    public async Task SegmentedButtonGroupStandsInTabActionsAndHidesActionsContainerWhenInitialTabHasNone()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var activeWithSwitch = Tabs(html, "stats-tokens");
        var strip = activeWithSwitch.IndexOf("role=\"tablist\"", StringComparison.Ordinal);
        var group = activeWithSwitch.IndexOf("data-ui-tab-actions=\"tokens\"", StringComparison.Ordinal);
        var switcher = activeWithSwitch.IndexOf("data-ui-name=\"detail-switch\"", StringComparison.Ordinal);

        Assert.Contains("ui-tabs__band", activeWithSwitch, StringComparison.Ordinal);
        Assert.Contains("ui-button-group--small", activeWithSwitch, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"ui-tabs__actions\" hidden", activeWithSwitch, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-tab-actions=\"tokens\" hidden", activeWithSwitch, StringComparison.Ordinal);
        Assert.True(strip >= 0 && group > strip && switcher > group, activeWithSwitch);

        var inactiveSwitch = Tabs(html, "stats-timing");
        Assert.Contains("class=\"ui-tabs__actions\" hidden", inactiveSwitch, StringComparison.Ordinal);
        Assert.Contains("data-ui-tab-actions=\"tokens\" hidden", inactiveSwitch, StringComparison.Ordinal);
    }

    /// <summary>The markup of the tabs named <paramref name="name"/>, up to the next tabs or the end.</summary>
    private static string Tabs(string html, string name)
    {
        var at = html.IndexOf($"data-ui-name=\"{name}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No '{name}' in the render.");

        // The next tabs root: its class is ui-tabs itself, not one of its parts (ui-tabs__band).
        var next = Math.Min(Position(html.IndexOf("\"ui-tabs ", at, StringComparison.Ordinal)), Position(html.IndexOf("\"ui-tabs\"", at, StringComparison.Ordinal)));

        return html[at..Math.Min(next, html.Length)];
    }

    private static int Position(int index)
        => index < 0 ? int.MaxValue : index;

    internal sealed class ActionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tabs-actions";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TabsComponent("acted")
                    .AddTab("a", "A", new TextComponent().SetTitle("Page A"))
                    .AddTab("b", "B", new TextComponent().SetTitle("Page B"))
                    .AddAction(new ButtonComponent("settings").SetTooltip("Settings"))
                    .AddTabAction("b", new ButtonComponent("share").SetTooltip("Send your set"))
                )
                .AddChild(new TabsComponent("stats-tokens")
                    .AddTab("tokens", "Context and tokens", new TextComponent().SetTitle("Tokens"))
                    .AddTab("timing", "Speed and time", new TextComponent().SetTitle("Timing"))
                    .AddTabAction("tokens", CreateDetailSwitch("detail-switch"))
                )
                .AddChild(new TabsComponent("stats-timing")
                    .SetSelectedKey("timing")
                    .AddTab("tokens", "Context and tokens", new TextComponent().SetTitle("Tokens"))
                    .AddTab("timing", "Speed and time", new TextComponent().SetTitle("Timing"))
                    .AddTabAction("tokens", CreateDetailSwitch("detail-switch-hidden"))
                )
                .AddChild(new TabsComponent("plain").AddTab("a", "A", new TextComponent().SetTitle("Page A")));

        private static ButtonGroupComponent CreateDetailSwitch(string id)
            => new ButtonGroupComponent(id)
                .SetSize(UISize.Small)
                .SetSelectedKey("compact")
                .SetItems(
                [
                    new ButtonItem { Id = "compact", Title = "Compact" },
                    new ButtonItem { Id = "detailed", Title = "Detailed" }
                ]);
    }
}
