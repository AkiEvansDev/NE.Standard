using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A field is named by its caption, says it is required and points at its validation line on the element a screen reader lands on,
/// since most fields' roots are no label element.
/// </summary>
public sealed class FieldAccessibilityRenderTests
{
    [Fact]
    public async Task ANumberFieldIsNamedRequiredAndDescribedByItsCaption()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var field = RenderedView.FirstTag(RenderedView.From(html, "ui-number-input__field"));
        var message = RenderedView.FirstTag(RenderedView.From(RenderedView.From(html, "ui-number-input"), "ui-validation-message"));
        var id = Attribute(message, "id");

        Assert.Contains("aria-label=\"Amount\"", field, StringComparison.Ordinal);
        Assert.Contains("aria-required=\"true\"", field, StringComparison.Ordinal);
        Assert.NotNull(id);
        Assert.Contains($"aria-describedby=\"{id}\"", field, StringComparison.Ordinal);
        Assert.Contains("aria-live=\"polite\"", message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARequiredMarkIsNoLongerOnTheRoot()
    {
        var html = await RenderedView.RenderAsync<FieldView>();

        Assert.DoesNotContain("aria-required", RenderedView.FirstTag(RenderedView.From(html, "ui-number-input")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASelectsTriggerIsANamedCombobox()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var trigger = RenderedView.FirstTag(RenderedView.From(html, "ui-select__trigger"));

        Assert.StartsWith("<div", trigger, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", trigger, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Plan\"", trigger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMultiSelectsFieldIsANamedComboboxOverAListThatTakesSeveral()
    {
        var html = await RenderedView.RenderAsync<MultiSelectFieldView>();
        var field = RenderedView.From(html, "ui-multi-select");
        var trigger = RenderedView.FirstTag(RenderedView.From(field, "ui-select__trigger"));
        var popup = RenderedView.FirstTag(RenderedView.From(field, "ui-select__popup"));

        // A focusable box, not a button: the chips' remove buttons stand inside it, and a button's content is no control.
        Assert.StartsWith("<div", trigger, StringComparison.Ordinal);
        Assert.Contains("role=\"combobox\"", trigger, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-haspopup=\"listbox\"", trigger, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Regions\"", trigger, StringComparison.Ordinal);
        Assert.Contains("role=\"listbox\"", popup, StringComparison.Ordinal);
        Assert.Contains("aria-multiselectable=\"true\"", popup, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChipsRemoveButtonIsNamedForTheOptionItTakesOut()
    {
        var html = await RenderedView.RenderAsync<MultiSelectFieldView>();
        var remove = RenderedView.FirstTag(RenderedView.From(html, "ui-multi-select__chip-remove"));

        Assert.Contains("aria-label=\"Remove A\"", remove, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARadioGroupIsTheHostTheCaptionNames()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var host = RenderedView.FirstTag(RenderedView.From(html, "ui-radio-group__host"));

        Assert.Contains("role=\"radiogroup\"", host, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Size\"", host, StringComparison.Ordinal);
        Assert.DoesNotContain("role=", RenderedView.FirstTag(RenderedView.From(html, "ui-radio-group")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASwitchIsASwitchToAScreenReader()
    {
        var html = await RenderedView.RenderAsync<FieldView>();

        Assert.Contains("role=\"switch\"", RenderedView.FirstTag(RenderedView.From(html, "ui-switch__input")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AProgressBarCarriesItsRangeAndReading()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var progress = RenderedView.FirstTag(RenderedView.From(html, "ui-progress"));

        Assert.Contains("role=\"progressbar\"", progress, StringComparison.Ordinal);
        Assert.Contains("aria-valuemin=\"0\"", progress, StringComparison.Ordinal);
        Assert.Contains("aria-valuemax=\"100\"", progress, StringComparison.Ordinal);
        Assert.Contains("aria-valuenow=\"40\"", progress, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Upload\"", progress, StringComparison.Ordinal);
        Assert.Contains("role=\"status\"", RenderedView.FirstTag(RenderedView.From(html, "ui-spinner")), StringComparison.Ordinal);
    }

    /// <summary>The words beside a bar and a spinner stand in the part the stylesheet lays them out by, spelled out here.</summary>
    [Fact]
    public async Task AProgressBarsAndASpinnersWordsStandInTheirTitle()
    {
        var html = await RenderedView.RenderAsync<FieldView>();

        Assert.Matches("<span class=\"ui-progress__title\"[^>]*>Upload</span>", RenderedView.From(html, "ui-progress"));
        Assert.Matches("<span class=\"ui-spinner__title\"[^>]*>Loading</span>", RenderedView.From(html, "ui-spinner"));
    }

    [Fact]
    public async Task ANumberFieldCarriesTheCultureAndFormatItIsWrittenIn()
    {
        var html = await RenderedView.RenderAsync<FieldView>();
        var root = RenderedView.FirstTag(RenderedView.From(html, "ui-number-input"));

        Assert.Contains(WebAttributes.NumberCulture, root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.NumberFormat}=\"N2\"", root, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnAccessibleNameOutranksTheWordsAControlShows()
    {
        var html = await RenderedView.RenderAsync<FieldView>();

        Assert.Contains("aria-label=\"Match case\"", RenderedView.FirstTag(RenderedView.From(html, "ui-button")), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Select row\"", RenderedView.FirstTag(RenderedView.From(html, "ui-checkbox__input")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryInputTakesTheAuthorsName()
    {
        var html = await RenderedView.RenderAsync<PickerFieldView>();

        Assert.Equal("Search the archive", Attribute(RenderedView.FirstTag(RenderedView.From(html, "ui-text-input__field")), "aria-label"));
    }

    /// <summary>A group answering one caption — a band's handles, a period's parts, a month — is named and described, never aria-required, which a group does not take.</summary>
    [Fact]
    public async Task ARequiredGroupIsNamedAndDescribedButNotMarkedRequired()
    {
        var html = await RenderedView.RenderAsync<RequiredGroupView>();
        List<string> groups = [];

        for (var at = html.IndexOf(" role=\"group\"", StringComparison.Ordinal); at >= 0; at = html.IndexOf(" role=\"group\"", at + 1, StringComparison.Ordinal))
            groups.Add(RenderedView.FirstTag(html[html.LastIndexOf('<', at, StringComparison.Ordinal)..]));

        Assert.Equal(3, groups.Count);

        foreach (var group in groups)
        {
            Assert.NotNull(Attribute(group, "aria-label"));
            Assert.NotNull(Attribute(group, "aria-describedby"));
            Assert.DoesNotContain("aria-required", group, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("ui-color-input__swatch")]
    [InlineData("ui-image-input__surface")]
    public async Task APickersControlIsNamedRequiredAndDescribedByItsField(string part)
    {
        var html = await RenderedView.RenderAsync<PickerFieldView>();
        var control = RenderedView.FirstTag(RenderedView.From(html, part));

        Assert.Equal(part.StartsWith("ui-color", StringComparison.Ordinal) ? "Brand" : "Avatar", Attribute(control, "aria-label"));
        Assert.Contains("aria-required=\"true\"", control, StringComparison.Ordinal);
        Assert.NotNull(Attribute(control, "aria-describedby"));
    }

    [Theory]
    [InlineData("ui-color-input__swatch")]
    [InlineData("ui-image-input__surface")]
    public async Task APickerWithNoCaptionIsNamedByItsOwnWord(string part)
    {
        var html = await RenderedView.RenderAsync<UncaptionedPickerView>();
        var control = RenderedView.FirstTag(RenderedView.From(html, part));

        Assert.False(string.IsNullOrWhiteSpace(Attribute(control, "aria-label")));
        Assert.Contains(WebAttributes.Words, control, StringComparison.Ordinal);
    }

    /// <summary>A pushed caption rewrites the name only of a field it names: an author's name is not the caption's to overwrite.</summary>
    [Fact]
    public async Task ACaptionDoesNotNameASwitchItsAuthorNamed()
    {
        var html = await RenderedView.RenderAsync<NamedSwitchView>();
        var first = RenderedView.From(html, "ui-switch__input");
        var named = RenderedView.FirstTag(first);
        var captioned = RenderedView.FirstTag(RenderedView.From(first[named.Length..], "ui-switch__input"));

        Assert.Equal("Match case", Attribute(named, "aria-label"));
        Assert.DoesNotContain("data-ui-labelled", named, StringComparison.Ordinal);
        Assert.Equal("Aa", Attribute(captioned, "aria-label"));
        Assert.Contains("data-ui-labelled", captioned, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryNativeFormControlCarriesAName()
    {
        var html = await RenderedView.RenderAsync<EveryInputView>();
        List<string> unnamed = [];

        foreach (var marker in new[] { "<input ", "<textarea " })
        {
            for (var at = html.IndexOf(marker, StringComparison.Ordinal); at >= 0; at = html.IndexOf(marker, at + marker.Length, StringComparison.Ordinal))
            {
                var tag = RenderedView.FirstTag(html[at..]);

                if (string.IsNullOrWhiteSpace(Attribute(tag, "name")))
                    unnamed.Add(tag);
            }
        }

        Assert.Empty(unnamed);
    }

    [Fact]
    public async Task ATextInputsRootIsADivAndItsCaptionLabelsTheFieldWithoutWrappingActions()
    {
        var html = await RenderedView.RenderAsync<TextInputLabelView>();
        var rootTag = RenderedView.FirstTag(RenderedView.From(html, "ui-text-input"));
        var titleTag = RenderedView.FirstTag(RenderedView.From(html, "ui-text__title"));
        var fieldTag = RenderedView.FirstTag(RenderedView.From(html, "ui-text-input__field"));
        var fieldId = Attribute(fieldTag, "id");

        Assert.StartsWith("<div", rootTag, StringComparison.Ordinal);
        Assert.StartsWith("<label", titleTag, StringComparison.Ordinal);
        Assert.NotNull(fieldId);
        Assert.Equal(fieldId, Attribute(titleTag, "for"));
    }

    [Fact]
    public async Task AMultiSelectButtonKeepsItsCountInItsSpokenNameAndRendersTieredSizeAndChevronChoice()
    {
        var html = await RenderedView.RenderAsync<MultiSelectButtonView>();
        var root = RenderedView.From(html, "ui-multi-select");
        var rootTag = RenderedView.FirstTag(root);
        var mainTag = RenderedView.FirstTag(RenderedView.From(root, "ui-split-button__main"));

        Assert.DoesNotContain("aria-label=", mainTag, StringComparison.Ordinal);
        Assert.Contains("ui-button--small", rootTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.TierSize}=\"ui-button--small ui-button--small ui-button--large", rootTag, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.SelectPlacement}=\"bottom-start\"", rootTag, StringComparison.Ordinal);

        var iconChevron = RenderedView.FirstTag(RenderedView.From(root[rootTag.Length..], "ui-multi-select"));

        Assert.DoesNotContain("ui-select--no-chevron", iconChevron, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenamableExpanderAndTabHeadersDoNotNestASecondTabStop()
    {
        var html = await RenderedView.RenderAsync<RenamableRegionView>();
        var summaryInner = RenderedView.FirstTag(RenderedView.From(html, "ui-expander__header-region"));
        var tabInner = RenderedView.FirstTag(RenderedView.From(html, "ui-tab__caption"));

        Assert.Contains(WebAttributes.TextRenamable, summaryInner, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=", summaryInner, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextRenamable, tabInner, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=", tabInner, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupedItemsMarkGroupBoundariesForAccordionBorders()
    {
        var html = await RenderedView.RenderAsync<GroupedAccordionView>();

        Assert.Contains(WebAttributes.GroupStart, html, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.GroupEnd, html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("area", "ui-text-area__field")]
    [InlineData("number", "ui-number-input__field")]
    [InlineData("date", "ui-temporal-input__field")]
    [InlineData("tags", "ui-multi-select__entry")]
    public async Task EverySingleFieldInputLinksItsCaptionLabelToItsNativeInput(string name, string fieldClass)
    {
        var html = await RenderedView.RenderAsync<LabelForEveryFieldView>();
        var slice = NamedSlice(html, name);
        var titleTag = RenderedView.FirstTag(RenderedView.From(slice, "ui-text__title"));
        var fieldTag = RenderedView.FirstTag(RenderedView.From(slice, fieldClass));
        var fieldId = Attribute(fieldTag, "id");

        Assert.StartsWith("<label", titleTag, StringComparison.Ordinal);
        Assert.NotNull(fieldId);
        Assert.Equal(fieldId, Attribute(titleTag, "for"));
    }

    [Theory]
    [InlineData("area", "ui-text-area__field", "Write notes")]
    [InlineData("number", "ui-number-input__field", "0.00")]
    [InlineData("date", "ui-temporal-input__field", null)]
    [InlineData("select", "ui-select__trigger", "Choose plan")]
    [InlineData("multi", "ui-select__trigger", "Choose tags")]
    [InlineData("free-multi", "ui-multi-select__entry", "Add tag")]
    [InlineData("search-trigger", "ui-select__trigger", null)]
    [InlineData("search-trigger", "ui-search__input", null)]
    public async Task UncaptionedFieldsCarryAnAccessibleNameFromPlaceholderOrFrameworkFallback(string name, string partClass, string? expected)
    {
        var html = await RenderedView.RenderAsync<UncaptionedFieldNamingView>();
        var slice = NamedSlice(html, name);
        var controlTag = RenderedView.FirstTag(RenderedView.From(slice, partClass));
        var label = Attribute(controlTag, "aria-label");

        Assert.False(string.IsNullOrWhiteSpace(label));

        if (expected is not null)
            Assert.Equal(expected, label);

        if (partClass != "ui-search__input")
            Assert.Contains(WebAttributes.PlaceholderNames, controlTag, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RenamableTextInsideInteractiveItemsAndSurfacesSuppressesDuplicateTabStop()
    {
        var html = await RenderedView.RenderAsync<InteractiveAncestorRenameView>();
        var listText = RenderedView.FirstTag(RenderedView.From(NamedSlice(html, "selectable-list"), "ui-text"));
        var clickableCardText = RenderedView.FirstTag(RenderedView.From(NamedSlice(html, "clickable-card"), "ui-text"));
        var linkedSurfaceText = RenderedView.FirstTag(RenderedView.From(NamedSlice(html, "linked-surface"), "ui-text"));
        var plainText = RenderedView.NamedTag(html, "standalone-text");

        Assert.Contains(WebAttributes.TextRenamable, listText, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=", listText, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextRenamable, clickableCardText, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=", clickableCardText, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextRenamable, linkedSurfaceText, StringComparison.Ordinal);
        Assert.DoesNotContain("tabindex=", linkedSurfaceText, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.TextRenamable, plainText, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\"", plainText, StringComparison.Ordinal);
    }

    private static string? Attribute(string tag, string name)
    {
        var marker = $" {name}=\"";
        var start = tag.IndexOf(marker, StringComparison.Ordinal);

        if (start < 0)
            return null;

        start += marker.Length;

        return tag[start..tag.IndexOf('"', start, StringComparison.Ordinal)];
    }

    private static string NamedSlice(string html, string name)
    {
        var marker = $"{WebAttributes.Name}=\"{name}\"";
        var at = html.IndexOf(marker, StringComparison.Ordinal);

        Assert.True(at >= 0, $"No element named {name}.");

        var start = html.LastIndexOf('<', at, StringComparison.Ordinal);
        var next = html.IndexOf($" {WebAttributes.Name}=\"", at + marker.Length, StringComparison.Ordinal);

        return next < 0 ? html[start..] : html[start..html.LastIndexOf('<', next, StringComparison.Ordinal)];
    }

    internal sealed class FieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new NumberInputComponent().SetTitle("Amount").SetDisplayFormat("N2").Required("An amount is needed"))
                .AddChild(new SelectComponent().SetTitle("Plan").SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new RadioGroupComponent().SetTitle("Size").SetOptions(new List<OptionItem> { new() { Id = "s", Title = "S" } }))
                .AddChild(new SwitchComponent().SetTitle("On"))
                .AddChild(new ProgressComponent().SetValue(40).SetTitle("Upload"))
                .AddChild(new SpinnerComponent().SetTitle("Loading"))
                .AddChild(new ButtonComponent().SetTitle("Aa").SetAccessibleName("Match case"))
                .AddChild(new CheckboxComponent().SetAccessibleName("Select row"));
    }

    internal sealed class PickerFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-pickers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent().SetAccessibleName("Search the archive"))
                .AddChild(new ColorInputComponent().SetTitle("Brand").Required("A colour is needed"))
                .AddChild(new ImageInputComponent().SetTitle("Avatar").Required("A picture is needed"));
    }

    internal sealed class RequiredGroupView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-required-groups";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SliderComponent().SetIsRange().SetTitle("Band").Required("A band is needed"))
                .AddChild(new DateInputComponent().SetIsRange().SetTitle("Stay").Required("A stay is needed"))
                .AddChild(new CalendarComponent().SetTitle("Day").Required("A day is needed"));
    }

    internal sealed class UncaptionedPickerView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-uncaptioned-pickers";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ColorInputComponent())
                .AddChild(new ImageInputComponent());
    }

    /// <summary>The named switch first, then the captioned one.</summary>
    internal sealed class NamedSwitchView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-named-switch";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new SwitchComponent().SetTitle("Aa").SetAccessibleName("Match case"))
                .AddChild(new SwitchComponent().SetTitle("Aa"));
    }

    /// <summary>On a page of its own: its field wears the select's trigger class, which the select's test above looks up first.</summary>
    internal sealed class MultiSelectFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-multi";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent().SetTitle("Regions").SetOptions([new OptionItem { Id = "a", Title = "A" }]).SetValue(["a"]));
    }

    internal sealed class EveryInputView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-every-input";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent())
                .AddChild(new TextAreaComponent())
                .AddChild(new NumberInputComponent())
                .AddChild(new CheckboxComponent())
                .AddChild(new SwitchComponent())
                .AddChild(new SliderComponent())
                .AddChild(new SliderComponent().SetIsRange())
                .AddChild(new RadioGroupComponent().SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new SelectComponent().SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new MultiSelectComponent().SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new MultiSelectComponent().SetAllowFreeText().SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new SearchComponent().SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new ColorInputComponent().SetShowOpacity(true))
                .AddChild(new FileInputComponent())
                .AddChild(new ImageInputComponent())
                .AddChild(new DateInputComponent())
                .AddChild(new DateInputComponent().SetIsRange())
                .AddChild(new DateTimeInputComponent())
                .AddChild(new TimeInputComponent())
                .AddChild(new CalendarComponent());
    }

    internal sealed class TextInputLabelView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-text-label";

        protected override IVisualComponent CreateContent()
            => new TextInputComponent().SetTitle("Subject").SetTrailingAction(new FlyoutComponent().SetAnchor(new ButtonComponent().SetTitle("More")).SetContent(new TextComponent().SetTitle("Body")));
    }

    internal sealed class MultiSelectButtonView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-multi-button";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new MultiSelectComponent()
                    .SetVariant(UIMultiSelectVariant.Button)
                    .SetTitle("Status")
                    .SetSize(UIResponsive<UISize>.Create(UISize.Small, md: UISize.Large))
                    .SetPopupPlacement(UIPopupPlacement.BottomStart)
                    .SetOptions([new OptionItem { Id = "open", Title = "Open" }])
                    .SetValue(["open"])
                )
                .AddChild(new MultiSelectComponent()
                    .SetVariant(UIMultiSelectVariant.Button)
                    .SetIcon("filter_list")
                    .SetTooltip("Filter")
                    .SetShowChevron(true)
                    .SetOptions([new OptionItem { Id = "open", Title = "Open" }])
                );
    }

    internal sealed class RenamableRegionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-renamable-regions";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent()
                    .SetTemplate(new ExpanderComponent()
                        .ConfigureDefaultHeader(header => header.BindTitle(nameof(OptionItem.Title), UIBindingScope.Relative).SetRenamable(true).BindRenamedTitle(nameof(OptionItem.Title), UIBindingScope.Relative))
                        .SetContent(new TextComponent().SetTitle("Body"))
                    )
                    .SetItems([new OptionItem { Id = "section", Title = "Section" }])
                )
                .AddChild(new TabsViewComponent()
                    .SetTemplate(new TabItemComponent()
                        .ConfigureDefaultCaption(caption => caption.BindTitle(nameof(TabItem.Title), UIBindingScope.Relative).SetRenamable(true).BindRenamedTitle(nameof(TabItem.Title), UIBindingScope.Relative))
                    )
                    .SetItems([new TabItem { Id = "main", Title = "Main" }])
                );
    }

    internal sealed class GroupedAccordionView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-grouped-accordion";

        protected override IVisualComponent CreateContent()
            => new ItemsViewComponent()
                .SetLayoutType(UIItemsLayoutType.Accordion)
                .ConfigureDefaultGroupTemplate(static _ => { })
                .SetTemplate(new ExpanderComponent().ConfigureDefaultHeader(header => header.BindTitle(nameof(OptionItem.Title), UIBindingScope.Relative)).SetContent(new TextComponent().SetTitle("Body")))
                .SetItems([
                    new OptionItem { Id = "1", Title = "One", Group = "A" },
                    new OptionItem { Id = "2", Title = "Two", Group = "A" },
                    new OptionItem { Id = "3", Title = "Three", Group = "B" }
                ]);
    }

    internal sealed class LabelForEveryFieldView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-label-for";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextAreaComponent("area").SetTitle("Notes"))
                .AddChild(new NumberInputComponent("number").SetTitle("Amount"))
                .AddChild(new DateInputComponent("date").SetTitle("Due"))
                .AddChild(new MultiSelectComponent("tags").SetAllowFreeText().SetTitle("Tags").SetOptions([new OptionItem { Id = "a", Title = "A" }]));
    }

    internal sealed class UncaptionedFieldNamingView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-uncaptioned-fields";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextAreaComponent("area").SetPlaceholder("Write notes"))
                .AddChild(new NumberInputComponent("number").SetPlaceholder("0.00"))
                .AddChild(new DateInputComponent("date"))
                .AddChild(new SelectComponent("select").SetPlaceholder("Choose plan").SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new MultiSelectComponent("multi").SetPlaceholder("Choose tags").SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new MultiSelectComponent("free-multi").SetAllowFreeText().SetPlaceholder("Add tag").SetOptions([new OptionItem { Id = "a", Title = "A" }]))
                .AddChild(new SearchComponent("search-trigger").SetOptions([new OptionItem { Id = "a", Title = "A" }]));
    }

    internal sealed class InteractiveAncestorRenameView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-accessibility-interactive-ancestors";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new ItemsViewComponent("selectable-list")
                    .SetSelectionMode(UISelectionMode.One)
                    .ConfigureDefaultTemplate(template => template.BindTitle(nameof(OptionItem.Title), UIBindingScope.Relative).SetRenamable(true).BindRenamedTitle(nameof(OptionItem.Title), UIBindingScope.Relative))
                    .SetItems([new OptionItem { Id = "1", Title = "Row" }])
                )
                .AddChild(new CardComponent("clickable-card")
                    .SetClickable(true)
                    .SetContent(new TextComponent().SetTitle("Card title").SetRenamable(true).BindRenamedTitle(nameof(RenderedViewController.Text)))
                )
                .AddChild(new SurfaceComponent("linked-surface")
                    .SetUrl("/docs")
                    .SetContent(new TextComponent().SetTitle("Docs").SetRenamable(true).BindRenamedTitle(nameof(RenderedViewController.Text)))
                )
                .AddChild(new TextComponent("standalone-text").SetTitle("Standalone").SetRenamable(true).BindRenamedTitle(nameof(RenderedViewController.Text)));
    }
}
