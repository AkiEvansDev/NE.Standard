using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// The shell's regions are landmarks — the header the banner, the content the main region, the footer the content information, a side
/// the page's navigation where it holds a menu alone and complementary otherwise, unless the view says — and they are the way past a
/// side, with nothing standing before them; the regions stand in the order the page reads in.
/// </summary>
public sealed class ShellLandmarksRenderTests
{
    private static readonly string[] ReadingOrder = ["header", "left-side", "content", "right-side", "footer"];

    [Fact]
    public async Task EveryRegionIsALandmark()
    {
        var html = await RenderedView.RenderAsync<FullView>();

        Assert.Contains("role=\"banner\"", RegionTag(html, "header"), StringComparison.Ordinal);
        Assert.Contains("role=\"main\"", RegionTag(html, "content"), StringComparison.Ordinal);
        Assert.Contains("role=\"contentinfo\"", RegionTag(html, "footer"), StringComparison.Ordinal);
        Assert.Contains("role=\"navigation\"", RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.Contains("role=\"complementary\"", RegionTag(html, "right-side"), StringComparison.Ordinal);
    }

    /// <summary>The regions stand in the order the page reads in, so a screen reader and Tab reach the content before the right side and the footer.</summary>
    [Fact]
    public async Task TheRegionsStandInReadingOrder()
    {
        var html = await RenderedView.RenderAsync<FullView>();
        var at = ReadingOrder.Select(key => html.IndexOf($"{WebAttributes.Region}=\"{key}\"", StringComparison.Ordinal)).ToArray();

        Assert.DoesNotContain(-1, at);
        Assert.Equal([.. at.Order()], at);
    }

    [Fact]
    public async Task AMenuInPlainBoxesIsTheNavigation()
        => Assert.Contains("role=\"navigation\"", RegionTag(await RenderedView.RenderAsync<WrappedMenuView>(), "left-side"), StringComparison.Ordinal);

    [Fact]
    public async Task AMenuBesideSomethingElseIsComplementary()
        => Assert.Contains("role=\"complementary\"", RegionTag(await RenderedView.RenderAsync<MenuAndMoreView>(), "left-side"), StringComparison.Ordinal);

    [Fact]
    public async Task TheViewSaysWhatItsSidesAre()
    {
        var html = await RenderedView.RenderAsync<OverriddenView>();

        Assert.Contains("role=\"complementary\"", RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.Contains("role=\"navigation\"", RegionTag(html, "right-side"), StringComparison.Ordinal);
    }

    /// <summary>A side is named by its menu's root, which carries the menu's name, else as the left or the right panel.</summary>
    [Fact]
    public async Task ASideIsNamedByItsMenusNameElseAsTheLeftOrTheRightPanel()
    {
        var html = await RenderedView.RenderAsync<NamedMenuView>();
        var side = RegionTag(html, "left-side");
        var menu = RenderedView.TagWith(html, $"id=\"{LabelledBy(side)}\"");

        Assert.Contains("ui-menu", menu, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Mailboxes\"", menu, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=", side, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Right panel\"", RegionTag(html, "right-side"), StringComparison.Ordinal);
    }

    /// <summary>
    /// A menu's bound name names its side by the same reference, so a push, which renames the menu's root, renames the side with it;
    /// the panel's word stays under the reference for while the name is empty.
    /// </summary>
    [Fact]
    public async Task APushedMenuNameRenamesItsSide()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundNameMenuView>(new NamedRenderValues(new Dictionary<string, object?> { [IAccessibleNameComponent.AccessibleNameProperty.Name] = "Folders" }));
        var side = RegionTag(html, "left-side");
        var menu = RenderedView.TagWith(html, $"id=\"{LabelledBy(side)}\"");
        WebDomOperation push = metadata.PropertyDefinitions
            .Single(definition => definition.ComponentTypeKey == MenuComponent.ComponentTypeKey && definition.PropertyName == IAccessibleNameComponent.AccessibleNameProperty.Name)
            .Operations.Single();

        Assert.Contains("aria-label=\"Folders\"", menu, StringComparison.Ordinal);
        Assert.Equal("aria-label", push.Name);
        Assert.Null(push.Target);
        Assert.Contains("aria-label=\"Left panel\"", side, StringComparison.Ordinal);
    }

    /// <summary>Two sides with no name of their own are still two landmarks a reader tells apart.</summary>
    [Fact]
    public async Task TwoUnnamedSidesAreNamedApart()
    {
        var html = await RenderedView.RenderAsync<FullView>();

        Assert.Contains("aria-label=\"Left panel\"", RegionTag(html, "left-side"), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Right panel\"", RegionTag(html, "right-side"), StringComparison.Ordinal);
    }

    /// <summary>The landmarks are the way past a side, and the side's menu is one stop: nothing stands before the regions.</summary>
    [Fact]
    public async Task APageWithALeftSideOpensWithItsRegions()
    {
        var html = await RenderedView.RenderAsync<FullView>();

        Assert.DoesNotContain("<a ", html[..html.IndexOf("<section", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"ui-content\"", html, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the region named <paramref name="key"/>.</summary>
    private static string RegionTag(string html, string key)
    {
        var at = html.IndexOf($"{WebAttributes.Region}=\"{key}\"", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No region {key}.");

        var start = html.LastIndexOf("<section", at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    /// <summary>The id a side's <c>aria-labelledby</c> names.</summary>
    private static string LabelledBy(string tag)
    {
        const string Attribute = "aria-labelledby=\"";
        var at = tag.IndexOf(Attribute, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No aria-labelledby on {tag}.");

        at += Attribute.Length;

        return tag[at..tag.IndexOf('"', at, StringComparison.Ordinal)];
    }

    private static MenuComponent Menu()
        => new MenuComponent().AddItems([new MenuItem { Id = "inbox", Title = "Inbox" }]);

    internal sealed class FullView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-full";

        protected override IVisualComponent? CreateHeader()
            => new TextComponent().SetTitle("Header");

        protected override IVisualComponent? CreateFooter()
            => new TextComponent().SetTitle("Footer");

        protected override IVisualComponent? CreateLeftSide()
            => Menu();

        protected override IVisualComponent? CreateRightSide()
            => new TextComponent().SetTitle("Details");

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }

    internal sealed class NamedMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-named";

        protected override IVisualComponent? CreateLeftSide()
            => Menu().SetAccessibleName("Mailboxes");

        protected override IVisualComponent? CreateRightSide()
            => new TextComponent().SetTitle("Details");

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }

    internal sealed class BoundNameMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-bound-name";

        protected override IVisualComponent? CreateLeftSide()
            => Menu().Bind(IAccessibleNameComponent.AccessibleNameProperty, nameof(RenderedViewController.Text));

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }

    internal sealed class WrappedMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-wrapped";

        protected override IVisualComponent? CreateLeftSide()
            => new ContainerComponent().SetPadding(UIThickness.Uniform(16)).AddChild(Menu());

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }

    internal sealed class MenuAndMoreView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-menu-and-more";

        protected override IVisualComponent? CreateLeftSide()
            => new StackPanelComponent()
                .AddChild(Menu())
                .AddChild(new TextComponent().SetTitle("Signed in as Robin"));

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }

    internal sealed class OverriddenView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.landmarks-overridden";

        public override UIViewOptions Options { get; } = new() { LeftSideLandmark = UISideLandmark.Complementary, RightSideLandmark = UISideLandmark.Navigation };

        protected override IVisualComponent? CreateLeftSide()
            => Menu();

        protected override IVisualComponent? CreateRightSide()
            => new TextComponent().SetTitle("Links");

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");
    }
}
