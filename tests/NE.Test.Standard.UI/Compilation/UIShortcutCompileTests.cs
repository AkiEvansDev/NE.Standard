using System;
using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Interaction;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A view's own chords compile as events and effect interactions of its content; every literal chord is read as the page reads it,
/// and one that names no key, one the browser keeps for itself, one every row repeats and one claimed twice page-wide are refused.
/// </summary>
public sealed class UIShortcutCompileTests
{
    [Fact]
    public void AViewsCommandChordIsAnEventOfItsContent()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestShortcutView(view: [new UIShortcut(" Ctrl + S ", "Save")]), null);

        CompiledUIEvent shortcut = Assert.Single(view.Events.All, compiled => compiled.Address.EventName.StartsWith("shortcut:", StringComparison.Ordinal));

        Assert.Equal("shortcut:Ctrl+S", shortcut.Address.EventName);
        Assert.Equal("Save", shortcut.Command);
        Assert.Equal(view.Regions.Single(region => region.Key == "content").RootComponentId, shortcut.Address.ComponentId);
    }

    [Fact]
    public void AViewsEffectChordIsAnInteractionOfItsContentWithNoRoundTrip()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestShortcutView(view: [new UIShortcut("/", new FocusEffect("search"))]), null);

        CompiledUIInteraction shortcut = Assert.Single(view.Interactions.All, compiled => compiled.SourceEvent?.EventName == "shortcut:/");

        Assert.Equal(UIInteractionActionKind.Effect, shortcut.ActionKind);
        Assert.Equal(new FocusEffect("search").Kind, shortcut.Effect?.Kind);
        Assert.DoesNotContain(view.Events.All, compiled => compiled.Address.EventName == "shortcut:/");
    }

    [Fact]
    public void AnEffectThatNeedsARoundTripIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(view: [new UIShortcut("F5", new NavigateEffect("/"))]), null));

        Assert.Contains("cannot be run by an interaction", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Ctrl+W")]
    [InlineData("ctrl+t")]
    [InlineData("Ctrl+Shift+N")]
    [InlineData("Ctrl+Tab")]
    [InlineData("Ctrl+Shift+Tab")]
    [InlineData("Ctrl+PageDown")]
    [InlineData("Alt+F4")]
    [InlineData("Ctrl+Q")]
    [InlineData("Cmd+W")]
    public void AChordTheBrowserKeepsIsRefused(string chord)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: [chord]), null));

        Assert.Contains("keeps for itself", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Ctrl+S")]
    [InlineData("Ctrl+P")]
    [InlineData("Ctrl+Shift+S")]
    [InlineData("Ctrl+Alt+W")]
    [InlineData("Ctrl+1")]
    [InlineData("/")]
    [InlineData("Delete")]
    [InlineData("F2")]
    public void AChordThePageMayTakeCompiles(string chord)
        => Assert.NotNull(UIViewCompiler.Compile(new UITestShortcutView(buttons: [chord]), null));

    [Theory]
    [InlineData("Ctrl+Foo")]
    [InlineData("Ctrl+")]
    [InlineData("F25")]
    [InlineData("F01")]
    public void AChordThatNamesNoKeyIsRefused(string chord)
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: [chord]), null));

        Assert.Contains("names no key", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AChordClaimedByTwoControlsIsRefusedHoweverItIsWritten()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: ["Ctrl+S", "shift+ctrl+s", "s+ctrl"]), null));

        Assert.Contains("'button-0'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("'button-2'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AChordClaimedByAControlAndTheViewIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: ["Ctrl+S"], view: [new UIShortcut("Ctrl+S", "Save")]), null));

        Assert.Contains("the view's own shortcut", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AChordClaimedByAControlAndAMenusEntryIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: ["Ctrl+E"], menu: "Ctrl+E"), null));

        Assert.Contains("entry 'export'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TwoMenusEntriesOfOneChordCompileAsTwoOfOneComponentMay()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestShortcutView(menu: "Ctrl+E", menus: 2), null));

    [Fact]
    public void TwoMenusEntriesAndAControlOfOneChordAreRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(buttons: ["Ctrl+E"], menu: "Ctrl+E", menus: 2), null));

        Assert.Contains("'button-0'", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AContextMenusEntryActsOnItsRowAndClaimsNothingPageWide()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestShortcutView(buttons: ["Ctrl+E"], contextMenu: "Ctrl+E", rows: true), null));

    [Fact]
    public void AContextMenusEntryIsStillReadForItsKey()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(contextMenu: "Ctrl+W", rows: true), null));

        Assert.Contains("keeps for itself", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ASplitButtonsMenuEntryClaimsNothingPageWideAndWorksInARowTemplate()
        => Assert.NotNull(UIViewCompiler.Compile(new UITestShortcutView(buttons: ["F2"], splitMenu: "F2", rows: true), null));

    [Fact]
    public void ASplitButtonsMenuEntryIsStillReadForItsKey()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(splitMenu: "Ctrl+W"), null));

        Assert.Contains("keeps for itself", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AChordInATemplateEveryRowRepeatsIsRefused()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestShortcutView(rowButton: "Ctrl+K"), null));

        Assert.Contains("in a template", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>A control that answers its own menu's chords in its focus keeps them in every row's copy; a menu of a row's own does not.</summary>
    [Fact]
    public void AShortcutOwnersMenuInATemplateKeepsItsChordsWhereARowsMenuIsRefused()
    {
        Assert.NotNull(UIViewCompiler.Compile(new UITestRowMenuView(owned: true), null));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestRowMenuView(owned: false), null));

        Assert.Contains("'row-menu' entry 'save' has the shortcut 'Ctrl+S' in a template", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SeparateDialogsFlyoutsAndTabsMayShareChordsWhileDuplicatesWithinOneScopeAreRefused()
    {
        Assert.NotNull(UIViewCompiler.Compile(new UITestScopedShortcutView(duplicateWithinDialog: false, duplicateWithinTab: false), null));

        InvalidOperationException dialogCollision = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestScopedShortcutView(duplicateWithinDialog: true, duplicateWithinTab: false), null));
        Assert.Contains("Ctrl+Enter", dialogCollision.Message, StringComparison.Ordinal);

        InvalidOperationException tabCollision = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestScopedShortcutView(duplicateWithinDialog: false, duplicateWithinTab: true), null));
        Assert.Contains("Alt+R", tabCollision.Message, StringComparison.Ordinal);
    }
}

