using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs.NumberInput;
using DemoApp.Views.Base;

namespace DemoApp.Views.Inputs.NumberInput;

/// <summary>
/// One numeric field and every property that can be bound to it; then money, a count, a percentage or a limit: what the value may be, and how it is written down.
/// </summary>
/// <remarks>The Format rows can leave the value in a state the component refuses, so the controller brings it back with them. A bound the server holds is on the Values page.</remarks>
internal sealed class NumberInputView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(NumberInputController.ValueGroup);
    private const string FieldGroup = nameof(NumberInputController.FieldGroup);
    private const string AffixesGroup = nameof(NumberInputController.AffixesGroup);
    private const string FormatGroup = nameof(NumberInputController.FormatGroup);
    private const string LabelGroup = nameof(NumberInputController.LabelGroup);
    private const string BorderGroup = nameof(NumberInputController.BorderGroup);

    public static string ViewKey => "demo.inputs.number-input";

    protected override string ComponentRoute => "/inputs/number-input";
    protected override string Header => "demo.inputs.number-input.header";
    protected override string HeaderDescription => "demo.inputs.number-input.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/values", "demo.nav.mechanisms.values");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new NumberInputComponent()
            .BindStandard()
            .BindValue<NumberInputController>(static x => x.ValueGroup.Value)
            .BindMin<NumberInputController>(static x => x.ValueGroup.Min)
            .BindMax<NumberInputController>(static x => x.ValueGroup.Max)
            .BindStep<NumberInputController>(static x => x.ValueGroup.Step)
            .BindIsReadOnly<NumberInputController>(static x => x.ValueGroup.IsReadOnly)
            .BindAppearance<NumberInputController>(static x => x.FieldGroup.Appearance)
            .BindSize<NumberInputController>(static x => x.FieldGroup.Size)
            .BindPlaceholder<NumberInputController>(static x => x.FieldGroup.Placeholder)
            .BindShowClearButton<NumberInputController>(static x => x.FieldGroup.ShowClearButton)
            .BindShowStepper<NumberInputController>(static x => x.FieldGroup.ShowStepper)
            .BindPrefixText<NumberInputController>(static x => x.AffixesGroup.PrefixText)
            .BindSuffixText<NumberInputController>(static x => x.AffixesGroup.SuffixText)
            .BindPrefixIcon<NumberInputController>(static x => x.AffixesGroup.PrefixIcon)
            .BindSuffixIcon<NumberInputController>(static x => x.AffixesGroup.SuffixIcon)
            .BindDisplayFormat<NumberInputController>(static x => x.FormatGroup.DisplayFormat)
            .BindAllowDecimals<NumberInputController>(static x => x.FormatGroup.AllowDecimals)
            .BindAllowNegative<NumberInputController>(static x => x.FormatGroup.AllowNegative)
            .BindAllowThousandsSeparator<NumberInputController>(static x => x.FormatGroup.AllowThousandsSeparator)
            .BindTrimTrailingZeros<NumberInputController>(static x => x.FormatGroup.TrimTrailingZeros)
            .BindLabel(LabelGroup)
            .BindBorder(BorderGroup)
            .SetPlacement(1, 1, 24, 1)
        ));

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ValueGroup, "Value"),
            DemoUI.CreateOptionSection(FieldGroup, "Field"),
            DemoUI.CreateOptionSection(AffixesGroup, "Affixes"),
            DemoUI.CreateOptionSection(FormatGroup, "Format"),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        => [.. DemoUI.CreateColumns([CreateQuantityGroup()], [CreateFormatGroup()]), CreateBoundsGroup(), CreateLinkedQuotaGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateStyleMatrixGroup()])];

    /// <summary>
    /// What the affixes are for: a unit belongs beside the number rather than in it — a service's settings, outlined throughout.
    /// </summary>
    private static ContainerComponent CreateQuantityGroup()
    {
        return DemoUI.CreateExample("Steppers, units & affixes",
            UILayout.Stack(12)
                .AddChild(new NumberInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Replicas")
                    .SetValue(12)
                    .SetRange(1, 64)
                    .SetStep(1)
                    .SetShowStepper()
                )
                .AddChild(new NumberInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Request timeout")
                    .SetValue(30)
                    .SetSuffixText("seconds")
                    .SetStep(5)
                    .SetShowStepper()
                )
                .AddChild(new NumberInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Monthly spend")
                    .SetValue(2400)
                    .SetPrefixText("€")
                    .SetAllowThousandsSeparator()
                    .SetStep(100)
                )
                .AddChild(new NumberInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Error budget spent")
                    .SetIcon(DemoIcons.Alert)
                    .SetValue(41.5m)
                    .SetSuffixText("%")
                    .SetRange(0, 100)
                    .SetAllowDecimals()
                    .SetStep(0.5m)
                )
        );
    }

    /// <summary>
    /// What may be typed follows from the thing being measured, so each row is named by the thing rather than by the flag.
    /// </summary>
    private static ContainerComponent CreateFormatGroup()
    {
        return DemoUI.CreateExample("Decimal, sign & display formatting",
            UILayout.Stack(12)
                .AddChild(new NumberInputComponent()
                    .SetTitle("Replicas — a count, so no decimals and no minus")
                    .SetValue(12)
                    .SetAllowDecimals(false)
                    .SetAllowNegative(false)
                    .SetShowStepper()
                )
                .AddChild(new NumberInputComponent()
                    .SetTitle("Latency budget — decimals, no trailing zeros")
                    .SetValue(1.500m)
                    .SetSuffixText("ms")
                    .SetAllowDecimals()
                    .SetTrimTrailingZeros()
                )
                .AddChild(new NumberInputComponent()
                    .SetTitle("Price per seat — money, always two places")
                    .SetValue(6m)
                    .SetPrefixText("€")
                    .SetAllowDecimals()
                    .SetDisplayFormat("N2")
                )
                .AddChild(new NumberInputComponent()
                    .SetTitle("Time zone offset — the one field that may go below zero")
                    .SetValue(-5)
                    .SetSuffixText("hours")
                    .SetAllowNegative()
                    .SetAllowDecimals()
                ),
            note: "Every rule here is a property; what the page is for is which rule the measured thing asks for."
        );
    }

    /// <summary>
    /// What the field says about a value: the ends it refuses outright, the answer it insists on, and two rules on one field of
    /// which only the stronger ever speaks.
    /// </summary>
    /// <remarks>Full width, three across: the three are read against each other, not down a column.</remarks>
    private static ContainerComponent CreateBoundsGroup()
    {
        return DemoUI.CreateExample("Range bounds & multi-rule validation",
            UILayout.Row(24)
                .AddChild(DemoUI.CreateLabelled("Both ends — the stepper stops at them, a number typed past one is refused", new NumberInputComponent()
                    .SetTitle("Replicas")
                    .SetValue(8)
                    .SetRange(1, 64)
                    .SetShowStepper()
                    .SetWidth(UILayoutLength.Absolute(300))
                    )
                )
                .AddChild(DemoUI.CreateLabelled("Empty is not an answer", new NumberInputComponent()
                    .SetTitle("Replicas")
                    .SetPlaceholder("How many?")
                    .SetShowStepper()
                    .Required("A replica count is required.")
                    .SetWidth(UILayoutLength.Absolute(300))
                    )
                )
                .AddChild(DemoUI.CreateLabelled("Two rules, and the field says the graver one", new NumberInputComponent()
                    .SetTitle("Monthly spend")
                    .SetPrefixText("€")
                    .SetValue(50)
                    .SetAllowThousandsSeparator()
                    .SetStep(10)
                    .SetShowStepper()
                    .Validate(UIValidationTrigger.Change, UIComparisonOperator.GreaterOrEqual, 10, "Under €10 the plan cannot be billed at all.", UIValidationSeverity.Error)
                    .Validate(UIValidationTrigger.Change, UIComparisonOperator.GreaterOrEqual, 100, "Under €100 the plan costs more to run than it takes.", UIValidationSeverity.Warning)
                    .SetWidth(UILayoutLength.Absolute(300))
                    )
                ),
            columns: 24,
            note: "`Min` and `Max` are validated with the value rather than only guarding the stepper: type 100 and the field keeps it and says \"At most 64.\" rather than pulling it back to 64; bound, it would not be sent. "
                + "The spend carries two `Validate` rules on the `Change` trigger, so both are answered on every keystroke — type 5 and the error speaks, 50 and the warning does, 150 and neither."
        );
    }

    private static ContainerComponent CreateLinkedQuotaGroup()
        => DemoUI.CreateExample("Live cross-bound Min/Max autoscaling calculator",
            UILayout.Stack(12)
                .AddChild(UILayout.Row(24)
                    .AddChild(new NumberInputComponent()
                        .SetAppearance(UIInputAppearance.Outline)
                        .SetTitle("Minimum replicas (floor)")
                        .SetWidth(UILayoutLength.Absolute(240))
                        .SetMin(1)
                        .BindMax<LinkedQuotaGroupContext>(static x => x.Ceiling, UIBindingScope.Relative)
                        .BindValue<LinkedQuotaGroupContext>(static x => x.Floor, UIBindingScope.Relative)
                        .SetAllowDecimals(false)
                        .SetShowStepper()
                        .OnChange(nameof(NumberInputController.RecalculateQuota))
                    )
                    .AddChild(new NumberInputComponent()
                        .SetAppearance(UIInputAppearance.Outline)
                        .SetTitle("Maximum replicas (ceiling)")
                        .SetWidth(UILayoutLength.Absolute(240))
                        .BindMin<LinkedQuotaGroupContext>(static x => x.Floor, UIBindingScope.Relative)
                        .SetMax(64)
                        .BindValue<LinkedQuotaGroupContext>(static x => x.Ceiling, UIBindingScope.Relative)
                        .SetAllowDecimals(false)
                        .SetShowStepper()
                        .OnChange(nameof(NumberInputController.RecalculateQuota))
                    )
                )
                .AddChild(new BadgeComponent()
                    .SetHorizontalAlignment(UIAlignment.Start)
                    .SetVariant(UIBadgeVariant.Primary)
                    .BindTitle<LinkedQuotaGroupContext>(static x => x.Estimate, UIBindingScope.Relative)
                ),
            columns: 24,
            context: nameof(NumberInputController.QuotaGroup),
            note: "Each field's bound comes from the sibling's value (`BindMax(Ceiling)` and `BindMin(Floor)`), keeping the autoscaling window inverted-proof."
        );

    private static ContainerComponent CreateStyleMatrixGroup()
        => DemoUI.CreateExample("Appearance × size × stepper matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Small).SetTitle("Filled · Small").SetValue(8).SetSuffixText("GB").SetShowStepper(),
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Medium).SetTitle("Filled · Medium").SetValue(16).SetSuffixText("GB").SetShowStepper(),
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Medium).SetTitle("Outline · Medium").SetPrefixText("€").SetValue(128.50m).SetAllowDecimals().SetDisplayFormat("N2"),
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Large).SetTitle("Outline · Large").SetValue(250).SetSuffixText("ms").SetShowStepper(),
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Underline).SetTitle("Underline · Inline").SetValue(99.9m).SetAllowDecimals().SetSuffixText("%"),
                    new NumberInputComponent().SetAppearance(UIInputAppearance.Ghost).SetTitle("Ghost · Quiet cell").SetValue(42).SetShowStepper()
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme island"),
                        new NumberInputComponent().SetAppearance(UIInputAppearance.Filled).SetTitle("Dark Filled + stepper").SetValue(12).SetShowStepper(),
                        new NumberInputComponent().SetAppearance(UIInputAppearance.Outline).SetTitle("Dark Outline + currency").SetPrefixText("€").SetValue(640).SetAllowThousandsSeparator()
                    ))
            ),
            columns: 24
        );
}
