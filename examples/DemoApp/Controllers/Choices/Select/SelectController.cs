using DemoApp.Controllers.Base;
using DemoApp.Controllers.Inputs;

namespace DemoApp.Controllers.Choices.Select;

/// <summary>
/// The dropdown's own surface: what the trigger looks like, and what it says with nothing selected.
/// </summary>
internal sealed partial class SelectFieldGroupContext : OptionsFieldGroupContext
{
    [RecursiveMember]
    public partial UISelectVariant? Variant { get; set; } = UISelectVariant.Field;

    public SelectFieldGroupContext() : base("Pick a region", DemoIcons.Navigation, DemoIcons.Filter)
    {
        AddOption(nameof(Variant), CycleVariant, () => Variant);
        AddAppearanceOption();
        AddSizeOption();
        AddPlaceholderOption();
        AddAffixIconOptions();
        AddAdornmentOptions();
    }

    public void CycleVariant()
        => SetLastChange(nameof(Variant), Variant = CycleEnum(Variant));
}

/// <summary>
/// Full multi-region catalogue for the Select preview so both desktop dropdowns and phone bottom sheets scroll through grouped entries.
/// </summary>
internal sealed partial class SelectOptionsGroupContext() : OptionListGroupContext(
[
    CreateOption("eu-west", "Amsterdam", "Europe", "Europe West · primary cluster, opened 2019"),
    CreateOption("eu-central", "Frankfurt", "Europe", "Europe Central · low-latency core"),
    CreateOption("eu-north", "Stockholm", "Europe", "Europe North · hydro-powered compute"),
    CreateOption("eu-south", "Milan", "Europe", "Europe South · Mediterranean edge"),
    CreateOption("uk-south", "London", "Europe", "UK South · financial services zone"),
    CreateOption("us-east", "Ashburn", "Americas", "US East · primary North America hub"),
    CreateOption("us-central", "Chicago", "Americas", "US Central · inland peering hub"),
    CreateOption("us-west", "Portland", "Americas", "US West · Pacific coast availability"),
    CreateOption("ca-central", "Montreal", "Americas", "Canada Central · sovereign residency"),
    CreateOption("sa-east", "São Paulo", "Americas", "South America East · regional gateway"),
    CreateOption("ap-south", "Singapore", "Asia Pacific", "Asia South · Southeast Asia hub"),
    CreateOption("ap-northeast", "Tokyo", "Asia Pacific", "Asia Northeast · low-jitter edge"),
    CreateOption("ap-southeast", "Sydney", "Asia Pacific", "Australia Southeast · Oceania hub"),
    CreateOption("me-central", "Dubai", "Middle East", "Middle East Central · Gulf gateway"),
]);

/// <summary>
/// One command per options section, each dispatching to the row its key names; and the roster dialog's two.
/// </summary>
internal sealed partial class SelectController() : DemoStandardController
{
    /// <summary>The roster dialog's key.</summary>
    public const string RosterKey = "demo-select-roster";

    [RecursiveMember]
    public partial OptionValueGroupContext ValueGroup { get; set; } = new();

    [RecursiveMember]
    public partial SelectFieldGroupContext FieldGroup { get; set; } = new();

    [RecursiveMember]
    public partial SelectOptionsGroupContext OptionsGroup { get; set; } = new();

    [RecursiveMember]
    public partial TextLabelGroupContext LabelGroup { get; set; } = new("Region");

    [RecursiveMember]
    public partial BorderGroupContext BorderGroup { get; set; } = new();

    [RecursiveMember]
    public partial CascadingRegionGroupContext CascadeGroup { get; set; } = new();

    [UICommand]
    public static UICommandResult CloseRoster()
        => UICommandResult.Ok([new CloseDialogEffect(RosterKey)]);

    [UICommand]
    public void ChangeCascadeRegion()
        => CascadeGroup.ReloadZones();

    [UICommand]
    public void ChangeCascadeZone()
        => CascadeGroup.Describe();
}

/// <summary>Cascading <c>Region → Availability Zone → Instance shape</c> dropdowns with capacity-exhausted disabled entries.</summary>
internal sealed partial class CascadingRegionGroupContext : DemoGroupContext
{
    [RecursiveMember]
    public partial string? Region { get; set; } = "eu-west";

    [RecursiveMember]
    public partial string? Zone { get; set; } = "eu-west-1a";

    [RecursiveMember]
    public partial string? Shape { get; set; } = "c4.large";

    [RecursiveMember(false)]
    public RecursiveCollection<OptionItem> Zones { get; } = [];

    [RecursiveMember]
    public partial string Summary { get; set; } = string.Empty;

    public CascadingRegionGroupContext()
    {
        ReloadZones();
    }

    public void ReloadZones()
    {
        OptionItem[] next = Region switch
        {
            "us-east" =>
            [
                new OptionItem { Id = "us-east-1a", Title = "us-east-1a · Ashburn North", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success },
                new OptionItem { Id = "us-east-1b", Title = "us-east-1b · Ashburn West", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success },
                new OptionItem { Id = "us-east-1c", Title = "us-east-1c · Full", BadgeTitle = "Full", BadgeVariant = UIBadgeVariant.Warning, Enabled = false }
            ],
            "ap-south" =>
            [
                new OptionItem { Id = "ap-south-1a", Title = "ap-south-1a · Jurong", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success },
                new OptionItem { Id = "ap-south-1b", Title = "ap-south-1b · Changi", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success }
            ],
            _ =>
            [
                new OptionItem { Id = "eu-west-1a", Title = "eu-west-1a · Schiphol", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success },
                new OptionItem { Id = "eu-west-1b", Title = "eu-west-1b · Haarlem", BadgeTitle = "Ready", BadgeVariant = UIBadgeVariant.Success },
                new OptionItem { Id = "eu-west-1c", Title = "eu-west-1c · Maintenance", BadgeTitle = "Draining", BadgeVariant = UIBadgeVariant.Warning, Enabled = false }
            ]
        };

        Zones.Clear();
        Zones.AddRange(next);
        Zone = next[0].Id;
        Describe();
    }

    public void Describe()
    {
        Summary = $"Target: {Region} / {Zone} · {Shape}";
        LogEvent(Summary);
    }
}
