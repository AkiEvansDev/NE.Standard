using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A picture drawn round: <c>IconShape</c> on a text's icon, a menu entry's from its item, a standalone icon's and a badge's, and an
/// image's <c>Shape</c>, each as its modifier class on the element that draws the picture — and nothing where no shape is given.
/// </summary>
public sealed class IconShapeRenderTests
{
    private const string Avatar = "/images/avatar.png";

    [Fact]
    public async Task ATextsRoundIconWearsTheCircle()
    {
        var html = await RenderedView.RenderAsync<ShapesView>();

        Assert.Contains("ui-icon--circle", ClassesOf(html, "data-ui-name=\"round\"", "ui-text__icon"), StringComparison.Ordinal);
        Assert.Contains("ui-icon--image", ClassesOf(html, "data-ui-name=\"round\"", "ui-text__icon"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon--circle", ClassesOf(html, "data-ui-name=\"square\"", "ui-text__icon"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEntryTemplateBindsTheShapeFromTheItem()
    {
        var html = await RenderedView.RenderAsync<ShapesView>();
        var bound = await RenderedView.RenderAsync<BoundShapesMenuView>();

        Assert.Contains("data-ui-bind-icon-shape=", RenderedView.From(bound, "ui-menu-item"), StringComparison.Ordinal);
        Assert.Contains("ui-icon--circle", ClassesOf(EntryOf(html, "Carol"), "<a ", "ui-text__icon"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-icon--circle", ClassesOf(EntryOf(html, "Dan"), "<a ", "ui-text__icon"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStandaloneIconAndABadgesIconWearTheCircle()
    {
        var html = await RenderedView.RenderAsync<ShapesView>();

        Assert.Contains("ui-icon--circle", ClassesOf(html, "data-ui-name=\"icon\"", "ui-icon"), StringComparison.Ordinal);
        Assert.Contains("ui-icon--circle", ClassesOf(html, "data-ui-name=\"chip\"", "ui-badge__icon"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARoundImageWearsTheCircleAndADefaultOneNothing()
    {
        var html = await RenderedView.RenderAsync<ShapesView>();

        Assert.Contains("ui-image--circle", ClassesOf(html, "data-ui-name=\"face\"", "ui-image"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-image--circle", ClassesOf(html, "data-ui-name=\"banner\"", "ui-image"), StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemStartsWithNoShape()
        => Assert.Null(new MenuItem().IconShape);

    /// <summary>The class list of the first element wearing <paramref name="className"/> from the tag holding <paramref name="marker"/> on.</summary>
    private static string ClassesOf(string html, string marker, string className)
    {
        var from = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(from >= 0, $"No {marker} in the render.");

        var at = html.IndexOf($"class=\"{className}", html.LastIndexOf('<', from, StringComparison.Ordinal), StringComparison.Ordinal);

        Assert.True(at >= 0, $"No {className} after {marker}.");

        var start = at + "class=\"".Length;

        return html[start..html.IndexOf('"', start, StringComparison.Ordinal)];
    }

    /// <summary>The rendered entry titled <paramref name="title"/>, from its opening tag to its closing one.</summary>
    private static string EntryOf(string html, string title)
    {
        var at = html.IndexOf($">{title}<", StringComparison.Ordinal);

        Assert.True(at >= 0, $"No entry titled {title}.");

        var start = html.LastIndexOf("<a ", at, StringComparison.Ordinal);

        return html[start..html.IndexOf("</a>", at, StringComparison.Ordinal)];
    }

    internal sealed class ShapesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-icon-shape";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("round").SetIcon(Avatar).SetIconShape(UIShape.Circle).SetTitle("Anna"))
                .AddChild(new TextComponent("square").SetIcon(Avatar).SetTitle("Logo"))
                .AddChild(new IconComponent("icon").SetIcon(Avatar).SetShape(UIShape.Circle))
                .AddChild(new BadgeComponent("chip").SetIcon(Avatar).SetIconShape(UIShape.Circle).SetTitle("Anna"))
                .AddChild(new ImageComponent("face").SetSource(Avatar).SetShape(UIShape.Circle))
                .AddChild(new ImageComponent("banner").SetSource(Avatar))
                .AddChild(new MenuComponent().AddItems(
                [
                    new MenuItem { Id = "carol", Title = "Carol", Icon = Avatar, IconShape = UIShape.Circle },
                    new MenuItem { Id = "dan", Title = "Dan", Icon = Avatar }
                ]));
    }

    internal sealed class BoundShapesMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-icon-shape-bound";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new MenuComponent().BindItems("Items"));
    }
}
