using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A composite's root — a tree, an items view, a table, a command bar, a menu — takes the name its <c>AccessibleName</c> gives it; a
/// progress bar is named by its title or that name over it; a spinner by its words, that name, or the framework's "Loading".
/// </summary>
public sealed class CompositeNamesRenderTests
{
    [Theory]
    [InlineData("tree", "role=\"tree\"")]
    [InlineData("list", "role=\"list\"")]
    [InlineData("table", "role=\"table\"")]
    [InlineData("bar", "role=\"toolbar\"")]
    [InlineData("sidebar", "role=\"group\"")]
    public async Task AHostsRootTakesItsAccessibleName(string name, string role)
    {
        var root = RenderedView.NamedTag(await RenderedView.RenderAsync<NamedHostsView>(), name);

        Assert.Contains(role, root, StringComparison.Ordinal);
        Assert.Contains($"aria-label=\"Named {name}\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUnnamedSidebarMenuHasNoRoleToStandOn()
    {
        var root = RenderedView.NamedTag(await RenderedView.RenderAsync<NamedHostsView>(), "plain-sidebar");

        Assert.DoesNotContain("role=", root, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProgressBarIsNamedByItsTitleOrItsAccessibleNameOverIt()
    {
        var html = await RenderedView.RenderAsync<IndicatorsView>();

        Assert.Contains("aria-label=\"Uploading\"", RenderedView.NamedTag(html, "titled-bar"), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Upload of report.pdf\"", RenderedView.NamedTag(html, "named-bar"), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=\"Uploading\"", RenderedView.NamedTag(html, "named-bar"), StringComparison.Ordinal);
    }

    /// <summary>A pushed title renames only the bar its title names: an author's name is not the title's to overwrite.</summary>
    [Fact]
    public async Task APushedTitleRenamesOnlyABarItsTitleNames()
    {
        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<IndicatorsView>();
        WebDomOperation label = metadata.PropertyDefinitions
            .Single(definition => definition.ComponentTypeKey == ProgressComponent.ComponentTypeKey && definition.PropertyName == "Title")
            .Operations.Single(operation => operation.Name == "aria-label");

        Assert.Equal($"[{TextContentRendererBase.LabelledAttribute}]", label.Target);
        Assert.True(label.Optional);
        Assert.Contains(TextContentRendererBase.LabelledAttribute, RenderedView.NamedTag(html, "titled-bar"), StringComparison.Ordinal);
        Assert.DoesNotContain(TextContentRendererBase.LabelledAttribute, RenderedView.NamedTag(html, "named-bar"), StringComparison.Ordinal);
        Assert.DoesNotContain(TextContentRendererBase.LabelledAttribute, RenderedView.NamedTag(html, "bound-named-bar"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnUntitledSpinnerSaysLoadingAndATitledOneItsWords()
    {
        var html = await RenderedView.RenderAsync<IndicatorsView>();

        Assert.Contains("aria-label=\"Loading\"", RenderedView.NamedTag(html, "untitled-spinner"), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label", RenderedView.NamedTag(html, "titled-spinner"), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Fetching mail\"", RenderedView.NamedTag(html, "named-spinner"), StringComparison.Ordinal);
        Assert.DoesNotContain("Loading", RenderedView.NamedTag(html, "named-spinner"), StringComparison.Ordinal);
    }

    internal sealed class NamedHostsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.composite-names";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TreeComponent("tree").SetAccessibleName("Named tree").SetItems([new TreeNode { Id = "n", Title = "Node" }]))
                .AddChild(new ItemsViewComponent("list").SetAccessibleName("Named list").SetItems([new TextItem { Id = "a", Title = "A" }]))
                .AddChild(new TableComponent("table").SetAccessibleName("Named table").AddTextColumn("Name", nameof(TextItem.Title)).SetItems([new TextItem { Id = "r", Title = "Row" }]))
                .AddChild(new CommandBarComponent("bar").SetAccessibleName("Named bar").SetItems([new ButtonItem { Id = "save", Title = "Save" }]))
                .AddChild(new MenuComponent("sidebar").SetAccessibleName("Named sidebar").SetItems([new MenuItem { Id = "home", Title = "Home", Url = "/" }]))
                .AddChild(new MenuComponent("plain-sidebar").SetItems([new MenuItem { Id = "home", Title = "Home", Url = "/" }]));
    }

    internal sealed class IndicatorsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.indicator-names";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ProgressComponent("titled-bar").SetTitle("Uploading").SetValue(40))
                .AddChild(new ProgressComponent("named-bar").SetTitle("Uploading").SetAccessibleName("Upload of report.pdf").SetValue(40))
                .AddChild(new ProgressComponent("bound-named-bar").Bind(ProgressComponent.TitleProperty, nameof(RenderedViewController.Text)).SetAccessibleName("Upload of report.pdf").SetValue(40))
                .AddChild(new SpinnerComponent("untitled-spinner"))
                .AddChild(new SpinnerComponent("titled-spinner").SetTitle("Syncing"))
                .AddChild(new SpinnerComponent("named-spinner").SetAccessibleName("Fetching mail"));
    }
}
