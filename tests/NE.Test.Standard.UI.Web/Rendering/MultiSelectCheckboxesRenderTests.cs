using System;
using System.Threading.Tasks;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A multi-select drawn as checkboxes has no field and no list: a checkbox's own input and box per option in a group, checked where
/// its key is chosen, the unchecked ones off once the field is full; the value is the chips' JSON list on the root and the value input.
/// Free text past the setters is the compiler's to refuse (<c>MultiSelectFreeTextTests</c>).
/// </summary>
public sealed class MultiSelectCheckboxesRenderTests
{
    /// <summary>A property's patch is registered once per type: every variant on one page must register it the same way.</summary>
    [Fact]
    public async Task EveryVariantRendersOnOnePage()
    {
        var html = await RenderedView.RenderAsync<AllVariantsView>().ConfigureAwait(true);

        Assert.Contains("ui-multi-select--checkboxes", html, StringComparison.Ordinal);
        Assert.Contains("ui-badge-select", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRootWearsTheCheckboxesMarkAndNoSelectShell()
    {
        var field = await ComponentAsync("days");
        var root = RenderedView.FirstTag(field);

        Assert.Contains("class=\"ui-multi-select ui-multi-select--checkboxes", root, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-select ", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectedKeys}=\"[&quot;wed&quot;,&quot;mon&quot;]\"", root, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-select__trigger", field, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"listbox\"", field, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-multi-select__chip", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryOptionIsACheckboxCheckedWhereItsKeyIsChosen()
    {
        var field = await ComponentAsync("days");
        var host = RenderedView.FirstTag(RenderedView.From(field, "ui-multi-select__checks"));

        Assert.Contains("role=\"group\"", host, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Days\"", host, StringComparison.Ordinal);
        Assert.Equal(3, Count(field, "class=\"ui-checkbox__input\""));
        Assert.Equal(3, Count(field, "class=\"ui-checkbox__box\""));
        Assert.Equal(3, Count(field, "class=\"ui-multi-select__check\""));
        Assert.Contains("value=\"mon\" checked", field, StringComparison.Ordinal);
        Assert.Contains("value=\"wed\" checked", field, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"tue\" checked", field, StringComparison.Ordinal);
        Assert.DoesNotContain("disabled", field, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheValueInputCarriesTheChosenKeysAsTheChipsDo()
    {
        var input = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("days"), "ui-select__value-input"));

        Assert.Contains($"{WebAttributes.ValueKind}=\"{WebValueKinds.SelectedKeys}\"", input, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectedKeys}=\"[&quot;wed&quot;,&quot;mon&quot;]\"", input, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFullFieldTurnsOffTheBoxesItDoesNotHold()
    {
        var field = await ComponentAsync("capped");

        Assert.Contains($"{WebAttributes.SelectMax}=\"2\"", RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.Contains("value=\"tue\" disabled", field, StringComparison.Ordinal);
        Assert.Equal(1, Count(field, " disabled"));
        Assert.Equal(1, Count(field, "aria-disabled=\"true\""));
        Assert.DoesNotContain("value=\"mon\" checked disabled", field, StringComparison.Ordinal);
    }

    /// <summary>A group takes no aria-readonly: each box says it, as a checkbox's own input does.</summary>
    [Fact]
    public async Task ReadOnlyIsTheRootsMarkAndEachBoxsOwn()
    {
        var field = await ComponentAsync("fixed");

        Assert.Contains("ui-readonly", RenderedView.FirstTag(field), StringComparison.Ordinal);
        Assert.DoesNotContain("aria-readonly", RenderedView.FirstTag(RenderedView.From(field, "ui-multi-select__checks")), StringComparison.Ordinal);
        Assert.Equal(3, Count(field, "aria-readonly=\"true\""));
        Assert.Equal(0, Count(await ComponentAsync("days"), "aria-readonly"));
        Assert.DoesNotContain("disabled", field, StringComparison.Ordinal);
    }

    /// <summary>A group takes no aria-required: the required set of boxes is named and described as a field, its validation says the rest.</summary>
    [Fact]
    public async Task ARequiredGroupIsNamedButNotMarkedRequired()
    {
        var host = RenderedView.FirstTag(RenderedView.From(await ComponentAsync("needed"), "ui-multi-select__checks"));

        Assert.Contains("aria-label=\"Needed\"", host, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-required", host, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheBoxesRunAcrossWhereTheOrientationSaysSo()
        => Assert.Contains("ui-orientation--horizontal", RenderedView.FirstTag(await ComponentAsync("across")), StringComparison.Ordinal);

    [Fact]
    public async Task DisabledCheckboxesAndRadioGroupDisableTheirNativeInputsOnFirstPaint()
    {
        var html = await RenderedView.RenderAsync<DisabledGroupView>().ConfigureAwait(true);
        var radios = RenderedView.From(html, "ui-radio-group");
        var checks = RenderedView.From(html, "ui-multi-select__checks")[..^radios.Length];

        Assert.Equal(2, Count(checks, "class=\"ui-checkbox__input\""));
        Assert.Equal(2, Count(checks, " disabled"));
        Assert.Equal(2, Count(radios, "class=\"ui-radio-group__input\""));
        Assert.Equal(2, Count(radios, " disabled"));
    }

    /// <summary>The render from the component's root, found by its authored id, to the next field.</summary>
    private static async Task<string> ComponentAsync(string name)
    {
        var html = await RenderedView.RenderAsync<CheckboxesView>().ConfigureAwait(true);
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        var root = html[html.LastIndexOf('<', start, StringComparison.Ordinal)..];
        var next = root.IndexOf("class=\"ui-multi-select ", root.IndexOf('>', StringComparison.Ordinal), StringComparison.Ordinal);

        return next < 0 ? root : root[..root.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    private static int Count(string html, string mark)
        => html.Split(mark).Length - 1;

    internal sealed class CheckboxesView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.multi-select-checkboxes-render";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent("days").SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Days").SetOptions(Days()).SetValue(["wed", "mon", "wed"]))
                .AddChild(new MultiSelectComponent("capped").SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Capped").SetOptions(Days()).SetMaxSelected(2).SetValue(["mon", "wed"]))
                .AddChild(new MultiSelectComponent("fixed").SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Fixed").SetOptions(Days()).SetIsReadOnly(true).SetValue(["mon"]))
                .AddChild(new MultiSelectComponent("across").SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Across").SetOptions(Days()).SetOrientation(UIOrientation.Horizontal))
                .AddChild(new MultiSelectComponent("needed").SetVariant(UIMultiSelectVariant.Checkboxes).SetTitle("Needed").SetOptions(Days()).Required("Pick a day"));

        private static OptionItem[] Days()
            => [
                new() { Id = "mon", Title = "Monday" },
                new() { Id = "tue", Title = "Tuesday" },
                new() { Id = "wed", Title = "Wednesday" }
            ];
    }

    internal sealed class AllVariantsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.multi-select-all-variants";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent().SetTitle("Chips").SetIsReadOnly(true).SetOptions(Letters()))
                .AddChild(new MultiSelectComponent().SetTitle("Badges").SetVariant(UIMultiSelectVariant.Badges).SetIsReadOnly(true).SetOptions(Letters()))
                .AddChild(new MultiSelectComponent().SetTitle("Checks").SetVariant(UIMultiSelectVariant.Checkboxes).SetIsReadOnly(true).SetOptions(Letters()));

        private static OptionItem[] Letters()
            => [new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }];
    }

    internal sealed class DisabledGroupView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.disabled-checkboxes-and-radios";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetEnabled(false).SetOptions(Letters()))
                .AddChild(new RadioGroupComponent().SetEnabled(false).SetOptions(Letters()));

        private static OptionItem[] Letters()
            => [new OptionItem { Id = "a", Title = "A" }, new OptionItem { Id = "b", Title = "B" }];
    }
}
