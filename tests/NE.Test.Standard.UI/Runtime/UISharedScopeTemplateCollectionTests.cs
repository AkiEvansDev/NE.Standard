using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// Verifies <see cref="UIBindingScope.Root"/> and <see cref="UIBindingScope.Parent"/> template collections across <c>UIRuntime</c>
/// and <c>UIClientPage</c>, including bound item property mutations before and after inserting inner rows.
/// </summary>
public sealed class UISharedScopeTemplateCollectionTests
{
    private const string Route = "/shared-scope-template-collections";

    [Fact]
    public async Task RootAndParentTemplateCollectionsResolveAndPropagateItemMutationsToExistingAndFutureRows()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            null,
            application => application.Route<SharedScopeTemplateView, SharedScopeTemplateController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        SharedScopeTemplateController controller = page.Controller<SharedScopeTemplateController>();

        UIClientRow sec1 = page.Component("sections").Row("sec-1");
        UIClientRow card1 = sec1.Component("cards").Row("c-1");

        Assert.Equal(["Viewer", "Editor"], [.. card1.Component("root-select").Rows.Select(static r => r.Component("root-opt").Title)]);
        Assert.Equal(["Alpha"], [.. card1.Component("parent-tags").Rows.Select(static r => r.Component("parent-tag-text").Title)]);

        // Mutate bound properties on both the Root-scoped option item and the Parent-scoped section tag item (including nested meta).
        controller.GlobalOptions[0].Title = "Admin";
        controller.Sections[0].SectionTags[0].Meta.Label = "Alpha v2";
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Admin", "Editor"], [.. card1.Component("root-select").Rows.Select(static r => r.Component("root-opt").Title)]);
        Assert.Equal(["Alpha v2"], [.. card1.Component("parent-tags").Rows.Select(static r => r.Component("parent-tag-text").Title)]);

        // Insert a new inner card row into sec-1 and confirm it inherits the updated Root and Parent collections.
        controller.Sections[0].Cards.Add(new SharedScopeCard { Id = "c-2", Name = "Card Two", RoleId = "g-1" });
        await page.FlushAsync(TestContext.Current.CancellationToken);

        UIClientRow card2 = page.Component("sections").Row("sec-1").Component("cards").Row("c-2");
        Assert.Equal(["Admin", "Editor"], [.. card2.Component("root-select").Rows.Select(static r => r.Component("root-opt").Title)]);
        Assert.Equal(["Alpha v2"], [.. card2.Component("parent-tags").Rows.Select(static r => r.Component("parent-tag-text").Title)]);

        // Removing c-1 leaves sec-1's Parent-scoped collection intact for c-2 and future rows.
        controller.Sections[0].Cards.RemoveAt(0);
        controller.Sections[0].SectionTags.Add(new SharedScopeTag("pt-2", "Beta"));
        controller.Sections[0].Cards.Add(new SharedScopeCard { Id = "c-3", Name = "Card Three", RoleId = "g-2" });
        await page.FlushAsync(TestContext.Current.CancellationToken);

        UIClientRow card3 = page.Component("sections").Row("sec-1").Component("cards").Row("c-3");
        Assert.Equal(["Alpha v2", "Beta"], [.. card3.Component("parent-tags").Rows.Select(static r => r.Component("parent-tag-text").Title)]);
        Assert.Equal(["Admin", "Editor"], [.. card3.Component("root-select").Rows.Select(static r => r.Component("root-opt").Title)]);

        // Clearing all inner cards (`Cards.Clear()`) preserves sec-1's Parent-scoped SectionTags for cards added afterwards.
        controller.Sections[0].Cards.Clear();
        await page.FlushAsync(TestContext.Current.CancellationToken);

        controller.Sections[0].Cards.Add(new SharedScopeCard { Id = "c-4", Name = "Card Four", RoleId = "g-1" });
        await page.FlushAsync(TestContext.Current.CancellationToken);

