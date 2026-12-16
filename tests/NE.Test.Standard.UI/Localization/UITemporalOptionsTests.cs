using System;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// The application's dates and times: patterns in the shared tokens that a field can show a value in, checked when they are set and
/// when the application is built, and an hour cycle a time pattern does not contradict.
/// </summary>
public sealed class UITemporalOptionsTests
{
    [Theory]
    [InlineData("dd.MM.yyyy")]
    [InlineData("yyyy/M/d")]
    [InlineData("d MMMM yyyy")]
    [InlineData("ddd, d MMM yyyy")]
    [InlineData("yyyy年M月d日")]
    public void ADatePatternInTheSharedTokensIsTaken(string pattern)
        => new UITemporalOptions { DateFormat = pattern }.Validate();

    [Theory]
    [InlineData("HH:mm")]
    [InlineData("H.mm")]
    [InlineData("h:mm tt")]
    [InlineData("tt h:mm")]
    [InlineData("HH:mm:ss")]
    public void ATimePatternInTheSharedTokensIsTaken(string pattern)
        => new UITemporalOptions { TimeFormat = pattern }.Validate();

    [Theory]
    [InlineData("dd.MM.yy", "four digits")]
    [InlineData("dd.MM.yyyy g", "'g' is no token")]
    [InlineData("d 'de' MMMM yyyy", "no quoting")]
    [InlineData("dd.MM", "year, month and day")]
    [InlineData("dddd, MMMM yyyy", "year, month and day")]
    [InlineData("dd.MM.yyyy HH:mm", "no part of a time")]
    public void ADatePatternOutsideTheSubsetIsRefusedSayingWhy(string pattern, string reason)
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => new UITemporalOptions { DateFormat = pattern }.Validate());

        Assert.Contains("DateFormat", refused.Message, StringComparison.Ordinal);
        Assert.Contains(reason, refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABlankPatternIsRefused()
        => Assert.Throws<ArgumentException>(() => new UITemporalOptions { DateFormat = "   " }.Validate());

    [Fact]
    public void TheHourCycleDefaultsToTheCountOfThePatternAFieldFallsBackOn()
        => Assert.Equal(UIHourCycle.Default, new UITemporalOptions().HourCycle);

    [Theory]
    [InlineData("HH:mm:ss.fff", "'f' is no token")]
    [InlineData("h:mm", "AM or PM")]
    [InlineData("HH", "hour and its minute")]
    [InlineData("dd HH:mm", "no part of a date")]
    [InlineData("HH:mm zzz", "'z' is no token")]
    public void ATimePatternOutsideTheSubsetIsRefusedSayingWhy(string pattern, string reason)
    {
        InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => new UITemporalOptions { TimeFormat = pattern }.Validate());

        Assert.Contains("TimeFormat", refused.Message, StringComparison.Ordinal);
        Assert.Contains(reason, refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(UIHourCycle.TwentyFourHour, "h:mm tt")]
    [InlineData(UIHourCycle.TwelveHour, "HH:mm")]
    public void ATimePatternThatContradictsTheHourCycleIsRefused(UIHourCycle hourCycle, string pattern)
        => Assert.Throws<InvalidOperationException>(() => new UITemporalOptions { HourCycle = hourCycle, TimeFormat = pattern }.Validate());

    [Theory]
    [InlineData(UIHourCycle.TwentyFourHour, "h:mm tt")]
    [InlineData(UIHourCycle.TwelveHour, "HH:mm")]
    public void ATimePatternThatContradictsTheHourCycleIsRefusedWhenTheCultureIsFollowedToo(UIHourCycle hourCycle, string pattern)
        => Assert.Throws<InvalidOperationException>(() => new UITemporalOptions { FollowCulture = true, HourCycle = hourCycle, TimeFormat = pattern }.Validate());

    [Fact]
    public void ByDefaultTheCultureIsNotFollowed()
        => Assert.False(new UITemporalOptions().FollowCulture);

    [Fact]
    public void AnHourCycleThatIsNoneIsRefused()
        => Assert.Throws<InvalidOperationException>(() => new UITemporalOptions { HourCycle = (UIHourCycle)7 }.Validate());

    [Fact]
    public void ConfiguringRefusesABadPatternAtOnce()
        => Assert.Throws<InvalidOperationException>(() => new UIApplicationBuilder().ConfigureTemporal(options => options.DateFormat = "dd.MM.yy"));

    [Fact]
    public void TheBuiltApplicationKeepsACopyTheBuilderCannotChange()
    {
        UIApplicationBuilder builder = new UIApplicationBuilder().ConfigureTemporal(options =>
        {
            options.FollowCulture = true;
            options.HourCycle = UIHourCycle.TwentyFourHour;
            options.DateFormat = "dd.MM.yyyy";
        });

        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = builder.Build(services);

        _ = builder.ConfigureTemporal(options =>
        {
            options.FollowCulture = false;
            options.DateFormat = "yyyy-MM-dd";
        });

        Assert.True(application.Temporal.FollowCulture);
        Assert.Equal(UIHourCycle.TwentyFourHour, application.Temporal.HourCycle);
        Assert.Equal("dd.MM.yyyy", application.Temporal.DateFormat);
        Assert.Null(application.Temporal.TimeFormat);
    }

    [Fact]
    public void TheSubsetsTokensAreListedLongestFirst()
    {
        for (var i = 0; i < UITemporalPattern.Tokens.Count; i++)
        {
            for (var j = i + 1; j < UITemporalPattern.Tokens.Count; j++)
                Assert.False(UITemporalPattern.Tokens[j].StartsWith(UITemporalPattern.Tokens[i], StringComparison.Ordinal));
        }
    }
}
