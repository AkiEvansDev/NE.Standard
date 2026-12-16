using System;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.Foundation.Inputs;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A calendar holds its days as a date input holds them — inside the bounds, a period's end after its start — and either, offering
/// only its marked days, holds its value and end on them, whichever of the three is set last.
/// </summary>
public sealed class MarkedDaysAuthoringTests
{
    private static readonly DateOnly[] Marked = [new(2026, 9, 3), new(2026, 9, 10)];

    [Fact]
    public void ACalendarPeriodInsideItsBoundsIsAccepted()
    {
        CalendarComponent calendar = new CalendarComponent()
            .SetRange(new DateOnly(2026, 9, 1), new DateOnly(2026, 9, 30))
            .SetIsRange()
            .SetValue(new DateOnly(2026, 9, 10))
            .SetEndValue(new DateOnly(2026, 9, 14));

        Assert.True(calendar.IsRange);
        Assert.Equal(new DateOnly(2026, 9, 14), calendar.EndValue);
    }

    [Fact]
    public void ACalendarDayOutsideItsBoundsIsRefused()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetMax(new DateOnly(2026, 9, 30)).SetValue(new DateOnly(2026, 10, 1)));

        // A bound moved after the day was set still holds it, the end's too.
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetEndValue(new DateOnly(2026, 9, 10)).SetMin(new DateOnly(2026, 9, 11)));
    }

    [Fact]
    public void ACalendarEndBeforeItsStartIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent()
            .SetValue(new DateOnly(2026, 9, 10))
            .SetEndValue(new DateOnly(2026, 9, 4)));

    [Fact]
    public void AnUnmarkedDayIsRefusedWhereOnlyMarkedDaysAreOnOffer()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetMarkedDays(Marked).SetMarkedDaysOnly().SetValue(new DateOnly(2026, 9, 4)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetMarkedDays(Marked).SetMarkedDaysOnly().SetEndValue(new DateOnly(2026, 9, 4)));

        // Whichever is set last is checked: the mode turned on over a value, and a set that leaves the value out.
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetValue(new DateOnly(2026, 9, 4)).SetMarkedDays(Marked).SetMarkedDaysOnly());
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetMarkedDays(Marked).SetMarkedDaysOnly().SetValue(new DateOnly(2026, 9, 3)).SetMarkedDays([new DateOnly(2026, 9, 10)]));
    }

    [Fact]
    public void AnUnmarkedDayIsTakenWhereMarkedDaysAreOnlyMarked()
    {
        DateInputComponent input = new DateInputComponent().SetMarkedDays(Marked).SetValue(new DateOnly(2026, 9, 4));

        Assert.Equal(new DateOnly(2026, 9, 4), input.Value);
        Assert.Equal(2, input.MarkedDays!.Count);
    }

    [Fact]
    public void AMarkedDayIsTakenWhereOnlyMarkedDaysAreOnOffer()
    {
        CalendarComponent calendar = new CalendarComponent()
            .SetMarkedDays(Marked)
            .SetMarkedDaysOnly()
            .SetIsRange()
            .SetValue(new DateOnly(2026, 9, 3))
            .SetEndValue(new DateOnly(2026, 9, 10));

        Assert.Equal(new DateOnly(2026, 9, 10), calendar.EndValue);
        Assert.True(calendar.MarkedDaysOnly);
    }

    [Fact]
    public void ADateTimeIsHeldToItsMarkedDaysByTheDayItsClockReads()
    {
        DateTimeOffset marked = new(2026, 9, 3, 23, 30, 0, TimeSpan.FromHours(-5));

        DateTimeInputComponent input = new DateTimeInputComponent().SetMarkedDays(Marked).SetMarkedDaysOnly().SetValue(marked);

        Assert.Equal(marked, input.Value);
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => input.SetValue(new DateTimeOffset(2026, 9, 4, 0, 30, 0, TimeSpan.FromHours(-5))));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateTimeInputComponent().SetValue(new DateTimeOffset(2026, 9, 4, 9, 0, 0, TimeSpan.Zero)).SetMarkedDays(Marked).SetMarkedDaysOnly());
    }

    [Fact]
    public void OnlyTheInputsThatDrawACalendarTakeItsWeek()
    {
        Assert.NotNull(typeof(DateInputComponent).GetProperty(nameof(DateInputComponent.FirstDayOfWeek)));
        Assert.NotNull(typeof(DateTimeInputComponent).GetProperty(nameof(DateTimeInputComponent.FirstDayOfWeek)));
        Assert.NotNull(typeof(CalendarComponent).GetProperty(nameof(CalendarComponent.FirstDayOfWeek)));
        Assert.Null(typeof(TimeInputComponent).GetProperty(nameof(DateInputComponent.FirstDayOfWeek)));
    }
}
