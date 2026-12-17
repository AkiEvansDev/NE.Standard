using System.Collections.Generic;
using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.Scroll;
using DemoApp.Views.Base;

namespace DemoApp.Views.Layouts.Scroll;

/// <summary>
/// One viewport and every property that can be bound to it; then things actually bigger than the box holding them, and where a
/// viewport is looking after its content has grown, and where a scroll comes to rest.
/// </summary>
/// <remarks>
/// The preview holds a grid bigger than its box, since a viewport is only one once its content overflows. <c>Disabled</c> cuts
/// the content rather than shrinking it. Each example's scroll properties are read off what the screen is for rather than chosen
/// to show a value.
/// </remarks>
internal sealed class ScrollView : DemoComponentView, IUIViewDefinition
{
    private const string MainGroup = nameof(DemoStandardController.MainGroup);
    private const string ScrollGroup = nameof(ScrollController.ScrollGroup);
    private const string AnchorGroup = nameof(ScrollController.AnchorGroup);

    public static string ViewKey => "demo.layouts.scroll";

    protected override string ComponentRoute => "/layouts/scroll";
    protected override string Header => "demo.layouts.scroll.header";
    protected override string HeaderDescription => "demo.layouts.scroll.description";
    protected override (string Route, string Title)? ComposedIn => ("/screens/chat", "demo.nav.screens.chat");

    protected override ContainerComponent CreatePreview()
        => DemoUI.CreatePreview(frame => frame.AddChild(new ScrollContainerComponent()
            .BindStandard()
            .BindHorizontalScroll<ScrollController>(static x => x.ScrollGroup.HorizontalScroll)
            .BindVerticalScroll<ScrollController>(static x => x.ScrollGroup.VerticalScroll)
            .BindScrollSnap<ScrollController>(static x => x.ScrollGroup.ScrollSnap)
            .BindScrollFade<ScrollController>(static x => x.ScrollGroup.ScrollFade)
            .SetPadding(UIThickness.Uniform(12))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            // MaxHeight rather than Height: the bound Height row would render its unset state as `auto`.
            .SetMaxHeight(UILayoutLength.Absolute(220))
            // Bigger than the box on both axes, or neither scroll row would say anything.
            .AddChildren(CreateTileRows(rows: 6, columns: 12))
            .SetPlacement(1, 1, 24, 1)
        ), contentMinHeight: 280, framed: false);

    /// <summary>
    /// The rows as children of the viewport itself: a scroll comes to rest on a child, so a wrapper would leave one stop.
    /// </summary>
    private static IVisualComponent[] CreateTileRows(int rows, int columns)
    {
        IVisualComponent[] tiles = DemoUI.CreateTiles(rows * columns);
        IVisualComponent[] result = new IVisualComponent[rows];

        for (var row = 0; row < rows; row++)
        {
            result[row] = new StackPanelComponent()
                .SetOrientation(UIOrientation.Horizontal)
                .SetSpacing(8)
                .SetMargin(UIThickness.All(0, 0, 0, 8))
                .AddChildren(tiles[(row * columns)..((row + 1) * columns)]);
        }

        return result;
    }

    protected override ContainerComponent CreateOptions()
        => DemoUI.CreateOptions(
            DemoUI.CreateOptionSection(MainGroup, "Standard"),
            DemoUI.CreateOptionSection(ScrollGroup, "Scroll")
        );

    protected override IVisualComponent[] CreateExamples()
        => [CreateDirectionGroup(), CreateSyncDiffGroup(), CreateAnchorGroup(), CreateSnapGroup()];

    protected override IReadOnlyList<DemoComponentTab> CreateExtraTabs()
        => [new DemoComponentTab("styles", "demo.tab.styles", [CreateFadeAndDarkMatrixGroup()])];

