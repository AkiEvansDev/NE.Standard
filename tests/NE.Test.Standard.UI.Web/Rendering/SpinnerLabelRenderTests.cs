using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>A spinner without a visible title or AccessibleName carries the framework's loading label, including while a bound Title is empty.</summary>
public sealed class SpinnerLabelRenderTests
{
    [Fact]
    public async Task AnUntitledOrBlankBoundSpinnerCarriesTheLoadingLabel()
    {
        var html = await RenderedView.RenderAsync<SpinnerView>();

        var untitled = RenderedView.NamedTag(html, "untitled");
        var boundNull = RenderedView.NamedTag(html, "bound-title");
        var titled = RenderedView.NamedTag(html, "static-title");
        var named = RenderedView.NamedTag(html, "accessible-name");

        Assert.Contains("data-ui-labelled", untitled, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Loading\"", untitled, StringComparison.Ordinal);

        Assert.Contains("data-ui-labelled", boundNull, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Loading\"", boundNull, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-spinner-title", boundNull, StringComparison.Ordinal);

        Assert.Contains("data-ui-labelled", titled, StringComparison.Ordinal);
        Assert.Contains("data-ui-spinner-title", titled, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=", titled, StringComparison.Ordinal);

        Assert.DoesNotContain("data-ui-labelled", named, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Syncing items\"", named, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABoundSpinnerWithWordsDropsTheFallbackLabelOnFirstPaint()
    {
        CompiledView compiled = await RenderedView.CompileAsync<SpinnerView>();
        UIPropertyAddress titleAddress = new(compiled.Graph.GetRequiredComponentId("bound-title"), SpinnerComponent.TitleProperty);
        var html = await RenderedView.RenderAsync<SpinnerView>(new SingleValue(titleAddress, "Saving changes"));
        var boundTitled = RenderedView.NamedTag(html, "bound-title");

        Assert.Contains("data-ui-labelled", boundTitled, StringComparison.Ordinal);
        Assert.Contains("data-ui-spinner-title", boundTitled, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-label=", boundTitled, StringComparison.Ordinal);
    }

    private sealed class SingleValue(UIPropertyAddress address, object? value) : IWebRenderValues
    {
        public bool TryGetValue(UIPropertyAddress candidate, out object? result)
        {
            var matches = candidate == address;

            result = matches ? value : null;
            return matches;
        }

        public bool TryGetItems(UIComponentAddress component, out IReadOnlyList<object?> items)
        {
            items = [];
            return false;
        }
    }

    private sealed class SpinnerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.spinner-labels";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SpinnerComponent("untitled"))
                .AddChild(new SpinnerComponent("bound-title").BindTitle(nameof(RenderedViewController.Text)))
                .AddChild(new SpinnerComponent("static-title").SetTitle("Working"))
                .AddChild(new SpinnerComponent("accessible-name").SetAccessibleName("Syncing items"));
    }
}
