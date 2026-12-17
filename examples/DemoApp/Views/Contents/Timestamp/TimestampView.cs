using System;
using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Contents.Timestamp;
using DemoApp.Views.Base;

namespace DemoApp.Views.Contents.Timestamp;

/// <summary>
/// One timestamp and every property that can be bound to it; then a moment where the panel shows one: the five formats of a value
/// the controller stamps, a feed kept current, and the quiet line under a record.
/// </summary>
/// <remarks>
/// The page writes the moment in the reader's zone and language; the server's first paint is UTC and says so. A moment standing in
/// words is the Words page's.
/// </remarks>
internal sealed class TimestampView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string TimestampGroup = nameof(TimestampController.TimestampGroup);
    private const string StampGroup = nameof(TimestampController.StampGroup);
    private const string ActivityGroup = nameof(TimestampController.ActivityGroup);
    private static readonly DateTimeOffset Opened = new(2026, 9, 30, 9, 14, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Resolved = new(2026, 9, 30, 11, 2, 0, TimeSpan.Zero);

    public static string ViewKey => "demo.contents.timestamp";

    protected override string ComponentRoute => "/contents/timestamp";
    protected override string Header => "demo.contents.timestamp.header";
    protected override string HeaderDescription => "demo.contents.timestamp.description";
    protected override (string Route, string Title)? ComposedIn => ("/mechanisms/words", "demo.nav.mechanisms.words");

    // Format is read once at render, so each of the five is drawn, all bound to the one moment.
    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(440,
            ("DateTime — the day and the time of day", frame => frame.AddChild(Bind(new TimestampComponent().SetFormat(UITimestampFormat.DateTime)))),
            ("Date — the day alone", frame => frame.AddChild(Bind(new TimestampComponent().SetFormat(UITimestampFormat.Date)))),
            ("Time — the time of day alone", frame => frame.AddChild(Bind(new TimestampComponent().SetFormat(UITimestampFormat.Time)))),
            ("Relative — how long ago, kept current", frame => frame.AddChild(Bind(new TimestampComponent().SetFormat(UITimestampFormat.Relative)))),
            ("RelativeDate — the day as a messenger heads it", frame => frame.AddChild(Bind(new TimestampComponent().SetFormat(UITimestampFormat.RelativeDate))))
        );

    private static TimestampComponent Bind(TimestampComponent timestamp)
        => timestamp
            .BindStandard()
            .BindValue<TimestampController>(static x => x.TimestampGroup.Value)
            .BindTextType<TimestampController>(static x => x.TimestampGroup.TextType)
            .BindColor<TimestampController>(static x => x.TimestampGroup.Color)
            .BindTooltip<TimestampController>(static x => x.TimestampGroup.Tooltip)
            .BindTooltipPlacement<TimestampController>(static x => x.TimestampGroup.TooltipPlacement)
            .SetPlacement(1, 1, 24, 1);

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(TimestampGroup, "Timestamp", "Value steps through now, yesterday, in two hours, a fixed day, none and five minutes ago, each read at the press.")
        );

    protected override IVisualComponent[] CreateExamples()
        // The five ways beside the feed and the record stacked, as tall together: paired, the record stood alone in a row of its own.
        => [CreateStampGroup(), DemoUI.CreateHalf(CreateFeedGroup(), CreateRecordGroup())];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateTypographyAndDarkMatrixGroup()])];

    /// <summary>
    /// One value of the controller's, written five ways; a press stamps it again and every one follows.
    /// </summary>
    private static ContainerComponent CreateStampGroup()
    {
        return DemoUI.CreateExample("All five UITimestampFormat modes",
            new SurfaceComponent()
                .SetContent(UILayout.Stack(10)
                    .AddChild(UILayout.Ends(
                        UIText.Label("DateTime"),
                        new TimestampComponent().BindValue<StampGroupContext>(static x => x.Moment, UIBindingScope.Relative)
                    ))
                    .AddChild(new SeparatorComponent())
                    .AddChild(UILayout.Ends(
                        UIText.Label("Date"),
                        new TimestampComponent().SetFormat(UITimestampFormat.Date).BindValue<StampGroupContext>(static x => x.Moment, UIBindingScope.Relative)
                    ))
                    .AddChild(new SeparatorComponent())
                    .AddChild(UILayout.Ends(
                        UIText.Label("Time"),
                        new TimestampComponent().SetFormat(UITimestampFormat.Time).BindValue<StampGroupContext>(static x => x.Moment, UIBindingScope.Relative)
                    ))
                    .AddChild(new SeparatorComponent())
                    .AddChild(UILayout.Ends(
                        UIText.Label("Relative"),
                        new TimestampComponent().SetFormat(UITimestampFormat.Relative).BindValue<StampGroupContext>(static x => x.Moment, UIBindingScope.Relative)
                    ))
                    .AddChild(new SeparatorComponent())
                    .AddChild(UILayout.Ends(
                        UIText.Label("RelativeDate"),
                        new TimestampComponent().SetFormat(UITimestampFormat.RelativeDate).BindValue<StampGroupContext>(static x => x.Moment, UIBindingScope.Relative)
                    ))
                ),
            note: "Formats in the browser's locale and time zone, ticking `Relative` every 15 s. Press Stamp now to update all five together.",
            context: StampGroup,
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                ["Stamp now"] = nameof(TimestampController.StampNow)
            })
        );
    }

    /// <summary>
    /// A feed: each row says what happened and how long ago, a coming expiry included, read off the controller's rows.
    /// </summary>
    private static ContainerComponent CreateFeedGroup()
    {
        return DemoUI.CreateExample("Relative activity feed",
            new SurfaceComponent()
                .SetContent(new ItemsViewComponent()
                    .BindItems<ActivityGroupContext>(static x => x.Entries, UIBindingScope.Relative)
                    .SetSpacing(12)
                    // A plain grid, not a split, which stacks by the window's width: on a phone the moment stood alone between two rows.
                    .SetTemplate(new ContainerComponent()
                        // The moment's column as wide as its words, the rest the text's; no spacing, which twenty-three gaps would take from
                        // the moment on a phone, but the air on the moment's own side.
                        .SetColumn(24, UIGridUnit.Auto())
                        .AddChild(new TextComponent()
                            .BindIcon<TextItem>(static x => x.Icon, UIBindingScope.Relative)
                            .SetIconColor(UIThemeColor.Muted)
                            .BindTitle<TextItem>(static x => x.Title, UIBindingScope.Relative)
                            .AsBody()
                            .BindDescription<TextItem>(static x => x.Description, UIBindingScope.Relative)
                            .SetDescriptionType(UITextAppearance.Caption)
                            .SetDescriptionColor(UIThemeColor.Muted)
                            .SetPlacement(1, 1, 23, 1)
                        )
                        .AddChild(new TimestampComponent()
                            .SetFormat(UITimestampFormat.Relative)
                            .BindValue<DemoActivityItem>(static x => x.At, UIBindingScope.Relative)
                            .SetTextType(UITextAppearance.Caption)
                            .SetColor(UIThemeColor.Muted)
                            .SetHorizontalAlignment(UIAlignment.End)
                            .SetVerticalAlignment(UIAlignment.Start)
                            .SetMargin(UIThickness.All(12, 0, 0, 0))
                            .SetPlacement(24, 1, 1, 1)
                        )
                    )
                ),
            note: "A moment ahead reads as one: the certificate expires \"in 3 days\".",
            context: ActivityGroup
        );
    }

    /// <summary>
    /// The quiet line under a record: fixed moments, small and muted, one with its full date in a tooltip.
    /// </summary>
    private static ContainerComponent CreateRecordGroup()
    {
        return DemoUI.CreateExample("Record metadata timestamps",
            new CardComponent()
                .ConfigureDefaultHeader(header => header
                    .SetIcon(DemoIcons.Alert)
                    .SetTitle("Slow API in Europe West")
                    .SetDescription("A full database disk on db-eu-west-2; the follow-ups are in the incident report.")
                )
                .SetContent(UILayout.Stack(8)
                    .AddChild(UILayout.Row(8)
                        .AddChild(new TextComponent()
                            .SetTitle("Opened")
                            .SetTitleType(UITextAppearance.Caption)
                            .SetTitleColor(UIThemeColor.Muted)
                        )
                        .AddChild(new TimestampComponent()
                            .SetValue(Opened)
                            .SetTextType(UITextAppearance.Caption)
                        )
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(new TextComponent()
                            .SetTitle("Resolved")
                            .SetTitleType(UITextAppearance.Caption)
                            .SetTitleColor(UIThemeColor.Muted)
                        )
                        .AddChild(new TimestampComponent()
                            .SetValue(Resolved)
                            .SetFormat(UITimestampFormat.Time)
                            .SetTextType(UITextAppearance.Caption)
                            .SetColor(UIThemeColor.FromStyle(UIColorStyle.Success))
                            .SetTooltip("The health check was green again from here.")
                        )
                    )
                    .AddChild(UILayout.Row(8)
                        .AddChild(new TextComponent()
                            .SetTitle("Report due")
                            .SetTitleType(UITextAppearance.Caption)
                            .SetTitleColor(UIThemeColor.Muted)
                        )
                        .AddChild(new TimestampComponent()
                            .SetValue(Resolved.AddDays(2))
                            .SetFormat(UITimestampFormat.Date)
                            .SetTextType(UITextAppearance.Caption)
                        )
                    )
                ),
            note: "Fixed moments in UTC, each shown where you are: the incident opened at 09:14 UTC, whatever your clock says it was."
        );
    }

    private static ContainerComponent CreateTypographyAndDarkMatrixGroup()
        => DemoUI.CreateExample("Typography × semantic color & Dark-theme timestamp matrix",
            UILayout.Columns(16,
                UILayout.Stack(10,
                    new TimestampComponent().SetValue(Opened).SetTextType(UITextAppearance.Subtitle),
                    new TimestampComponent().SetValue(Opened).SetTextType(UITextAppearance.Body).SetColor(UIThemeColor.FromStyle(UIColorStyle.Primary)),
                    new TimestampComponent().SetValue(Resolved).SetFormat(UITimestampFormat.Time).SetTextType(UITextAppearance.Caption).SetColor(UIThemeColor.FromStyle(UIColorStyle.Success)),
                    new TimestampComponent().SetValue(Resolved.AddHours(6)).SetFormat(UITimestampFormat.DateTime).SetTextType(UITextAppearance.Caption).SetColor(UIThemeColor.FromStyle(UIColorStyle.Warning)),
                    new TimestampComponent().SetValue(Opened).SetFormat(UITimestampFormat.Date).SetTextType(UITextAppearance.Overline).SetColor(UIThemeColor.Muted)
                ),
                DemoUI.CreateDarkIsland(UILayout.Stack(10,
                    UIText.Label("Dark theme audit timestamps"),
                    UILayout.Ends(UIText.Caption("Incident opened"), new TimestampComponent().SetValue(Opened).SetTextType(UITextAppearance.Caption).SetColor(UIThemeColor.Muted)),
                    UILayout.Ends(UIText.Caption("Mitigation live"), new TimestampComponent().SetValue(Resolved).SetFormat(UITimestampFormat.Time).SetTextType(UITextAppearance.Caption).SetColor(UIThemeColor.FromStyle(UIColorStyle.Success)))
                ))
            ),
            columns: 24
        );
}
