using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A button of the page's own that opens a side's drawer (<c>OpensDrawer</c>) wears the shell's button's marks, and the shell then
/// draws none for that side, so a header collapsed on a phone leaves no band; a side's drawer is named by the buttons opening it.
/// </summary>
public sealed class DrawerOpenerRenderTests
{
    private const string ShellToggleClass = "ui-shell__drawer-toggle";

    [Fact]
    public async Task APageOpenerTakesTheShellButtonsPlace()
    {
        var html = await RenderedView.RenderAsync<OpenerView>();
        var button = Tag(html, "data-ui-name=\"menu\"");

        Assert.DoesNotContain(ShellToggleClass, html, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.DrawerToggle}=\"left-side\"", button, StringComparison.Ordinal);
        Assert.Contains("aria-expanded=\"false\"", button, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"ui-left-side\"", button, StringComparison.Ordinal);
        Assert.Contains("id=\"ui-left-side\"", Tag(html, $"{WebAttributes.Region}=\"left-side\""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheOtherSideKeepsTheShellsButton()
    {
        var html = await RenderedView.RenderAsync<OpenerAndRightView>();
        var shellToggle = Tag(html, $"class=\"{ShellToggleClass}\"");

        Assert.Contains($"{WebAttributes.DrawerToggle}=\"right-side\"", shellToggle, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"ui-right-side\"", shellToggle, StringComparison.Ordinal);
        Assert.Equal(html.IndexOf(ShellToggleClass, StringComparison.Ordinal), html.LastIndexOf(ShellToggleClass, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CloseButtonInsideUIPageDrawerOrDialogDoesNotSuppressShellToggle()
    {
        var html = await RenderedView.RenderAsync<PresetDrawerAndDialogView>();
        var shellToggle = Tag(html, $"class=\"{ShellToggleClass}\"");

        Assert.Contains($"{WebAttributes.DrawerToggle}=\"left-side\"", shellToggle, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"ui-left-side\"", shellToggle, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnOpenerWithoutDrawersOrItsSideIsAPlainButton()
    {
        Assert.DoesNotContain(WebAttributes.DrawerToggle, Tag(await RenderedView.RenderAsync<FixedOpenerView>(), "data-ui-name=\"menu\""), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.DrawerToggle, Tag(await RenderedView.RenderAsync<SidelessOpenerView>(), "data-ui-name=\"menu\""), StringComparison.Ordinal);
    }

    [Fact]
    public void ADrawerIsALeftOrARightSide()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonComponent().SetOpensDrawer(UISide.Top));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ButtonComponent().SetPinsDrawer(UISide.Bottom));
    }

    [Fact]
    public async Task APagesOwnPinNamesItsSideAndIsAnUnpressedToggle()
    {
        var pin = Tag(await RenderedView.RenderAsync<PinView>(), "data-ui-name=\"pin\"");

        Assert.Contains($"{WebAttributes.DrawerPin}=\"left-side\"", pin, StringComparison.Ordinal);
        Assert.Contains("aria-pressed=\"false\"", pin, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.Pressed}\"", pin, StringComparison.Ordinal);
        Assert.Contains("aria-controls=\"ui-left-side\"", pin, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.DrawerPin, Tag(await RenderedView.RenderAsync<FixedPinView>(), "data-ui-name=\"pin\""), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASidebarMenuOffersItsSidesPinAtTheEndOfItsTopRow()
    {
        var html = await RenderedView.RenderAsync<MenuPinView>();
        var pin = Tag(html, "class=\"ui-collapsible__pin\"");
        var bar = html.IndexOf("ui-collapsible__bar\"", StringComparison.Ordinal);

        Assert.Contains($"{WebAttributes.DrawerPin}=\"right-side\"", pin, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Pin the side panel\"", pin, StringComparison.Ordinal);
        Assert.True(bar >= 0 && bar < html.IndexOf("ui-collapsible__toggle", bar, StringComparison.Ordinal), "the switch stands in the top row");
        Assert.True(html.IndexOf("ui-collapsible__toggle", bar, StringComparison.Ordinal) < html.IndexOf("ui-collapsible__pin", bar, StringComparison.Ordinal), "the pin ends the row");
        Assert.DoesNotContain("ui-collapsible__pin", await RenderedView.RenderAsync<OpenerView>(), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the element carrying <paramref name="marker"/>.</summary>
    private static string Tag(string html, string marker)
    {
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No element with {marker}.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);

        return html[start..(html.IndexOf('>', at, StringComparison.Ordinal) + 1)];
    }

    private static ButtonComponent Opener()
        => new ButtonComponent("menu")
            .SetTooltip("Menu")
            .SetOpensDrawer(UISide.Left);

    internal sealed class PinView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-pin";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent().AddChild(new ButtonComponent("pin").SetTooltip("Pin").SetPinsDrawer(UISide.Left));
    }

    internal sealed class FixedPinView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-pin-fixed";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Never };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent().AddChild(new ButtonComponent("pin").SetTooltip("Pin").SetPinsDrawer(UISide.Left));
    }

    internal sealed class MenuPinView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-menu-pin";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.BelowXl };

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateRightSide()
            => new MenuComponent("chats").SetSide(UISide.Right).SetShowCollapseToggle(true).SetDrawerPin(true);
    }

    internal sealed class OpenerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-opener";

        protected override IVisualComponent CreateHeader()
            => new ContainerComponent().AddChild(Opener());

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Side");
    }

    internal sealed class OpenerAndRightView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-opener-right";

        protected override IVisualComponent CreateHeader()
            => new ContainerComponent().AddChild(Opener());

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Side");

        protected override IVisualComponent CreateRightSide()
            => new TextComponent().SetTitle("Details");
    }

    internal sealed class FixedOpenerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-opener-fixed";

        public override UIViewOptions Options { get; } = new() { SideDrawers = UISideDrawers.Never };

        protected override IVisualComponent CreateContent()
            => new ContainerComponent().AddChild(Opener());

        protected override IVisualComponent CreateLeftSide()
            => new TextComponent().SetTitle("Side");
    }

    internal sealed class SidelessOpenerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-opener-sideless";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent().AddChild(Opener());
    }

    internal sealed class PresetDrawerAndDialogView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.drawer-preset-and-dialog";

        protected override IVisualComponent CreateHeader()
            => new TextComponent().SetTitle("Dashboard");

        protected override IVisualComponent CreateLeftSide()
            => new ContainerComponent().AddChild(new ButtonComponent("close").SetTooltip("Close").SetOpensDrawer(UISide.Left));

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("Content");

        protected override IReadOnlyList<UIDialog> CreateDialogs()
            => [new UIDialog { Key = "dlg", Content = Opener() }];
    }
}