internal sealed class UITestScopedShortcutView(bool duplicateWithinDialog, bool duplicateWithinTab) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.shortcuts.scoped";

    protected override IReadOnlyList<UIDialog> CreateDialogs() =>
    [
        new UIDialog
        {
            Key = "first",
            Content = new StackPanelComponent()
                .AddChild(new ButtonComponent("first-ok").SetTitle("OK").SetShortcut("Ctrl+Enter"))
                .AddChild(new ButtonComponent("first-extra").SetTitle("Extra").SetShortcut(duplicateWithinDialog ? "Ctrl+Enter" : "Ctrl+Shift+Enter"))
        },
        new UIDialog { Key = "second", Content = new ButtonComponent("second-ok").SetTitle("OK").SetShortcut("Ctrl+Enter") }
    ];

    protected override IVisualComponent CreateContent()
    {
        FlyoutComponent firstFlyout = new FlyoutComponent("flyout-a")
            .SetAnchor(new ButtonComponent("open-a").SetTitle("Open A"))
            .SetContent(new ButtonComponent("apply-a").SetTitle("Apply").SetShortcut("Ctrl+Enter"));
        FlyoutComponent secondFlyout = new FlyoutComponent("flyout-b")
            .SetAnchor(new ButtonComponent("open-b").SetTitle("Open B"))
            .SetContent(new ButtonComponent("apply-b").SetTitle("Apply").SetShortcut("Ctrl+Enter"));

        StackPanelComponent alphaTab = new StackPanelComponent()
            .AddChild(new ButtonComponent("alpha-refresh").SetTitle("Refresh").SetShortcut("Alt+R"))
            .AddChild(new ButtonComponent("alpha-more").SetTitle("More").SetShortcut(duplicateWithinTab ? "Alt+R" : "Alt+Shift+R"));

        TabsComponent tabs = new TabsComponent("scoped-tabs")
            .AddTab("alpha", "Alpha", alphaTab)
            .AddTab("beta", "Beta", new ButtonComponent("beta-refresh").SetTitle("Refresh").SetShortcut("Alt+R"));

        return new StackPanelComponent()
            .AddChild(new ButtonComponent("page-submit").SetTitle("Submit").SetShortcut("Ctrl+Enter"))
            .AddChild(firstFlyout)
            .AddChild(secondFlyout)
            .AddChild(tabs);
    }
}

