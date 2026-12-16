using System;
using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs.Temporal;
using DemoApp.Views.Base;

namespace DemoApp.Views.Inputs.Temporal;

/// <summary>
/// One moment field — a date, a time and the offset they are read in — and every property that can be bound to it; then a moment
/// rather than a day or a time of day: one popup, and one value that carries an offset.
/// </summary>
/// <remarks>
/// <c>Format</c>, <c>Culture</c>, <c>FormatMessage</c>, <c>Step</c> and <c>FirstDayOfWeek</c> are unbindable and have no rows. The page's
/// language is shown for the whole family on the date input's page.
/// </remarks>
internal sealed class DateTimeInputView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ValueGroup = nameof(DateTimeInputController.ValueGroup);
    private const string FieldGroup = nameof(DateTimeInputController.FieldGroup);
    private const string LabelGroup = nameof(DateTimeInputController.LabelGroup);
    private const string BorderGroup = nameof(DateTimeInputController.BorderGroup);
    private static readonly DateTimeOffset Cutover = new(2026, 8, 12, 2, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WindowOpens = new(2026, 8, 12, 1, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WindowCloses = new(2026, 8, 12, 5, 0, 0, TimeSpan.Zero);

    public static string ViewKey => "demo.inputs.date-time-input";

    protected override string ComponentRoute => "/inputs/date-time-input";
    protected override string Header => "demo.inputs.date-time-input.header";
    protected override string HeaderDescription => "demo.inputs.date-time-input.description";

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(360,
            ("One moment", frame => frame.AddChild(Bind(new DateTimeInputComponent()))),
            ("A period: both ends on one calendar, the clock for the end being set", frame => frame.AddChild(Bind(new DateTimeInputComponent()).SetIsRange()))
        );

    /// <summary>The same rows on both panes: <c>IsRange</c> is authoring-only, so the period is a second instance.</summary>
    private static DateTimeInputComponent Bind(DateTimeInputComponent input)
        => input
            .BindStandard()
            .BindValue<DateTimeInputController>(static x => x.ValueGroup.Value)
            .BindMin<DateTimeInputController>(static x => x.ValueGroup.Min)
            .BindMax<DateTimeInputController>(static x => x.ValueGroup.Max)
            .BindIsReadOnly<DateTimeInputController>(static x => x.ValueGroup.IsReadOnly)
            .BindDisplayFormat<DateTimeInputController>(static x => x.FieldGroup.DisplayFormat)
            .BindAppearance<DateTimeInputController>(static x => x.FieldGroup.Appearance)
            .BindSize<DateTimeInputController>(static x => x.FieldGroup.Size)
            .BindPrefixIcon<DateTimeInputController>(static x => x.FieldGroup.PrefixIcon)
            .BindSuffixIcon<DateTimeInputController>(static x => x.FieldGroup.SuffixIcon)
            .BindLabel(LabelGroup)
            .BindBorder(BorderGroup)
            .BindEndValue<DateTimeInputController>(static x => x.ValueGroup.EndValue)
            .BindMinDistance<DateTimeInputController>(static x => x.ValueGroup.MinDistance)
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
        => DemoUI.CreateColumns([CreateUsesGroup(), CreateBoundsGroup()], [CreateFormatGroup(), CreateAgainstNarrowerGroup()]);

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateAppearanceMatrixGroup()])];

    /// <summary>
    /// The jobs it is given: a scheduled moment, and the two ends of a window that may cross midnight — a change request's form,
    /// outlined throughout.
    /// </summary>
    private static ContainerComponent CreateUsesGroup()
    {
        return DemoUI.CreateExample("Timestamp & date-time range",
            UILayout.Stack(16)
                .AddChild(new DateTimeInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Cutover starts")
                    .SetIcon(DemoIcons.Clock)
                    .SetValue(Cutover)
                    .SetStepMinutes(15)
                )
                // One period: the calendar takes both ends, the clock the end being set, and the two fields cannot cross.
                .AddChild(new DateTimeInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Deploy freeze")
                    .SetIsRange()
                    .SetValue(WindowOpens)
                    .SetEndValue(WindowCloses)
                    .SetStepMinutes(30)
                    .SetBadgeTitle("UTC")
                    .SetBadgeVariant(UIBadgeVariant.Info)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetAppearance(UIInputAppearance.Outline)
                    .SetTitle("Snapshot taken at")
                    .SetPrefixIcon(DemoIcons.History)
                    .SetDisplayFormat("yyyy-MM-dd HH:mm")
                    .SetValue(Cutover)
                    .SetIsReadOnly(true)
                )
        );
    }

    /// <summary>
    /// The format carries both halves at once; unset, the framework's own <c>yyyy-MM-dd HH:mm</c>.
    /// </summary>
    private static ContainerComponent CreateFormatGroup()
    {
        return DemoUI.CreateExample("Display formats",
            UILayout.Stack(16)
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("Unset — yyyy-MM-dd HH:mm")
                    .SetValue(Cutover)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("dd.MM.yyyy HH:mm")
                    .SetDisplayFormat("dd.MM.yyyy HH:mm")
                    .SetValue(Cutover)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("dd MMM yyyy, HH:mm:ss")
                    .SetDisplayFormat("dd MMM yyyy, HH:mm:ss")
                    .SetValue(Cutover)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("ddd d MMM, h:mm tt")
                    .SetDisplayFormat("ddd d MMM, h:mm tt")
                    .SetValue(Cutover)
                )
        );
    }

    /// <summary>
    /// Bounded at both ends, which greys out the calendar as well as refusing what is typed.
    /// </summary>
    private static ContainerComponent CreateBoundsGroup()
    {
        return DemoUI.CreateExample("Min/max bounds & week start",
            UILayout.Stack(16)
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("Inside the maintenance window")
                    .SetDisplayFormat("yyyy-MM-dd HH:mm")
                    .SetValue(Cutover)
                    .SetRange(WindowOpens, WindowCloses)
                    .SetStepMinutes(15)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("Weeks starting Monday")
                    .SetFirstDayOfWeek(UIDayOfWeek.Monday)
                    .SetValue(Cutover)
                )
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("Weeks starting Sunday")
                    .SetFirstDayOfWeek(UIDayOfWeek.Sunday)
                    .SetValue(Cutover)
                )
        );
    }

    /// <summary>
    /// The same moment expressed three ways; two narrow fields fail as soon as the time can belong to the next day.
    /// </summary>
    private static ContainerComponent CreateAgainstNarrowerGroup()
    {
        return DemoUI.CreateExample("Combined vs separate date and time fields",
            UILayout.Stack(16)
                .AddChild(new DateTimeInputComponent()
                    .SetTitle("One field")
                    .SetDisplayFormat("yyyy-MM-dd HH:mm")
                    .SetValue(Cutover)
                    .SetStepMinutes(15)
                )
                .AddChild(new DateInputComponent()
                    .SetTitle("Two fields — the day")
                    .SetDisplayFormat("yyyy-MM-dd")
                    .SetValue(new DateOnly(2026, 8, 12))
                )
                .AddChild(new TimeInputComponent()
                    .SetTitle("and the time of day")
                    .SetDisplayFormat("HH:mm")
                    .SetValue(new TimeOnly(2, 30))
                    .SetStepMinutes(15)
                )
                .AddChild(UIText.Note("**Split them** while the two answers are independent — a birthday and a reminder time. **Keep them together** when one is meaningless without the other, or when the window runs past midnight."))
        );
    }

    private static ContainerComponent CreateAppearanceMatrixGroup()
        => DemoUI.CreateExample("Appearance × size & dark-theme matrix",
            UILayout.Columns(24,
                UILayout.Stack(12,
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Small).SetTitle("Filled · Small").SetValue(Cutover),
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetSize(UISize.Medium).SetTitle("Filled · Medium + Clear").SetValue(Cutover).SetShowClearButton(),
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Medium).SetTitle("Outline · Range").SetIsRange().SetValue(WindowOpens).SetEndValue(WindowCloses),
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetSize(UISize.Large).SetTitle("Outline · Large").SetValue(Cutover),
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Underline).SetTitle("Underline · Medium").SetValue(Cutover),
                    new DateTimeInputComponent().SetAppearance(UIInputAppearance.Ghost).SetTitle("Ghost · Inline").SetValue(Cutover)
                ),
                new SurfaceComponent()
                    .SetTheme(UIThemeMode.Dark)
                    .SetSurface(UISurfaceStyle.Background)
                    .SetPadding(UIThickness.Uniform(16))
                    .SetContent(UILayout.Stack(12,
                        UIText.Label("Dark theme island"),
                        new DateTimeInputComponent().SetAppearance(UIInputAppearance.Filled).SetTitle("Dark Filled").SetValue(Cutover),
                        new DateTimeInputComponent().SetAppearance(UIInputAppearance.Outline).SetTitle("Dark Outline Range").SetIsRange().SetValue(WindowOpens).SetEndValue(WindowCloses)
                    ))
            ),
            columns: 24
        );
}
