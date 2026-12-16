using DemoApp.Controllers.Base;
using DemoApp.Controllers.Layouts.Card;

namespace DemoApp.Controllers.Layouts.Surface;

internal sealed partial class SurfaceToolbarGroupContext : DemoGroupContext
{
    private bool _staging;
    private bool _thirtyDays;

    [RecursiveMember]
    public partial string ReleaseCount { get; set; } = "48";

    [RecursiveMember]
    public partial string EnvironmentTitle { get; set; } = "Production";

    [RecursiveMember]
    public partial string WindowTitle { get; set; } = "7 days";

    public void CycleEnvironment()
    {
        _staging = !_staging;
        Apply();
    }

    public void CycleWindow()
    {
        _thirtyDays = !_thirtyDays;
        Apply();
    }

    public void Reset()
    {
        _staging = false;
        _thirtyDays = false;
        Apply();
    }

    private void Apply()
    {
        EnvironmentTitle = _staging ? "Staging" : "Production";
        WindowTitle = _thirtyDays ? "30 days" : "7 days";
        ReleaseCount = (_staging, _thirtyDays) switch
        {
            (false, false) => "48",
            (false, true) => "164",
            (true, false) => "92",
            (true, true) => "318"
        };
        LogEvent($"{EnvironmentTitle} · {WindowTitle} ({ReleaseCount} releases)");
    }
}

internal sealed partial class SurfaceChoiceGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial UISurfaceStyle NowSurface { get; set; } = UISurfaceStyle.Background;

    [RecursiveMember]
    public partial UIThemeColor? NowBackground { get; set; }

    [RecursiveMember]
    public partial UIThemeColor? NowBorder { get; set; }

    [RecursiveMember]
    public partial UISurfaceStyle ScheduleSurface { get; set; } = UISurfaceStyle.Tinted;

    [RecursiveMember]
    public partial UIThemeColor? ScheduleBackground { get; set; } = UIThemeColor.FromStyle(UIColorStyle.Primary);

    [RecursiveMember]
    public partial UIThemeColor? ScheduleBorder { get; set; } = UIThemeColor.FromStyle(UIColorStyle.Primary);

    [RecursiveMember]
    public partial UISurfaceStyle StageSurface { get; set; } = UISurfaceStyle.Background;

    [RecursiveMember]
    public partial UIThemeColor? StageBackground { get; set; }

    [RecursiveMember]
    public partial UIThemeColor? StageBorder { get; set; }

    public void Pick(string mode)
    {
        UIThemeColor primary = UIThemeColor.FromStyle(UIColorStyle.Primary);

        var now = mode == "now";
        NowSurface = now ? UISurfaceStyle.Tinted : UISurfaceStyle.Background;
        NowBackground = now ? primary : null;
        NowBorder = now ? primary : null;

        var schedule = mode == "schedule";
        ScheduleSurface = schedule ? UISurfaceStyle.Tinted : UISurfaceStyle.Background;
        ScheduleBackground = schedule ? primary : null;
        ScheduleBorder = schedule ? primary : null;

        var stage = mode == "stage";
        StageSurface = stage ? UISurfaceStyle.Tinted : UISurfaceStyle.Background;
        StageBackground = stage ? primary : null;
        StageBorder = stage ? primary : null;

        LogEvent($"Selected deploy strategy: {mode}");
    }
}

internal sealed partial class SurfaceArchiveGroupContext : DemoGroupContext
{
    private bool _archived;

    [RecursiveMember]
    public partial string Heading { get; set; } = "No releases match that filter";

    [RecursiveMember]
    public partial string Body { get; set; } = "Releases older than **thirty days** are archived and hidden by default.";

    [RecursiveMember]
    public partial string ButtonTitle { get; set; } = "Show archived releases";

    public void Toggle()
    {
        _archived = !_archived;
        Heading = _archived ? "4 archived releases included" : "No releases match that filter";
        Body = _archived
            ? "Showing **billing:2.3.8** through **billing:2.4.0** from cold archive storage."
            : "Releases older than **thirty days** are archived and hidden by default.";
        ButtonTitle = _archived ? "Hide archived releases" : "Show archived releases";
        LogEvent(Heading);
    }
}

/// <summary>
/// The base a card is built on, and every property that can be bound to it.
/// </summary>
/// <remarks>It reuses the card's own two group contexts: both answer the same questions.</remarks>
internal sealed partial class SurfaceController() : DemoStandardController
{
    [RecursiveMember]
    public partial CardSurfaceGroupContext SurfaceGroup { get; set; } = new();

    [RecursiveMember]
    public partial BackgroundImageGroupContext BackgroundImageGroup { get; set; } = new();

    [RecursiveMember]
    public partial BorderGroupContext BorderGroup { get; set; } = new();

    [RecursiveMember]
    public partial SurfaceToolbarGroupContext ToolbarGroup { get; set; } = new();

    [RecursiveMember]
    public partial SurfaceChoiceGroupContext ChoiceGroup { get; set; } = new();

    [RecursiveMember]
    public partial SurfaceArchiveGroupContext ArchiveGroup { get; set; } = new();

    [UICommand]
    public void CycleToolbarEnvironment()
        => ToolbarGroup.CycleEnvironment();

    [UICommand]
    public void CycleToolbarWindow()
        => ToolbarGroup.CycleWindow();

    [UICommand]
    public void ResetToolbar()
        => ToolbarGroup.Reset();

    [UICommand]
    public void PickDeployChoice(string mode)
        => ChoiceGroup.Pick(mode);

    [UICommand]
    public void ToggleArchivedReleases()
        => ArchiveGroup.Toggle();
}
