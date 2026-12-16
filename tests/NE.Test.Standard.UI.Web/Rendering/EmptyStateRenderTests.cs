using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// <c>ShowEmptyTemplate</c> off marks every host that has it with one attribute on its root, so the one shared stylesheet rule
/// (<c>.ui-empty-state-host()</c>) draws no empty state in it; on by default, nothing is marked. The empty template itself stays, so a
/// bound flag turned on shows it again. Its title is in the text's own ink and a description under it muted, as a row's. A host drawing
/// its empty state is marked as showing it, so the stylesheet gives the empty state the host's whole box; a host with rows is not.
/// </summary>
public sealed class EmptyStateRenderTests
{
    // Read by the stylesheet alone, so no WebAttributes constant names it.
    private const string NoEmpty = "data-ui-no-empty";

    /// <summary>Every <see cref="IEmptyStateComponent"/> the framework ships, each by its root class <c>ui-&lt;kebab name&gt;</c>.</summary>
    public static TheoryData<string> EmptyStateHosts()
        => [.. typeof(ItemsViewComponent).Assembly.GetTypes()
            .Where(static type => type is { IsAbstract: false, IsGenericTypeDefinition: false } && typeof(IEmptyStateComponent).IsAssignableFrom(type))
            .Select(static type => RootClass(type.Name))
            .Order(StringComparer.Ordinal)
        ];

    [Theory]
    [MemberData(nameof(EmptyStateHosts))]
    public async Task EachHostWithTheEmptyStateOffIsMarked(string rootClass)
    {
        var html = await RenderedView.RenderAsync<SilentView>();

        Assert.Contains(NoEmpty, RenderedView.FirstTag(RenderedView.From(html, rootClass)), StringComparison.Ordinal);
    }

    /// <summary>A host's stylesheet takes the shared rule, so no host centres, or hides, its empty state its own way.</summary>
    [Theory]
    [MemberData(nameof(EmptyStateHosts))]
    public void EachHostsStylesheetUsesTheSharedRule(string rootClass)
    {
        var stylesheet = File.ReadAllText(Path.Combine(RepositoryPaths.Root(), "src", "Platforms", "Web", "NE.Standard.UI.Web", "Client", "src", "styles", "components", $"{rootClass}.less"));

        Assert.Contains(".ui-empty-state-host(", stylesheet, StringComparison.Ordinal);
    }

    private static string RootClass(string typeName)
    {
        var name = typeName.EndsWith("Component", StringComparison.Ordinal) ? typeName[..^"Component".Length] : typeName;

        return "ui" + string.Concat(name.Select(static character => char.IsUpper(character) ? $"-{char.ToLowerInvariant(character)}" : character.ToString()));
    }

    /// <summary>An empty menu says nothing (#249) until its empty state is asked for, which then stands in its host in the author's words.</summary>
    [Fact]
    public async Task AMenuDrawsAnEmptyStateOnlyWhenAskedFor()
    {
        var silent = await RenderedView.RenderAsync<EmptyMenuView>();
        var worded = await RenderedView.RenderAsync<WordedMenuView>();

        Assert.DoesNotContain(WebAttributes.EmptyPlaceholder, silent, StringComparison.Ordinal);

        var host = RenderedView.From(worded, "ui-menu__host");

        Assert.Contains(WebAttributes.EmptyPlaceholder, host, StringComparison.Ordinal);
        Assert.Contains("No chats yet", host, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ByDefaultNoHostIsMarked()
    {
        var html = await RenderedView.RenderAsync<DefaultView>();

        Assert.DoesNotContain(NoEmpty, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachHostDrawingItsEmptyStateIsMarked()
    {
        var html = await RenderedView.RenderAsync<DefaultView>();

        foreach (var element in (string[])["ui-items-view", "ui-items-view__host", "ui-tree", "ui-tree__host", "ui-table", "ui-table__host"])
            Assert.Contains(WebAttributes.ItemsEmpty, RenderedView.FirstTag(RenderedView.From(html, element)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AHostWithRowsIsNotMarkedEmpty()
    {
        var html = await RenderedView.RenderAsync<FilledView>();

        Assert.DoesNotContain(WebAttributes.ItemsEmpty, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEmptyStatesTitleIsInFullInkAndItsDescriptionMuted()
    {
        var html = await RenderedView.RenderAsync<ExplainedView>();
        var at = html.IndexOf(WebAttributes.EmptyPlaceholder, StringComparison.Ordinal);

        Assert.True(at >= 0, "No empty state in the render.");

        // The title's colour is on the body that holds the title and its icon, the template's root inside the placeholder.
        var empty = html[at..];
        var title = RenderedView.FirstTag(RenderedView.From(empty, "ui-text"));
        var description = RenderedView.FirstTag(RenderedView.From(empty, "ui-text__description"));

        Assert.Contains("ui-color--on-background", title, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-color--muted", title, StringComparison.Ordinal);
        Assert.Contains("ui-color--muted", description, StringComparison.Ordinal);
    }

    private sealed class ExplainedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-explained";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent().SetItems([]).ConfigureDefaultEmptyTemplate(empty => empty.SetDescription("Add the first one."));
    }

    private sealed class SilentView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-off";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([]).SetShowEmptyTemplate(false))
                .AddChild(new TreeComponent().SetItems([]).SetShowEmptyTemplate(false))
                .AddChild(new TableComponent().SetItems([]).AddColumn("Name", new TextComponent()).SetShowEmptyTemplate(false))
                // The menu ahead of the tabs view, whose tab menu is a menu too.
                .AddChild(new MenuComponent().SetItems([]).ConfigureDefaultEmptyTemplate(empty => empty.SetTitle("No chats yet")).SetShowEmptyTemplate(false))
                .AddChild(new TabsViewComponent().SetItems([]).SetPageTemplate(new TextComponent()).SetShowEmptyTemplate(false))
                .AddChild(new RadioGroupComponent().SetOptions([]).SetShowEmptyTemplate(false))
                .AddChild(new KeyValueActionComponent().SetItems([]).SetShowEmptyTemplate(false));
    }

    private sealed class EmptyMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-menu";

        protected override IVisualComponent CreateContent()
            => new MenuComponent().SetItems([]);
    }

    private sealed class WordedMenuView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-menu-worded";

        protected override IVisualComponent CreateContent()
            => new MenuComponent().SetItems([]).ConfigureDefaultEmptyTemplate(empty => empty.SetTitle("No chats yet"));
    }

    private sealed class FilledView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-filled";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "one", Title = "One" }]))
                .AddChild(new TreeComponent().SetItems([new TreeNode { Id = "notes", Title = "Notes" }]))
                .AddChild(new TableComponent().AddTextColumn("Name", nameof(TextItem.Title)).SetItems([new TextItem { Id = "row", Title = "Row" }]));
    }

    private sealed class DefaultView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.empty-state-default";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent().SetItems([]))
                .AddChild(new TreeComponent().SetItems([]))
                .AddChild(new TableComponent().SetItems([]).AddColumn("Name", new TextComponent()));
    }
}
