using System;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Web.Abstractions.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A field's own buttons stand in one group per end, in the markup as they are drawn beside the text — the leading ones before it,
/// the trailing after — so the keyboard meets them in that order; a text area with any gets a box around its text and them, a bare
/// one stays the box itself, and a growing or Enter-submitting area says so on its text.
/// </summary>
public sealed class FieldActionsRenderTests
{
    [Fact]
    public async Task ATextInputsActionsStandAroundItsValueAsDrawn()
    {
        var row = Part(await RenderedView.RenderAsync<ActionsView>(), "input", "ui-text-input__row");
        var field = row.IndexOf("ui-text-input__field", StringComparison.Ordinal);
        var leading = row.IndexOf("ui-text-input__action ui-text-input__action--leading", StringComparison.Ordinal);
        var trailing = row.IndexOf("class=\"ui-text-input__action\"", StringComparison.Ordinal);

        Assert.True(leading >= 0 && field > leading && trailing > field, "The leading group does not stand before the value and the trailing after it.");
        Assert.True(row.IndexOf("Attach", StringComparison.Ordinal) < row.IndexOf("Emoji", StringComparison.Ordinal));
        Assert.True(row.IndexOf("Copy", StringComparison.Ordinal) < row.IndexOf("Send", StringComparison.Ordinal));
    }

    /// <summary>
    /// With no caption or <c>AccessibleName</c>, the placeholder names the field rather than its action buttons; a caption names it as
    /// it always has.
    /// </summary>
    [Fact]
    public async Task ATextInputIsNamedByItsCaptionOrPlaceholderNeverByItsActions()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var bare = RenderedView.FirstTag(Part(html, "input", "ui-text-input__field"));
        var titled = RenderedView.FirstTag(Part(html, "titled", "ui-text-input__field"));

