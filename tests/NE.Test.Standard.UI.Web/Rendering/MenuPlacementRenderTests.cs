using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Contents;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Where a split button's menu opens is said only where the author placed it elsewhere than its end, and a bound placement is patched
/// on every popup opener alike; a menu's host is marked while an entry of its own carries an icon, so the others keep the icon's room;
/// a paragraph that is a field's note says so.
/// </summary>
public sealed class MenuPlacementRenderTests
{
    [Fact]
    public async Task OnlyAPlacedSplitButtonSaysWhereItsMenuOpens()
    {
        var html = await RenderedView.RenderAsync<MarksView>();
        var placed = RenderedView.FirstTag(RenderedView.From(html, "ui-split-button"));
        var rest = html[(html.IndexOf(placed, StringComparison.Ordinal) + placed.Length)..];
        var plain = RenderedView.FirstTag(RenderedView.From(rest, "ui-split-button"));

        Assert.Contains($"{WebAttributes.SplitPlacement}=\"top-start\"", placed, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SplitPlacement, plain, StringComparison.Ordinal);
    }

    /// <summary>
    /// A select's list, a split button's menu and a flyout's content all open where <c>PopupPlacement</c> says, bound alike: each
    /// renders the binding and registers how a patch writes the place the client reads as it opens.
    /// </summary>
    [Theory]
    [InlineData("standard.input.select", WebAttributes.SelectPlacement, WebDomConverters.SelectPlacementAttribute)]
    [InlineData("standard.split-button", WebAttributes.SplitPlacement, WebDomConverters.SplitPlacementAttribute)]
    [InlineData("standard.flyout", null, WebDomConverters.FlyoutPlacementClass)]
    public async Task ABoundPopupPlacementIsPatchedWhereTheOpenerReadsIt(string typeKey, string? attribute, string converter)
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<BoundPlacementView, PlacementController>();
        WebDomOperation operation = Assert.Single(metadata.PropertyDefinitions.Single(definition => definition.ComponentTypeKey == typeKey && definition.PropertyName == IPopupPlacementComponent.PopupPlacementProperty.Name).Operations);

        Assert.Equal(attribute, operation.Name);
        Assert.Equal(converter, operation.Converter);
        Assert.Equal(3, html.Split(WebAttributes.BindingPrefix + "popup-placement", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public async Task AMenuHostIsMarkedOnlyWhileAnEntryCarriesAnIcon()
    {
        var html = await RenderedView.RenderAsync<MarksView>();

        Assert.Contains(WebAttributes.MenuIcons, HostOf(html, "Show usage"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.MenuIcons, HostOf(html, "Status"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldNoteIsMarked()
    {
        var html = await RenderedView.RenderAsync<MarksView>();

        Assert.Contains(ParagraphComponentRenderer.FieldNoteClassName, html, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the menu host an entry's title stands in: the last host opened before it.</summary>
    private static string HostOf(string html, string title)
    {
        var before = html[..html.IndexOf(title, StringComparison.Ordinal)];

        return RenderedView.FirstTag(before[before.LastIndexOf("<div class=\"ui-menu__host", StringComparison.Ordinal)..]);
    }

    internal sealed class MarksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.menu-placement-marks";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SplitButtonComponent("placed").SetMode(UISplitButtonMode.Menu).SetIcon("ne-bolt").SetPopupPlacement(UIPopupPlacement.TopStart).AddItem(new MenuItem { Id = "ok", Title = "On it" }))
                .AddChild(new SplitButtonComponent("default").SetTitle("Run").AddItem(new MenuItem { Id = "all", Title = "Run all" }))
                .AddChild(new MenuComponent("mixed").SetOrientation(UIOrientation.Vertical).AddItem(new MenuItem { Id = "a", Title = "Rename", Icon = "ne-edit" }).AddItem(new MenuItem { Id = "b", Title = "Show usage" }))
                .AddChild(new MenuComponent("plain").SetOrientation(UIOrientation.Vertical).AddItem(new MenuItem { Id = "c", Title = "Status" }))
                .AddChild(new ParagraphComponent().SetDescription("Eight characters or more.").SetFieldNote(true));
    }

    internal sealed class BoundPlacementView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.bound-popup-placement";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SelectComponent("bound-select").BindPopupPlacement(nameof(PlacementController.Placement)))
                .AddChild(new SplitButtonComponent("bound-split").SetTitle("Run").AddItem(new MenuItem { Id = "all", Title = "Run all" }).BindPopupPlacement(nameof(PlacementController.Placement)))
                .AddChild(new FlyoutComponent("bound-flyout").BindPopupPlacement(nameof(PlacementController.Placement)));
    }
}

/// <summary>A controller whose placement the bound popups open at; the render reads its values from the stub, never from here.</summary>
internal sealed partial class PlacementController : UIControllerBase
{
    [RecursiveMember]
    public partial UIPopupPlacement? Placement { get; set; }
}
