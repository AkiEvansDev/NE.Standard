using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Renderers.Actions;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A menu button with <c>ShowChevron</c> off is marked so its end part is not drawn — a "⋮" that says it opens a menu by its icon
/// alone; one that keeps it, and a split button whatever it says, is not.
/// </summary>
public sealed partial class SplitButtonChevronRenderTests
{
    [Fact]
    public async Task OnlyAMenuButtonWithItsChevronOffIsMarked()
    {
        var html = await RenderedView.RenderAsync<ChevronsView>();
        var more = RenderedView.FirstTag(RenderedView.From(html, "ui-split-button"));
        var rest = html[(html.IndexOf(more, StringComparison.Ordinal) + more.Length)..];
        var replies = RenderedView.FirstTag(RenderedView.From(rest, "ui-split-button"));
        var run = RenderedView.FirstTag(RenderedView.From(rest[(rest.IndexOf(replies, StringComparison.Ordinal) + replies.Length)..], "ui-split-button"));

        Assert.Contains(SplitButtonComponentRenderer.NoChevronClassName, more, StringComparison.Ordinal);
        Assert.DoesNotContain(SplitButtonComponentRenderer.NoChevronClassName, replies, StringComparison.Ordinal);
        Assert.DoesNotContain(SplitButtonComponentRenderer.NoChevronClassName, run, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MenuButtonFallbackWordDoesNotOverrideTooltipOrBoundTitleAndStaticRowMenusHaveNoDuplicateIds()
    {
        var html = await RenderedView.RenderAsync<MenuButtonLabelsAndStaticRowMenuView>();

        var untitled = RenderedView.NamedTag(html, "untitled-menu-btn");
        var tooltipped = RenderedView.NamedTag(html, "tooltip-menu-btn");
        var boundTitle = RenderedView.NamedTag(html, "bound-menu-btn");

        var untitledSection = html[html.IndexOf(untitled, StringComparison.Ordinal)..];
        var untitledMain = RenderedView.FirstTag(RenderedView.From(untitledSection, SplitButtonComponentRenderer.MainClassName));
        Assert.Contains(UIStrings.SplitButtonMore, untitledMain, StringComparison.Ordinal);

        var tooltipSection = html[html.IndexOf(tooltipped, StringComparison.Ordinal)..];
        var tooltipMain = RenderedView.FirstTag(RenderedView.From(tooltipSection, SplitButtonComponentRenderer.MainClassName));
        Assert.DoesNotContain(UIStrings.SplitButtonMore, tooltipMain, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Custom more\"", tooltipMain, StringComparison.Ordinal);

        var boundSection = html[html.IndexOf(boundTitle, StringComparison.Ordinal)..];
        var boundMain = RenderedView.FirstTag(RenderedView.From(boundSection, SplitButtonComponentRenderer.MainClassName));
        Assert.DoesNotContain(UIStrings.SplitButtonMore, boundMain, StringComparison.Ordinal);

        MatchCollection idMatches = HtmlIdRegex().Matches(html);
        HashSet<string> seenIds = [with(StringComparer.Ordinal)];
        foreach (Match match in idMatches)
        {
            var idValue = match.Groups[1].Value;
            Assert.True(seenIds.Add(idValue), $"Duplicate HTML id '{idValue}' rendered in SSR document.");
        }
    }

    [GeneratedRegex("(?:^|\\s)id=\"([^\"]+)\"")]
    private static partial Regex HtmlIdRegex();

    internal sealed class ChevronsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.split-button-chevrons";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SplitButtonComponent("more").SetMode(UISplitButtonMode.Menu).SetIcon("ne-more-vert").SetShowChevron(false).AddItem(new MenuItem { Id = "day", Title = "Go to a day" }))
                .AddChild(new SplitButtonComponent("replies").SetMode(UISplitButtonMode.Menu).SetIcon("ne-bolt").AddItem(new MenuItem { Id = "ok", Title = "On it" }))
                .AddChild(new SplitButtonComponent("run").SetTitle("Run").SetShowChevron(false).AddItem(new MenuItem { Id = "all", Title = "Run all" }));
    }

    internal sealed class MenuButtonLabelsAndStaticRowMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.split-button-labels-and-row-menus";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SplitButtonComponent("untitled-menu-btn")
                    .SetMode(UISplitButtonMode.Menu)
                    .SetIcon("ne-more-vert")
                    .AddItem(new MenuItem { Id = "a", Title = "Action A" })
                )
                .AddChild(new SplitButtonComponent("tooltip-menu-btn")
                    .SetMode(UISplitButtonMode.Menu)
                    .SetIcon("ne-more-vert")
                    .SetTooltip("Custom more")
                    .AddItem(new MenuItem { Id = "b", Title = "Action B" })
                )
                .AddChild(new SplitButtonComponent("bound-menu-btn")
                    .SetMode(UISplitButtonMode.Menu)
                    .BindTitle("DynamicMenuLabel")
                    .AddItem(new MenuItem { Id = "c", Title = "Action C" })
                )
                .AddChild(new ItemsViewComponent("static-menu-rows")
                    .AddItem(new TextItem { Id = "r1", Title = "Row 1" })
                    .AddItem(new TextItem { Id = "r2", Title = "Row 2" })
                    .SetTemplate(new MenuComponent("row-menu")
                        .SetAccessibleName("Row actions")
                        .AddItem(new MenuItem { Id = "open", Title = "Open" })
                    )
                );
    }
}