        Assert.Contains("aria-label=\"Write a message\"", bare, StringComparison.Ordinal);
        Assert.Contains("data-ui-placeholder-names", bare, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Recipient\"", titled, StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-placeholder-names", titled, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextInputWithOneTrailingActionDrawsNoLeadingGroup()
    {
        var single = Part(await RenderedView.RenderAsync<ActionsView>(), "single", "ui-text-input__row");

        Assert.Contains("class=\"ui-text-input__action\"", single, StringComparison.Ordinal);
        Assert.DoesNotContain("__action--leading", single, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATextAreaWithActionsBoxesItsTextAndThem()
    {
        var area = Part(await RenderedView.RenderAsync<ActionsView>(), "composer", "ui-text-area__box");
        var box = RenderedView.FirstTag(area);
        var text = RenderedView.FirstTag(RenderedView.From(area, "ui-text-area__field"));

        Assert.Contains("ui-field-box", box, StringComparison.Ordinal);
        Assert.Contains("ui-field", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ui-field-box", text, StringComparison.Ordinal);
        Assert.True(area.IndexOf("__action--leading", StringComparison.Ordinal) < area.IndexOf("<textarea", StringComparison.Ordinal));
        Assert.True(area.IndexOf("<textarea", StringComparison.Ordinal) < area.IndexOf("class=\"ui-text-area__action\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ABareTextAreaStaysTheBoxItself()
    {
        var text = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ActionsView>(), "bare", "ui-text-area__field"));

        Assert.Contains("ui-field-box", text, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.TextAreaGrow, text, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.SubmitOnEnter, text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AGrowingAreaCarriesItsRowsAndMostRows()
    {
        var text = RenderedView.FirstTag(Part(await RenderedView.RenderAsync<ActionsView>(), "composer", "ui-text-area__field"));

        Assert.Contains(WebAttributes.TextAreaGrow, text, StringComparison.Ordinal);
        Assert.Contains("rows=\"1\"", text, StringComparison.Ordinal);
        Assert.Contains("--ui-text-area-rows: 1", text, StringComparison.Ordinal);
        Assert.Contains("--ui-text-area-max-rows: 6", text, StringComparison.Ordinal);
        Assert.Contains(WebAttributes.SubmitOnEnter, text, StringComparison.Ordinal);
    }

    /// <summary>The stylesheet fills a growing area's room by a mark on its root, never by asking the root what its field holds.</summary>
    [Fact]
    public async Task AGrowingAreaMarksItsRootAndAFixedOneDoesNot()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.Contains("ui-text-area--grow", RootTag(html, "composer"), StringComparison.Ordinal);
        Assert.DoesNotContain("ui-text-area--grow", RootTag(html, "bare"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFlyoutActionStandsInTheGroupAndOpensFromItsButton()
    {
        var group = Part(await RenderedView.RenderAsync<ActionsView>(), "panel-composer", "ui-text-area__action ui-text-area__action--leading");
        var flyout = AfterFirstTag(group);
        var anchor = AfterFirstTag(flyout);

        Assert.Contains("class=\"ui-flyout ", RenderedView.FirstTag(flyout), StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.FlyoutSheet, RenderedView.FirstTag(flyout), StringComparison.Ordinal);
        Assert.Contains("class=\"ui-flyout__anchor\"", RenderedView.FirstTag(anchor), StringComparison.Ordinal);
        Assert.StartsWith("<button", AfterFirstTag(anchor), StringComparison.Ordinal);
        Assert.True(anchor.IndexOf("Emoji", StringComparison.Ordinal) < anchor.IndexOf("ui-flyout__content", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFlyoutWithMenuContentMarksSheetOnPhone()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.Contains(WebAttributes.FlyoutSheet, RootTag(html, "menu-flyout"), StringComparison.Ordinal);
    }

    /// <summary>The trailing in-field action stands last in a group of its own, after the other trailing ones whenever it was added.</summary>
    [Fact]
    public async Task ATrailingInFieldActionStandsLastInAGroupOfItsOwn()
    {
        var area = Part(await RenderedView.RenderAsync<ActionsView>(), "messenger", "ui-text-area__box");
        var trailing = area.IndexOf("class=\"ui-text-area__action\"", StringComparison.Ordinal);
        var inField = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--in-field\"", StringComparison.Ordinal);

        Assert.True(trailing >= 0 && inField > trailing, "The in-field group does not follow the trailing one.");
        Assert.True(area.IndexOf("Voice", StringComparison.Ordinal) < inField && area.IndexOf("Send", StringComparison.Ordinal) > inField);
    }

    /// <summary>
    /// The leading in-field action stands first in a group of its own, before the other leading ones whenever it was added, and
    /// before the text as they are.
    /// </summary>
    [Fact]
    public async Task ALeadingInFieldActionStandsFirstInAGroupOfItsOwn()
    {
        var area = Part(await RenderedView.RenderAsync<ActionsView>(), "messenger", "ui-text-area__box");
        var text = area.IndexOf("<textarea", StringComparison.Ordinal);
        var inField = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--leading ui-text-area__action--in-field\"", StringComparison.Ordinal);
        var leading = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--leading\"", StringComparison.Ordinal);

        Assert.True(inField >= 0 && leading > inField && text > leading, "The leading in-field group does not stand before the leading one and the text.");
        Assert.True(area.IndexOf("Emoji", StringComparison.Ordinal) < leading && area.IndexOf("Attach", StringComparison.Ordinal) > leading);
    }

    /// <summary>The tier is the root's word for the stylesheet's bands; below the base tier there is nothing to be below.</summary>
    [Fact]
    public async Task ActionsBelowNamesItsTierOnTheRoot()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.Contains("data-ui-actions-below=\"md\"", RootTag(html, "messenger"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-actions-below", RootTag(html, "composer"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-actions-below", RootTag(html, "base-below"), StringComparison.Ordinal);
    }

    /// <summary>
    /// A text input's in-field actions stand at the ends of its groups, the leading one first and the trailing one after the clear
    /// and the other trailing ones, as an area's do.
    /// </summary>
    [Fact]
    public async Task ATextInputsInFieldActionsStandAtTheEndsOfItsGroups()
    {
        var row = Part(await RenderedView.RenderAsync<ActionsView>(), "comment", "ui-text-input__row");
        var field = row.IndexOf("ui-text-input__field", StringComparison.Ordinal);
        var clear = row.IndexOf("ui-text-input__clear", StringComparison.Ordinal);
        var leadingInField = row.IndexOf("class=\"ui-text-input__action ui-text-input__action--leading ui-text-input__action--in-field\"", StringComparison.Ordinal);
        var leading = row.IndexOf("class=\"ui-text-input__action ui-text-input__action--leading\"", StringComparison.Ordinal);
        var trailing = row.IndexOf("class=\"ui-text-input__action\"", StringComparison.Ordinal);
        var inField = row.IndexOf("class=\"ui-text-input__action ui-text-input__action--in-field\"", StringComparison.Ordinal);

        Assert.True(leadingInField >= 0 && leading > leadingInField && field > leading && clear > field && trailing > clear && inField > trailing, "The groups do not stand in their order.");
        Assert.True(row.IndexOf("Mention", StringComparison.Ordinal) < inField && row.IndexOf("Post", StringComparison.Ordinal) > inField);
    }

    /// <summary>A text input names its tier as an area does.</summary>
    [Fact]
    public async Task ATextInputsActionsBelowNamesItsTierOnTheRoot()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.Contains("data-ui-actions-below=\"md\"", RootTag(html, "comment"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-actions-below", RootTag(html, "input"), StringComparison.Ordinal);
    }

    /// <summary>With no tool to stand under the field there is no row to lay out and no hairline to draw: the root names no tier.</summary>
    [Fact]
    public async Task ActionsBelowWithTheInFieldActionsAloneNamesNoTier()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();

        Assert.DoesNotContain("data-ui-actions-below", RootTag(html, "send-only"), StringComparison.Ordinal);
        Assert.DoesNotContain("data-ui-actions-below", RootTag(html, "send-only-area"), StringComparison.Ordinal);
    }

    /// <summary>
    /// A leading action sent to the row's end stands in a group of its own after the leading one, which beside the field keeps it at
    /// the start; alone at that end it needs no pair. The tools sent away alone are tools all the same: the root names its tier.
    /// </summary>
    [Fact]
    public async Task ALeadingActionSentToTheRowsEndStandsInAGroupOfItsOwnAfterTheLeadingOne()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var area = Part(html, "drawers", "ui-text-area__box");
        var leading = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--leading\"", StringComparison.Ordinal);
        var sent = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--leading ui-text-area__action--below-end\"", StringComparison.Ordinal);
        var send = area.IndexOf("class=\"ui-text-area__action ui-text-area__action--in-field\"", StringComparison.Ordinal);

        Assert.True(leading >= 0 && sent > leading && area.IndexOf("<textarea", StringComparison.Ordinal) > sent && send > sent, "The sent group does not stand between the leading one and the text.");
        Assert.True(area.IndexOf("Generation", StringComparison.Ordinal) < sent && area.IndexOf("Chats", StringComparison.Ordinal) > sent);
        Assert.DoesNotContain("ui-text-area__below", area[..send], StringComparison.Ordinal);
        Assert.Contains("data-ui-actions-below=\"md\"", RootTag(html, "sent-only"), StringComparison.Ordinal);
    }

    /// <summary>
    /// Two groups sharing an end of the row under the field stand in one pair, in the row's order: the leading tools before a
    /// trailing group sent to the start, a leading group sent to the end before the trailing tools. The start's pair stands before
    /// the value with its leading tools, the end's after it with its trailing ones.
    /// </summary>
    [Fact]
    public async Task TwoGroupsSharingAnEndOfTheRowStandInOnePair()
    {
        var row = Part(await RenderedView.RenderAsync<ActionsView>(), "both-ends", "ui-text-input__row");
        var start = row.IndexOf("class=\"ui-text-input__below ui-text-input__below--start\"", StringComparison.Ordinal);
        var end = row.IndexOf("class=\"ui-text-input__below ui-text-input__below--end\"", StringComparison.Ordinal);
        var startPair = row[start..end];
        var endPair = row[end..];

        var field = row.IndexOf("ui-text-input__field", StringComparison.Ordinal);

        Assert.True(start >= 0 && field > start && end > field, "The pairs do not stand on the value's two sides, start first.");
        Assert.True(startPair.IndexOf("ui-text-input__action--leading\"", StringComparison.Ordinal) < startPair.IndexOf("ui-text-input__action--below-start\"", StringComparison.Ordinal));
        Assert.True(startPair.IndexOf("Attach", StringComparison.Ordinal) < startPair.IndexOf("Format", StringComparison.Ordinal));
        Assert.True(endPair.IndexOf("ui-text-input__action--below-end\"", StringComparison.Ordinal) < endPair.IndexOf("class=\"ui-text-input__action\"", StringComparison.Ordinal));
        Assert.True(endPair.IndexOf("Chats", StringComparison.Ordinal) < endPair.IndexOf("Mention", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ASelectAndAMultiSelectPlaceTheirTrailingActionsBetweenTheClearAndChevron()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var selectTrigger = Part(html, "select-actions", "ui-select__trigger");
        var selectLeading = selectTrigger.IndexOf("class=\"ui-select__action ui-select__action--leading\"", StringComparison.Ordinal);
        var selectPlaceholder = selectTrigger.IndexOf("ui-select__placeholder", StringComparison.Ordinal);
        var selectClear = selectTrigger.IndexOf("ui-select__clear", StringComparison.Ordinal);
        var selectTrailing = selectTrigger.IndexOf("class=\"ui-select__action\"", StringComparison.Ordinal);
        var selectChevron = selectTrigger.IndexOf("ui-select__chevron", StringComparison.Ordinal);

        Assert.True(selectLeading >= 0 && selectPlaceholder > selectLeading && selectClear > selectPlaceholder && selectTrailing > selectClear && selectChevron > selectTrailing, "Select actions do not stand around the value with trailing actions between the clear and chevron.");

        var multiTrigger = Part(html, "multi-actions", "ui-select__trigger");
        var multiLeading = multiTrigger.IndexOf("class=\"ui-select__action ui-select__action--leading\"", StringComparison.Ordinal);
        var multiChips = multiTrigger.IndexOf("ui-multi-select__chips", StringComparison.Ordinal);
        var multiClear = multiTrigger.IndexOf("ui-select__clear", StringComparison.Ordinal);
        var multiTrailing = multiTrigger.IndexOf("class=\"ui-select__action\"", StringComparison.Ordinal);
        var multiChevron = multiTrigger.IndexOf("ui-select__chevron", StringComparison.Ordinal);

        Assert.True(multiLeading >= 0 && multiChips > multiLeading && multiClear > multiChips && multiTrailing > multiClear && multiChevron > multiTrailing, "Multi-select actions do not stand around the chips with trailing actions between the clear and chevron.");
    }

    [Fact]
    public async Task AnInputWithoutHeaderActionDrawsItsHeaderSpanDirectlyAndOneWithHeaderActionWrapsItInOneRow()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var titled = html[html.IndexOf($"{WebAttributes.Name}=\"titled\"", StringComparison.Ordinal)..];
        var nextField = titled.IndexOf("ui-text-input__row", StringComparison.Ordinal);

        Assert.DoesNotContain("ui-input__header-row", titled[..nextField], StringComparison.Ordinal);
        Assert.Contains("class=\"ui-input__header ", titled[..nextField], StringComparison.Ordinal);

        var row = Part(html, "header-actions", "ui-input__header-row");
        var header = row.IndexOf("class=\"ui-input__header ", StringComparison.Ordinal);
        var actions = row.IndexOf("class=\"ui-input__header-action\"", StringComparison.Ordinal);

        Assert.True(header >= 0 && actions > header, "The header row does not place the caption before its trailing actions.");
        Assert.True(row.IndexOf("Paste", StringComparison.Ordinal) < row.IndexOf("Clear", StringComparison.Ordinal));
    }

    [Fact]
    public void HeaderActionRefusesInputsWithNoTopCaptionRow()
    {
        _ = Assert.Throws<ArgumentException>(() => new CheckboxComponent().SetHeaderAction(new ButtonComponent().SetTitle("Help")));
        _ = Assert.Throws<ArgumentException>(() => new SwitchComponent().SetHeaderAction(new ButtonComponent().SetTitle("Help")));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Button).SetHeaderAction(new ButtonComponent().SetTitle("Help")));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetHeaderAction(new ButtonComponent().SetTitle("Help")).SetVariant(UIMultiSelectVariant.Button));

        MultiSelectComponent checkboxes = new MultiSelectComponent()
            .SetVariant(UIMultiSelectVariant.Checkboxes)
            .SetHeaderAction(new ButtonComponent().SetTitle("Select all"));

        checkboxes.ValidateConfiguration();
        Assert.NotNull(checkboxes.HeaderAction);
    }

    [Fact]
    public async Task AnExpandableTextAreaMarksItsRootAndAppendsItsTriggerAfterAuthoredHeaderActions()
    {
        var html = await RenderedView.RenderAsync<ActionsView>();
        var root = RootTag(html, "expandable-area");
        var row = Part(html, "expandable-area", "ui-input__header-row");

        Assert.Contains(WebAttributes.FieldExpandable, root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FieldExpandAppearance}=\"ui-input--outline\"", root, StringComparison.Ordinal);
        Assert.Contains($"{WebAttributes.FieldExpandWidth}=\"--ui-width: 720px\"", root, StringComparison.Ordinal);
        Assert.True(row.IndexOf("Clear", StringComparison.Ordinal) < row.IndexOf(WebAttributes.FieldExpand, StringComparison.Ordinal), "The expand button does not follow authored header actions.");

        var buttonlessRoot = RootTag(html, "buttonless-expandable");
        var buttonlessSlice = html[html.IndexOf($"{WebAttributes.Name}=\"buttonless-expandable\"", StringComparison.Ordinal)..];

        Assert.Contains(WebAttributes.FieldExpandable, buttonlessRoot, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.FieldExpand + ">", buttonlessSlice, StringComparison.Ordinal);
        Assert.DoesNotContain(WebAttributes.FieldExpand + " ", buttonlessSlice, StringComparison.Ordinal);
    }

    /// <summary>The opening tag of the named component's root.</summary>
    private static string RootTag(string html, string name)
    {
        var start = html.LastIndexOf('<', html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal), StringComparison.Ordinal);

        return RenderedView.FirstTag(html[start..]);
    }

    /// <summary>The render past its first opening tag, from the first element inside it.</summary>
    private static string AfterFirstTag(string html)
        => html[RenderedView.FirstTag(html).Length..];

    /// <summary>The render from the named component on, from its first element wearing <paramref name="className"/>.</summary>
    private static string Part(string html, string name, string className)
    {
        var start = html.IndexOf($"{WebAttributes.Name}=\"{name}\"", StringComparison.Ordinal);

        Assert.True(start >= 0, $"No component named {name} in the render.");

        return RenderedView.From(html[start..], className);
    }

    internal sealed class ActionsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.field-actions";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextInputComponent("input")
                    .SetPlaceholder("Write a message")
                    .AddTrailingAction(new ButtonComponent().SetTitle("Copy"))
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .AddLeadingAction(new ButtonComponent().SetTitle("Emoji"))
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"))
                )
                .AddChild(new TextAreaComponent("composer")
                    .SetRows(1)
                    .SetAutoGrow(6)
                    .SetSubmitOnEnter()
                    .SetFormId("chat")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send").OnSubmit("chat", nameof(RenderedViewController.Act)))
                )
                .AddChild(new TextAreaComponent("messenger")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .AddLeadingAction(new ButtonComponent().SetTitle("Emoji"), inField: true)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Voice"))
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextAreaComponent("base-below")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .SetActionsBelow(UIResponsiveTier.Base)
                )
                .AddChild(new TextAreaComponent("send-only-area")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Emoji"), inField: true)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true)
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextInputComponent("comment")
                    .SetShowClearButton()
                    .AddTrailingAction(new ButtonComponent().SetTitle("Post"), inField: true)
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .AddLeadingAction(new ButtonComponent().SetTitle("Emoji"), inField: true)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Mention"))
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextInputComponent("send-only")
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true)
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextAreaComponent("drawers")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Chats"), belowAt: UIAlignment.End)
                    .AddLeadingAction(new ButtonComponent().SetTitle("Extras"), inField: true)
                    .AddLeadingAction(new ButtonComponent().SetTitle("Generation"))
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true)
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextAreaComponent("sent-only")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Chats"), belowAt: UIAlignment.End)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true)
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                .AddChild(new TextInputComponent("both-ends")
                    .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                    .AddLeadingAction(new ButtonComponent().SetTitle("Chats"), belowAt: UIAlignment.End)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Format"), belowAt: UIAlignment.Start)
                    .AddTrailingAction(new ButtonComponent().SetTitle("Mention"))
                    .SetActionsBelow(UIResponsiveTier.Md)
                )
                // After every area with a leading in-field group, whose class a search for the leading one's would find first.
                .AddChild(new TextAreaComponent("panel-composer")
                    .AddLeadingAction(new FlyoutComponent()
                        .SetAnchor(new ButtonComponent().SetTitle("Emoji"))
                        .SetContent(new TextComponent().SetTitle("Smileys"))
                    )
                )
                .AddChild(new SelectComponent("select-actions")
                    .SetShowClearButton()
                    .AddLeadingAction(new ButtonComponent().SetTitle("Filter"))
                    .AddTrailingAction(new ButtonComponent().SetTitle("Add"))
                )
                .AddChild(new MultiSelectComponent("multi-actions")
                    .SetShowClearButton()
                    .AddLeadingAction(new ButtonComponent().SetTitle("Filter"))
                    .AddTrailingAction(new ButtonComponent().SetTitle("Add"))
                )
                .AddChild(new TextAreaComponent("bare"))
                .AddChild(new TextInputComponent("single").SetTrailingAction(new ButtonComponent().SetTitle("Copy")))
                .AddChild(new TextInputComponent("titled")
                    .SetTitle("Recipient")
                    .SetPlaceholder("Name or address")
                    .AddTrailingAction(new ButtonComponent().SetTitle("Pick"))
                )
                .AddChild(new TextAreaComponent("header-actions")
                    .SetTitle("Prompt")
                    .SetHeaderActions(
                        new ButtonComponent().SetTitle("Paste"),
                        new ButtonComponent().SetTitle("Clear")
                    )
                )
                .AddChild(new TextAreaComponent("expandable-area")
                    .SetTitle("Notes")
                    .SetHeaderAction(new ButtonComponent().SetTitle("Clear"))
                    .SetExpandable(expand => expand
                        .SetAppearance(UIInputAppearance.Outline)
                        .SetWidth(UILayoutLength.Absolute(720))
                    )
                )
                .AddChild(new TextAreaComponent("buttonless-expandable")
                    .SetTitle("Hidden")
                    .SetExpandable(expand => expand.SetShowButton(false))
                )
                .AddChild(new FlyoutComponent("menu-flyout")
                    .SetAnchor(new ButtonComponent().SetTitle("More"))
                    .SetContent(new MenuComponent())
                );
    }
}
