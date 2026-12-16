using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs;

namespace DemoApp.Controllers.Choices.RadioGroup;

/// <summary>
/// The list a radio group shows, plus the direction its options are laid out in.
/// </summary>
internal sealed partial class RadioOptionsGroupContext : OptionListGroupContext
{
    [RecursiveMember]
    public partial UIOrientation? Orientation { get; set; } = UIOrientation.Vertical;

    [RecursiveMember]
    public partial UISize? Size { get; set; } = UISize.Medium;

    [RecursiveMember]
    public partial UIResponsive<double>? Spacing { get; set; }

    public RadioOptionsGroupContext()
    {
        AddOption(nameof(Orientation), CycleOrientation, () => Orientation);
        AddOption(nameof(Size), CycleSize, () => Size);
        AddOption(nameof(Spacing), CycleSpacing, () => Spacing);
    }

    public void CycleOrientation()
        => SetLastChange(nameof(Orientation), Orientation = CycleEnum(Orientation));

    public void CycleSize()
        => SetLastChange(nameof(Size), Size = CycleEnum(Size));

    // Unset is the stylesheet's own gap for the orientation; the rest are what an author would write.
    public void CycleSpacing()
        => SetLastChange(nameof(Spacing), Spacing = CycleValue(Spacing, null, 4d, 12d, 24d));
}

/// <summary>
/// One command per options section, each dispatching to the row its key names.
/// </summary>
internal sealed partial class RadioGroupController() : DemoStandardController
{
    [RecursiveMember]
    public partial OptionValueGroupContext ValueGroup { get; set; } = new();

    [RecursiveMember]
    public partial RadioOptionsGroupContext OptionsGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextLabelGroupContext LabelGroup { get; set; } = new("Deploy target");

    [RecursiveMember]
    public partial ComputeTierRadioGroupContext TierGroup { get; set; } = new();

    [UICommand]
    public void SelectComputeTier()
        => TierGroup.Describe();
}

/// <summary>Live compute tier choice with disabled exhausted hardware option.</summary>
internal sealed partial class ComputeTierRadioGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial string? Tier { get; set; } = "standard";

    [RecursiveMember]
    public partial string PriceSummary { get; set; } = "Standard · 4 vCPU · 16 GB RAM · 64 € / mo";

    public void Describe()
    {
        PriceSummary = Tier switch
        {
            "starter" => "Starter · 2 vCPU · 4 GB RAM · 18 € / mo",
            "dedicated" => "Dedicated · 16 vCPU · 64 GB RAM · 240 € / mo",
            _ => "Standard · 4 vCPU · 16 GB RAM · 64 € / mo"
        };
        LogEvent(PriceSummary);
    }
}
