using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Html;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Renderers.Foundation;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>What a value can hold never fails the page, and what renders once per row is registered once per page.</summary>
public sealed class RenderResilienceTests
{
    [Theory]
    [InlineData("⭐")]
    [InlineData("#")]
    [InlineData("→")]
    public void AnIconNameWithNoGlyphCharacterWritesNothing(string icon)
    {
        HtmlContentBuilder builder = new();

        _ = builder.Element("span", target => IconValueRenderer.RenderIconValue(target, icon));

        using StringWriter writer = new();

        builder.WriteTo(writer);

        Assert.Equal("<span></span>", writer.ToString());
    }

    [Theory]
    [InlineData("⭐")]
    [InlineData("—")]
    public void AStandaloneIconWithNoGlyphCharacterCarriesNoMark(string icon)
    {
        HtmlContentBuilder builder = new();

        _ = builder.Element("span", parent => IconValueRenderer.RenderIcon(parent, icon));

        using StringWriter writer = new();

        builder.WriteTo(writer);

        Assert.Equal("<span><span class=\"ui-icon\" aria-hidden=\"true\"></span></span>", writer.ToString());
    }

    [Fact]
    public async Task AnIconValueThatDrawsNothingMarksNothingAndItsLiveMarksAskWhetherItDraws()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Text"] = "⭐" });

        (var html, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<SymbolIconView>(values);
        WebDomOperation[] operations = [.. metadata.PropertyDefinitions.SelectMany(static definition => definition.Operations)];

        // A symbol from data names no glyph: neither the icon's own mark nor the root's "an icon is here" is written.
        Assert.DoesNotContain("data-ui-icon", html, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextIcon, html, StringComparison.Ordinal);
        Assert.Contains(operations, static operation => operation.Name == WebAttributes.Icon && operation.Condition == WebValueCondition.DrawsIcon);
        Assert.Contains(operations, static operation => operation.Name == WebAttributes.TextIcon && operation.Condition == WebValueCondition.DrawsIcon);
        Assert.DoesNotContain(operations, static operation => operation.Name == WebAttributes.Icon && operation.Condition == WebValueCondition.HasText);
    }

    [Fact]
    public async Task AMutedColourIsTheMutedTextColourAndOnlyTheDefaultIsWrittenAsNothing()
    {
        var html = await RenderedView.RenderAsync<ColourView>();

        Assert.Contains("--ui-quote-color: var(--ui-text-muted)", html, StringComparison.Ordinal);
        Assert.Contains("--ui-selected-background: var(--ui-text-muted)", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("--ui-quote-color", StringSplitOptions.None).Length);
    }

    [Fact]
    public async Task ANestedListsValuesArePublishedPerRowByTheRowsAddress()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<NestedView>(new NamedRenderValues());

