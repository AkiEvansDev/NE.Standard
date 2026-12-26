using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>What an item refuses its host becomes marks on its row, written on the first paint from the item itself.</summary>
public sealed class ItemAbilitiesRenderTests
{
    private const string NestedRoute = "/nested-abilities";

    [Fact]
    public async Task AnItemsRefusalsAreMarksOnItsRow()
    {
        var html = await RenderedView.RenderAsync<AbilitiesView>();
        var row = RowOf(html, "fixed");

        Assert.Contains("data-ui-unselectable", row, StringComparison.Ordinal);
        Assert.Contains("data-ui-undraggable", row, StringComparison.Ordinal);
        Assert.Contains("data-ui-unremovable", row, StringComparison.Ordinal);
        Assert.Contains("data-ui-unrenamable", row, StringComparison.Ordinal);
        Assert.Contains("data-ui-no-context-menu", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnItemThatRefusesNothingCarriesNoMark()
    {
        var html = await RenderedView.RenderAsync<AbilitiesView>();
        var row = RowOf(html, "free");

        Assert.DoesNotContain("data-ui-un", row, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-no-context-menu", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OnlyTheAbilityTheItemTurnsOffIsMarked()
    {
        var html = await RenderedView.RenderAsync<AbilitiesView>();
        var row = RowOf(html, "kept");

        Assert.Contains("data-ui-unremovable", row, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-unselectable", row, StringComparison.Ordinal);
    }

    /// <summary>#106's shape: a nested list's template takes its drag from the controller, and the first paint marks the nested row.</summary>
    [Fact]
    public async Task ARootBoundAbilityOnANestedListsTemplateIsMarkedOnTheFirstPaint()
    {
        var html = await RenderHydratedAsync();

        Assert.Contains("data-ui-undraggable", RowRootOf(html, "child"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-undraggable", RowRootOf(html, "group"), StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the template root inside the row the key names, the element a template's ability marks.</summary>
    private static string RowRootOf(string html, string key)
        => RenderedView.FirstTag(html[html.IndexOf('<', html.IndexOf($"data-ui-key=\"{key}\"", StringComparison.Ordinal), StringComparison.Ordinal)..]);

    /// <summary>The opening tag of the row the key names: the wrapper the items host writes around a template of the application's own.</summary>
    private static string RowOf(string html, string key)
        => RenderedView.FirstTag(html[html.LastIndexOf('<', html.IndexOf($"data-ui-key=\"{key}\"", StringComparison.Ordinal), StringComparison.Ordinal)..]);

    /// <summary>The page as its route serves it: rendered, then painted with the values its runtime's attach holds.</summary>
    private static async Task<string> RenderHydratedAsync()
    {
        using ServiceProvider provider = RenderedView.CreateProvider<NestedWebStartup, NestedUIStartup>();

        IUIHost host = provider.GetRequiredService<IUIHost>();
        IWebViewRenderer renderer = provider.GetRequiredService<IWebViewRenderer>();
        UIViewResolution resolution = await RenderedView.ResolveAsync(provider, NestedRoute).ConfigureAwait(true);

        WebCachedViewRender render = await WebEndpointRouteBuilderExtensions.GetOrRenderViewAsync(resolution, renderer, provider.GetRequiredService<IWebViewRenderCache>(), TestContext.Current.CancellationToken).ConfigureAwait(true);
        WebPageWords words = WebPageWords.For(provider.GetRequiredService<UIApplication>(), resolution, provider.GetServices<IUIStringsSource>());
        WebHydration hydration = await WebHydration.PrepareAsync(host, resolution, render, words, TestContext.Current.CancellationToken).ConfigureAwait(true);

        return RenderedView.Write(renderer.Render(resolution, hydration.Values));
    }

    internal sealed class AbilitiesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.item-abilities";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetTemplate(new ButtonComponent().SetTitle("Open"))
                .SetItems(
                [
                    new TextItem { Id = "fixed", Title = "Fixed", CanSelect = false, CanDrag = false, CanRemove = false, CanRename = false, CanShowContextMenu = false },
                    new TextItem { Id = "free", Title = "Free" },
                    new TextItem { Id = "kept", Title = "Kept", CanRemove = false, CanSelect = true }
                ]);
    }

    private sealed class NestedUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => _ = application.Route<NestedAbilitiesView, NestedAbilitiesController>(NestedRoute, static route => route.AllowAnonymous());
    }

    private sealed class NestedWebStartup : WebStartupBase<NestedUIStartup>;

    private sealed class NestedAbilitiesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.nested-abilities";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent("groups")
                .BindItems(nameof(NestedAbilitiesController.Groups))
                .SetTemplate(new ItemsViewComponent("children")
                    .BindItems(nameof(NestedAbilityGroup.Children), UIBindingScope.Relative)
                    .SetDraggable(true)
                    .SetTemplate(new DefaultTextTemplate(binds: true).Bind(IItemAbilitiesComponent.CanDragProperty, nameof(NestedAbilitiesController.CanEdit), UIBindingScope.Root))
                );
    }
}

/// <summary>A row holding a list of its own.</summary>
internal sealed partial class NestedAbilityGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Children { get; } = [new TextItem { Id = "child", Title = "Child" }];
}

internal sealed partial class NestedAbilitiesController : UIControllerBase
{
    [RecursiveMember]
    public partial bool CanEdit { get; set; }

    [RecursiveMember(false)]
    public RecursiveCollection<NestedAbilityGroup> Groups { get; } = [new NestedAbilityGroup("group")];
}