/// <summary>A list whose row holds a menu with a chord: as a region of a control that answers it, or as the row's own.</summary>
internal sealed class UITestRowMenuView(bool owned) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.shortcuts.row-menu";

    protected override IVisualComponent CreateContent()
    {
        MenuComponent menu = new MenuComponent("row-menu").AddItems([new MenuItem { Id = "save", Title = "Save", Shortcut = "Ctrl+S" }]);
        IVisualComponent row = owned ? new UITestShortcutOwner(menu) : new StackPanelComponent().AddChild(menu);

        return new ItemsViewComponent().SetItems([new MenuItem { Id = "a", Title = "A" }]).SetTemplate(row);
    }
}

/// <summary>A control whose menu is its region and whose chords it answers in its own focus, as a graph canvas does.</summary>
internal sealed class UITestShortcutOwner(MenuComponent menu) : VisualComponentBase<UITestShortcutOwner>(null), IUIComponentDefinition, IRegionContainerComponent, IShortcutOwnerComponent
{
    public static string ComponentTypeKey => "test.shortcut-owner";

    public IReadOnlyDictionary<string, IVisualComponent> Regions { get; } = new Dictionary<string, IVisualComponent> { ["menu"] = menu };

    public bool HasRegions => true;
}

internal sealed class UITestShortcutView(IReadOnlyList<string>? buttons = null, IReadOnlyList<UIShortcut>? view = null, string? menu = null, string? contextMenu = null, string? splitMenu = null, bool rows = false, string? rowButton = null, int menus = 1) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.shortcuts";

    protected override IReadOnlyList<UIShortcut> CreateShortcuts()
        => view ?? [];

    protected override IVisualComponent CreateContent()
    {
        StackPanelComponent content = new StackPanelComponent().AddChild(new TextInputComponent("search"));

        for (var i = 0; i < (buttons?.Count ?? 0); i++)
            _ = content.AddChild(new ButtonComponent($"button-{i}").SetTitle("Press").SetShortcut(buttons![i]));

        for (var i = 0; menu is not null && i < menus; i++)
            _ = content.AddChild(new MenuComponent($"menu-{i}").AddItems([new MenuItem { Id = "export", Title = "Export", Shortcut = menu }]));

        if (splitMenu is not null)
            _ = content.AddChild(new SplitButtonComponent("split").SetTitle("More").SetItems([new MenuItem { Id = "rename", Title = "Rename", Shortcut = splitMenu }]));

        if (rows || rowButton is not null)
        {
            StackPanelComponent row = new();

            if (contextMenu is not null)
                _ = row.SetContextMenu(new MenuComponent("row-menu").AddItems([new MenuItem { Id = "edit", Title = "Edit", Shortcut = contextMenu }]));

            if (splitMenu is not null)
                _ = row.AddChild(new SplitButtonComponent("row-split").SetTitle("More").SetItems([new MenuItem { Id = "rename", Title = "Rename", Shortcut = splitMenu }]));

            if (rowButton is not null)
                _ = row.AddChild(new ButtonComponent("row-button").SetTitle("Open").SetShortcut(rowButton));

            _ = content.AddChild(new ItemsViewComponent().SetItems([new MenuItem { Id = "a", Title = "A" }]).SetTemplate(row));
        }

        return content;
    }
}