        Assert.Equal(2, metadata.ItemValues.Count);
        Assert.Equal(["a"], metadata.ItemValues[0].DynamicParameters);
        Assert.Equal(["a1", "a2"], metadata.ItemValues[0].Items.Select(static item => item.Key));
        Assert.Equal(["b"], metadata.ItemValues[1].DynamicParameters);
        Assert.Equal(["b1"], metadata.ItemValues[1].Items.Select(static item => item.Key));
    }

    [Fact]
    public async Task AnEmptyTemplatesCopyCarriesNoIdTheClientWouldClone()
    {
        var html = await RenderedView.RenderAsync<EmptyView>();
        var template = html[html.IndexOf("data-ui-empty-template", StringComparison.Ordinal)..];

        template = template[..template.IndexOf("</template>", StringComparison.Ordinal)];

        Assert.DoesNotContain(" id=\"", template, StringComparison.Ordinal);
        _ = Assert.Single(html.Split("-validation\" aria-live")[1..]);
    }

    [Fact]
    public async Task ANestedListsTemplateIsRegisteredOnce()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<NestedView>();

        Assert.Equal(metadata.ItemsTemplates.Count, metadata.ItemsTemplates.Select(static entry => entry.ComponentId).Distinct().Count());
        Assert.Equal(metadata.ItemsFilterSort.Count, metadata.ItemsFilterSort.Select(static entry => entry.ComponentId).Distinct().Count());
    }

    [Fact]
    public void TheStandardRenderersCanBeAddedTwice()
    {
        ServiceCollection services = new();

        _ = services.AddStandardRenderers();
        var count = services.Count;

        _ = services.AddStandardRenderers();

        Assert.Equal(count, services.Count);
    }

    [Fact]
    public async Task ControllerRenderReusesBaselineMetadataJsonAndPromotesWhenMutated()
    {
        NamedRenderValues firstValues = new(new Dictionary<string, object?> { ["Text"] = "Alpha" });
        NamedRenderValues secondValues = new(new Dictionary<string, object?> { ["Text"] = "Beta" });

        (_, WebRenderMetadata first) = await RenderedView.RenderResultAsync<SymbolIconView>(firstValues);
        (_, WebRenderMetadata second) = await RenderedView.RenderResultAsync<SymbolIconView>(secondValues);

        Assert.True(first.UsesUnmodifiedBaseline);
        Assert.False(first.CachedMetadataJson.IsEmpty);
        Assert.True(second.UsesUnmodifiedBaseline);
        Assert.Equal(WebShellRenderer.SerializeMetadata(first), WebShellRenderer.SerializeMetadata(second));

        second.CompileWarnings = ["dynamic warning"];

        Assert.False(second.UsesUnmodifiedBaseline);
        Assert.True(second.CachedMetadataJson.IsEmpty);
        Assert.Contains("dynamic warning", WebShellRenderer.SerializeMetadata(second), StringComparison.Ordinal);
        Assert.DoesNotContain("dynamic warning", WebShellRenderer.SerializeMetadata(first), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BaselineDeltaItemValuesAndWordsStayImmutableAndMatchFullSerialization()
    {
        NamedRenderValues values = new(new Dictionary<string, object?> { ["Text"] = "Alpha" });

        (_, WebRenderMetadata fastDelta) = await RenderedView.RenderResultAsync<SymbolIconView>(values);
        (_, WebRenderMetadata fastPromoted) = await RenderedView.RenderResultAsync<SymbolIconView>(values);

        UIComponentAddress hostAddress = new(new UIComponentId(1), ["row-1"]);
        WebRenderItemValue[] items = [new() { Key = "k1", Item = new TextItem { Id = "k1", Title = "First" } }];
        var usedPropertyId = fastDelta.PropertyDefinitions[0].PropertyId;

        // 1. Fast path: delta ItemValues + delta Words referencing an already-used PropertyId (`HasDeltaPropertyDefinitions == false`).
        fastDelta.RegisterItemValues(hostAddress, items);
        fastDelta.AddWord(new UIComponentId(2), usedPropertyId, ["row-1"], "greeting.key");

        Assert.True(fastDelta.UsesBaseline);
        Assert.False(fastDelta.UsesUnmodifiedBaseline);
        Assert.False(fastDelta.HasDeltaPropertyDefinitions);

        fastPromoted.CompileWarnings = ["temp"];
        fastPromoted.CompileWarnings = [];
        Assert.False(fastPromoted.UsesBaseline);
        fastPromoted.RegisterItemValues(hostAddress, items);
        fastPromoted.AddWord(new UIComponentId(2), usedPropertyId, ["row-1"], "greeting.key");

        Assert.Equal(WebShellRenderer.SerializeMetadata(fastPromoted), WebShellRenderer.SerializeMetadata(fastDelta));

        // 2. Expanded path: delta Word activates a baseline PropertyDefinition that was unused during static baseline render.
        (_, WebRenderMetadata expandedDelta) = await RenderedView.RenderResultAsync<SymbolIconView>(values);
        (_, WebRenderMetadata expandedPromoted) = await RenderedView.RenderResultAsync<SymbolIconView>(values);
        expandedDelta.RegisterItemValues(hostAddress, items);
        var unusedPropertyId = expandedDelta.ActiveBaseline!.AllPropertyDefinitions.First(definition => !expandedDelta.ActiveBaseline.UsedPropertyDefinitionIds.Contains(definition.PropertyId)).PropertyId;
        expandedDelta.AddWord(new UIComponentId(2), unusedPropertyId, ["row-1"], "unused.prop.key");

        Assert.True(expandedDelta.UsesBaseline);
        Assert.True(expandedDelta.HasDeltaPropertyDefinitions);

        expandedPromoted.CompileWarnings = ["temp"];
        expandedPromoted.CompileWarnings = [];
        expandedPromoted.RegisterItemValues(hostAddress, items);
        expandedPromoted.AddWord(new UIComponentId(2), unusedPropertyId, ["row-1"], "unused.prop.key");

        Assert.Equal(WebShellRenderer.SerializeMetadata(expandedPromoted), WebShellRenderer.SerializeMetadata(expandedDelta));
    }

    internal sealed class ColourView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-colours";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ParagraphComponent().SetDescription("Quoted").SetShowQuoteLine(true).SetQuoteLineColor(UIThemeColor.Muted))
                .AddChild(new ParagraphComponent().SetDescription("Inherits").SetShowQuoteLine(true).SetQuoteLineColor(UIThemeColor.Default))
                .AddChild(new ItemsViewComponent().SetSelectionStyle(UISelectionStyle.Ground(UIThemeColor.Muted)).SetItems([new TextItem { Id = "1", Title = "One" }]));
    }

    internal sealed class SymbolIconView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-symbol-icon";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new IconComponent().Bind(IconComponent.IconProperty, nameof(RenderedViewController.Text)))
                .AddChild(new ButtonComponent().Bind(ITextBaseComponent.IconProperty, nameof(RenderedViewController.Text)).SetTitle("Star"));
    }

    internal sealed class EmptyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-empty";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent().SetEmptyTemplate(new TextInputComponent().SetTitle("Nothing yet").Required("Needed"));
    }

    internal sealed class NestedView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.render-nested";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetTemplate(new ItemsViewComponent().BindItems(nameof(MenuItem.Items), UIBindingScope.Relative).FilterBy(nameof(MenuItem.Title), UIComparisonOperator.LikeIgnoreCase, "a"))
                .SetItems([Group("a", "a1", "a2"), Group("b", "b1")]);

        private static MenuItem Group(string id, params string[] children)
        {
            MenuItem group = new() { Id = id, Title = id };

            foreach (var child in children)
                group.Items.Add(new MenuItem { Id = child, Title = child });

            return group;
        }
    }
}
