using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal sealed partial class UITestValueBoundsController : UIControllerBase
{
    [RecursiveMember]
    public partial DateOnly? Day { get; set; } = new DateOnly(2026, 9, 15);

    [RecursiveMember]
    public partial DateOnly? TypedDay { get; set; } = new DateOnly(2026, 9, 15);

    [RecursiveMember]
    public partial DateTimeOffset? Moment { get; set; } = new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.FromHours(2));

    [RecursiveMember]
    public partial TimeOnly? ShiftStart { get; set; } = new TimeOnly(9, 0);

    [RecursiveMember]
    public partial TimeOnly? ShiftEnd { get; set; } = new TimeOnly(17, 0);

    [RecursiveMember]
    public partial decimal? Count { get; set; } = 5;

    [RecursiveMember]
    public partial decimal? Limit { get; set; } = 10;

    [RecursiveMember]
    public partial decimal? Level { get; set; } = 50;

    [RecursiveMember]
    public partial decimal? Volume { get; set; } = 5;

    [RecursiveMember]
    public partial DateOnly? Pick { get; set; } = new DateOnly(2026, 9, 15);

    [RecursiveMember]
    public partial decimal? PriceFrom { get; set; } = 20;

    [RecursiveMember]
    public partial decimal? PriceTo { get; set; } = 80;

    [RecursiveMember]
    public partial decimal? HoursFrom { get; set; } = 2;

    [RecursiveMember]
    public partial decimal? HoursTo { get; set; } = 6;

    [RecursiveMember]
    public partial decimal? LeastHours { get; set; } = 2;

    [RecursiveMember]
    public partial decimal? Ratio { get; set; } = 0.5m;

    [RecursiveMember]
    public partial DateOnly? TripFrom { get; set; } = new DateOnly(2026, 9, 10);

    [RecursiveMember]
    public partial DateOnly? TripTo { get; set; } = new DateOnly(2026, 9, 14);

    [RecursiveMember]
    public partial TimeOnly? SlotFrom { get; set; } = new TimeOnly(9, 0);

    [RecursiveMember]
    public partial TimeOnly? SlotTo { get; set; } = new TimeOnly(11, 0);

    [RecursiveMember]
    public partial TimeSpan? LeastSlot { get; set; } = TimeSpan.FromHours(1);

    [RecursiveMember]
    public partial DateTimeOffset? MeetFrom { get; set; } = new DateTimeOffset(2026, 9, 10, 8, 0, 0, TimeSpan.FromHours(2));

    [RecursiveMember]
    public partial DateTimeOffset? MeetTo { get; set; } = new DateTimeOffset(2026, 9, 12, 8, 0, 0, TimeSpan.FromHours(2));

    [RecursiveMember]
    public partial DateOnly? StayFrom { get; set; } = new DateOnly(2026, 9, 10);

    [RecursiveMember]
    public partial DateOnly? StayTo { get; set; } = new DateOnly(2026, 9, 20);

    [RecursiveMember]
    public partial decimal? Seats { get; set; } = 25;

    [RecursiveMember]
    public partial decimal? SeatStep { get; set; } = 10;

    [RecursiveMember]
    public partial decimal? Quantity { get; set; } = 5;

    [RecursiveMember]
    public partial decimal? Fine { get; set; } = 3;

    [RecursiveMember]
    public partial decimal? FineStep { get; set; }

    [RecursiveMember]
    public partial string? Code { get; set; } = "AB";

    [RecursiveMember]
    public partial string? Note { get; set; } = "A note";

    [RecursiveMember]
    public partial decimal? DynamicSliderMin { get; set; }

    [RecursiveMember]
    public partial decimal? DynamicSliderMax { get; set; }

    [RecursiveMember]
    public partial decimal? DynamicSliderStart { get; set; } = 10;

    [RecursiveMember]
    public partial decimal? DynamicSliderEnd { get; set; } = 20;

    [RecursiveMember]
    public partial decimal? DynamicSliderDistance { get; set; } = 5;

    [RecursiveMember]
    public partial bool DynamicRangeMode { get; set; }

    [RecursiveMember]
    public partial DateOnly? DynamicPeriodFrom { get; set; } = new DateOnly(2026, 9, 10);

    [RecursiveMember]
    public partial DateOnly? DynamicPeriodTo { get; set; } = new DateOnly(2026, 9, 14);
}