    /// <summary>
    /// Three things bigger than their box, each scrolled only the way its content needs.
    /// </summary>
    private static ContainerComponent CreateDirectionGroup()
    {
        // The two lists side by side, the picture across under them: a box as wide as the group still has a picture wider than it.
        return DemoUI.CreateExample("Vertical, horizontal & both-axis scrolling",
            UILayout.Stack(16,
                UILayout.Columns(16,
                    // Down only: sideways would take each row's trailing state out of sight.
                    DemoUI.CreateLabelled("Down only — more rows than room", new ScrollContainerComponent()
                        .SetHeight(UILayoutLength.Absolute(260))
                        .SetPadding(UIThickness.Uniform(12))
                        .SetBorderThickness(UIThickness.Uniform(1))
                        .SetBorderColor(UIThemeColor.Border)
                        .SetBorderRadius(UICornerRadius.Uniform(8))
                        .VerticalScrollOnly()
                        .SetScrollFade(true)
                        .AddChild(CreateDeployRows())
                    ),
                    // Sideways only: matching viewport frame height and radius beside the vertical list.
                    DemoUI.CreateLabelled("Sideways only — more columns than room", new ScrollContainerComponent()
                        .SetHeight(UILayoutLength.Absolute(260))
                        .HorizontalScrollOnly()
                        .SetPadding(UIThickness.Uniform(12))
                        .SetBorderThickness(UIThickness.Uniform(1))
                        .SetBorderColor(UIThemeColor.Border)
                        .SetBorderRadius(UICornerRadius.Uniform(8))
                        .SetScrollFade(true)
                        .AddChild(CreateReleaseTable())
                    )
                ),
                // Both axes at once: the picture fills its viewport edge to edge inside one rounded border.
                DemoUI.CreateLabelled("Both ways — panning a large image", new ScrollContainerComponent()
                    .SetHeight(UILayoutLength.Absolute(240))
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .SetScroll(UIScrollMode.Auto, UIScrollMode.Auto)
                    .AddChild(new ImageComponent()
                        .SetSource(DemoImages.HarbourSky)
                        .SetFit(UIImageFit.Cover)
                        .SetWidth(UILayoutLength.Absolute(1400))
                        .SetHeight(UILayoutLength.Absolute(560))
                    )
                )
            ),
            columns: 24,
            note: "Lock scrolling to the axis that actually overflows (`VerticalScrollOnly`, `HorizontalScrollOnly`, or both) with soft `ScrollFade` masks."
        );
    }

    /// <summary>The deploys the first viewport lists, ten of them, so the list is longer than its box.</summary>
    private static StackPanelComponent CreateDeployRows()
    {
        (string Icon, UIColorStyle Color, string Title, string Description)[] deploys =
        [
            (DemoIcons.Check, UIColorStyle.Success, "billing · #481", "Deployed 4 minutes ago"),
            (DemoIcons.Undo, UIColorStyle.Danger, "dns · #127", "Rolled back"),
            (DemoIcons.Clock, UIColorStyle.Warning, "panel · #902", "Waiting on approval"),
            (DemoIcons.Check, UIColorStyle.Success, "billing-worker · #58", "Deployed 20 min ago"),
            (DemoIcons.Check, UIColorStyle.Success, "status-page · #311", "Deployed an hour ago"),
            (DemoIcons.Clock, UIColorStyle.Warning, "identity · #76", "Waiting on approval"),
            (DemoIcons.Check, UIColorStyle.Success, "edge-router · #1204", "Deployed two hours ago"),
            (DemoIcons.Undo, UIColorStyle.Danger, "object-storage · #44", "Rolled back"),
            (DemoIcons.Check, UIColorStyle.Success, "metrics · #19", "Deployed yesterday"),
            (DemoIcons.Check, UIColorStyle.Success, "scheduler · #615", "Deployed yesterday")
        ];

        StackPanelComponent rows = UILayout.Stack(2);

        foreach ((var icon, UIColorStyle color, var title, var description) in deploys)
        {
            _ = rows.AddChild(new ActionComponent()
                .SetVariant(UIButtonVariant.Ghost)
                .SetIcon(DemoIcons.Outline(icon))
                .SetIconColor(UIThemeColor.FromStyle(color))
                .SetTitle(title)
                .SetDescription(description)
                .SetShowChevron(false)
                .SetTrailingText("Details")
            );
        }

        return rows;
    }

    /// <summary>The releases the second viewport tabulates: seven fixed columns, wider together than the box.</summary>
    private static StackPanelComponent CreateReleaseTable()
    {
        double[] widths = [160, 90, 130, 110, 90, 110, 130];
        string[][] rows =
        [
            ["billing", "#481", "production", "8 of 8", "17:04", "4 m 12 s", "Passed"],
            ["dns", "#127", "staging", "2 of 4", "16:51", "11 m 03 s", "Rolled back"],
            ["panel", "#902", "staging", "4 of 4", "16:40", "2 m 55 s", "Waiting"],
            ["billing-worker", "#58", "production", "3 of 3", "16:22", "1 m 47 s", "Passed"],
            ["edge-router", "#1204", "production", "12 of 12", "15:58", "6 m 30 s", "Passed"]
        ];

        // A rule under the head only: a box round every cell would read as a spreadsheet.
        StackPanelComponent table = UILayout.Stack(0)
            .AddChild(new ContainerComponent()
                .SetBorderThickness(UIThickness.All(0, 0, 0, 1))
                .SetBorderColor(UIThemeColor.Border)
                .SetPadding(UIThickness.All(0, 0, 0, 6))
                .AddChild(CreateReleaseRow(["Service", "Release", "Environment", "Replicas", "Started", "Duration", "Result"], widths, head: true))
            );

        foreach (var row in rows)
        {
            _ = table.AddChild(new ContainerComponent()
                .SetPadding(UIThickness.All(0, 6, 0, 6))
                .AddChild(CreateReleaseRow(row, widths, head: false))
            );
        }

        return table;
    }

