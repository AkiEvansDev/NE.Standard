using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// An items view's FirstVisibleKey and LastVisibleKey: where one is bound, a hidden element of its own carries the binding and the
/// reader's kind, empty so the page always reports once; unbound, nothing is drawn and the page measures nothing.
/// </summary>
public sealed class ItemsVisibleKeyRenderTests
{
    [Fact]
    public async Task ABoundKeyDrawsItsOwnEmptyElementAndAnUnboundOneNone()
    {
        var html = await RenderedView.RenderAsync<FirstVisibleView>();
        var holder = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view__first-visible"));

        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.FirstVisibleKey}\"", holder, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-first-visible-key=\"", holder, StringComparison.Ordinal);
        Assert.Contains("hidden", holder, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.FirstVisibleKey + "=", holder, StringComparison.Ordinal);
        Assert.Equal(html.IndexOf("ui-items-view__first-visible", StringComparison.Ordinal), html.LastIndexOf("ui-items-view__first-visible", StringComparison.Ordinal));
        Assert.DoesNotContain("ui-items-view__last-visible", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundFootKeyDrawsItsOwnEmptyElementBesideTheTopOnes()
    {
        var html = await RenderedView.RenderAsync<LastVisibleView>();
        var holder = RenderedView.FirstTag(RenderedView.From(html, "ui-items-view__last-visible"));

        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.LastVisibleKey}\"", holder, StringComparison.Ordinal);
        Assert.Contains("data-ui-bind-last-visible-key=\"", holder, StringComparison.Ordinal);
        Assert.Contains("hidden", holder, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.LastVisibleKey + "=", holder, StringComparison.Ordinal);
        Assert.Contains("ui-items-view__first-visible", html, StringComparison.Ordinal);
    }

    internal sealed class FirstVisibleView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.items-first-visible";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .BindFirstVisibleKey(nameof(RenderedViewController.Key))
                    .SetItems([new TextItem { Id = "one", Title = "One" }])
                )
                .AddChild(new ItemsViewComponent().SetItems([new TextItem { Id = "two", Title = "Two" }]));
    }

    internal sealed class LastVisibleView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.items-last-visible";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .BindFirstVisibleKey(nameof(RenderedViewController.Key))
                .BindLastVisibleKey(nameof(RenderedViewController.Text))
                .SetItems([new TextItem { Id = "one", Title = "One" }]);
    }
}
