using DemoApp.Controllers.Base;

namespace DemoApp.Controllers.Contents.Link;

internal sealed partial class LinkCommandGroupContext : DemoGroupContext
{
    private int _requests;

    public void RequestChange()
    {
        _requests++;
        LogEvent($"Opened change request CHG-{482 + _requests}");
    }
}

/// <summary>
/// One link, and every property that can be bound to it.
/// </summary>
internal sealed partial class LinkController() : DemoStandardController
{
    [RecursiveMember]
    public partial LinkGroupContext LinkGroup { get; set; } = new();

    [RecursiveMember]
    public partial LinkIconGroupContext IconGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextBadgeGroupContext BadgeGroup { get; set; } = new();

    [RecursiveMember]
    public partial LinkCommandGroupContext CommandGroup { get; set; } = new();

    [UICommand]
    public void RequestChange()
        => CommandGroup.RequestChange();
}