        UIClientRow card4 = page.Component("sections").Row("sec-1").Component("cards").Row("c-4");
        Assert.Equal(["Alpha v2", "Beta"], [.. card4.Component("parent-tags").Rows.Select(static r => r.Component("parent-tag-text").Title)]);
        Assert.Equal(["Admin", "Editor"], [.. card4.Component("root-select").Rows.Select(static r => r.Component("root-opt").Title)]);
    }

    [Fact]
    public async Task ThreeLevelOuterWithVariantsMiddleRootAndInnerRelativeHydratesAndAppliesIncrementalMutations()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>(
            null,
            application => application.Route<ThreeLevelRootMiddleTemplateView, ThreeLevelRootMiddleController>(Route)
        );
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);
        ThreeLevelRootMiddleController controller = page.Controller<ThreeLevelRootMiddleController>();

        string[] ReadSubItems(string sectionKey, string categoryKey)
        {
            return [.. page.Component("sections").Row(sectionKey).Component("categories").Row(categoryKey).Component("sub-items").Rows.Select(static r => r.Component("sub-item-name").Title ?? string.Empty)];
        }

        Assert.Equal(["Sword", "Shield"], ReadSubItems("sec-1", "cat-1"));
        Assert.Equal(["Sword", "Shield"], ReadSubItems("sec-2", "cat-1"));

        // Incremental Add, Move, and item property mutation on Inner under Root-scoped Middle propagate to every Outer section.
        controller.Categories[0].SubItems[0].Name = "Greatsword";
        controller.Categories[0].SubItems.Add(new SharedScopeLeaf { Id = "sub-3", Name = "Helm" });
        controller.Categories[0].SubItems.Move(2, 0);
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Helm", "Greatsword", "Shield"], ReadSubItems("sec-1", "cat-1"));
        Assert.Equal(["Helm", "Greatsword", "Shield"], ReadSubItems("sec-2", "cat-1"));

        // Adding a new rich Outer section inherits the updated 3rd-level collection.
        controller.Sections.Add(new VariantSharedSection { Id = "sec-3", Variant = "rich", Heading = "Third" });
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Helm", "Greatsword", "Shield"], ReadSubItems("sec-3", "cat-1"));

        // Replacing a Middle category item re-sends its descendant Inner sub-items without wiping them.
        SharedScopeCategory replacement = new() { Id = "cat-1", Title = "Weapons v2" };
        replacement.SubItems.Add(new SharedScopeLeaf { Id = "sub-9", Name = "Spear" });
        controller.Categories[0] = replacement;
        await page.FlushAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Spear"], ReadSubItems("sec-1", "cat-1"));
        Assert.Equal(["Spear"], ReadSubItems("sec-3", "cat-1"));
    }
}

internal sealed class ThreeLevelRootMiddleTemplateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.three-level-root-middle-collections";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("sections")
            .BindItems<ThreeLevelRootMiddleController>(static x => x.Sections)
            .SetTemplateKeyProperty(nameof(VariantSharedSection.Variant))
            .SetFallbackTemplateKey("rich")
            .AddTemplateVariant(
                "rich",
                new ItemsViewComponent("categories")
                    .BindItems<ThreeLevelRootMiddleController>(static x => x.Categories, UIBindingScope.Root)
                    .SetTemplate(
                        new StackPanelComponent()
                            .AddChild(new TextComponent("cat-title").BindTitle<SharedScopeCategory>(static x => x.Title, UIBindingScope.Relative).AsContent())
                            .AddChild(
                                new ItemsViewComponent("sub-items")
                                    .BindItems<SharedScopeCategory>(static x => x.SubItems, UIBindingScope.Relative)
                                    .SetTemplate(new TextComponent("sub-item-name").BindTitle<SharedScopeLeaf>(static x => x.Name, UIBindingScope.Relative).AsContent())
                            )
                    )
            )
            .AddTemplateVariant(
                "compact",
                new TextComponent("compact-heading").BindTitle<VariantSharedSection>(static x => x.Heading, UIBindingScope.Relative).AsContent()
            );
}

internal sealed partial class ThreeLevelRootMiddleController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<VariantSharedSection> Sections { get; } =
    [
        new() { Id = "sec-1", Variant = "rich", Heading = "First" },
        new() { Id = "sec-2", Variant = "rich", Heading = "Second" },
        new() { Id = "sec-compact", Variant = "compact", Heading = "Compact" }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<SharedScopeCategory> Categories { get; } =
    [
        CreateCategory("cat-1", "Gear", ("sub-1", "Sword"), ("sub-2", "Shield"))
    ];

    private static SharedScopeCategory CreateCategory(string id, string title, params (string Id, string Name)[] items)
    {
        SharedScopeCategory category = new() { Id = id, Title = title };

        for (var i = 0; i < items.Length; i++)
            category.SubItems.Add(new SharedScopeLeaf { Id = items[i].Id, Name = items[i].Name });

        return category;
    }
}

internal sealed partial class VariantSharedSection : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public required string Id { get; init; }

    [RecursiveMember]
    public partial string Variant { get; set; } = "rich";

    [RecursiveMember]
    public partial string Heading { get; set; } = string.Empty;
}

