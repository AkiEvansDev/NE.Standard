using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>The page is finished the moment it is parsed: what the engines would set on arrival is already in the markup.</summary>
public sealed class FirstPaintRenderTests
{
    [Fact]
    public async Task OnlyTheChosenTabsPageIsShown()
    {
        var html = await RenderedView.RenderAsync<PaintView>();
        var tabs = RenderedView.From(html, "ui-tabs");

        var first = RenderedView.TagWith(tabs, "data-ui-tab-page=\"a\"");
        var second = RenderedView.TagWith(tabs, "data-ui-tab-page=\"b\"");

        Assert.Contains("role=\"tabpanel\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain(" hidden", first, StringComparison.Ordinal);
        Assert.Contains(" hidden", second, StringComparison.Ordinal);
        Assert.Contains("<template data-ui-tab-template>", tabs, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AlwaysSideDrawersDeferClosedDrawerContentsIntoTemplates()
    {
        var html = await RenderedView.RenderAsync<AlwaysDrawerPaintView>();

        Assert.Contains("data-ui-region=\"left-side\"", html, StringComparison.Ordinal);
        Assert.Contains("<template data-ui-drawer-template>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheChosenTabsCaptionWearsItsSelection()
    {
        var html = await RenderedView.RenderAsync<PaintView>();
        var first = RenderedView.FirstTag(RenderedView.From(html, "ui-tab-caption"));

        Assert.Contains("ui-tab-caption--selected", first, StringComparison.Ordinal);
        Assert.Contains("aria-selected=\"true\"", first, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATabsViewShowsItsFirstTabWhenNoneIsChosen()
    {
        var html = await RenderedView.RenderAsync<PaintView>();
        var view = RenderedView.From(html, "ui-tabs-view");
        var first = view.IndexOf("class=\"ui-tab-item__page\" role=\"tabpanel\">", StringComparison.Ordinal);
        var second = view.IndexOf("class=\"ui-tab-item__page\" role=\"tabpanel\" hidden>", StringComparison.Ordinal);

        Assert.True(first >= 0 && second > first, "The first tab's page is not the one shown.");
        _ = Assert.Single(view.Split("role=\"tabpanel\" hidden>")[1..]);
        Assert.Contains("ui-tab-item--selected", view, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnImageInputPaintsItsPicture()
    {
        var html = await RenderedView.RenderAsync<PaintView>();

        Assert.Contains("src=\"/img/avatar.png\"", RenderedView.FirstTag(RenderedView.From(html, "ui-image-input__picture")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundRadioGroupArrivesWithItsChoiceChecked()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Value"] = "b" });

        var html = await RenderedView.RenderAsync<PaintView>(values);
        var group = RenderedView.From(html, "ui-radio-group");

        Assert.Contains("value=\"b\" checked", group, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"a\" checked", group, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextAreaKeepsTheLineBreakItsValueStartsWith()
    {
        var html = await RenderedView.RenderAsync<PaintView>();

        Assert.Contains(">\n\nsecond line</textarea>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnImageLoadsLazilyAndDecodesOffTheFrame()
    {
        var html = await RenderedView.RenderAsync<PaintView>();
        var image = RenderedView.FirstTag(RenderedView.From(html, "ui-image__picture"));

        Assert.Contains("loading=\"lazy\"", image, StringComparison.Ordinal);
        Assert.Contains("decoding=\"async\"", image, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ANumberThatTrimsItsZerosPaintsThemTrimmed()
    {
        var html = await RenderedView.RenderAsync<PaintView>();
        var fields = RenderedView.From(html, "ui-number-input__field");

        Assert.Contains("value=\"1.5\"", fields, StringComparison.Ordinal);
        Assert.Contains("value=\"2.500\"", fields, StringComparison.Ordinal);
    }

    internal sealed class PaintView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.first-paint";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TabsComponent().AddTab("a", "A", new TextComponent().SetTitle("Page A")).AddTab("b", "B", new TextComponent().SetTitle("Page B")))
                .AddChild(new TabsViewComponent().SetItems([new TabItem { Id = "t1", Title = "T1" }, new TabItem { Id = "t2", Title = "T2" }]))
                .AddChild(new ImageInputComponent().SetValue("/img/avatar.png"))
                .AddChild(new RadioGroupComponent().BindValue(nameof(RenderedViewController.Key)).SetOptions(new List<OptionItem> { new() { Id = "a", Title = "A" }, new() { Id = "b", Title = "B" } }))
                .AddChild(new TextAreaComponent().SetValue("\nsecond line"))
                .AddChild(new ImageComponent().SetSource("/img/photo.png"))
                .AddChild(new NumberInputComponent().SetValue(1.500m).SetTrimTrailingZeros())
                .AddChild(new NumberInputComponent().SetValue(2.500m));
    }

    internal sealed class AlwaysDrawerPaintView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.always-drawer-paint";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Always };

        protected override IVisualComponent? CreateLeftSide()
            => new StackPanelComponent("chats-drawer").AddChild(new TextComponent().SetTitle("Chats"));

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Main");
    }
}