internal sealed class UITestValueBoundsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.value-bounds";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new DateInputComponent("bounded-day").SetRange(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30)).BindValue(nameof(UITestValueBoundsController.Day)))
            .AddChild(new DateInputComponent("bounded-typed").SetFormat("dd.MM.yyyy").SetMax(new DateOnly(2026, 9, 30)).BindValue(nameof(UITestValueBoundsController.TypedDay)))
            .AddChild(new DateTimeInputComponent("bounded-moment").SetRange(new DateTimeOffset(2026, 9, 5, 9, 0, 0, TimeSpan.FromHours(2)), new DateTimeOffset(2026, 9, 5, 18, 0, 0, TimeSpan.FromHours(2))).BindValue(nameof(UITestValueBoundsController.Moment)))
            .AddChild(new TimeInputComponent("bounded-shift")
                .SetRange(new TimeOnly(8, 0), new TimeOnly(17, 30))
                .SetIsRange()
                .BindValue(nameof(UITestValueBoundsController.ShiftStart))
                .BindEndValue(nameof(UITestValueBoundsController.ShiftEnd))
            )
            .AddChild(new NumberInputComponent("bounded-count").BindMax(nameof(UITestValueBoundsController.Limit)).BindValue(nameof(UITestValueBoundsController.Count)))
            .AddChild(new SliderComponent("bounded-level").BindValue(nameof(UITestValueBoundsController.Level)))
            .AddChild(new SliderComponent("bounded-volume").SetMax(10).BindValue(nameof(UITestValueBoundsController.Volume)))
            .AddChild(new CalendarComponent("bounded-pick").SetMin(new DateOnly(2026, 9, 1)).BindValue(nameof(UITestValueBoundsController.Pick)))
            .AddChild(new SliderComponent("bounded-price")
                .SetIsRange()
                .SetMax(200)
                .SetStep(10)
                .BindValue(nameof(UITestValueBoundsController.PriceFrom))
                .BindEndValue(nameof(UITestValueBoundsController.PriceTo))
            )
            .AddChild(new SliderComponent("bounded-hours")
                .SetIsRange()
                .SetRange(0, 24)
                .BindMinDistance(nameof(UITestValueBoundsController.LeastHours))
                .BindValue(nameof(UITestValueBoundsController.HoursFrom))
                .BindEndValue(nameof(UITestValueBoundsController.HoursTo))
            )
            .AddChild(new DateInputComponent("distant-trip")
                .SetIsRange()
                .SetMinDistance(TimeSpan.FromDays(2))
                .BindValue(nameof(UITestValueBoundsController.TripFrom))
                .BindEndValue(nameof(UITestValueBoundsController.TripTo))
            )
            .AddChild(new TimeInputComponent("distant-slot")
                .SetIsRange()
                .BindMinDistance(nameof(UITestValueBoundsController.LeastSlot))
                .BindValue(nameof(UITestValueBoundsController.SlotFrom))
                .BindEndValue(nameof(UITestValueBoundsController.SlotTo))
            )
            .AddChild(new DateTimeInputComponent("distant-meet")
                .SetIsRange()
                .SetMinDistance(TimeSpan.FromHours(36))
                .BindValue(nameof(UITestValueBoundsController.MeetFrom))
                .BindEndValue(nameof(UITestValueBoundsController.MeetTo))
            )
            .AddChild(new CalendarComponent("distant-stay")
                .SetIsRange()
                .SetMinDistance(TimeSpan.FromDays(3))
                .BindValue(nameof(UITestValueBoundsController.StayFrom))
                .BindEndValue(nameof(UITestValueBoundsController.StayTo))
            )
            .AddChild(new SliderComponent("stepped-ratio").SetMax(10).SetStep(0.1m).BindValue(nameof(UITestValueBoundsController.Ratio)))
            .AddChild(new SliderComponent("stepped-seats")
                .SetRange(5, 105)
                .BindStep(nameof(UITestValueBoundsController.SeatStep))
                .BindValue(nameof(UITestValueBoundsController.Seats))
            )
            .AddChild(new SliderComponent("stepped-fine")
                .SetRange(0, 10)
                .BindStep(nameof(UITestValueBoundsController.FineStep))
                .BindValue(nameof(UITestValueBoundsController.Fine))
            )
            .AddChild(new NumberInputComponent("stepped-quantity").SetStep(5).BindValue(nameof(UITestValueBoundsController.Quantity)))
            .AddChild(new TextInputComponent("short-code").SetMaxLength(4).BindValue(nameof(UITestValueBoundsController.Code)))
            .AddChild(new TextAreaComponent("short-note").SetMaxLength(6).BindValue(nameof(UITestValueBoundsController.Note)))
            .AddChild(new SliderComponent("dynamic-slider")
                .SetIsRange()
                .BindMin(nameof(UITestValueBoundsController.DynamicSliderMin))
                .BindMax(nameof(UITestValueBoundsController.DynamicSliderMax))
                .BindMinDistance(nameof(UITestValueBoundsController.DynamicSliderDistance))
                .BindValue(nameof(UITestValueBoundsController.DynamicSliderStart))
                .BindEndValue(nameof(UITestValueBoundsController.DynamicSliderEnd))
            )
            .AddChild(new DateInputComponent("single-with-end")
                .BindValue(nameof(UITestValueBoundsController.DynamicPeriodFrom))
                .BindEndValue(nameof(UITestValueBoundsController.DynamicPeriodTo))
            )
            .AddChild(new UITestBindablePeriodInput("bound-range-mode")
                .SetMinDistance(TimeSpan.FromDays(2))
                .BindIsRange(nameof(UITestValueBoundsController.DynamicRangeMode))
                .BindValue(nameof(UITestValueBoundsController.DynamicPeriodFrom))
                .BindEndValue(nameof(UITestValueBoundsController.DynamicPeriodTo))
            );
}