    private static StackPanelComponent CreateReleaseRow(string[] cells, double[] widths, bool head)
    {
        StackPanelComponent line = new StackPanelComponent()
            .SetOrientation(UIOrientation.Horizontal)
            .SetSpacing(0);

        for (var i = 0; i < cells.Length; i++)
        {
            TextComponent cell = new TextComponent()
                .SetTitle(cells[i])
                .SetTitleType(head ? UITextAppearance.Overline : UITextAppearance.Body)
                .SetWidth(UILayoutLength.Absolute(widths[i]));

            _ = line.AddChild(head ? cell.SetTitleColor(UIThemeColor.Muted) : cell);
        }

        return line;
    }

    /// <summary>
    /// <c>ScrollAnchor</c>, visible only in the difference between two viewports after content arrives in both; and the other shape
    /// it was invented for, output nobody is scrolling through.
    /// </summary>
    private static ContainerComponent CreateAnchorGroup()
    {
        return DemoUI.CreateExample("Auto-pin to bottom (tail log)",
            UILayout.Stack(16,
                UILayout.Columns(16,
                    DemoUI.CreateLabelled("End — follows what arrives", CreateChat(anchored: true)),
                    DemoUI.CreateLabelled("None — stays where it was", CreateChat(anchored: false))
                ),
                // A job that has not finished: the anchor alone keeps the newest line in sight.
                DemoUI.CreateLabelled("End — live job output", new ScrollContainerComponent()
                    .VerticalScrollOnly()
                    .AnchorToEnd()
                    .SetScrollFade(true)
                    .SetHeight(UILayoutLength.Absolute(200))
                    .SetPadding(UIThickness.Uniform(12))
                    .SetBorderThickness(UIThickness.Uniform(1))
                    .SetBorderColor(UIThemeColor.Border)
                    .SetBorderRadius(UICornerRadius.Uniform(8))
                    .AddChild(new ParagraphComponent()
                        .BindDescription<ScrollAnchorGroupContext>(static x => x.Output, UIBindingScope.Relative)
                        .SetDescriptionType(UITextAppearance.Caption)
                        .SetDescriptionColor(UIThemeColor.Muted)
                    )
                )
            ),
            note: "`AnchorToEnd()` keeps new messages and log lines pinned to the bottom until the user scrolls up, then re-pins upon returning.",
            columns: 24,
            context: AnchorGroup,
            initControls: controls => DemoUI.InitControls(controls, new Dictionary<string, string>
            {
                ["Send a message"] = nameof(ScrollController.SendMessage),
                ["Append output"] = nameof(ScrollController.AppendOutput)
            })
        );
    }

