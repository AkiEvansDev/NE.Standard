using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Data;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Items;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A pager is a named navigation landmark aimed at its host by the id the page finds the host by, with the four ends named and hinted,
/// a place for the numbers and the line the page draws, its look, and the page sizes where the author offered them; a host that pages
/// says so on its items host, which the window engine reads.
/// </summary>
public sealed partial class PagerRenderTests
{
    [Fact]
    public async Task APagerIsANamedNavigationAimedAtItsHostByItsCompiledId()
    {
        var html = await RenderedView.RenderAsync<PagedView, PagedController>();
        var pager = RenderedView.FirstTag(RenderedView.From(html, "ui-pager"));
        var host = IdRegex().Match(RenderedView.FirstTag(html[html.LastIndexOf('<', html.IndexOf("data-ui-name=\"results\"", StringComparison.Ordinal), StringComparison.Ordinal)..])).Groups["id"].Value;

        Assert.StartsWith("<nav ", pager, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Pages\"", pager, StringComparison.Ordinal);
        Assert.Contains($"data-ui-pager-target=\"{host}\"", pager, StringComparison.Ordinal);
        Assert.Contains("data-ui-pager-mode=\"Full\"", pager, StringComparison.Ordinal);
        Assert.Contains("data-ui-number-culture=", pager, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEndsAreNamedAndHintedAndThePageDrawsTheNumbersAndTheLine()
    {
        var pager = RenderedView.From(await RenderedView.RenderAsync<PagedView, PagedController>(), "ui-pager");

        foreach ((var page, var name) in new[] { ("first", "First page"), ("previous", "Previous page"), ("next", "Next page"), ("last", "Last page") })
        {
            var button = RenderedView.FirstTag(pager[pager.LastIndexOf('<', pager.IndexOf($"data-ui-pager-page=\"{page}\"", StringComparison.Ordinal), StringComparison.Ordinal)..]);

            Assert.StartsWith("<button ", button, StringComparison.Ordinal);
            Assert.Contains($"aria-label=\"{name}\"", button, StringComparison.Ordinal);
            Assert.Contains($"data-ui-tooltip=\"{name}\"", button, StringComparison.Ordinal);
        }

        Assert.Contains("<span class=\"ui-pager__pages\"></span>", pager, StringComparison.Ordinal);
        Assert.Contains("<span class=\"ui-pager__range\" aria-live=\"polite\"></span>", pager, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-pager__size", pager, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheSizesOfferedAreAMenuOfOneChoiceEach()
    {
        var pager = RenderedView.From(await RenderedView.RenderAsync<SizedView, PagedController>(), "ui-pager");

        Assert.Contains("data-ui-pager-mode=\"Compact\"", RenderedView.FirstTag(pager), StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"menu\"", pager, StringComparison.Ordinal);
        Assert.Contains("role=\"menu\"", pager, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Rows per page\"", pager, StringComparison.Ordinal);
        Assert.Equal(3, ChoiceRegex().Count(pager));
        Assert.Matches("role=\"menuitemradio\"[^>]*data-ui-pager-size=\"50\"", pager);
    }

    [Fact]
    public async Task AHostThatPagesSaysSoOnItsItemsHost()
    {
        var html = await RenderedView.RenderAsync<PagedView, PagedController>();
        var host = RenderedView.FirstTag(html[html.LastIndexOf('<', html.IndexOf("data-ui-items-host", StringComparison.Ordinal), StringComparison.Ordinal)..]);

        Assert.Contains("data-ui-window-paged", host, StringComparison.Ordinal);
        Assert.Contains("data-ui-window-size=\"20\"", host, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AWindowedHostThatScrollsIsNoPage()
    {
        var html = await RenderedView.RenderAsync<ScrollingView, PagedController>();

        Assert.DoesNotContain("data-ui-window-paged", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("data-ui-id=\"(?<id>[0-9]+)\"")]
    private static partial Regex IdRegex();

    [GeneratedRegex("class=\"ui-pager__size-choice\"")]
    private static partial Regex ChoiceRegex();

    internal sealed partial class ResultRow(string id) : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public string Id { get; } = id;
    }

    internal sealed class ResultSource : UIItemSourceBase<ResultRow>
    {
        protected override Task<UIItemWindow<ResultRow>> GetWindowAsync(UIItemWindowRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new UIItemWindow<ResultRow>([]));
    }

    internal sealed partial class PagedController : UIControllerBase
    {
        [RecursiveMember(false)]
        public ResultSource Results { get; } = new();
    }

    private static ItemsViewComponent Results(bool paged)
        => new ItemsViewComponent("results")
            .BindSource(nameof(PagedController.Results))
            .SetWindowSize(20)
            .SetPaging(paged)
            .SetTemplate(new TextComponent().BindTitle(nameof(ResultRow.Id), UIBindingScope.Relative));

    private sealed class PagedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pager";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(Results(paged: true))
                .AddChild(new PagerComponent().SetTarget("results"));
    }

    private sealed class SizedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pager-sized";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(Results(paged: true))
                .AddChild(new PagerComponent().SetTarget("results").SetMode(UIPagerMode.Compact).SetPageSizes([10, 20, 50]));
    }

    private sealed class ScrollingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.pager-scrolling";

        protected override IVisualComponent CreateContent()
            => Results(paged: false);
    }
}
