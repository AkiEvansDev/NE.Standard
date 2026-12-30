using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// Verifies <see cref="ITooltipComponent.TooltipTitleProperty"/>, <see cref="ITooltipComponent.TooltipImageProperty"/>, composite row stamping
/// (<c>Tooltip</c>, <c>ContextMenu</c>, <c>ActionBar</c>, <c>ShowContextMenuButton</c>), and <c>ConfigureDefaultTemplate</c> across collection hosts.
/// </summary>
public sealed partial class CardTooltipAndRowRenderTests
{
    [Fact]
    public async Task CardTooltipAttributesRenderAndRejectUnsafeImageUrls()
    {
        var html = await RenderedView.RenderAsync<CardTooltipView>();

        var safe = TagOf(html, "safe-card");
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Ferrium Ore\"", safe, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/ferrium.png\"", safe, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipImagePlacement, safe, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"Refined in a **Smelter**.\"", safe, StringComparison.Ordinal);

        var topCard = TagOf(html, "top-card");
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/night.png\"", topCard, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImagePlacement}=\"top\"", topCard, StringComparison.Ordinal);

        var unsafeCard = TagOf(html, "unsafe-card");
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Bad Image\"", unsafeCard, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipImage, unsafeCard, StringComparison.Ordinal);

        var iconButton = TagOf(html, "icon-title-only");
        Assert.Contains("aria-label=\"Originium Catalyst\"", iconButton, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TableAndItemsViewStampRowContextMenusActionBarsAndMoreButtons()
    {
        var html = await RenderedView.RenderAsync<CardTooltipView>();
        var table = RenderedView.From(html, "ui-table");

        Assert.Contains(WebClassNames.TableRowMore, table, StringComparison.Ordinal);

        var rowAt = table.IndexOf("data-ui-key=\"ore\"", StringComparison.Ordinal);
        Assert.True(rowAt >= 0);

        var rowTag = RenderedView.FirstTag(table[table.LastIndexOf('<', rowAt, StringComparison.Ordinal)..]);
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Originium Ore\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/originium.png\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"High-energy mineral.\"", rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipPlacement}=\"right\"", rowTag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuOwner, rowTag, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ContextMenuLater, rowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ActionBar}=\"end\"", rowTag, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.RowMore, table, StringComparison.Ordinal);

        var itemsView = RenderedView.From(html, "ui-items-view");
        Assert.Contains("role=\"list\"", itemsView, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.TextWithMore, itemsView, StringComparison.Ordinal);
        Assert.Contains(WebClassNames.TextMore, itemsView, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigureDefaultTemplateWorksAcrossAllCollectionHosts()
    {
        SelectComponent select = new SelectComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        MultiSelectComponent multi = new MultiSelectComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        RadioGroupComponent radios = new RadioGroupComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        BreadcrumbsComponent crumbs = new BreadcrumbsComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        ButtonGroupComponent group = new ButtonGroupComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        CommandBarComponent bar = new CommandBarComponent().ConfigureDefaultTemplate(t => t.SetTooltipPlacement(UIPopupPlacement.Right));
        TabsViewComponent tabs = new TabsViewComponent().ConfigureDefaultTemplate(t => t.SetEnabled(false));

        Assert.Equal(UIPopupPlacement.Right, select.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, multi.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, radios.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, crumbs.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, group.Template?.TooltipPlacement);
        Assert.Equal(UIPopupPlacement.Right, bar.Template?.TooltipPlacement);
        Assert.Equal(false, tabs.Template?.Enabled);
    }

    [Fact]
    public async Task ConfigureDefaultRowAppliesTooltipImagePlacementToCustomRowModelsWithoutProperty()
    {
        var staticHtml = await RenderedView.RenderAsync<CustomRowTooltipStaticView>();

        var customStaticTable = RenderedView.From(staticHtml, "ui-table");
        var customRowTag = RowTag(customStaticTable, "alloy");
        Assert.Contains($"{WebAttributes.TooltipTitle}=\"Ferrium Alloy\"", customRowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/alloy.png\"", customRowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.Tooltip}=\"Smelted plate.\"", customRowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipImagePlacement}=\"top\"", customRowTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TooltipPlacement}=\"right\"", customRowTag, StringComparison.Ordinal);

        var secondTableStart = staticHtml.IndexOf($"{WebAttributes.Name}=\"override-recipes\"", StringComparison.Ordinal);
        Assert.True(secondTableStart >= 0);
        var overrideTable = staticHtml[secondTableStart..];
        Assert.Contains($"{WebAttributes.TooltipImagePlacement}=\"top\"", RowTag(overrideTable, "default-top"), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TooltipImagePlacement, RowTag(overrideTable, "explicit-start"), StringComparison.Ordinal);

        CancellationToken ct = TestContext.Current.CancellationToken;
        WebApplication app = WebTestHostStart.Build<CustomRowTooltipWebStartup, CustomRowTooltipUIStartup>();

        try
        {
            await WebTestHostStart.StartAsync(app);
            TestServer server = app.GetTestServer();

            using (HttpClient http = server.CreateClient())
            using (HttpRequestMessage request = new(HttpMethod.Get, new Uri("/custom-row-tooltips", UriKind.Relative)))
            {
                request.Headers.Add("Sec-Fetch-Dest", "document");
                using HttpResponseMessage response = await http.SendAsync(request, ct);
                _ = response.EnsureSuccessStatusCode();
                var boundSsrHtml = await response.Content.ReadAsStringAsync(ct);

                var boundRowTag = RowTag(RenderedView.From(boundSsrHtml, "ui-table"), "bound-alloy");
                Assert.Contains($"{WebAttributes.TooltipTitle}=\"Bound Ferrium\"", boundRowTag, StringComparison.Ordinal);
                Assert.Contains($"{WebAttributes.TooltipImage}=\"/images/bound-alloy.png\"", boundRowTag, StringComparison.Ordinal);
                Assert.Contains($"{WebAttributes.TooltipImagePlacement}=\"top\"", boundRowTag, StringComparison.Ordinal);
                Assert.Contains($"{WebAttributes.TooltipPlacement}=\"right\"", boundRowTag, StringComparison.Ordinal);
            }

            RemoteUIClientSession session = new(new Uri("http://localhost"), server.CreateHandler, HttpTransportType.LongPolling);

            try
            {
                UIClientPage page = await session.OpenPageAsync("/custom-row-tooltips", cancellationToken: ct);
                UIClientComponent? rowSlot = page.Component("bound-table").Row("bound-alloy").Slot(TemplateNames.Row);
                Assert.NotNull(rowSlot);
                Assert.Equal(UITooltipImagePlacement.Top, rowSlot.Get<UITooltipImagePlacement>(ITooltipComponent.TooltipImagePlacementProperty));
                Assert.Equal(UIPopupPlacement.Right, rowSlot.Get<UIPopupPlacement>(ITooltipComponent.TooltipPlacementProperty));
            }
            finally
            {
                await session.DisposeAsync();
            }
        }
        finally
        {
            await WebTestHostStart.StopAndDisposeAsync(app);
        }
    }

    private static string RowTag(string html, string key)
    {
        var rowAt = html.IndexOf($"data-ui-key=\"{key}\"", StringComparison.Ordinal);
        Assert.True(rowAt >= 0, $"Row '{key}' was not found.");
        return RenderedView.FirstTag(html[html.LastIndexOf('<', rowAt, StringComparison.Ordinal)..]);
    }

    private static string TagOf(string html, string name)
    {
        var at = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);
        Assert.True(at >= 0);
        return RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]);
    }

    internal sealed class CardTooltipView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-card-tooltip-and-row";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("safe-card")
                    .SetTitle("Ferrium")
                    .SetTooltipTitle("Ferrium Ore")
                    .SetTooltipImage("/images/ferrium.png")
                    .SetTooltip("Refined in a **Smelter**.")
                )
                .AddChild(new TextComponent("top-card")
                    .SetTitle("Top Card")
                    .SetTooltipTitle("Night Relay")
                    .SetTooltipImage("/images/night.png")
                    .SetTooltipImagePlacement(UITooltipImagePlacement.Top)
                    .SetTooltip("Centered preview.")
                )
                .AddChild(new TextComponent("unsafe-card")
                    .SetTitle("Unsafe")
                    .SetTooltipTitle("Bad Image")
                    .SetTooltipImage("javascript:alert(1)")
                )
                .AddChild(new ButtonComponent("icon-title-only")
                    .SetIcon("bolt")
                    .SetTooltipTitle("Originium Catalyst")
                )
                .AddChild(new TableComponent("recipes")
                    .ConfigureDefaultRow(row => row
                        .SetTooltipPlacement(UIPopupPlacement.Right)
                        .SetContextMenu(new MenuComponent().AddItem(new MenuItem { Id = "inspect", Title = "Inspect", InActionBar = true }))
                        .SetActionBar(UIActionBarAlignment.End)
                        .SetShowContextMenuButton(true)
                    )
                    .AddTextColumn("Material", nameof(TextItem.Title))
                    .SetItems([
                        new TextItem
                        {
                            Id = "ore",
                            Title = "Originium",
                            TooltipTitle = "Originium Ore",
                            TooltipImage = "/images/originium.png",
                            Tooltip = "High-energy mineral."
                        }
                    ])
                )
                .AddChild(new ItemsViewComponent("feed")
                    .SetSelectionMode(UISelectionMode.One)
                    .ConfigureDefaultTemplate(row => row
                        .SetContextMenu(new MenuComponent().AddItem(new MenuItem { Id = "pin", Title = "Pin" }))
                        .SetShowContextMenuButton(true)
                    )
                    .SetItems([new TextItem { Id = "n1", Title = "First note" }])
                );
    }

    internal sealed partial class CustomAlloyRow : RecursiveObservable, IBindableItem
    {
        [RecursiveMember(false)]
        public required string Id { get; init; }

        [RecursiveMember]
        public partial string? Name { get; set; }

        [RecursiveMember]
        public partial string? Thumb { get; set; }

        [RecursiveMember]
        public partial string? Summary { get; set; }
    }

    internal sealed class CustomRowTooltipStaticView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-custom-row-card-tooltip-static";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TableComponent("custom-recipes")
                    .ConfigureDefaultRow(row => row
                        .BindTooltipTitle<CustomAlloyRow>(static r => r.Name, UIBindingScope.Relative)
                        .BindTooltipImage<CustomAlloyRow>(static r => r.Thumb, UIBindingScope.Relative)
                        .BindTooltip<CustomAlloyRow>(static r => r.Summary, UIBindingScope.Relative)
                        .SetTooltipImagePlacement(UITooltipImagePlacement.Top)
                        .SetTooltipPlacement(UIPopupPlacement.Right)
                    )
                    .AddTextColumn("Material", nameof(CustomAlloyRow.Name))
                    .SetItems([
                        new CustomAlloyRow
                        {
                            Id = "alloy",
                            Name = "Ferrium Alloy",
                            Thumb = "/images/alloy.png",
                            Summary = "Smelted plate."
                        }
                    ])
                )
                .AddChild(new TableComponent("override-recipes")
                    .ConfigureDefaultRow(row => row.SetTooltipImagePlacement(UITooltipImagePlacement.Top))
                    .AddTextColumn("Material", nameof(TextItem.Title))
                    .SetItems([
                        new TextItem { Id = "default-top", Title = "Top by default", TooltipImage = "/images/top.png" },
                        new TextItem { Id = "explicit-start", Title = "Start override", TooltipImage = "/images/start.png", TooltipImagePlacement = UITooltipImagePlacement.Start }
                    ])
                );
    }

    internal sealed partial class CustomRowTooltipController : UIControllerBase
    {
        [RecursiveMember]
        public partial IReadOnlyList<CustomAlloyRow>? Rows { get; set; }

        public CustomRowTooltipController()
        {
            Rows =
            [
                new CustomAlloyRow
                {
                    Id = "bound-alloy",
                    Name = "Bound Ferrium",
                    Thumb = "/images/bound-alloy.png",
                    Summary = "Controller row."
                }
            ];
        }
    }

    internal sealed class CustomRowTooltipBoundView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-custom-row-card-tooltip-bound";

        protected override IVisualComponent CreateContent()
            => new TableComponent("bound-table")
                .ConfigureDefaultRow(row => row
                    .BindTooltipTitle<CustomAlloyRow>(static r => r.Name, UIBindingScope.Relative)
                    .BindTooltipImage<CustomAlloyRow>(static r => r.Thumb, UIBindingScope.Relative)
                    .BindTooltip<CustomAlloyRow>(static r => r.Summary, UIBindingScope.Relative)
                    .SetTooltipImagePlacement(UITooltipImagePlacement.Top)
                    .SetTooltipPlacement(UIPopupPlacement.Right)
                )
                .AddTextColumn("Material", nameof(CustomAlloyRow.Name))
                .BindItems<CustomRowTooltipController>(static c => c.Rows);
    }

    private sealed class CustomRowTooltipUIStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
            => application.Route<CustomRowTooltipBoundView, CustomRowTooltipController>("/custom-row-tooltips");
    }

    private sealed class CustomRowTooltipWebStartup : WebStartupBase<CustomRowTooltipUIStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => _ = services
                .AddStandardRenderers()
                .Configure<WebEndpointOptions>(static options => options.EnableClientViewEndpoint = true);
    }
}
