using System;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Components.BuiltIns.Indicators;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A configuration the setters refuse — bounds out of order, a step of zero, a count below one — written on the properties past them
/// fails the compile by the setters' own rule, naming the component, so no platform draws it.
/// </summary>
public sealed class ConfigurationCompileTests
{
    [Fact]
    public void ANumberInputsBoundsOutOfOrderFailTheCompile()
        => AssertRefused(new NumberInputComponent("field") { Min = 10, Max = 5 });

    [Fact]
    public void AFractionalBoundOfAWholeNumberFailsTheCompile()
        => AssertRefused(new NumberInputComponent("field") { AllowDecimals = false, Min = 0.5m });

    [Fact]
    public void AValueOutsideADatesBoundsFailsTheCompile()
        => AssertRefused(new DateInputComponent("field") { Min = new DateOnly(2026, 1, 10), Value = new DateOnly(2026, 1, 1) });

    [Fact]
    public void APeriodsEndBeforeItsStartFailsTheCompile()
        => AssertRefused(new CalendarComponent("field") { IsRange = true, Value = new DateOnly(2026, 1, 10), EndValue = new DateOnly(2026, 1, 1) });

    [Fact]
    public void ADatePeriodsDistanceWithAPartOfADayFailsTheCompile()
        => AssertRefused(new DateInputComponent("field") { IsRange = true, MinDistance = TimeSpan.FromHours(12) });

    [Fact]
    public void ATimePeriodsDistanceOfADayFailsTheCompile()
        => AssertRefused(new TimeInputComponent("field") { IsRange = true, MinDistance = TimeSpan.FromDays(1) });

    [Fact]
    public void AProgressValuePastItsBoundsFailsTheCompile()
        => AssertRefused(new ProgressComponent("field") { Max = 10, Value = 20 });

    [Fact]
    public void ASliderStepOfZeroFailsTheCompile()
        => AssertRefused(new SliderComponent("field") { Step = 0 });

    [Fact]
    public void ASliderDistanceLongerThanItsTrackFailsTheCompile()
        => AssertRefused(new SliderComponent("field") { IsRange = true, Min = 0, Max = 20, MinDistance = 30 });

    [Fact]
    public void ASliderValueOffItsStepFailsTheCompile()
        => AssertRefused(new SliderComponent("field") { Step = 5, Value = 12 });

    [Fact]
    public void AMultiSelectMaximumOfZeroFailsTheCompile()
        => AssertRefused(new MultiSelectComponent("field") { MaxSelected = 0 });

    [Fact]
    public void AMultiSelectHoldingMoreKeysThanItsMaximumFailsTheCompile()
        => AssertRefused(new MultiSelectComponent("field") { MaxSelected = 1, Value = ["a", "b"] });

    [Fact]
    public void ATextMaximumLengthOfZeroFailsTheCompile()
        => AssertRefused(new TextAreaComponent("field") { MaxLength = 0 });

    [Fact]
    public void AFileSizeLimitOfZeroFailsTheCompile()
        => AssertRefused(new FileInputComponent("field") { MaxFileSize = 0 });

    [Fact]
    public void AValidConfigurationCompiles()
    {
        StackPanelComponent root = new StackPanelComponent("root")
            .AddChild(new NumberInputComponent("number") { Min = 0, Max = 10, Value = 5, AllowDecimals = false })
            .AddChild(new SliderComponent("slider") { IsRange = true, Min = 0, Max = 100, Step = 5, Value = 10, EndValue = 40, MinDistance = 20 })
            .AddChild(new DateInputComponent("date") { IsRange = true, MinDistance = TimeSpan.FromDays(2) })
            .AddChild(new TimeInputComponent("time") { IsRange = true, MinDistance = TimeSpan.FromHours(1) })
            .AddChild(new MultiSelectComponent("tags") { MaxSelected = 2, Value = ["a", "a", "b"] })
            .AddChild(new TextInputComponent("text") { MaxLength = 40 })
            .AddChild(new FileInputComponent("file") { MaxFileSize = 1024 });

        Assert.NotNull(UIViewCompiler.Compile(new UITestConfigurationView(root), null));
    }

    private static void AssertRefused(IVisualComponent component)
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => UIViewCompiler.Compile(new UITestConfigurationView(component), null));

        Assert.Contains("'field'", error.Message, StringComparison.Ordinal);
        _ = Assert.IsAssignableFrom<ArgumentException>(error.InnerException);
    }
}

internal sealed class UITestConfigurationView(IVisualComponent root) : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.configuration";

    protected override IVisualComponent CreateContent()
        => root;
}
