using System.Threading;
using System.Threading.Tasks;
using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Inputs.NumberInput;

/// <summary>
/// The number, and the window it is allowed to move in.
/// </summary>
/// <remarks>Min and Max live with the value because the control validates the three together.</remarks>
internal sealed partial class NumberValueGroupContext : InputValueGroupContext
{
    [RecursiveMember]
    public partial decimal? Value { get; set; } = 12.5m;

    [RecursiveMember]
    public partial decimal? Min { get; set; }

    [RecursiveMember]
    public partial decimal? Max { get; set; }

    [RecursiveMember]
    public partial decimal? Step { get; set; }

    public NumberValueGroupContext()
    {
        AddOption(nameof(Value), CycleValue, () => Value);
        AddOption(nameof(Min), CycleMin, () => Min);
        AddOption(nameof(Max), CycleMax, () => Max);
        AddOption(nameof(Step), CycleStep, () => Step);
        AddReadOnlyOption();
    }

    // No row clamps for itself: only the controller knows whether decimals and the minus sign are still allowed.
    public void CycleValue()
        => SetLastChange(nameof(Value), Value = CycleValue(Value, 12.5m, -3m, 1250m, null));

    public void CycleMin()
        => SetLastChange(nameof(Min), Min = CycleValue(Min, null, 0m, -100m));

    public void CycleMax()
        => SetLastChange(nameof(Max), Max = CycleValue(Max, null, 100m, 2000m));

    // Seen with ShowStepper on, or with the arrow keys in the field.
    public void CycleStep()
        => SetLastChange(nameof(Step), Step = CycleValue(Step, null, 0.5m, 5m, 100m));

    /// <summary>
    /// Brings the value back between the bounds, and the bounds back into order, under the Format section's rules.
    /// </summary>
    public void Clamp(bool allowDecimals = true, bool allowNegative = true)
    {
        if (Min is decimal min && Max is decimal max && min > max)
            (Min, Max) = (max, min);

        if (!allowDecimals)
        {
            if (Min is decimal decimalMin)
                Min = decimal.Truncate(decimalMin);

            if (Max is decimal decimalMax)
                Max = decimal.Truncate(decimalMax);

            if (Step is decimal decimalStep && decimal.Truncate(decimalStep) != decimalStep)
                Step = decimalStep < 1m ? 1m : decimal.Truncate(decimalStep);
        }

        if (!allowNegative)
        {
            if (Min is decimal lowerBound && lowerBound < 0m)
                Min = 0m;

            if (Max is decimal upperBound && upperBound < 0m)
                Max = 0m;
        }

        if (Value is not decimal value)
            return;

        if (!allowDecimals)
            value = decimal.Truncate(value);

        if (!allowNegative && value < 0m)
            value = 0m;

        if (Min is decimal lower && value < lower)
            value = lower;
        else if (Max is decimal upper && value > upper)
            value = upper;

        Value = value;
    }
}

/// <summary>
/// The field itself: the appearances, size, empty hint, clear button and stepper.
/// </summary>
internal sealed partial class NumberFieldGroupContext : ClearableFieldGroupContext
{
    [RecursiveMember]
    public partial bool ShowStepper { get; set; }

    public NumberFieldGroupContext() : base("0")
    {
        AddAppearanceOption();
        AddSizeOption();
        AddPlaceholderOption();
        AddClearButtonOption();
        AddOption(nameof(ShowStepper), ToggleShowStepper, () => ShowStepper);
    }

    public void ToggleShowStepper()
        => SetLastChange(nameof(ShowStepper), ShowStepper = !ShowStepper);
}

