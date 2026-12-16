using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Models;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A command bar carries its "…" after the commands, a named menu trigger and a tab stop of its own, for the client to show.</summary>
public sealed class CommandBarOverflowRenderTests
{
    [Fact]
    public async Task ACommandBarEndsInItsMoreButton()
    {
        var html = await RenderedView.RenderAsync<BarView>().ConfigureAwait(true);
        var host = html.IndexOf("ui-command-bar__host", StringComparison.Ordinal);
        var more = html.IndexOf("ui-command-bar__overflow", StringComparison.Ordinal);

        Assert.True(host >= 0 && more > host, "The '…' button should follow the commands' host.");

        var tag = html[html.LastIndexOf('<', more, StringComparison.Ordinal)..(html.IndexOf('>', more, StringComparison.Ordinal) + 1)];

        Assert.StartsWith("<button", tag, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"More commands\"", tag, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"menu\"", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", tag, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-tab-overflow", tag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnsetSpacingLeavesTheGapToTheStylesheet()
    {
        var html = await RenderedView.RenderAsync<BarView>().ConfigureAwait(true);
        var spaced = await RenderedView.RenderAsync<SpacedBarView>().ConfigureAwait(true);

        Assert.DoesNotContain("--ui-command-bar-spacing", RenderedView.FirstTag(RenderedView.From(html, "ui-command-bar")), StringComparison.Ordinal);
        Assert.Contains("--ui-command-bar-spacing: 2px", RenderedView.FirstTag(RenderedView.From(spaced, "ui-command-bar")), StringComparison.Ordinal);
    }

    internal sealed class BarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.command-bar-overflow";

        protected override IVisualComponent CreateContent()
            => new CommandBarComponent("bar").SetItems([new ButtonItem { Id = "promote", Title = "Promote" }, new ButtonItem { Id = "logs", Title = "Logs" }]);
    }

    internal sealed class SpacedBarView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.command-bar-spaced";

        protected override IVisualComponent CreateContent()
            => new CommandBarComponent("bar").SetSpacing(2).SetItems([new ButtonItem { Id = "promote", Title = "Promote" }]);
    }
}
