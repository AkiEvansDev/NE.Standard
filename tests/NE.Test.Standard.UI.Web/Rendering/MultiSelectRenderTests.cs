using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A multi-select is the select's shell holding a chip per chosen option: drawn on the first paint in option order by default (or chosen
/// order when asked), its value a JSON list on the root and on the one input the value binding reads, its list a listbox that takes several;
/// taking free text, an entry after the chips is the combobox, and a key no option has is a chip of its own words.
/// </summary>
public sealed class MultiSelectRenderTests
{
    [Fact]
    public async Task TheRootWearsTheSelectsShellAndCarriesTheChosenKeys()
    {
        var root = RenderedView.FirstTag(await ComponentAsync("days"));

        Assert.Contains("class=\"ui-multi-select ui-select", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectedKeys}=\"[&quot;wed&quot;,&quot;mon&quot;]\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectMax}=\"2\"", root, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.Clearable, root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChipStandsForEachChosenOptionInOptionOrderByDefaultAndChosenOrderWhenAsked()
    {
        var optionOrdered = Chips(await ComponentAsync("days"));
        var chosenField = await ComponentAsync("days-chosen");
        var chosenOrdered = Chips(chosenField);

        Assert.Equal(["mon", "wed"], optionOrdered);
        Assert.Contains($"{WebAttributes.SelectOrder}=\"chosen\"", RenderedView.FirstTag(chosenField), StringComparison.Ordinal);
        Assert.Equal(["wed", "mon"], chosenOrdered);
    }

    [Fact]
    public async Task ThePlaceholderHidesWhileAChipStandsAndShowsWithNone()
    {
        var chosen = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("days"), "ui-select__placeholder"));
        var empty = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("empty"), "ui-select__placeholder"));

        Assert.Contains("display: none", chosen, StringComparison.Ordinal);
        Assert.DoesNotContain("display", empty, StringComparison.Ordinal);
        Assert.Empty(Chips(await ComponentAsync("empty")));
    }

    [Fact]
    public async Task TheChipsHostSaysAChipStandsWhichTheClearReads()
    {
        var chosen = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("days"), "ui-multi-select__chips"));
        var stray = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("stray"), "ui-multi-select__chips"));
        var empty = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("empty"), "ui-multi-select__chips"));

        Assert.Contains(WebAttributes.SelectChips, chosen, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SelectChips, stray, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SelectChips, empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFreeTextFieldsPlaceholderComesAfterItsEntryWhichItReadsAsASibling()
    {
        var field = await ComponentAsync("first");

        Assert.True(field.IndexOf("ui-multi-select__entry", StringComparison.Ordinal) < field.IndexOf("ui-select__placeholder", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheValueInputIsReadAsAListOfChosenKeys()
    {
        var input = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("days"), "ui-select__value-input"));

        Assert.Contains("type=\"hidden\"", input, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.ValueHolder, input, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.SelectedKeys}\"", input, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectedKeys}=\"[&quot;wed&quot;,&quot;mon&quot;]\"", input, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryOptionSaysWhetherItIsChosenOnTheFirstPaint()
    {
        var field = await ComponentAsync("days");

        Assert.Contains("data-ui-key=\"mon\" role=\"option\" tabindex=\"-1\" aria-selected=\"true\"", field, StringComparison.Ordinal);
        Assert.Contains("data-ui-key=\"tue\" role=\"option\" tabindex=\"-1\" aria-selected=\"false\"", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReadOnlyFieldSaysSoAndStaysFocusable()
    {
        var trigger = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("fixed"), "ui-select__trigger"));

        Assert.Contains("aria-readonly=\"true\"", trigger, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("disabled", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACaptionInsideStandsInTheField()
    {
        var field = await ComponentAsync("fixed");
        var trigger = field.IndexOf("ui-select__trigger", StringComparison.Ordinal);
        var header = field.IndexOf("ui-input__header", StringComparison.Ordinal);

        Assert.Contains("ui-input--title-inside", RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.Contains("ui-input--small", RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.True(trigger >= 0 && header > trigger, "The caption is not inside the field.");
    }

    [Fact]
    public async Task AClientBuiltOptionIsTheRoleTheServersAre()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<MultiSelectView>();

        Assert.Contains(metadata.ItemsTemplates, static entry => entry.ItemWrapperRole == "option" && entry.AnnouncesSelection && entry.ItemWrapperClassName == "ui-select__option");
    }

    [Fact]
    public async Task AnOptionWithABlankTitleShowsItsKey()
    {
        var field = await ComponentAsync("blank");

        Assert.Equal(["sat"], Chips(field));
        Assert.Contains(">sat</span>", RenderedView.From(field, "ui-multi-select__chip-label"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldTakingFreeTextMakesItsEntryTheComboboxInTheBoxsPlace()
    {
        var field = await ComponentAsync("tags");
        var trigger = RenderedView.FirstTag(RenderedView.From(field, "ui-select__trigger"));
        var entry = RenderedView.FirstTag(RenderedView.From(field, "ui-multi-select__entry"));

        Assert.Contains(WebAttributes.SelectFreeText, RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.DoesNotContain("role=", trigger, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex", trigger, StringComparison.Ordinal);
        Assert.StartsWith("<input", entry, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", entry, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"listbox\"", entry, StringComparison.Ordinal);
        Assert.Contains("aria-autocomplete=\"list\"", entry, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Labels\"", entry, StringComparison.Ordinal);
        Assert.Contains("autocomplete=\"off\"", entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EnterTakingTheFirstSuggestionIsSaidOnTheRootAndTheTypedTextIsNot()
    {
        Assert.Contains($"{WebAttributes.SelectTagEntry}=\"first-suggestion\"", RenderedView.FirstTag(await ComponentAsync("first")), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SelectTagEntry, RenderedView.FirstTag(await ComponentAsync("tags")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AKeyTheReaderTypedIsAChipOfItsOwnWords()
    {
        var field = await ComponentAsync("tags");

        Assert.Equal(["mon", "roadmap"], Chips(field));
        Assert.Contains(">roadmap</span>", field[field.IndexOf($"{WebAttributes.SelectChip}=\"roadmap\"", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFieldOfOptionsAloneDrawsNoEntryAndNoChipForAKeyNoOptionHas()
    {
        var field = await ComponentAsync("days");

        Assert.DoesNotContain("ui-multi-select__entry", field, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SelectFreeText, RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.Empty(Chips(await ComponentAsync("stray")));
    }

    [Fact]
    public async Task AReadOnlyFreeTextEntrySaysSo()
    {
        var entry = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("fixed-tags"), "ui-multi-select__entry"));

        Assert.Contains("aria-readonly=\"true\"", entry, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARuleEveryTagMustMatchTravelsAsItsOwnOperator()
    {
        (_, WebRenderMetadata metadata) = await RenderedView.RenderResultAsync<MultiSelectView>();

        WebRenderValidationMetadata rule = Assert.Single(metadata.Validations, static rule => rule.Operator == UIComparisonOperator.RegexEach);

        Assert.Equal(@"^\S{2,}$", rule.Value);
    }

    /// <summary>The render from the component's root, found by its authored id, to the end of the page.</summary>
    private static async Task<string> ComponentAsync(string name)
    {
        var html = await RenderedView.RenderAsync<MultiSelectView>().ConfigureAwait(true);
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf("class=\"ui-multi-select ", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    private static string[] Chips(string field)
    {
        const string marker = $"{WebAttributes.SelectChip}=\"";

        return [.. field.Split(marker).Skip(1).Select(static part => part[..part.IndexOf('"', StringComparison.Ordinal)])];
    }

    internal sealed class MultiSelectView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.multi-select-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent("days")
                    .SetTitle("Maintenance days")
                    .SetOptions(Days())
                    .SetValue(["wed", "mon", "wed"])
                    .SetMaxSelected(2)
                    .SetShowClearButton()
                )
                .AddChild(new MultiSelectComponent("days-chosen")
                    .SetTitle("Chosen days")
                    .SetChipOrder(UIMultiSelectChipOrder.Chosen)
                    .SetOptions(Days())
                    .SetValue(["wed", "mon", "wed"])
                )
                .AddChild(new MultiSelectComponent("empty").SetTitle("Nothing yet").SetOptions(Days()))
                .AddChild(new MultiSelectComponent("fixed")
                    .SetTitle("Read only")
                    .SetTitlePlacement(UIInputTitlePlacement.Inside)
                    .SetSize(UISize.Small)
                    .SetIsReadOnly(true)
                    .SetOptions(Days())
                    .SetValue(["tue"])
                )
                .AddChild(new MultiSelectComponent("blank")
                    .SetTitle("From data")
                    .SetOptions([new OptionItem { Id = "sat", Title = "   " }])
                    .SetValue(["sat"])
                )
                .AddChild(new MultiSelectComponent("tags")
                    .SetTitle("Labels")
                    .SetAllowFreeText()
                    .SetOptions(Days())
                    .SetValue(["mon", "roadmap"])
                    .RegexEach(@"^\S{2,}$", "Two characters at least, no spaces.")
                )
                .AddChild(new MultiSelectComponent("first").SetTitle("First").SetAllowFreeText().SetTagEntry(UITagEntry.FirstSuggestion).SetOptions(Days()))
                .AddChild(new MultiSelectComponent("fixed-tags").SetTitle("Fixed labels").SetAllowFreeText().SetIsReadOnly(true).SetValue(["roadmap"]))
                .AddChild(new MultiSelectComponent("stray").SetTitle("Stray").SetOptions(Days()).SetValue(["roadmap"]));

        private static OptionItem[] Days()
            => [
                new() { Id = "mon", Title = "Monday" },
                new() { Id = "tue", Title = "Tuesday" },
                new() { Id = "wed", Title = "Wednesday" }
            ];
    }
}