    private static ScrollContainerComponent CreateChat(bool anchored)
    {
        ScrollContainerComponent viewport = new ScrollContainerComponent()
            .VerticalScrollOnly()
            .SetScrollFade(true)
            .SetScrollAnchor(anchored ? UIScrollAnchor.End : UIScrollAnchor.None)
            .SetHeight(UILayoutLength.Absolute(220))
            .SetPadding(UIThickness.Uniform(12))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8));

        return viewport.AddChild(UILayout.Stack(10)
            .AddChild(CreateMessage("Robin", "The staging deploy is stuck on the health check again.", false))
            .AddChild(CreateMessage("You", "Which replica?", true))
            .AddChild(CreateMessage("Robin", "Two of eight, both in eu-west.", false))
            .AddChild(CreateMessage("You", "Same pair as Tuesday. Rolling back to 480 while I look.", true))
            .AddChild(CreateMessage("Robin", "Rollback is green, traffic is on the old revision.", false))
            .AddChild(CreateReply("Alex", "I have the logs — the gate times out on the migration, not the app.", nameof(ScrollAnchorGroupContext.Reply1)))
            .AddChild(CreateReply("You", "Then it is the index rebuild. That ran long on Tuesday too.", nameof(ScrollAnchorGroupContext.Reply2)))
            .AddChild(CreateReply("Alex", "Raising the gate to ten minutes and queueing 481 again.", nameof(ScrollAnchorGroupContext.Reply3)))
            .AddChild(CreateReply("Robin", "481 is green. Eight of eight, four minutes twelve.", nameof(ScrollAnchorGroupContext.Reply4)))
        );
    }

    private static SurfaceComponent CreateMessage(string author, string text, bool mine)
        => new SurfaceComponent()
            .SetSurface(mine ? UISurfaceStyle.Tinted : UISurfaceStyle.Surface)
            .SetBackground(mine ? UIThemeColor.Primary : null)
            .SetMaxWidth(UILayoutLength.Absolute(280))
            .SetHorizontalAlignment(mine ? UIAlignment.End : UIAlignment.Start)
            .SetPadding(UIThickness.All(10, 8, 10, 8))
            .SetContent(UILayout.Stack(2)
                .AddChild(new TextComponent()
                    .SetTitle(author)
                    .SetTitleType(UITextAppearance.Caption)
                    .SetTitleColor(UIThemeColor.Muted)
                )
                .AddChild(new ParagraphComponent()
                    .SetDescription(text)
                    .SetDescriptionType(UITextAppearance.Body)
                )
            );

    // Already in the tree and hidden: Visible is display:none, so revealing one grows the content.
    private static SurfaceComponent CreateReply(string author, string text, string flag)
        => CreateMessage(author, text, author == "You")
            .BindVisibility(flag, UIBindingScope.Relative);

    /// <summary>
    /// <c>ScrollSnap</c> on a list whose rows are the viewport's own children: a scroll comes to rest with a whole row at the top.
    /// </summary>
    /// <remarks>The rows are not wrapped in a stack: a scroll rests on the viewport's children, and a wrapper would be one stop.</remarks>
    private static ContainerComponent CreateSnapGroup()
    {
        return DemoUI.CreateExample("Scroll snapping (Mandatory vs Proximity)",
            UILayout.Columns(16,
                DemoUI.CreateLabelled("Mandatory — always aligns to a whole row", CreateSnapList(UIScrollSnapMode.Mandatory)),
                DemoUI.CreateLabelled("Proximity — snaps only near a row edge", CreateSnapList(UIScrollSnapMode.Proximity))
            ),
            columns: 24,
            note: "Place items directly as children of `ScrollContainerComponent` so `ScrollSnap` lands cleanly on row boundaries without clipping titles."
        );
    }

    private static ScrollContainerComponent CreateSnapList(UIScrollSnapMode mode)
        => new ScrollContainerComponent()
            .VerticalScrollOnly()
            .SetScrollSnap(mode)
            .SetScrollFade(true)
            .SetHeight(UILayoutLength.Absolute(240))
            .SetPadding(UIThickness.All(8, 4, 8, 4))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger)).SetTitle("INC-2207 · web-eu-west-1 down").SetDescription("Resolved in 14 minutes · Robin Hale").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2206 · slow API in Europe West").SetDescription("Resolved in 52 minutes · Grace Kim").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2205 · db-us-east-2 disk full").SetDescription("Resolved in 3 hours · Alex Warren").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2204 · mail-relay queue backed up").SetDescription("Resolved in 25 minutes · Ada Lin").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Danger)).SetTitle("INC-2203 · edge-router dropped us-east").SetDescription("Resolved in 9 minutes · Sam Ortega").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2202 · billing-worker retries").SetDescription("Resolved in 1 hour · Priya Nair").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2201 · certificate renewal failed").SetDescription("Resolved in 40 minutes · Robin Hale").SetShowChevron(false))
            .AddChild(new ActionComponent().SetVariant(UIButtonVariant.Ghost).SetIcon(DemoIcons.Outline(DemoIcons.Alert)).SetIconColor(UIThemeColor.FromStyle(UIColorStyle.Warning)).SetTitle("INC-2200 · scheduler missed a backup").SetDescription("Resolved in 2 hours · Grace Kim").SetShowChevron(false));

    private static ContainerComponent CreateSyncDiffGroup()
        => DemoUI.CreateExample("Synchronized side-by-side scrolling (SetScrollGroup)",
            UILayout.Columns(16,
                DemoUI.CreateLabelled("nginx.conf · revision 480", CreateDiffViewport(after: false)),
                DemoUI.CreateLabelled("nginx.conf · revision 481", CreateDiffViewport(after: true))
            ),
            columns: 24,
            note: "`SetScrollGroup(\"demo-nginx-diff\")` links multiple scroll viewports on the client: scrolling either revision pane moves its sibling in lockstep with zero server round trips."
        );

    private static ScrollContainerComponent CreateDiffViewport(bool after)
    {
        StackPanelComponent lines = UILayout.Stack(4);
        string[] rows =
        [
            "01  worker_processes auto;",
            "02  worker_rlimit_nofile 65536;",
            "03  events { worker_connections 16384; }",
            after ? "04  + keepalive_timeout 30s;" : "04  - keepalive_timeout 75s;",
            "05  upstream billing_pool {",
            "06      zone billing 64k;",
            after ? "07  +   server 10.24.0.12:8080 max_fails=2;" : "07  -   server 10.24.0.12:8080 max_fails=5;",
            "08      server 10.24.0.14:8080 max_fails=2;",
            "09      keepalive 64;",
            "10  }",
            after ? "11  + proxy_read_timeout 18s;" : "11  - proxy_read_timeout 60s;",
            "12  proxy_next_upstream error timeout http_502;"
        ];

        foreach (var line in rows)
        {
            UIThemeColor color = line.Contains(" + ", System.StringComparison.Ordinal)
                ? UIThemeColor.FromStyle(UIColorStyle.Success)
                : line.Contains(" - ", System.StringComparison.Ordinal)
                    ? UIThemeColor.FromStyle(UIColorStyle.Danger)
                    : UIThemeColor.Default;

            _ = lines.AddChild(new TextComponent()
                .SetTitle(line)
                .SetTitleType(UITextAppearance.Caption)
                .SetTitleColor(color)
            );
        }

        return new ScrollContainerComponent()
            .SetScrollGroup("demo-nginx-diff")
            .VerticalScrollOnly()
            .SetScrollFade(true)
            .SetHeight(UILayoutLength.Absolute(180))
            .SetPadding(UIThickness.Uniform(12))
            .SetBorderThickness(UIThickness.Uniform(1))
            .SetBorderColor(UIThemeColor.Border)
            .SetBorderRadius(UICornerRadius.Uniform(8))
            .AddChild(lines);
    }

    private static ContainerComponent CreateFadeAndDarkMatrixGroup()
        => DemoUI.CreateExample("ScrollFade edge masks & Dark-theme viewport",
            UILayout.Columns(16,
                DemoUI.CreateLabelled("ScrollFade enabled (soft top/bottom edge mask)",
                    new ScrollContainerComponent()
                        .VerticalScrollOnly()
                        .SetScrollFade(true)
                        .SetHeight(UILayoutLength.Absolute(180))
                        .SetPadding(UIThickness.Uniform(12))
                        .SetBorderThickness(UIThickness.Uniform(1))
                        .SetBorderColor(UIThemeColor.Border)
                        .SetBorderRadius(UICornerRadius.Uniform(8))
                        .AddChild(CreateMatrixLogRows())
                ),
                DemoUI.CreateDarkIsland(DemoUI.CreateLabelled("Dark-theme log viewport (ScrollSnap.Proximity)",
                    new ScrollContainerComponent()
                        .VerticalScrollOnly()
                        .SetScrollSnap(UIScrollSnapMode.Proximity)
                        .SetScrollFade(true)
                        .SetHeight(UILayoutLength.Absolute(156))
                        .SetPadding(UIThickness.Uniform(10))
                        .SetBorderThickness(UIThickness.Uniform(1))
                        .SetBorderColor(UIThemeColor.Border)
                        .SetBorderRadius(UICornerRadius.Uniform(8))
                        .AddChildren(CreateSnapLogChildren())
                ), padding: 14)
            ),
            columns: 24
        );

    private static StackPanelComponent CreateMatrixLogRows()
    {
        StackPanelComponent stack = UILayout.Stack(6);
        for (var index = 1; index <= 10; index++)
        {
            _ = stack.AddChild(new TextComponent()
                .SetTitle($"14:0{index % 10}:12  health probe #{index * 2} · 200 OK in 4 ms")
                .SetTitleType(UITextAppearance.Caption)
            );
        }

        return stack;
    }

    private static IVisualComponent[] CreateSnapLogChildren()
    {
        IVisualComponent[] items = new IVisualComponent[8];
        for (var index = 0; index < items.Length; index++)
        {
            items[index] = new TextComponent()
                .SetTitle($"[eu-west-{index + 1}] TLS session ticket key rotated")
                .SetTitleType(UITextAppearance.Caption)
                .SetMargin(UIThickness.All(0, 0, 0, 6));
        }

        return items;
    }
}