internal sealed partial class UITestBindablePeriodInput(string? id = null) : BoundedInputComponentBase<UITestBindablePeriodInput, DateOnly?>(id), IPeriodInputComponent, IUIComponentDefinition
{
    public static string ComponentTypeKey => "test.bindable-period-input";

    [UIComponentProperty(Contract = typeof(IPeriodInputComponent), DefaultValue = false)]
    public bool? IsRange { get; set; }

    [UIComponentProperty(Contract = typeof(IPeriodInputComponent), BindingCapabilities = UIBindingCapabilities.SourceToTarget | UIBindingCapabilities.TargetToSource | UIBindingCapabilities.SubmitBufferedTargetToSource, DefaultBindingMode = UIBindingMode.TwoWay, DefaultValue = null)]
    public DateOnly? EndValue { get; set; }

    [UIComponentProperty(Contract = typeof(IPeriodInputComponent), DefaultValue = null)]
    public TimeSpan? MinDistance { get; set; }

    protected override void ValidateRange(DateOnly? min, DateOnly? max, DateOnly? value)
        => OrderedRange.Validate(min, max, value, nameof(value));
}

/// <summary>
/// A value written outside an input's <c>Min</c>/<c>Max</c> — a date, a date and time, a time or a period's end, a number, a
/// slider's, a calendar's day — is refused and answered with the server's value, as a write to a read-only input is; the bounds are
/// static or the controller's, and a slider's unset bound is the one its page draws. A text past its field's <c>MaxLength</c> is
/// refused the same way.
/// </summary>
public sealed class UIValueBoundsGateTests
{
    [Fact]
    public async Task ADayOutsideTheBoundsIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "bounded-day", IInputComponent.ValueProperty, "2026-10-01");

        Assert.Equal(new DateOnly(2026, 9, 15), controller.Day);
        Assert.Equal(new DateOnly(2026, 9, 15), Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "bounded-day", IInputComponent.ValueProperty, "2026-09-30");

        Assert.Equal(new DateOnly(2026, 9, 30), controller.Day);

        _ = await WriteAsync(testHost, resolution, "bounded-day", IInputComponent.ValueProperty, null);

        Assert.Null(controller.Day);
    }

    [Fact]
    public async Task ADayTypedInTheInputsFormatIsJudgedAsTheDayItNames()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-typed", IInputComponent.ValueProperty, "01.10.2026");

        Assert.Equal(new DateOnly(2026, 9, 15), controller.TypedDay);

        _ = await WriteAsync(testHost, resolution, "bounded-typed", IInputComponent.ValueProperty, "20.09.2026");

        Assert.Equal(new DateOnly(2026, 9, 20), controller.TypedDay);
    }

    /// <summary>By instant, whatever offset the bound and the value carry: 07:30 at UTC is 09:30 at the bound's +02:00.</summary>
    [Fact]
    public async Task AMomentIsHeldToItsBoundsByInstant()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-moment", IInputComponent.ValueProperty, "2026-09-05T08:30:00+02:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 5, 12, 0, 0, TimeSpan.FromHours(2)), controller.Moment);

        _ = await WriteAsync(testHost, resolution, "bounded-moment", IInputComponent.ValueProperty, "2026-09-05T07:30:00+00:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 5, 7, 30, 0, TimeSpan.Zero), controller.Moment);

        // 17:00 on its own clock, under the bound's 18:00, yet 19:00 at +02:00.
        ServerChangeSet refused = await WriteAsync(testHost, resolution, "bounded-moment", IInputComponent.ValueProperty, "2026-09-05T17:00:00+00:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 5, 7, 30, 0, TimeSpan.Zero), controller.Moment);
        _ = Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>());

        _ = await WriteAsync(testHost, resolution, "bounded-moment", IInputComponent.ValueProperty, "2026-09-05T19:00:00+04:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 5, 19, 0, 0, TimeSpan.FromHours(4)), controller.Moment);
    }

    [Fact]
    public async Task APeriodsEndOutsideTheBoundsIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-shift", TimeInputComponent.EndValueProperty, "18:00:00");

        Assert.Equal(new TimeOnly(17, 0), controller.ShiftEnd);

        _ = await WriteAsync(testHost, resolution, "bounded-shift", TimeInputComponent.EndValueProperty, "17:30:00");

        Assert.Equal(new TimeOnly(17, 30), controller.ShiftEnd);
    }

    [Fact]
    public async Task ANumberPastTheControllersBoundIsRefusedUntilTheBoundMoves()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-count", IInputComponent.ValueProperty, "11");

        Assert.Equal(5m, controller.Count);

        controller.Limit = 20;
        _ = await WriteAsync(testHost, resolution, "bounded-count", IInputComponent.ValueProperty, "11");

        Assert.Equal(11m, controller.Count);
    }

    /// <summary>The field goes back to the server's value, so the refusal of a text written before it no longer speaks.</summary>
    [Fact]
    public async Task ARefusedNumberTakesOffTheRefusalOfAnEarlierText()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet unread = await WriteAsync(testHost, resolution, "bounded-count", IInputComponent.ValueProperty, "many");

        Assert.Equal(UIStrings.ValueFormat, Assert.Single(unread.Updates.OfType<ServerValidationUIUpdate>()).Message);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "bounded-count", IInputComponent.ValueProperty, "11");

        Assert.Equal(5m, controller.Count);
        Assert.Equal(5m, Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);
        Assert.Null(Assert.Single(refused.Updates.OfType<ServerValidationUIUpdate>()).Message);
    }

    /// <summary>An emptied field sends its empty text; to a number or a day that is no value, which an optional one takes.</summary>
    [Fact]
    public async Task AnEmptiedNumberOrDayIsNoValueAndNoRefusal()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet number = await WriteAsync(testHost, resolution, "bounded-count", IInputComponent.ValueProperty, "");
        ServerChangeSet day = await WriteAsync(testHost, resolution, "bounded-typed", IInputComponent.ValueProperty, " ");

        Assert.Null(controller.Count);
        Assert.Null(controller.TypedDay);
        Assert.Empty(number.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Empty(day.Updates.OfType<ServerValidationUIUpdate>());
    }

    [Fact]
    public async Task ASlidersUnsetBoundIsTheOneItsPageDraws()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-level", IInputComponent.ValueProperty, "150");
        _ = await WriteAsync(testHost, resolution, "bounded-volume", IInputComponent.ValueProperty, "-1");

        Assert.Equal(50m, controller.Level);
        Assert.Equal(5m, controller.Volume);

        _ = await WriteAsync(testHost, resolution, "bounded-volume", IInputComponent.ValueProperty, "11");

        Assert.Equal(5m, controller.Volume);

        _ = await WriteAsync(testHost, resolution, "bounded-level", IInputComponent.ValueProperty, "100");

        Assert.Equal(100m, controller.Level);
    }

    [Fact]
    public async Task ABandsEndIsHeldToTheBoundsAsItsStartIs()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "250");

        Assert.Equal(80m, controller.PriceTo);
        Assert.Equal(80m, Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "200");

        Assert.Equal(200m, controller.PriceTo);
    }

    /// <summary>Each handle is written alone, so each is held to the other as the controller holds it; meeting it is allowed.</summary>
    [Fact]
    public async Task ABandsEndBelowItsStartIsRefusedAndSoIsAStartAboveItsEnd()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "10");
        _ = await WriteAsync(testHost, resolution, "bounded-price", IInputComponent.ValueProperty, "90");

        Assert.Equal(20m, controller.PriceFrom);
        Assert.Equal(80m, controller.PriceTo);

        _ = await WriteAsync(testHost, resolution, "bounded-price", IInputComponent.ValueProperty, "80");

        Assert.Equal(80m, controller.PriceFrom);

        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "80");
        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, null);

        Assert.Null(controller.PriceTo);
    }

    [Fact]
    public async Task ABandsEndsAreHeldTheLeastDistanceApartTheControllerNames()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-hours", SliderComponent.EndValueProperty, "3");
        _ = await WriteAsync(testHost, resolution, "bounded-hours", IInputComponent.ValueProperty, "5");

        Assert.Equal(2m, controller.HoursFrom);
        Assert.Equal(6m, controller.HoursTo);

        _ = await WriteAsync(testHost, resolution, "bounded-hours", SliderComponent.EndValueProperty, "4");

        Assert.Equal(4m, controller.HoursTo);

        controller.LeastHours = 0;
        _ = await WriteAsync(testHost, resolution, "bounded-hours", IInputComponent.ValueProperty, "4");

        Assert.Equal(4m, controller.HoursFrom);
    }

    /// <summary>Whole days apart, as a date's ends are; each end is held to the other as the controller holds it.</summary>
    [Fact]
    public async Task APeriodOfDaysIsHeldItsLeastDistanceApart()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "distant-trip", DateInputComponent.EndValueProperty, "2026-09-11");

        Assert.Equal(new DateOnly(2026, 9, 14), controller.TripTo);
        Assert.Equal(new DateOnly(2026, 9, 14), Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "distant-trip", IInputComponent.ValueProperty, "2026-09-13");
        _ = await WriteAsync(testHost, resolution, "distant-trip", DateInputComponent.EndValueProperty, "2026-09-08");

        Assert.Equal(new DateOnly(2026, 9, 10), controller.TripFrom);
        Assert.Equal(new DateOnly(2026, 9, 14), controller.TripTo);

        _ = await WriteAsync(testHost, resolution, "distant-trip", DateInputComponent.EndValueProperty, "2026-09-12");

        Assert.Equal(new DateOnly(2026, 9, 12), controller.TripTo);

        _ = await WriteAsync(testHost, resolution, "distant-trip", DateInputComponent.EndValueProperty, null);

        Assert.Null(controller.TripTo);
    }

    [Fact]
    public async Task ATimePeriodIsHeldTheLeastDistanceTheControllerNames()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "distant-slot", TimeInputComponent.EndValueProperty, "09:30:00");
        _ = await WriteAsync(testHost, resolution, "distant-slot", IInputComponent.ValueProperty, "12:00:00");

        Assert.Equal(new TimeOnly(9, 0), controller.SlotFrom);
        Assert.Equal(new TimeOnly(11, 0), controller.SlotTo);

        controller.LeastSlot = TimeSpan.FromMinutes(15);
        _ = await WriteAsync(testHost, resolution, "distant-slot", TimeInputComponent.EndValueProperty, "09:30:00");

        Assert.Equal(new TimeOnly(9, 30), controller.SlotTo);
    }

    /// <summary>By the time between the instants, as a moment's bounds are: the start is 06:00 at UTC, so its end is held to 18:00 the next day.</summary>
    [Fact]
    public async Task AMomentPeriodIsHeldItsLeastDistanceApartByInstant()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        // 36 hours by its clock, 34 by instant.
        _ = await WriteAsync(testHost, resolution, "distant-meet", DateTimeInputComponent.EndValueProperty, "2026-09-11T20:00:00+04:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 12, 8, 0, 0, TimeSpan.FromHours(2)), controller.MeetTo);

        // 35.5 hours by its clock, 37.5 by instant.
        _ = await WriteAsync(testHost, resolution, "distant-meet", DateTimeInputComponent.EndValueProperty, "2026-09-11T19:30:00+00:00");

        Assert.Equal(new DateTimeOffset(2026, 9, 11, 19, 30, 0, TimeSpan.Zero), controller.MeetTo);
    }

    [Fact]
    public async Task ACalendarsPeriodIsHeldItsLeastDistanceApart()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "distant-stay", IInputComponent.ValueProperty, "2026-09-18");

        Assert.Equal(new DateOnly(2026, 9, 10), controller.StayFrom);

        _ = await WriteAsync(testHost, resolution, "distant-stay", IInputComponent.ValueProperty, "2026-09-17");

        Assert.Equal(new DateOnly(2026, 9, 17), controller.StayFrom);
    }

    /// <summary>With no distance its page swaps ends typed the wrong way round, writing them in either order, so neither is refused.</summary>
    [Fact]
    public async Task ATemporalPeriodWithNoDistanceTakesAnEndBeforeItsStart()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-shift", TimeInputComponent.EndValueProperty, "08:30:00");

        Assert.Equal(new TimeOnly(8, 30), controller.ShiftEnd);
    }

    /// <summary>In decimal arithmetic: 0.3 is three steps of 0.1, as it is not in a double.</summary>
    [Fact]
    public async Task ASlidersValueOffItsStepIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet refused = await WriteAsync(testHost, resolution, "stepped-ratio", IInputComponent.ValueProperty, "0.35");

        Assert.Equal(0.5m, controller.Ratio);
        Assert.Equal(0.5m, Assert.Single(refused.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "stepped-ratio", IInputComponent.ValueProperty, "0.3");

        Assert.Equal(0.3m, controller.Ratio);
    }

    /// <summary>Counted from <c>Min</c>, as the page lands on it, by the step the controller holds now.</summary>
    [Fact]
    public async Task ASlidersStepIsCountedFromItsMinimumAndFollowsTheController()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "stepped-seats", IInputComponent.ValueProperty, "40");

        Assert.Equal(25m, controller.Seats);

        _ = await WriteAsync(testHost, resolution, "stepped-seats", IInputComponent.ValueProperty, "35");

        Assert.Equal(35m, controller.Seats);

        controller.SeatStep = 5;
        _ = await WriteAsync(testHost, resolution, "stepped-seats", IInputComponent.ValueProperty, "40");

        Assert.Equal(40m, controller.Seats);
    }

    [Fact]
    public async Task ABandsEndOffTheStepIsRefusedAsItsStartIs()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "85");
        _ = await WriteAsync(testHost, resolution, "bounded-price", IInputComponent.ValueProperty, "15.5");

        Assert.Equal(80m, controller.PriceTo);
        Assert.Equal(20m, controller.PriceFrom);

        _ = await WriteAsync(testHost, resolution, "bounded-price", SliderComponent.EndValueProperty, "90");

        Assert.Equal(90m, controller.PriceTo);
    }

    /// <summary>A slider with no step steps by the browser's 1, set or bound: a step the controller leaves null is 1 as well.</summary>
    [Fact]
    public async Task ASliderWithNoStepIsHeldToTheBrowsersOne()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-level", IInputComponent.ValueProperty, "50.5");
        _ = await WriteAsync(testHost, resolution, "stepped-fine", IInputComponent.ValueProperty, "2.5");

        Assert.Equal(50m, controller.Level);
        Assert.Equal(3m, controller.Fine);

        _ = await WriteAsync(testHost, resolution, "stepped-fine", IInputComponent.ValueProperty, "4");

        Assert.Equal(4m, controller.Fine);

        controller.FineStep = 0.5m;
        _ = await WriteAsync(testHost, resolution, "stepped-fine", IInputComponent.ValueProperty, "2.5");

        Assert.Equal(2.5m, controller.Fine);
    }

    /// <summary>A number input's step is a hint the reader may type past; only the slider family is held to it.</summary>
    [Fact]
    public async Task ANumberInputsValueOffItsStepIsTaken()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "stepped-quantity", IInputComponent.ValueProperty, "7");

        Assert.Equal(7m, controller.Quantity);
    }

    [Fact]
    public async Task ACalendarsDayBeforeItsMinimumIsRefused()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "bounded-pick", IInputComponent.ValueProperty, "2026-08-31");

        Assert.Equal(new DateOnly(2026, 9, 15), controller.Pick);
    }

    [Fact]
    public async Task ATextPastItsMaxLengthIsAnsweredWithTheServersValue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        ServerChangeSet answer = await WriteAsync(testHost, resolution, "short-code", IInputComponent.ValueProperty, "ABCDE");

        Assert.Equal("AB", controller.Code);
        Assert.Equal("AB", Assert.Single(answer.Updates.OfType<ServerValueUIUpdate>()).Value);

        _ = await WriteAsync(testHost, resolution, "short-note", IInputComponent.ValueProperty, "A longer note");
        _ = await WriteAsync(testHost, resolution, "short-code", IInputComponent.ValueProperty, "ABCD");

        Assert.Equal("A note", controller.Note);
        Assert.Equal("ABCD", controller.Code);
    }

    /// <summary>A line break counts once, as the browser's <c>maxlength</c> counts it, though a form sends it as <c>\r\n</c>.</summary>
    [Fact]
    public async Task ALineBreakCountsOnceAgainstTheMaxLength()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        _ = await WriteAsync(testHost, resolution, "short-note", IInputComponent.ValueProperty, "A\r\nB\r\nC");

        Assert.Equal("A\r\nB\r\nC", controller.Note);

        _ = await WriteAsync(testHost, resolution, "short-note", IInputComponent.ValueProperty, "A\r\nB\r\nCDE");

        Assert.Equal("A\r\nB\r\nC", controller.Note);
    }

    [Fact]
    public async Task AValueTheControllerSetPastTheMaxLengthMayBeShortened()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        controller.Code = "ABCDEFG";

        _ = await WriteAsync(testHost, resolution, "short-code", IInputComponent.ValueProperty, "ABCDEF");

        Assert.Equal("ABCDEF", controller.Code);

        _ = await WriteAsync(testHost, resolution, "short-code", IInputComponent.ValueProperty, "ABCDEFGH");

        Assert.Equal("ABCDEF", controller.Code);
    }

    [Fact]
    public async Task ASliderWithNullBoundLimitsFallsBackToBrowserDefaultsAndHandlesExtremeDecimalsWithoutOverflow()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        // Bound Min = null and Max = null clamp to [0, 100].
        _ = await WriteAsync(testHost, resolution, "dynamic-slider", IInputComponent.ValueProperty, "-2");
        _ = await WriteAsync(testHost, resolution, "dynamic-slider", SliderComponent.EndValueProperty, "120");

        Assert.Equal(10m, controller.DynamicSliderStart);
        Assert.Equal(20m, controller.DynamicSliderEnd);

        // Opposite-signed decimal extremes in IsOffStepNoLock and IsNearer must not throw OverflowException.
        controller.DynamicSliderMin = -10m;
        controller.DynamicSliderMax = decimal.MaxValue;
        controller.DynamicSliderStart = decimal.MinValue;
        controller.DynamicSliderDistance = decimal.MaxValue;

        _ = await WriteAsync(testHost, resolution, "dynamic-slider", SliderComponent.EndValueProperty, decimal.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal(decimal.MaxValue, controller.DynamicSliderEnd);
    }

    [Fact]
    public async Task APeriodInputsEndValueIsRefusedWhenIsRangeIsFalseAndEnforcedWhenBoundIsRangeTurnsTrue()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestValueBoundsController controller) = await AttachAsync(testHost);

        // Static IsRange = false refuses EndValue writes (including null).
        _ = await WriteAsync(testHost, resolution, "single-with-end", IPeriodInputComponent.EndValueProperty, "2026-09-20");
        _ = await WriteAsync(testHost, resolution, "single-with-end", IPeriodInputComponent.EndValueProperty, null);

        Assert.Equal(new DateOnly(2026, 9, 14), controller.DynamicPeriodTo);

        // Bound IsRange = false refuses EndValue writes while letting single Value move past EndValue.
        _ = await WriteAsync(testHost, resolution, "bound-range-mode", IPeriodInputComponent.EndValueProperty, "2026-09-20");
        _ = await WriteAsync(testHost, resolution, "bound-range-mode", IInputComponent.ValueProperty, "2026-09-18");

        Assert.Equal(new DateOnly(2026, 9, 14), controller.DynamicPeriodTo);
        Assert.Equal(new DateOnly(2026, 9, 18), controller.DynamicPeriodFrom);

        // Bound IsRange = true opens EndValue and enforces MinDistance (2 days).
        controller.DynamicPeriodFrom = new DateOnly(2026, 9, 10);
        controller.DynamicRangeMode = true;

        _ = await WriteAsync(testHost, resolution, "bound-range-mode", IPeriodInputComponent.EndValueProperty, "2026-09-11");
        Assert.Equal(new DateOnly(2026, 9, 14), controller.DynamicPeriodTo);

        _ = await WriteAsync(testHost, resolution, "bound-range-mode", IPeriodInputComponent.EndValueProperty, "2026-09-16");
        Assert.Equal(new DateOnly(2026, 9, 16), controller.DynamicPeriodTo);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureServices: null,
            configureApplication: static application => _ = application.Route<UITestValueBoundsView, UITestValueBoundsController>("/value-bounds")
        );

    private static async Task<(RuntimeResolution Resolution, UITestValueBoundsController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/value-bounds", "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestValueBoundsController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, string componentId, UIProperty property, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(componentId), property),
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
}
