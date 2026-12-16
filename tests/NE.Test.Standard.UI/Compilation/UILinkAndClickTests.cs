using System;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A surface, a card or a file tile with a click of its own — a command, an interaction on its click, an address — is clickable unless
/// its author set or bound <c>Clickable</c>. Whatever has an address is a link: a press of its own and a control inside it are refused,
/// its right-click menu aside — but a menu's entry and a trail's step take their host's item click beside it.
/// </summary>
public sealed class UILinkAndClickTests
{
    [Fact]
    public void AClickOfItsOwnMakesASurfaceOrATileClickable()
    {
        CompiledView view = UIViewCompiler.Compile(new ClicksView(), null);

        Assert.Equal(true, ClickableOf(view, "command"));
        Assert.Equal(true, ClickableOf(view, "interaction"));
        Assert.Equal(true, ClickableOf(view, "address"));
        Assert.Equal(true, ClickableOf(view, "tile"));
        Assert.Equal(false, ClickableOf(view, "plain"));
    }

    [Fact]
    public void ASetOrBoundClickableStaysTheGate()
    {
        CompiledView view = UIViewCompiler.Compile(new ClicksView(), null);

        Assert.Equal(false, ClickableOf(view, "refused"));
        Assert.True(view.State.TryGetValue(view.Graph.GetRequiredComponentId("bound"), IClickableComponent.ClickableProperty, out CompiledUIPropertyValue? bound));
        Assert.True(bound.IsBind);
    }

