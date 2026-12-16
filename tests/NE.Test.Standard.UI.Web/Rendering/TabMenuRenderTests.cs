using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A tabs view carries its own tab menu: every built-in entry in its fixed order, the chosen ones named on the strip; the client
/// leaves out what was not chosen, what a tab does not allow, and a rule with nothing shown on one side.
/// </summary>
public sealed class TabMenuRenderTests
{
    [Fact]
    public async Task AStripCarriesItsTabMenuWithEveryBuiltInEntry()
    {
        var strip = await RenderStripAsync<PlainStripView>();
        var menu = RenderedView.From(strip, "ui-context-menu");

        Assert.StartsWith("<div class=\"ui-context-menu\" data-ui-context-menu=\"tab\"", menu, StringComparison.Ordinal);
        Assert.Contains("data-ui-context-menu-owner", RenderedView.FirstTag(strip), StringComparison.Ordinal);

        foreach (var key in new[] { UITabMenu.Rename, UITabMenu.Pin, UITabMenu.Unpin, UITabMenu.Close, UITabMenu.Delete })
            Assert.Contains($"data-ui-key=\"{key}\"", menu, StringComparison.Ordinal);

        // The words are the framework's, translated as the menu renders.
        foreach (var word in new[] { ">Rename<", ">Pin<", ">Unpin<", ">Close<", ">Delete<" })
            Assert.Contains(word, menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithoutTheApplicationsEntriesOneRuleStandsBeforeTheRemoveEntry()
    {
        var menu = RenderedView.From(await RenderStripAsync<PlainStripView>(), "ui-context-menu");

        AssertInOrder(menu, UITabMenu.Rename, UITabMenu.Pin, UITabMenu.Unpin, UITabMenu.Separator, UITabMenu.Close, UITabMenu.Delete);
        Assert.DoesNotContain(UITabMenu.RemoveSeparator, menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheApplicationsEntriesStandBetweenPinAndTheRemoveEntryFencedByRules()
    {
        var menu = RenderedView.From(await RenderStripAsync<DeletingStripView>(), "ui-context-menu");

        AssertInOrder(menu, UITabMenu.Rename, UITabMenu.Pin, UITabMenu.Unpin, UITabMenu.Separator, "duplicate", "export", UITabMenu.RemoveSeparator, UITabMenu.Close, UITabMenu.Delete);
    }

    [Fact]
    public async Task ACaptionOpensTheStripsTabMenu()
    {
        var strip = await RenderStripAsync<PlainStripView>();

        Assert.Contains("class=\"ui-tab-item__caption\" data-ui-context-menu-use=\"tab\"", strip, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AStripNamesTheEntriesItChose()
    {
        var plain = RenderedView.FirstTag(await RenderStripAsync<PlainStripView>());
        var closing = RenderedView.FirstTag(await RenderStripAsync<ClosingStripView>());
        var deleting = RenderedView.FirstTag(await RenderStripAsync<DeletingStripView>());

        Assert.DoesNotContain("data-ui-tabs-menu", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-tabs-removes", plain, StringComparison.Ordinal);

        Assert.Contains("data-ui-tabs-menu=\"rename pin close\"", closing, StringComparison.Ordinal);
        Assert.Contains("data-ui-tabs-menu=\"rename pin delete\"", deleting, StringComparison.Ordinal);
        Assert.Contains("data-ui-tabs-removes", deleting, StringComparison.Ordinal);

        // The menu's Rename does not need the strip's Renamable, which governs the double click.
        Assert.DoesNotContain("data-ui-tabs-renamable", deleting, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheDeleteEntryIsDrawnInTheDangerColourWithTheTrash()
    {
        var menu = RenderedView.From(await RenderStripAsync<DeletingStripView>(), "ui-context-menu");
        var delete = EntryOf(menu, UITabMenu.Delete);
        var danger = WebClassNames.Color(UIColorStyle.Danger);

        Assert.Contains(UIGlyphs.Delete, delete, StringComparison.Ordinal);
        // On the words and on the glyph, each through the ink class a theme redefines for light and dark.
        Assert.Contains($"class=\"ui-button__content ui-text {danger} ", delete, StringComparison.Ordinal);
        Assert.Contains($"class=\"ui-text__icon ui-icon {danger} ", delete, StringComparison.Ordinal);

        // Close stays neutral: the cross and no colour of its own.
        var close = EntryOf(menu, UITabMenu.Close);

        Assert.DoesNotContain(danger, close, StringComparison.Ordinal);
        Assert.Contains(UIGlyphs.Close, close, StringComparison.Ordinal);
    }

    [Fact]
    public void CloseAndDeleteAreNotChosenTogether()
        => Assert.Throws<ArgumentException>(() => new TabsViewComponent().SetTabMenuEntries(UITabMenuEntries.Close | UITabMenuEntries.Delete));

    [Fact]
    public void TheTokensFollowTheFlags()
    {
        Assert.Equal(string.Empty, WebClassNames.TabMenuEntries(UITabMenuEntries.None));
        Assert.Equal("rename pin close", WebClassNames.TabMenuEntries(UITabMenuEntries.Rename | UITabMenuEntries.Pin | UITabMenuEntries.Close));
        Assert.Equal("pin delete", WebClassNames.TabMenuEntries(UITabMenuEntries.Delete | UITabMenuEntries.Pin));
    }

    [Fact]
    public async Task APinnedTabIsMarkedOnItsRootAndOnItsPin()
    {
        var strip = await RenderStripAsync<PlainStripView>();
        var pinned = strip[strip.IndexOf("data-ui-key=\"pinned\"", StringComparison.Ordinal)..];

        Assert.Contains("data-ui-tab-pinned", RenderedView.FirstTag(RenderedView.From(pinned, "ui-tab-item")), StringComparison.Ordinal);
        Assert.Contains("data-ui-value-kind=\"tab-pinned\" data-ui-tab-pinned", RenderedView.FirstTag(RenderedView.From(pinned, "ui-tab-item__pin")), StringComparison.Ordinal);

        var loose = strip[strip.IndexOf("data-ui-key=\"loose\"", StringComparison.Ordinal)..];

        Assert.DoesNotContain("data-ui-tab-pinned", RenderedView.FirstTag(RenderedView.From(loose, "ui-tab-item")), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-tab-pinned", RenderedView.FirstTag(RenderedView.From(loose, "ui-tab-item__pin")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATemplateWithAMenuOfItsOwnReplacesTheStrips()
    {
        var strip = await RenderStripAsync<OwnMenuStripView>();

        Assert.DoesNotContain("data-ui-context-menu=\"tab\"", strip, StringComparison.Ordinal);
        Assert.Contains("data-ui-key=\"own\"", strip, StringComparison.Ordinal);
    }

    [Fact]
    public void TheBuiltInTemplateWritesThePinBack()
    {
        UIBinding pinned = new DefaultTabItemTemplate(binds: true).Bindings.Single(static binding => binding.Target == TabItemComponent.PinnedProperty);

        Assert.Equal(UIBindingMode.TwoWay, pinned.Mode);
    }

    [Fact]
    public void AnEntryMayNotTakeTheStripsPrefix()
        => Assert.Throws<ArgumentException>(() => new TabsViewComponent().AddTabMenuEntries(new MenuItem { Id = UITabMenu.Prefix + "mine", Title = "Mine" }));

    [Fact]
    public void TheClientKnowsTheMenusNamesAsTheServerGivesThem()
    {
        var interactions = Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "interactions");
        var menu = File.ReadAllText(Path.Combine(interactions, "tab-menu.ts"));
        var engine = File.ReadAllText(Path.Combine(interactions, "tabs-view-engine.ts"));

        foreach (var name in new[] { UITabMenu.Name, UITabMenu.Prefix, UITabMenu.Rename, UITabMenu.Pin, UITabMenu.Unpin, UITabMenu.Close, UITabMenu.Delete, UITabMenu.Separator, UITabMenu.RemoveSeparator })
            Assert.Contains($"\"{name}\"", menu, StringComparison.Ordinal);

        Assert.Contains($"\"{EventNames.ItemMenuEntry}\"", engine, StringComparison.Ordinal);
    }

    private static async Task<string> RenderStripAsync<TView>()
        where TView : UIViewBase, IUIViewDefinition, new()
        => RenderedView.From(await RenderedView.RenderAsync<TView>().ConfigureAwait(true), "ui-tabs-view");

    private static void AssertInOrder(string menu, params string[] keys)
    {
        var previous = -1;

        foreach (var key in keys)
        {
            var at = menu.IndexOf($"data-ui-key=\"{key}\"", StringComparison.Ordinal);

            Assert.True(at > previous, $"'{key}' does not stand where the menu's order puts it.");
            previous = at;
        }
    }

    /// <summary>The markup of one entry of the menu, from its key to the next entry's.</summary>
    private static string EntryOf(string menu, string key)
    {
        var start = menu.IndexOf($"data-ui-key=\"{key}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No '{key}' in the menu.");

        var end = menu.IndexOf("data-ui-key=\"", start + 1, StringComparison.Ordinal);

        return end < 0 ? menu[start..] : menu[start..end];
    }

    private static TabItem[] Tabs()
        => [new TabItem { Id = "pinned", Title = "Pinned", Order = 1, Pinned = true }, new TabItem { Id = "loose", Title = "Loose", Order = 2 }];

    internal sealed class PlainStripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tab-menu.plain";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new TabsViewComponent().SetItems(Tabs()));
    }

    internal sealed class ClosingStripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tab-menu.closing";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new TabsViewComponent()
                .SetItems(Tabs())
                .SetTabMenuEntries(UITabMenuEntries.Rename | UITabMenuEntries.Pin | UITabMenuEntries.Close)
            );
    }

    internal sealed class DeletingStripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tab-menu.deleting";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new TabsViewComponent()
                .SetItems(Tabs())
                .SetTabMenuEntries(UITabMenuEntries.Rename | UITabMenuEntries.Pin | UITabMenuEntries.Delete)
                .AddTabMenuEntries(new MenuItem { Id = "duplicate", Title = "Duplicate" })
                .AddTabMenuEntries(new MenuItem { Id = "export", Title = "Export" })
                .OnItemMenuEntry(nameof(RenderedViewController.Act))
                .OnItemRemoveWithItemKey(nameof(RenderedViewController.Act))
            );
    }

    internal sealed class OwnMenuStripView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.tab-menu.own";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent().AddChild(new TabsViewComponent()
                .SetItems(Tabs())
                .SetTemplate(new DefaultTabItemTemplate(binds: true).SetContextMenu(new MenuComponent().AddItems([new MenuItem { Id = "own", Title = "Own" }])))
            );
    }
}
