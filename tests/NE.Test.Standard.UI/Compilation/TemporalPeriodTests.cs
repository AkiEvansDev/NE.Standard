using System;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using Xunit;

namespace NE.Test.Standard.UI.Compilation;

/// <summary>
/// A temporal input or a calendar editing a period holds its two ends in order, apart by its least distance and inside its bounds at
/// authoring time.
/// </summary>
public sealed class TemporalPeriodTests
{
    [Fact]
    public void AnEndAfterTheStartIsAccepted()
    {
        DateInputComponent input = new DateInputComponent()
            .SetIsRange()
            .SetValue(new DateOnly(2026, 9, 10))
            .SetEndValue(new DateOnly(2026, 9, 14));

        Assert.True(input.IsRange);
        Assert.Equal(new DateOnly(2026, 9, 14), input.EndValue);
    }

    [Fact]
    public void AnEndBeforeTheStartIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent()
            .SetValue(new DateOnly(2026, 9, 10))
            .SetEndValue(new DateOnly(2026, 9, 4)));

    /// <summary>The start set after the end is checked against it, as the end set after the start is.</summary>
    [Fact]
    public void AStartAfterTheEndIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent()
            .SetIsRange()
            .SetEndValue(new DateOnly(2026, 1, 1))
            .SetValue(new DateOnly(2026, 2, 1)));

    [Fact]
    public void AnEndOutsideTheBoundsIsRefused()
        => _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TimeInputComponent()
            .SetMax(new TimeOnly(17, 0))
            .SetEndValue(new TimeOnly(18, 0)));

    [Fact]
    public void AnEndWithNoStartIsAccepted()
    {
        DateTimeOffset end = new(2026, 9, 10, 9, 0, 0, TimeSpan.Zero);

        Assert.Equal(end, new DateTimeInputComponent().SetEndValue(end).EndValue);
    }

    [Fact]
    public void TheEndsAreHeldTheLeastDistanceApart()
    {
        DateOnly start = new(2026, 9, 10);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromDays(2)).SetValue(start).SetEndValue(start.AddDays(1)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromDays(2)).SetEndValue(start.AddDays(1)).SetValue(start));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetIsRange().SetValue(start).SetEndValue(start.AddDays(1)).SetMinDistance(TimeSpan.FromDays(2)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TimeInputComponent().SetMinDistance(TimeSpan.FromMinutes(-1)));

        Assert.Equal(start.AddDays(2), new DateInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromDays(2)).SetValue(start).SetEndValue(start.AddDays(2)).EndValue);
    }

    /// <summary>A time's ends by their clock, never around midnight; a moment's by the instant, as their order is checked.</summary>
    [Fact]
    public void ATimesAndAMomentsDistanceIsTheTimeBetweenTheirEnds()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TimeInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromHours(1)).SetValue(new TimeOnly(9, 0)).SetEndValue(new TimeOnly(9, 45)));

        Assert.Equal(new TimeOnly(10, 0), new TimeInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromHours(1)).SetValue(new TimeOnly(9, 0)).SetEndValue(new TimeOnly(10, 0)).EndValue);

        DateTimeOffset from = new(2026, 9, 10, 8, 0, 0, TimeSpan.FromHours(2));

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateTimeInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromHours(36)).SetValue(from).SetEndValue(from.AddHours(30)));

        Assert.Equal(from.AddHours(36), new DateTimeInputComponent().SetIsRange().SetMinDistance(TimeSpan.FromHours(36)).SetValue(from).SetEndValue(from.AddHours(36)).EndValue);
    }

    /// <summary>A period of days lies whole days apart, so a distance with a part of a day could never be what its ends keep.</summary>
    [Fact]
    public void ADayPeriodsDistanceIsAWholeNumberOfDays()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new DateInputComponent().SetMinDistance(TimeSpan.FromHours(36)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetMinDistance(TimeSpan.FromHours(12)));

        Assert.Equal(TimeSpan.FromHours(36), new DateTimeInputComponent().SetMinDistance(TimeSpan.FromHours(36)).MinDistance);
    }

    /// <summary>A period of times of day lies within one day, so a distance of a day or more could never be what its ends keep.</summary>
    [Fact]
    public void ATimePeriodsDistanceIsUnderADay()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TimeInputComponent().SetMinDistance(TimeSpan.FromDays(1)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new TimeInputComponent().SetMinDistance(TimeSpan.FromHours(30)));

        Assert.Equal(TimeSpan.FromHours(23), new TimeInputComponent().SetMinDistance(TimeSpan.FromHours(23)).MinDistance);
    }

    [Fact]
    public void ACalendarsEndsAreHeldTheLeastDistanceApart()
    {
        DateOnly start = new(2026, 9, 10);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetIsRange().SetMinDistance(TimeSpan.FromDays(3)).SetValue(start).SetEndValue(start.AddDays(2)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetIsRange().SetValue(start).SetEndValue(start.AddDays(2)).SetMinDistance(TimeSpan.FromDays(3)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CalendarComponent().SetMinDistance(TimeSpan.FromDays(-1)));

        Assert.Equal(start.AddDays(3), new CalendarComponent().SetIsRange().SetMinDistance(TimeSpan.FromDays(3)).SetValue(start).SetEndValue(start.AddDays(3)).EndValue);
    }
}