/// <summary>
/// What the number is allowed to be, and how it is written down once it is.
/// </summary>
/// <remarks>These four can leave the value in a state the component refuses, so the controller brings it back with them.</remarks>
internal sealed partial class NumberFormatGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial string? DisplayFormat { get; set; }

    [RecursiveMember]
    public partial bool AllowDecimals { get; set; } = true;

    [RecursiveMember]
    public partial bool AllowNegative { get; set; } = true;

    [RecursiveMember]
    public partial bool? AllowThousandsSeparator { get; set; }

    [RecursiveMember]
    public partial bool TrimTrailingZeros { get; set; }

    public NumberFormatGroupContext()
    {
        AddOption(nameof(DisplayFormat), CycleDisplayFormat, () => DisplayFormat);
        AddOption(nameof(AllowDecimals), ToggleAllowDecimals, () => AllowDecimals);
        AddOption(nameof(AllowNegative), ToggleAllowNegative, () => AllowNegative);
        AddOption(nameof(AllowThousandsSeparator), CycleAllowThousandsSeparator, () => AllowThousandsSeparator);
        AddOption(nameof(TrimTrailingZeros), ToggleTrimTrailingZeros, () => TrimTrailingZeros);
    }

    public void CycleDisplayFormat()
        => SetLastChange(nameof(DisplayFormat), DisplayFormat = CycleValue(DisplayFormat, null, "N2", "C"));

    public void ToggleAllowDecimals()
        => SetLastChange(nameof(AllowDecimals), AllowDecimals = !AllowDecimals);

    public void ToggleAllowNegative()
        => SetLastChange(nameof(AllowNegative), AllowNegative = !AllowNegative);

    // Unset leaves it to DisplayFormat: cycle the format with each to see N2 and C group and nothing else.
    public void CycleAllowThousandsSeparator()
        => SetLastChange(nameof(AllowThousandsSeparator), AllowThousandsSeparator = CycleValue(AllowThousandsSeparator, null, true, false));

    public void ToggleTrimTrailingZeros()
        => SetLastChange(nameof(TrimTrailingZeros), TrimTrailingZeros = !TrimTrailingZeros);
}

/// <summary>
/// One command per options section, each dispatching to the row its key names.
/// </summary>
internal sealed partial class NumberInputController() : DemoStandardController
{
    [RecursiveMember]
    public partial NumberValueGroupContext ValueGroup { get; set; } = new();

    [RecursiveMember]
    public partial NumberFieldGroupContext FieldGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextAffixesGroupContext AffixesGroup { get; set; } = new("€", "seconds", DemoIcons.Clock, DemoIcons.Sliders);

    [RecursiveMember]
    public partial NumberFormatGroupContext FormatGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextLabelGroupContext LabelGroup { get; set; } = new("Request timeout");

    [RecursiveMember]
    public partial BorderGroupContext BorderGroup { get; set; } = new();

    [RecursiveMember]
    public partial LinkedQuotaGroupContext QuotaGroup { get; set; } = new();

    /// <summary>
    /// The one page whose rows reach into another section: the value follows the constraint that was just tightened.
    /// </summary>
    protected override Task OnOptionCycledAsync(string group, string id, CancellationToken cancellationToken)
    {
        if (group is nameof(ValueGroup) or nameof(FormatGroup))
            ValueGroup.Clamp(FormatGroup.AllowDecimals, FormatGroup.AllowNegative);

        return Task.CompletedTask;
    }

    [UICommand]
    public void RecalculateQuota()
        => QuotaGroup.Recalculate();
}

/// <summary>Cross-bound <c>Min</c>/<c>Max</c> autoscaling floor and ceiling with live monthly euro estimate.</summary>
internal sealed partial class LinkedQuotaGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial decimal? Floor { get; set; } = 4;

    [RecursiveMember]
    public partial decimal? Ceiling { get; set; } = 16;

    [RecursiveMember]
    public partial string Estimate { get; set; } = "Baseline 128 € / mo · Burst cap 512 € / mo";

    public void Recalculate()
    {
        var min = Floor ?? 1m;
        var max = Ceiling ?? min;
        if (max < min)
        {
            max = min;
            Ceiling = max;
        }

        Estimate = $"Baseline {min * 32m:0} € / mo · Burst cap {max * 32m:0} € / mo";
        LogEvent(Estimate);
    }
}