    [Fact]
    public void ALinkWithAClickCommandIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new SurfaceComponent("card").SetUrl("/servers/7").OnClick("Open")), null));

        Assert.Contains("race the navigation", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkedButtonThatIsAToggleOrADrawersButtonIsRefused()
    {
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ButtonComponent("pin").SetTitle("Pin").SetUrl("/pins").SetPressed(false)), null));
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ButtonComponent("menu").SetTitle("Menu").SetUrl("/menu").SetOpensDrawer(UISide.Left)), null));
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ButtonComponent("save").SetTitle("Save").SetUrl("/saved").OnSubmit("form", "Save")), null));
    }

    [Fact]
    public void ALinkedActionRowIsRefusedWhatALinkedButtonIs()
    {
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ActionComponent("billing").SetAction("Billing").SetUrl("/billing").OnClick("Open")), null));
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ActionComponent("pin").SetAction("Pin").SetUrl("/pins").SetPressed(false)), null));
        Assert.NotNull(UIViewCompiler.Compile(new LinkView(new ActionComponent("billing").SetAction("Billing").SetUrl("/billing")), null));
    }

    [Fact]
    public void ALinkHoldingAControlIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new CardComponent("card")
            .SetUrl("/servers/7")
            .SetContent(new StackPanelComponent()
                .AddChild(new TextComponent().SetTitle("Europe North"))
                .AddChild(new ButtonComponent("restart").SetTitle("Restart").OnClick("Restart"))
            )
        ), null));

        Assert.Contains("'restart'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkOfWordsAndARightClickMenuCompiles()
    {
        CompiledView view = UIViewCompiler.Compile(new LinkView(new SurfaceComponent("card")
            .SetUrl("/servers/7")
            .SetContent(new TextComponent().SetTitle("Europe North"))
            .SetContextMenu(new MenuComponent().AddItems([UIStandardAction.Open.ToMenuItem("open")]))
        ), null);

        Assert.NotNull(view);
    }

    [Fact]
    public void ALinksRightClickMenuHoldingAnInputIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new SurfaceComponent("card")
            .SetUrl("/servers/7")
            .SetContent(new TextComponent().SetTitle("Europe North"))
            .SetContextMenu(new StackPanelComponent()
                .AddChild(new MenuComponent().AddItems([UIStandardAction.Open.ToMenuItem("open")]))
                .AddChild(new SwitchComponent("notify").SetTitle("Notify"))
            )
        ), null));

        Assert.Contains("'notify'", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A host whose own parts are presses is a control, whatever its items' template says.</summary>
    [Theory]
    [InlineData("tabs")]
    [InlineData("steps")]
    [InlineData("pager")]
    [InlineData("theme")]
    [InlineData("language")]
    [InlineData("expander")]
    [InlineData("panel")]
    [InlineData("tree")]
    [InlineData("chosen")]
    [InlineData("bound-choice")]
    [InlineData("splitter")]
    public void ALinkHoldingAHostOfPressesIsRefused(string host)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new CardComponent("card").SetUrl("/notes/1").SetContent(HostOfPresses(host))), null));

        Assert.Contains($"'card' links to an address and holds '{host}'", exception.Message, StringComparison.Ordinal);
    }

    private static IVisualComponent HostOfPresses(string host)
        => host switch
        {
            "tabs" => new TabsViewComponent(host).AddItems([new TabItem { Id = "general", Title = "General" }]),
            "steps" => new StepsComponent(host).AddItems([new TextItem { Id = "plan", Title = "Plan" }]),
            "pager" => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("results").BindSource("Rows").SetPaging(true))
                .AddChild(new PagerComponent(host).SetTarget("results")),
            "theme" => new ThemeSwitcherComponent(host),
            "language" => new LanguageSwitcherComponent(host),
            "expander" => new ExpanderComponent(host).SetContent(new TextComponent().SetTitle("More")),
            "panel" => new CollapsiblePanelComponent(host).SetContent(new TextComponent().SetTitle("More")),
            "tree" => new TreeComponent(host),
            "chosen" => new ItemsViewComponent(host).SetSelectionMode(UISelectionMode.One),
            "bound-choice" => new TableComponent(host).BindSelectionMode("Mode"),
            "splitter" => new GridSplitterComponent(host),
            _ => throw new ArgumentOutOfRangeException(nameof(host), host, null)
        };

    /// <summary>The strips whose entries are buttons are refused through their entries' template.</summary>
    [Theory]
    [InlineData("bar")]
    [InlineData("group")]
    [InlineData("crumbs")]
    [InlineData("menu")]
    [InlineData("clicked")]
    [InlineData("pages")]
    [InlineData("details")]
    public void ALinkHoldingAStripOfButtonsIsRefused(string host)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new CardComponent("card").SetUrl("/notes/1").SetContent(StripOfButtons(host))), null));

        Assert.Contains("'card' links to an address and holds", exception.Message, StringComparison.Ordinal);
    }

    private static IVisualComponent StripOfButtons(string host)
        => host switch
        {
            "bar" => new CommandBarComponent(host).AddItems([UIStandardAction.Open.ToButtonItem("open", UIButtonVariant.Ghost)]),
            "group" => new ButtonGroupComponent(host).AddItems([UIStandardAction.Open.ToButtonItem("open", UIButtonVariant.Ghost)]),
            "crumbs" => new BreadcrumbsComponent(host).AddItems([new BreadcrumbItem { Id = "home", Title = "Home" }]),
            "menu" => new MenuComponent(host).AddItems([UIStandardAction.Open.ToMenuItem("open")]),
            "clicked" => new ItemsViewComponent(host).OnItemClick("Open"),
            "pages" => new TabsComponent(host).AddTab("general", "General", new TextComponent().SetTitle("General")),
            "details" => new KeyValueActionComponent(host),
            _ => throw new ArgumentOutOfRangeException(nameof(host), host, null)
        };

    [Fact]
    public void ALinkHoldingRowsOfWordsOrAFoldWithNoToggleCompiles()
    {
        CompiledView view = UIViewCompiler.Compile(new LinkView(new CardComponent("card")
            .SetUrl("/notes/1")
            .SetContent(new StackPanelComponent()
                .AddChild(new ItemsViewComponent("tags"))
                .AddChild(new CollapsiblePanelComponent("panel").SetShowCollapseToggle(false).SetContent(new TextComponent().SetTitle("More")))
            )
        ), null);

        Assert.NotNull(view);
    }

    [Fact]
    public void ARowsLinkWithTheHostsItemClickIsRefused()
    {
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new ButtonGroupComponent("group")
            .SetTemplate(new ButtonComponent("row").BindUrl("Url", UIBindingScope.Relative))
            .OnItemClick("Open")
        ), null));
    }

    [Fact]
    public void AFileTileWithAnAddressIsALinkAndRefusedAClickCommand()
    {
        CompiledView view = UIViewCompiler.Compile(new LinkView(new FileTileComponent("tile").SetFileName("report.pdf").SetUrl("/files/report.pdf")), null);

        Assert.Equal(true, ClickableOf(view, "tile"));
        _ = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new FileTileComponent("tile").SetFileName("report.pdf").SetUrl("/files/report.pdf").OnClick("Download")), null));
    }

    [Fact]
    public void AMenusEntriesAndATrailsStepsTakeAnAddressBesideTheHostsItemClick()
    {
        CompiledView view = UIViewCompiler.Compile(new LinkView(new StackPanelComponent()
            .AddChild(new MenuComponent("menu").AddItems([new MenuItem { Id = "home", Title = "Home", Url = "/" }, new MenuItem { Id = "sync", Title = "Sync" }]).OnItemClick("Run"))
            .AddChild(new BreadcrumbsComponent("crumbs").AddItems([new BreadcrumbItem { Id = "home", Title = "Home", Url = "/" }]).OnItemClick("Run"))
        ), null);

        Assert.NotNull(view);
    }

    [Fact]
    public void AnEntryPlacedWithAnAddressAndAClickOfItsOwnIsRefused()
    {
        InvalidOperationException entry = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new StackPanelComponent()
            .AddChild(new MenuItemComponent("entry").SetTitle("Home").SetUrl("/").On(EventNames.Click, "Run"))
        ), null));
        InvalidOperationException step = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new StackPanelComponent()
            .AddChild(new BreadcrumbItemComponent("step").SetTitle("Home").SetUrl("/").On(EventNames.Click, "Run"))
        ), null));

        Assert.Contains("race the navigation", entry.Message, StringComparison.Ordinal);
        Assert.Contains("race the navigation", step.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEntryTakesAClickBesideAnAddressBoundPerEntryOrAsItsHostsTemplate()
    {
        CompiledView view = UIViewCompiler.Compile(new LinkView(new StackPanelComponent()
            .AddChild(new MenuItemComponent("entry").SetTitle("Home").BindUrl("HomeUrl", UIBindingScope.Relative).On(EventNames.Click, "Run"))
            .AddChild(new MenuComponent("menu").SetTemplate(new DefaultMenuItemTemplate().SetTitle("Help").SetUrl("/help")).AddItems([new MenuItem { Id = "help" }]).OnItemClick("Run"))
        ), null);

        Assert.NotNull(view);
    }

    /// <summary>An address bound to the controller is one address for every press: beside a click of the entry's own it races.</summary>
    [Fact]
    public void AnEntryWithAControllersAddressAndAClickOfItsOwnIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new StackPanelComponent()
            .AddChild(new MenuItemComponent("entry").SetTitle("Home").BindUrl("HomeUrl").On(EventNames.Click, "Run"))
        ), null));

        Assert.Contains("race the navigation", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AMenusEntryWithAnAddressIsRefusedWhatALinkedButtonIs()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new MenuComponent("menu")
            .SetTemplate(new DefaultMenuItemTemplate(binds: true).SetOpensDrawer(UISide.Left))
            .AddItems([new MenuItem { Id = "home", Title = "Home", Url = "/" }])
        ), null));

        Assert.Contains("drawer's button", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALinkWithAClickCommandOfItsOwnIsRefused()
        => Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new LinkView(new LinkComponent("docs").SetTitle("Docs").SetUrl("/docs").On(EventNames.Click, "Open")), null));

    private static object? ClickableOf(CompiledView view, string componentId)
    {
        UIComponentId id = view.Graph.GetRequiredComponentId(componentId);

        Assert.True(view.State.TryGetValue(id, IClickableComponent.ClickableProperty, out CompiledUIPropertyValue? value));

        return value.Value;
    }

    private sealed class ClicksView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.link-and-click.clicks";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SurfaceComponent("command").OnClick("Open"))
                .AddChild(new SurfaceComponent("interaction"))
                .AddChild(new TextComponent("note").SetTitle("Opened").InteractOn("interaction", EventNames.Click, IVisualComponent.EnabledProperty, false))
                .AddChild(new CardComponent("address").SetUrl("/servers/7"))
                .AddChild(new FileTileComponent("tile").SetFileName("minutes.pdf").OnClick("Download"))
                .AddChild(new SurfaceComponent("plain"))
                .AddChild(new SurfaceComponent("refused").SetClickable(false).OnClick("Open"))
                .AddChild(new SurfaceComponent("bound").BindClickable("CanOpen").OnClick("Open"));
    }

    private sealed class LinkView(IVisualComponent link) : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.link-and-click.link";

        protected override IVisualComponent CreateContent()
            => link;
    }
}