internal sealed partial class SharedScopeCategory : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public required string Id { get; init; }

    [RecursiveMember]
    public partial string Title { get; set; } = string.Empty;

    [RecursiveMember(false)]
    public RecursiveCollection<SharedScopeLeaf> SubItems { get; } = [];
}

internal sealed partial class SharedScopeLeaf : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public required string Id { get; init; }

    [RecursiveMember]
    public partial string Name { get; set; } = string.Empty;
}

internal sealed class SharedScopeTemplateView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.shared-scope-template-collections";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("sections")
            .BindItems<SharedScopeTemplateController>(static x => x.Sections)
            .SetTemplate(
                new StackPanelComponent()
                    .AddChild(new TextComponent("section-title").BindTitle<SharedScopeSection>(static x => x.Heading, UIBindingScope.Relative).AsContent())
                    .AddChild(
                        new ItemsViewComponent("cards")
                            .BindItems<SharedScopeSection>(static x => x.Cards, UIBindingScope.Relative)
                            .SetTemplate(
                                new StackPanelComponent()
                                    .AddChild(new TextComponent("card-title").BindTitle<SharedScopeCard>(static x => x.Name, UIBindingScope.Relative).AsContent())
                                    .AddChild(
                                        new SelectComponent("root-select")
                                            .BindItems<SharedScopeTemplateController>(static x => x.GlobalOptions, UIBindingScope.Root)
                                            .BindValue<SharedScopeCard>(static x => x.RoleId, UIBindingScope.Relative)
                                            .SetTemplate(new TextComponent("root-opt").BindTitle<OptionItem>(static x => x.Title, UIBindingScope.Relative).AsContent())
                                    )
                                    .AddChild(
                                        new ItemsViewComponent("parent-tags")
                                            .BindItems<SharedScopeSection>(static x => x.SectionTags, UIBindingScope.Parent)
                                            .SetTemplate(new TextComponent("parent-tag-text").BindTitle<SharedScopeTag>(static x => x.Meta.Label, UIBindingScope.Relative).AsContent())
                                    )
                            )
                    )
            );
}

internal sealed partial class SharedScopeTemplateController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<OptionItem> GlobalOptions { get; } =
    [
        new() { Id = "g-1", Title = "Viewer" },
        new() { Id = "g-2", Title = "Editor" }
    ];

    [RecursiveMember(false)]
    public RecursiveCollection<SharedScopeSection> Sections { get; } =
    [
        CreateSection("sec-1", "Primary", ("pt-1", "Alpha"), ("c-1", "Card One", "g-1")),
        CreateSection("sec-2", "Secondary", ("pt-9", "Omega"), ("c-9", "Card Nine", "g-2"))
    ];

    private static SharedScopeSection CreateSection(string id, string heading, (string Id, string Label) tag, (string Id, string Name, string RoleId) card)
    {
        SharedScopeSection section = new() { Id = id, Heading = heading };
        section.SectionTags.Add(new SharedScopeTag(tag.Id, tag.Label));
        section.Cards.Add(new SharedScopeCard { Id = card.Id, Name = card.Name, RoleId = card.RoleId });
        return section;
    }
}

internal sealed partial class SharedScopeTagMeta : RecursiveObservable
{
    [RecursiveMember]
    public partial string Label { get; set; } = string.Empty;
}

internal sealed partial class SharedScopeTag : RecursiveObservable, IBindableItem
{
    public SharedScopeTag(string id, string label)
    {
        Id = id;
        Meta = new SharedScopeTagMeta { Label = label };
    }

    [RecursiveMember(false)]
    public string Id { get; }

    [RecursiveMember]
    public partial SharedScopeTagMeta Meta { get; set; }
}

internal sealed partial class SharedScopeCard : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public required string Id { get; init; }

    [RecursiveMember]
    public partial string Name { get; set; } = string.Empty;

    [RecursiveMember]
    public partial string? RoleId { get; set; }
}

internal sealed partial class SharedScopeSection : RecursiveObservable, IBindableItem
{
    [RecursiveMember(false)]
    public required string Id { get; init; }

    [RecursiveMember]
    public partial string Heading { get; set; } = string.Empty;

    [RecursiveMember(false)]
    public RecursiveCollection<SharedScopeTag> SectionTags { get; } = [];

    [RecursiveMember(false)]
    public RecursiveCollection<SharedScopeCard> Cards { get; } = [];
}
