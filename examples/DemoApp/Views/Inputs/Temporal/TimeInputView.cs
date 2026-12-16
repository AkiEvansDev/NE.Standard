using System;
using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs.Temporal;
using DemoApp.Views.Base;

namespace DemoApp.Views.Inputs.Temporal;

/// <summary>
/// One time field and every property that can be bound to it; then the one temporal control with no popup: a segmented editor, one
/// span per clock unit, built from the <c>DisplayFormat</c> tokens.
/// </summary>
/// <remarks>
/// <c>Format</c>, <c>Culture</c>, <c>FormatMessage</c> and <c>Step</c> are unbindable and have no rows. The page's
/// language is shown for the whole family on the date input's page.
/// </remarks>
internal sealed class TimeInputView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(TimeInputController.ValueGroup);
    private const string FieldGroup = nameof(TimeInputController.FieldGroup);
    private const string LabelGroup = nameof(TimeInputController.LabelGroup);
    private const string BorderGroup = nameof(TimeInputController.BorderGroup);
    private static readonly TimeOnly Standup = new(9, 30);
    private static readonly TimeOnly Window = new(2, 15, 30);

    public static string ViewKey => "demo.inputs.time-input";

    protected override string ComponentRoute => "/inputs/time-input";
    protected override string Header => "demo.inputs.time-input.header";
    protected override string HeaderDescription => "demo.inputs.time-input.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/settings", "demo.nav.screens.settings");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(360,
            ("One time", frame => frame.AddChild(Bind(new TimeInputComponent()))),
            ("A period: two clocks, one stepper", frame => frame.AddChild(Bind(new TimeInputComponent()).SetIsRange()))
        );

    /// <summary>The same rows on both panes: <c>IsRange</c> is authoring-only, so the period is a second instance.</summary>
    private static TimeInputComponent Bind(TimeInputComponent input)
        => input
            .BindStandard()
            .BindValue<TimeInputController>(static x => x.ValueGroup.Value)
            .BindMin<TimeInputController>(static x => x.ValueGroup.Min)
            .BindMax<TimeInputController>(static x => x.ValueGroup.Max)
            .BindIsReadOnly<TimeInputController>(static x => x.ValueGroup.IsReadOnly)
            .BindDisplayFormat<TimeInputController>(static x => x.FieldGroup.DisplayFormat)
            .BindAppearance<TimeInputController>(static x => x.FieldGroup.Appearance)
            .BindSize<TimeInputController>(static x => x.FieldGroup.Size)
            .BindPrefixIcon<TimeInputController>(static x => x.FieldGroup.PrefixIcon)
            .BindSuffixIcon<TimeInputController>(static x => x.FieldGroup.SuffixIcon)
            .BindLabel(LabelGroup)
            .BindBorder(BorderGroup)
            .BindEndValue<TimeInputController>(static x => x.ValueGroup.EndValue)
            .BindMinDistance<TimeInputController>(static x => x.ValueGroup.MinDistance)
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ValueGroup, "Value", note: "EndValue and MinDistance are the period's: an end nearer the other than the distance is not on offer."),
            DemoUI.CreateOptionSection(FieldGroup, "Field"),
            DemoUI.CreateOptionSection(LabelGroup, "Label"),
            DemoUI.CreateOptionSection(BorderGroup, "Border")
        );

    protected override IVisualComponent[] CreateExamples()
        // Paired by height: the compact settings list beside the bounds, the segments beside the steps.
        => DemoUI.CreateColumns([CreateUsesGroup(), CreateSegmentsGroup()], [CreateBoundsGroup(), CreateStepGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateAppearanceMatrixGroup()])];

    /// <summary>The jobs it is given, and the pair that is a window rather than a moment.</summary>
    /// <remarks>
    /// A settings list, so each row reads as one: the caption inside an underlined row and the time at its far end, as a settings
    /// screen draws its values.
    /// </remarks>
    private static ContainerComponent CreateUsesGroup()
    {
        return DemoUI.CreateExample("Single time & time range",
            UILayout.Stack(8)
                .AddChild(new TimeInputComponent()
                    .SetAppearance(UIInputAppearance.Underline)
                    .SetTitlePlacement(UIInputTitlePlacement.Inside)
                    .SetTitle("Daily digest is sent at")
                    .SetIcon(DemoIcons.Clock)
                    .SetValue(Standup)
                    .SetStepMinutes(15)
                )
                // One period: two clocks in the row, one stepper, and an end stepped past the start swaps with it.
                .AddChild(new TimeInputComponent()
                    .SetAppearance(UIInputAppearance.Underline)
                    .SetTitlePlacement(UIInputTitlePlacement.Inside)
                    .SetTitle("Maintenance window, at least an hour")
                    .SetIsRange()
                    .SetMinDistance(TimeSpan.FromHours(1))
                    .SetValue(new TimeOnly(2, 0))
                    .SetEndValue(new TimeOnly(4, 0))
                    .SetStepMinutes(30)
                    .SetBadgeTitle("UTC")
                    .SetBadgeVariant(UIBadgeVariant.Info)
                )
                .AddChild(new TimeInputComponent()
                    .SetAppearance(UIInputAppearance.Underline)
                    .SetTitlePlacement(UIInputTitlePlacement.Inside)
                    .SetTitle("Quiet hours end at")
                    .SetPrefixIcon(DemoIcons.Clock)
                    .SetDisplayFormat("HH:mm")
                    .SetValue(new TimeOnly(7, 0))
                    .SetStepMinutes(30)
                )
        );
    }

    /// <summary>
    /// The format decides which segments the editor has; one with no seconds has no seconds segment to tab into.
    /// </summary>
    private static ContainerComponent CreateSegmentsGroup()
    {
        return DemoUI.CreateExample("Format-driven segments (24h, AM/PM, seconds)",
            UILayout.Stack(16)
                .AddChild(new TimeInputComponent()
                    .SetTitle("Unset — HH:mm, two segments, 24 hours")
                    .SetValue(Standup)
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("h:mm tt — a third for AM or PM")
                    .SetDisplayFormat("h:mm tt")
                    .SetValue(Standup)
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("HH:mm:ss — three")
                    .SetDisplayFormat("HH:mm:ss")
                    .SetValue(Window)
                )
        );
    }

    /// <summary>
    /// <c>Step</c> is what the arrows and the wheel move by, read once while the editor is built.
    /// </summary>
    private static ContainerComponent CreateStepGroup()
    {
        return DemoUI.CreateExample("Step intervals",
            UILayout.Stack(16)
                .AddChild(new TimeInputComponent()
                    .SetTitle("A minute at a time")
                    .SetDisplayFormat("HH:mm")
                    .SetStepMinutes(1)
                    .SetValue(Standup)
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("A quarter of an hour")
                    .SetDisplayFormat("HH:mm")
                    .SetStepMinutes(15)
                    .SetValue(Standup)
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("Five seconds")
                    .SetDisplayFormat("HH:mm:ss")
                    .SetStepSeconds(5)
                    .SetValue(Window)
                )
        );
    }

    /// <summary>
    /// <c>Min</c>/<c>Max</c> on a bounded line rather than a wrapping dial: past midnight needs two fields and a date.
    /// </summary>
    private static ContainerComponent CreateBoundsGroup()
    {
        return DemoUI.CreateExample("Min & max time bounds",
            UILayout.Stack(16)
                .AddChild(new TimeInputComponent()
                    .SetTitle("Working hours")
                    .SetDisplayFormat("HH:mm")
                    .SetValue(Standup)
                    .SetRange(new TimeOnly(8, 0), new TimeOnly(18, 0))
                    .SetStepMinutes(30)
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("Not before 08:00")
                    .SetDisplayFormat("HH:mm")
                    .SetValue(Standup)
                    .SetMin(new TimeOnly(8, 0))
                )
                .AddChild(UIText.Note("The editor is **segments only** — free text is gone for this control, so nothing it produces can fail to parse and `FormatMessage` is never reached from it."))
        );
    }

    private static ContainerComponent CreateAppearanceMatrixGroup()
        => DemoUI.CreateExample("Appearance × size & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    new TimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Small).SetTitle("Filled · Small").SetValue(Standup),
                    new TimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Medium).SetTitle("Filled · Medium").SetValue(Standup),
                    new TimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Medium).SetTitle("Outline · Range").SetIsRange().SetValue(new TimeOnly(2, 0)).SetEndValue(new TimeOnly(4, 0)),
                    new TimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Large).SetTitle("Outline · Large (HH:mm:ss)").SetDisplayFormat("HH:mm:ss").SetValue(Window),
                    new TimeInputComponent().SetAppearance(UIInputAppearance.Ghost).SetTitle("Ghost · Inline").SetValue(Standup)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme island"),
                        new TimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetTitle("Dark Filled").SetValue(Standup),
                        new TimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetTitle("Dark Outline Range").SetIsRange().SetValue(new TimeOnly(22, 0)).SetEndValue(new TimeOnly(23, 30))
                    ))
            ),
            columns: 24
        );
}
