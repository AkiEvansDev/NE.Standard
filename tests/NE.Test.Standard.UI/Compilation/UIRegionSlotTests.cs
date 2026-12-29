using System;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Primitives.Constants;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// The controls that carry another component without being a layout: a split button's menu and a field's actions at
/// either end compile as region slots, so their renderers find them by name.
/// </summary>
public sealed class UIRegionSlotTests
{
    [Fact]
    public void SplitButtonCompilesItsMenuAsARegion()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestRegionSlotView(), null);

        Assert.True(view.Graph.TryGetComponentId("split", out UIComponentId splitId));
        Assert.True(view.Graph.TryGetSlot(splitId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.Menu));
        Assert.Equal(MenuComponent.ComponentTypeKey, view.Graph.GetRequired(slot.RootComponentId).TypeKey);
    }

    [Fact]
    public void SplitButtonForwardsItsEntriesToTheMenu()
    {
        SplitButtonComponent button = new SplitButtonComponent()
            .SetItems([new MenuItem { Id = "a", Title = "A" }])
            .AddItem(new MenuItem { Id = "b", Title = "B" });

        Assert.Equal(2, button.Menu.Items?.Count);
    }

    [Fact]
    public void TextInputCompilesItsTrailingActionAsARegion()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestRegionSlotView(), null);

        Assert.True(view.Graph.TryGetComponentId("field", out UIComponentId fieldId));
        Assert.True(view.Graph.TryGetSlot(fieldId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.TrailingAction));
        Assert.Equal(ButtonComponent.ComponentTypeKey, view.Graph.GetRequired(slot.RootComponentId).TypeKey);
    }

    [Fact]
    public void TextInputWithoutATrailingActionHasNoRegions()
        => Assert.False(new TextInputComponent().HasRegions);

    [Fact]
    public void AFieldsActionsCompileAsNumberedRegionsPerEnd()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestRegionSlotView(), null);

        Assert.True(view.Graph.TryGetComponentId("composer", out UIComponentId areaId));

        foreach (var region in new[] { RegionNames.LeadingAction, RegionNames.TrailingAction, RegionNames.FieldAction(RegionNames.TrailingAction, 1) })
            Assert.True(view.Graph.TryGetSlot(areaId, UIComponentSlotKind.Region, out _, region), $"No {region} region.");

        Assert.Equal("trailing-action-2", RegionNames.FieldAction(RegionNames.TrailingAction, 1));
    }

    [Fact]
    public void SetTrailingActionLeavesItTheOneTrailingAction()
    {
        ButtonComponent copy = new ButtonComponent().SetTitle("Copy");
        TextInputComponent field = new TextInputComponent()
            .AddTrailingAction(new ButtonComponent().SetTitle("Paste"))
            .AddTrailingAction(new ButtonComponent().SetTitle("Clear"))
            .AddLeadingAction(new ButtonComponent().SetTitle("Pick"))
            .SetTrailingAction(copy);

        Assert.Same(copy, Assert.Single(field.TrailingActions));
        Assert.Same(copy, field.TrailingAction);
        _ = Assert.Single(field.LeadingActions);
        Assert.Equal(2, field.Regions.Count);
    }

    [Fact]
    public void AFlyoutActionStandsInItsRegionWholeAndIsListedByItsButton()
    {
        CompiledView view = UIViewCompiler.Compile(new UITestRegionSlotView(), null);

        Assert.True(view.Graph.TryGetComponentId("panel-composer", out UIComponentId areaId));
        Assert.True(view.Graph.TryGetSlot(areaId, UIComponentSlotKind.Region, out UIComponentSlot? slot, RegionNames.LeadingAction));
        Assert.Equal(FlyoutComponent.ComponentTypeKey, view.Graph.GetRequired(slot.RootComponentId).TypeKey);

        ButtonComponent emoji = new ButtonComponent().SetTitle("Emoji");
        FlyoutComponent panel = new FlyoutComponent().SetAnchor(emoji).SetContent(new TextComponent().SetTitle("Smileys"));
        TextInputComponent field = new TextInputComponent().SetTrailingAction(new ButtonComponent().SetTitle("Copy")).SetTrailingAction(panel);

        Assert.Same(emoji, field.TrailingAction);
        Assert.Same(panel, field.Regions[RegionNames.TrailingAction]);
    }

    [Fact]
    public void AFlyoutActionMustOpenFromAButton()
    {
        _ = Assert.Throws<ArgumentException>(() => new TextAreaComponent().AddLeadingAction(new FlyoutComponent().SetContent(new TextComponent())));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().AddTrailingAction(new FlyoutComponent().SetAnchor(new TextComponent().SetTitle("Emoji"))));
    }

    /// <summary>
    /// An in-field action stands in a region of its own, listed last of the trailing ones whenever it was added; the others keep
    /// their numbers without a gap.
    /// </summary>
    [Fact]
    public void ATrailingInFieldActionStandsInItsOwnRegionLastOfTheTrailingOnes()
    {
        ButtonComponent format = new ButtonComponent().SetTitle("Format");
        ButtonComponent send = new ButtonComponent().SetTitle("Send");
        ButtonComponent voice = new ButtonComponent().SetTitle("Voice");
        TextAreaComponent area = new TextAreaComponent()
            .AddTrailingAction(format)
            .AddTrailingAction(send, inField: true)
            .AddTrailingAction(voice, inField: false);

        Assert.Same(send, area.TrailingInFieldAction);
        Assert.Equal<IButtonComponent>([format, voice, send], area.TrailingActions);
        Assert.Same(send, area.Regions[RegionNames.TrailingInFieldAction]);
        Assert.Same(voice, area.Regions[RegionNames.FieldAction(RegionNames.TrailingAction, 1)]);
        Assert.Equal(3, area.Regions.Count);
    }

    /// <summary>A leading in-field action is listed first of the leading ones whenever it was added, in a region of its own.</summary>
    [Fact]
    public void ALeadingInFieldActionStandsInItsOwnRegionFirstOfTheLeadingOnes()
    {
        ButtonComponent attach = new ButtonComponent().SetTitle("Attach");
        ButtonComponent emoji = new ButtonComponent().SetTitle("Emoji");
        ButtonComponent voice = new ButtonComponent().SetTitle("Voice");
        TextInputComponent field = new TextInputComponent()
            .AddLeadingAction(attach)
            .AddLeadingAction(emoji, inField: true)
            .AddLeadingAction(voice);

        Assert.Same(emoji, field.LeadingInFieldAction);
        Assert.Equal<IButtonComponent>([emoji, attach, voice], field.LeadingActions);
        Assert.Same(emoji, field.Regions[RegionNames.LeadingInFieldAction]);
        Assert.Same(attach, field.Regions[RegionNames.LeadingAction]);
        Assert.Same(voice, field.Regions[RegionNames.FieldAction(RegionNames.LeadingAction, 1)]);
        Assert.Null(field.TrailingInFieldAction);
    }

    [Fact]
    public void AFieldHasOneInFieldActionAtEachEnd()
    {
        TextAreaComponent area = new TextAreaComponent()
            .AddLeadingAction(new ButtonComponent().SetTitle("Emoji"), inField: true)
            .AddTrailingAction(new ButtonComponent().SetTitle("Send"), inField: true);

        _ = Assert.Throws<InvalidOperationException>(() => area.AddTrailingAction(new ButtonComponent().SetTitle("Post"), inField: true));
        _ = Assert.Throws<InvalidOperationException>(() => area.AddLeadingAction(new ButtonComponent().SetTitle("Attach"), inField: true));
    }

    [Fact]
    public void AnInFieldFlyoutIsListedByItsButton()
    {
        ButtonComponent schedule = new ButtonComponent().SetTitle("Schedule");
        FlyoutComponent panel = new FlyoutComponent().SetAnchor(schedule).SetContent(new TextComponent().SetTitle("Tomorrow"));
        ButtonComponent emoji = new ButtonComponent().SetTitle("Emoji");
        FlyoutComponent smileys = new FlyoutComponent().SetAnchor(emoji).SetContent(new TextComponent().SetTitle("Smileys"));
        TextAreaComponent area = new TextAreaComponent().AddTrailingAction(panel, inField: true).AddLeadingAction(smileys, inField: true);

        Assert.Same(schedule, area.TrailingInFieldAction);
        Assert.Same(panel, area.Regions[RegionNames.TrailingInFieldAction]);
        Assert.Same(emoji, area.LeadingInFieldAction);
        Assert.Same(smileys, area.Regions[RegionNames.LeadingInFieldAction]);
    }

    /// <summary>A text input's in-field action stands in the same region as an area's; its one trailing action set takes its place too.</summary>
    [Fact]
    public void ATextInputsInFieldActionStandsInItsOwnRegionUntilOneActionReplacesThem()
    {
        ButtonComponent send = new ButtonComponent().SetTitle("Send");
        ButtonComponent copy = new ButtonComponent().SetTitle("Copy");
        TextInputComponent field = new TextInputComponent()
            .AddTrailingAction(new ButtonComponent().SetTitle("Mention"))
            .AddTrailingAction(send, inField: true);

        Assert.Same(send, field.TrailingInFieldAction);
        Assert.Same(send, field.Regions[RegionNames.TrailingInFieldAction]);

        _ = field.SetTrailingAction(copy);

        Assert.Null(field.TrailingInFieldAction);
        Assert.Same(copy, field.TrailingAction);
        Assert.Same(copy, Assert.Single(field.Regions).Value);
    }

    /// <summary>
    /// An action sent to the other end of the row under the field stands in a region of its own side's name for it, listed nearest
    /// the text beside it whenever it was added: a leading one last at the start, a trailing one first at the end.
    /// </summary>
    [Fact]
    public void AnActionSentToTheRowsOtherEndIsListedNearestTheText()
    {
        ButtonComponent extras = new ButtonComponent().SetTitle("Extras");
        ButtonComponent chats = new ButtonComponent().SetTitle("Chats");
        ButtonComponent generation = new ButtonComponent().SetTitle("Generation");
        ButtonComponent format = new ButtonComponent().SetTitle("Format");
        ButtonComponent voice = new ButtonComponent().SetTitle("Voice");
        ButtonComponent send = new ButtonComponent().SetTitle("Send");
        TextAreaComponent area = new TextAreaComponent()
            .AddLeadingAction(chats, belowAt: UIAlignment.End)
            .AddLeadingAction(extras, inField: true)
            .AddLeadingAction(generation)
            .AddTrailingAction(send, inField: true)
            .AddTrailingAction(voice)
            .AddTrailingAction(format, belowAt: UIAlignment.Start);

        Assert.Equal<IButtonComponent>([extras, generation, chats], area.LeadingActions);
        Assert.Equal<IButtonComponent>([format, voice, send], area.TrailingActions);
        Assert.Same(generation, area.Regions[RegionNames.LeadingAction]);
        Assert.Same(chats, area.Regions[RegionNames.LeadingBelowEndAction]);
        Assert.Same(voice, area.Regions[RegionNames.TrailingAction]);
        Assert.Same(format, area.Regions[RegionNames.TrailingBelowStartAction]);
        Assert.Equal(6, area.Regions.Count);
    }

    /// <summary>An action's own side is its end below, so naming it changes nothing; a row has no middle to send one to.</summary>
    [Fact]
    public void AnActionSentToItsOwnEndStaysThereAndNoneGoesToTheMiddle()
    {
        ButtonComponent attach = new ButtonComponent().SetTitle("Attach");
        ButtonComponent copy = new ButtonComponent().SetTitle("Copy");
        TextInputComponent field = new TextInputComponent()
            .AddLeadingAction(attach, belowAt: UIAlignment.Start)
            .AddTrailingAction(copy, belowAt: UIAlignment.End);

        Assert.Same(attach, field.Regions[RegionNames.LeadingAction]);
        Assert.Same(copy, field.Regions[RegionNames.TrailingAction]);
        Assert.Equal(2, field.Regions.Count);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => field.AddLeadingAction(new ButtonComponent().SetTitle("Mention"), belowAt: UIAlignment.Center));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => field.AddTrailingAction(new ButtonComponent().SetTitle("Post"), belowAt: UIAlignment.Stretch));
    }

    /// <summary>A sent flyout is listed by its button, as an in-field one; the one trailing action set takes a sent one's place too.</summary>
    [Fact]
    public void ASentFlyoutIsListedByItsButtonUntilOneActionReplacesTheTrailingOnes()
    {
        ButtonComponent emoji = new ButtonComponent().SetTitle("Emoji");
        FlyoutComponent smileys = new FlyoutComponent().SetAnchor(emoji).SetContent(new TextComponent().SetTitle("Smileys"));
        ButtonComponent copy = new ButtonComponent().SetTitle("Copy");
        TextInputComponent field = new TextInputComponent().AddTrailingAction(smileys, belowAt: UIAlignment.Start);

        Assert.Same(emoji, Assert.Single(field.TrailingActions));
        Assert.Same(smileys, field.Regions[RegionNames.TrailingBelowStartAction]);

        _ = field.SetTrailingAction(copy);

        Assert.Same(copy, Assert.Single(field.TrailingActions));
        Assert.Same(copy, Assert.Single(field.Regions).Value);
    }

    [Fact]
    public void ASelectSearchAndMultiSelectCompileTheirActionsAsRegions()
    {
        ButtonComponent filter = new ButtonComponent().SetTitle("Filter");
        ButtonComponent add = new ButtonComponent().SetTitle("Add");
        SelectComponent select = new SelectComponent()
            .AddLeadingAction(filter)
            .AddTrailingAction(new ButtonComponent().SetTitle("Reset"))
            .SetTrailingAction(add);
        SearchComponent search = new SearchComponent()
            .AddLeadingAction(new ButtonComponent().SetTitle("Scope"))
            .AddTrailingAction(new ButtonComponent().SetTitle("New"));
        MultiSelectComponent multi = new MultiSelectComponent()
            .AddLeadingAction(new ButtonComponent().SetTitle("All"))
            .AddTrailingAction(new ButtonComponent().SetTitle("Create"));

        Assert.Same(filter, Assert.Single(select.LeadingActions));
        Assert.Same(add, select.TrailingAction);
        Assert.Equal(2, select.Regions.Count);
        Assert.Equal(2, search.Regions.Count);
        Assert.Equal(2, multi.Regions.Count);
    }

    [Fact]
    public void AGrowingAreaNeverGrowsToFewerRowsThanItShows()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TextAreaComponent().SetAutoGrow(2).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TextAreaComponent().SetRows(1).SetAutoGrow(4).SetRows(5));
        Assert.Equal(4, new TextAreaComponent().SetRows(1).SetAutoGrow(4).MaxRows);
        Assert.Equal(2, new TextAreaComponent().SetAutoGrow(2).SetRows(1).MaxRows);
    }
}

internal sealed class UITestRegionSlotView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.region-slots";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new SplitButtonComponent("split")
                .SetTitle("Save")
                .SetItems([new MenuItem { Id = "save-as", Title = "Save as…" }])
            )
            .AddChild(new TextInputComponent("field")
                .SetTitle("Secret")
                .SetTrailingAction(new ButtonComponent().SetTitle("Copy"))
            )
            .AddChild(new TextAreaComponent("composer")
                .AddLeadingAction(new ButtonComponent().SetTitle("Attach"))
                .AddTrailingAction(new ButtonComponent().SetTitle("Emoji"))
                .AddTrailingAction(new ButtonComponent().SetTitle("Send"))
            )
            .AddChild(new TextAreaComponent("panel-composer")
                .AddLeadingAction(new FlyoutComponent()
                    .SetAnchor(new ButtonComponent().SetTitle("Emoji"))
                    .SetContent(new TextComponent().SetTitle("Smileys"))
                )
            );
}
