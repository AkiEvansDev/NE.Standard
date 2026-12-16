using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Layouts.Accordion;

/// <summary>
/// What an accordion paints around its sections: the room inside its edge, the ground behind them, and whether it clips.
/// </summary>
/// <remarks>No spacing row: the sections share their edges as one block, which is what makes it an accordion.</remarks>
internal sealed partial class AccordionSurfaceGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial UIResponsive<UIThickness>? Padding { get; set; }

    [RecursiveMember]
    public partial UIThemeColor? Background { get; set; }

    [RecursiveMember]
    public partial UIOverflow? Overflow { get; set; } = UIOverflow.Hidden;

    public AccordionSurfaceGroupContext()
    {
        AddOption(nameof(Padding), CyclePadding, () => Padding);
        AddOption(nameof(Background), CycleBackground, () => Background);
        AddOption(nameof(Overflow), CycleOverflow, () => Overflow);
    }

    public void CyclePadding()
        => SetLastChange(nameof(Padding), Padding = CycleValue(Padding, UIThickness.Uniform(8), UIThickness.Uniform(24), null));

    public void CycleBackground()
        => SetLastChange(nameof(Background), Background = CycleValue(Background, UIThemeColor.FromStyle(UIColorStyle.Surface), UIThemeColor.FromStyle(UIColorStyle.Info), null));

    public void CycleOverflow()
        => SetLastChange(nameof(Overflow), Overflow = CycleEnum(Overflow));
}

/// <summary>
/// A release set up in three steps, one section each: which is open is bound, so Next opens the following one from here, and a
/// header pressed by hand writes its own section back.
/// </summary>
internal sealed partial class ReleaseStepsGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial bool ImageOpen { get; set; } = true;

    [RecursiveMember]
    public partial bool RegionsOpen { get; set; }

    [RecursiveMember]
    public partial bool WindowOpen { get; set; }

    [RecursiveMember]
    public partial string? SelectedImage { get; set; } = "billing:2.5.0";

    [RecursiveMember]
    public partial bool? EuWest { get; set; } = true;

    [RecursiveMember]
    public partial bool? EuCentral { get; set; } = true;

    [RecursiveMember]
    public partial bool? UsEast { get; set; } = true;

    [RecursiveMember]
    public partial bool? EuNorth { get; set; } = false;

    [RecursiveMember]
    public partial bool? ApSouth { get; set; } = false;

    [RecursiveMember]
    public partial string? SelectedWindow { get; set; } = "tonight";

    [RecursiveMember]
    public partial string ImageSummary { get; set; } = "billing:2.5.0";

    [RecursiveMember]
    public partial string RegionsSummary { get; set; } = "3 of 5 selected";

    [RecursiveMember]
    public partial string WindowSummary { get; set; } = "Tonight, 02:00–04:00 UTC";

    [RecursiveMember]
    public partial bool HasSelectedRegion { get; set; } = true;

    public void RefreshSummaries()
    {
        ImageSummary = SelectedImage ?? "billing:2.5.0";
        System.Collections.Generic.List<string> regions = GetSelectedRegions();
        HasSelectedRegion = regions.Count > 0;
        RegionsSummary = HasSelectedRegion ? $"{regions.Count} of 5 selected" : "Select at least 1 region";
        WindowSummary = SelectedWindow == "saturday" ? "Saturday, 02:00–04:00 UTC" : "Tonight, 02:00–04:00 UTC";
    }

    public string FormatScheduleMessage()
    {
        RefreshSummaries();
        System.Collections.Generic.List<string> regions = GetSelectedRegions();
        var targets = regions.Count > 0 ? string.Join(", ", regions) : "no regions";
        var when = SelectedWindow == "saturday" ? "Saturday at 02:00 UTC" : "tonight at 02:00 UTC";
        return $"{ImageSummary} scheduled for {targets}, {when}";
    }

    private System.Collections.Generic.List<string> GetSelectedRegions()
    {
        System.Collections.Generic.List<string> list = [];
        if (EuWest == true)
            list.Add("eu-west");
        if (EuCentral == true)
            list.Add("eu-central");
        if (UsEast == true)
            list.Add("us-east");
        if (EuNorth == true)
            list.Add("eu-north");
        if (ApSouth == true)
            list.Add("ap-south");
        return list;
    }
}

internal sealed partial class AccordionController() : DemoStandardController
{
    [RecursiveMember]
    public partial AccordionSurfaceGroupContext AccordionGroup { get; set; } = new();

    [RecursiveMember]
    public partial BorderGroupContext BorderGroup { get; set; } = new();

    [RecursiveMember]
    public partial ReleaseStepsGroupContext StepsGroup { get; set; } = new();

    [UICommand]
    public void SyncWizardSelection()
        => StepsGroup.RefreshSummaries();

    /// <summary>Closes the step it is pressed in as well: the accordion would, but the controller's state must not wait on the page to say so.</summary>
    [UICommand]
    public void OpenRegions()
    {
        StepsGroup.RefreshSummaries();
        StepsGroup.ImageOpen = false;
        StepsGroup.RegionsOpen = true;
    }

    [UICommand]
    public void OpenWindow()
    {
        StepsGroup.RefreshSummaries();
        if (!StepsGroup.HasSelectedRegion)
        {
            StepsGroup.LogEvent("Choose at least one region before advancing to the window step.");
            return;
        }

        StepsGroup.RegionsOpen = false;
        StepsGroup.WindowOpen = true;
    }

    [UICommand]
    public void ScheduleRelease()
    {
        StepsGroup.RefreshSummaries();
        if (!StepsGroup.HasSelectedRegion)
        {
            StepsGroup.WindowOpen = false;
            StepsGroup.RegionsOpen = true;
            StepsGroup.LogEvent("Cannot schedule without at least one target region.");
            return;
        }

        StepsGroup.WindowOpen = false;
        StepsGroup.LogEvent(StepsGroup.FormatScheduleMessage());
    }
}
