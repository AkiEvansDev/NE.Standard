using System;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Primitives.Styling;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>A setter refuses at authoring time what the page could not show as asked.</summary>
public sealed class ComponentSetterChecksTests
{
    /// <summary>A value is checked against the range the page draws, an unset bound being its 0 or 100 at the compile.</summary>
    [Fact]
    public void AnOrderedValueChecksAgainstTheBoundsThePageDraws()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(500).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(-1).ValidateConfiguration());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetMin(150).SetValue(120));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetValue(50).SetMin(60));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new ProgressComponent().SetValue(250).ValidateConfiguration());

        Assert.Equal(500, new SliderComponent().SetMax(1000).SetValue(500).Value);
        Assert.Equal(500, new SliderComponent().SetValue(500).SetMax(1000).Value);
        Assert.Equal(-5, new SliderComponent().SetValue(-5).SetMin(-10).Value);
        Assert.Equal(250, new ProgressComponent().SetMax(300).SetValue(250).Value);
        Assert.Equal(250, new ProgressComponent().SetValue(250).SetMax(300).Value);
    }

    /// <summary>The bounds hold each other in check only when both are set, so either may come first.</summary>
    [Fact]
    public void OrderedBoundsCanBeSetInEitherOrder()
    {
        SliderComponent minFirst = new SliderComponent().SetMin(150).SetMax(300);
        SliderComponent maxFirst = new SliderComponent().SetMax(300).SetMin(150);

        Assert.Equal((150m, 300m), (minFirst.Min!.Value, minFirst.Max!.Value));
        Assert.Equal((150m, 300m), (maxFirst.Min!.Value, maxFirst.Max!.Value));
        Assert.Equal(-5, new ProgressComponent().SetMax(-5).Max);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetMin(150).SetMax(100));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SliderComponent().SetMax(100).SetMin(150));
    }

    /// <summary>A repeated key is one chip on the page, so it counts once.</summary>
    [Fact]
    public void AMultiSelectHoldsNoMoreKeysThanItsMaximum()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new MultiSelectComponent().SetValue(["a", "b", "c"]).SetMaxSelected(2));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new MultiSelectComponent().SetMaxSelected(2).SetValue(["a", "b", "c"]));

        Assert.Equal(["a", "b"], new MultiSelectComponent().SetMaxSelected(2).SetValue(["a", "b"]).Value);
        Assert.Equal(2, new MultiSelectComponent().SetValue(["a", "b", "a"]).SetMaxSelected(2).MaxSelected);
    }

    /// <summary>Checkboxes have no field to type a tag in, so the pair is refused whichever is set last.</summary>
    [Fact]
    public void AMultiSelectDrawnAsCheckboxesRefusesFreeText()
    {
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetAllowFreeText());
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetAllowFreeText().SetVariant(UIMultiSelectVariant.Checkboxes));

        Assert.Equal(false, new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetAllowFreeText(false).AllowFreeText);
        Assert.Equal(UIMultiSelectVariant.Badges, new MultiSelectComponent().SetAllowFreeText().SetVariant(UIMultiSelectVariant.Badges).Variant);
    }

    /// <summary>Checkboxes have no trigger box to place field actions in, so the pair is refused whichever is set last.</summary>
    [Fact]
    public void AMultiSelectDrawnAsCheckboxesRefusesFieldActions()
    {
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).AddLeadingAction(new ButtonComponent()));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).AddTrailingAction(new ButtonComponent()));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).SetTrailingAction(new ButtonComponent()));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().AddLeadingAction(new ButtonComponent()).SetVariant(UIMultiSelectVariant.Checkboxes));
        _ = Assert.Throws<ArgumentException>(() => new MultiSelectComponent().AddTrailingAction(new ButtonComponent()).SetVariant(UIMultiSelectVariant.Checkboxes));

        Assert.Equal(UIMultiSelectVariant.Badges, new MultiSelectComponent().AddTrailingAction(new ButtonComponent()).SetVariant(UIMultiSelectVariant.Badges).Variant);
    }

    /// <summary>The option template follows the variant while it is one the component installed; an author's own stays.</summary>
    [Fact]
    public void AMultiSelectsOptionTemplateFollowsItsVariantUnlessTheAuthorSetOne()
    {
        DefaultTextTemplate chips = Assert.IsType<DefaultTextTemplate>(new MultiSelectComponent().Template);
        DefaultTextTemplate badges = Assert.IsType<DefaultTextTemplate>(new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Badges).Template);
        DefaultTextTemplate checks = Assert.IsType<DefaultTextTemplate>(new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Checkboxes).Template);
        DefaultTextTemplate back = Assert.IsType<DefaultTextTemplate>(new MultiSelectComponent().SetVariant(UIMultiSelectVariant.Badges).SetVariant(UIMultiSelectVariant.Chips).Template);
        DefaultTextTemplate own = new DefaultTextTemplate(binds: true).SetBadgePlacement(UITextBadgePlacement.Trailing);

        Assert.NotEqual(UITextBadgePlacement.Inline, chips.BadgePlacement);
        Assert.Equal(UITextBadgePlacement.Inline, badges.BadgePlacement);
        Assert.Equal(UITextIconAlignment.Title, checks.IconAlignment);
        Assert.NotEqual(UITextBadgePlacement.Inline, back.BadgePlacement);
        Assert.Same(own, new MultiSelectComponent().SetTemplate(own).SetVariant(UIMultiSelectVariant.Badges).Template);
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(-1d)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ASplitterStepMustBeAFiniteDistance(double step)
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new GridSplitterComponent().SetStep(step));

    [Fact]
    public void ASplitterStepCanBeSetAndCleared()
    {
        Assert.Equal(24d, new GridSplitterComponent().SetStep(24).Step);
        Assert.Null(new GridSplitterComponent().SetStep(24).SetStep(null).Step);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ASplitterPositionMustBeAShare(double position)
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new GridSplitterComponent().SetPosition(position));

    [Fact]
    public void ASplitterPositionCanBeSetAtEitherEndAndCleared()
    {
        Assert.Equal(0d, new GridSplitterComponent().SetPosition(0).Position);
        Assert.Equal(1d, new GridSplitterComponent().SetPosition(1).Position);
        Assert.Null(new GridSplitterComponent().SetPosition(0.4).SetPosition(null).Position);
    }

    [Fact]
    public void ATableRefusesAColumnNamedAfterItsSelectionColumn()
        => _ = Assert.Throws<ArgumentException>(() => new TableComponent().AddTextColumn("Name", nameof(TextItem.Title), key: TableComponent.SelectionColumnKey));

    [Fact]
    public void AStepsBarRefusesToConfigureItsDefaultTemplateOnceReplaced()
        => _ = Assert.Throws<InvalidOperationException>(() => new StepsComponent().SetTemplate(new TextComponent().SetTitle("Plain")).ConfigureDefaultTemplate(_ => { }));

    [Fact]
    public void ATextTriggerValidatesItsPrefixAndItems()
    {
        _ = Assert.Throws<ArgumentException>(() => new UITextTrigger(""));
        _ = Assert.Throws<ArgumentException>(() => new UITextTrigger(" "));
        _ = Assert.Throws<ArgumentException>(() => new UITextTrigger("@\n"));
        _ = Assert.Throws<ArgumentException>(() => new UITextTriggerItem("", "Sam"));
        _ = Assert.Throws<ArgumentException>(() => new UITextTriggerItem("sam", ""));

        UITextTrigger mentions = new("@");

        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().SetTriggers(mentions, new UITextTrigger("@")));
        _ = Assert.Throws<ArgumentException>(() => new TextInputComponent().AddTrigger(mentions).AddTrigger(new UITextTrigger("@")));
        _ = Assert.Throws<ArgumentException>(() => new TextAreaComponent().SetTriggerItems(
            new UITextTriggerItem("a", "A"),
            new UITextTriggerItem("a", "B")
        ));
    }
}
