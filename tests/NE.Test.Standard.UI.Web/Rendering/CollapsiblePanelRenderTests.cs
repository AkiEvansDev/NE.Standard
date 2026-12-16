using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A collapsible panel drawn without its own switch says so on its root, so the stylesheet folds it to nothing without looking for
/// the switch inside it (no <c>:has()</c>); one with its switch carries no such mark.
/// </summary>
public sealed class CollapsiblePanelRenderTests
{
    private const string NoSwitchClass = "ui-collapsible--no-switch";

    [Fact]
    public async Task APanelWithNoSwitchOfItsOwnSaysSoOnItsRoot()
    {
        var root = Tag(await RenderedView.RenderAsync<SwitchlessView>(), "data-ui-name=\"details\"");

        Assert.Contains(NoSwitchClass, root, StringComparison.Ordinal);
        Assert.Contains("data-ui-collapsed", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task APanelWithItsSwitchCarriesNoMark()
    {
        var html = await RenderedView.RenderAsync<SwitchedView>();

        Assert.DoesNotContain(NoSwitchClass, Tag(html, "data-ui-name=\"details\""), StringComparison.Ordinal);
        Assert.Contains("ui-collapsible__toggle", html, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the element carrying <paramref name="marker"/>.</summary>
    private static string Tag(string html, string marker)
    {
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No element with {marker}.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    internal sealed class SwitchlessView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.collapsible-panel-switchless";

        protected override IVisualComponent CreateContent()
            => new CollapsiblePanelComponent("details")
                .SetShowCollapseToggle(false)
                .SetExpanded(false)
                .SetContent(new TextComponent().SetTitle("Plan"));
    }

    internal sealed class SwitchedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.collapsible-panel-switched";

        protected override IVisualComponent CreateContent()
            => new CollapsiblePanelComponent("details").SetContent(new TextComponent().SetTitle("Plan"));
    }
}
