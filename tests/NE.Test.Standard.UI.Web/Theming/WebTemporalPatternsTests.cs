using System.Globalization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Theming;

/// <summary>
/// What a temporal field shows with no pattern of its own: the canonical <c>yyyy-MM-dd</c> and <c>HH:mm</c> unless the application
/// follows the culture or the field names one; a culture's patterns in the shared tokens, a year in four digits.
/// </summary>
public sealed class WebTemporalPatternsTests
{
    [Theory]
    [InlineData("ru", "dd.MM.yyyy", "HH:mm", "HH:mm:ss")]
    [InlineData("ru-RU", "dd.MM.yyyy", "HH:mm", "HH:mm:ss")]
    [InlineData("en-US", "M/d/yyyy", "h:mm tt", "h:mm:ss tt")]
    [InlineData("en-GB", "dd/MM/yyyy", "HH:mm", "HH:mm:ss")]
    [InlineData("de-DE", "dd.MM.yyyy", "HH:mm", "HH:mm:ss")]
    [InlineData("zh-Hans", "yyyy/M/d", "HH:mm", "HH:mm:ss")]
    public void ACulturesPatternsAreItsOwnInTheSharedTokens(string culture, string date, string shortTime, string longTime)
        => Assert.Equal(new WebTemporalPatterns(date, shortTime, longTime), WebTemporalPatterns.FromCulture(CultureInfo.GetCultureInfo(culture)));

    [Fact]
    public void TheInvariantCulturesPatternsAreTheWiresOwn()
        => Assert.Equal(WebTemporalPatterns.Canonical, WebTemporalPatterns.FromCulture(CultureInfo.InvariantCulture));

    [Theory]
    [InlineData("d/M/yy", "d/M/yyyy")]
    [InlineData("d.M.y", "d.M.yyyy")]
    [InlineData("yyyyy-MM-dd", "yyyy-MM-dd")]
    [InlineData("d.MM.yyyy 'г.'", "d.MM.yyyy г.")]
    [InlineData("dd\\.MM\\.yyyy", "dd.MM.yyyy")]
    [InlineData("yyyy. MM. dd.", "yyyy. MM. dd.")]
    [InlineData("MMMMM d, yyyy", "MMMM d, yyyy")]
    [InlineData("g yyyy-MM-dd", "yyyy-MM-dd!")]
    [InlineData("dd.MM", "yyyy-MM-dd!")]
    [InlineData("d 'de' MMMM 'de' yyyy", "yyyy-MM-dd!")]
    [InlineData("yyyy-MM-dd 'unclosed", "yyyy-MM-dd!")]
    public void ADatePatternIsNormalisedOrFallsBack(string pattern, string expected)
        => Assert.Equal(expected.TrimEnd('!'), WebTemporalPatterns.Normalize(pattern, "yyyy-MM-dd", isTime: false));

    [Theory]
    [InlineData("H:mm", "H:mm")]
    [InlineData("h:mm t", "h:mm tt")]
    [InlineData("h:mm tt", "h:mm tt")]
    [InlineData("HH mm", "HH mm")]
    [InlineData("tt h:mm", "tt h:mm")]
    [InlineData("HHH:mm", "HH:mm")]
    [InlineData("HH 'h' mm", "HH:mm!")]
    [InlineData("h:mm", "HH:mm!")]
    [InlineData("HH:mm:ss.fff", "HH:mm!")]
    [InlineData("HH:mm:ss zzz", "HH:mm!")]
    [InlineData("dd HH:mm", "HH:mm!")]
    public void ATimePatternIsNormalisedOrFallsBack(string pattern, string expected)
        => Assert.Equal(expected.TrimEnd('!'), WebTemporalPatterns.Normalize(pattern, "HH:mm", isTime: true));

    [Theory]
    [InlineData("en-US")]
    [InlineData("ru-RU")]
    [InlineData("zh-Hans")]
    [InlineData("")]
    public void EveryCultureShowsTheCanonicalPatternsUnlessAsked(string culture)
    {
        CultureInfo resolved = CultureInfo.GetCultureInfo(culture);

        Assert.Equal(WebTemporalPatterns.Canonical, WebTemporalPatterns.Resolve(resolved, options: null, ownCulture: false));
        Assert.Equal(WebTemporalPatterns.Canonical, WebTemporalPatterns.Resolve(resolved, new UITemporalOptions(), ownCulture: false));
        Assert.Equal(WebTemporalPatterns.Canonical, WebTemporalPatterns.Resolve(resolved, new UITemporalOptions { HourCycle = UIHourCycle.TwentyFourHour }, ownCulture: false));
    }

    [Fact]
    public void FollowingTheCultureOrNamingItBringsBackItsPatterns()
    {
        CultureInfo american = CultureInfo.GetCultureInfo("en-US");

        Assert.Equal(WebTemporalPatterns.FromCulture(american), WebTemporalPatterns.Resolve(american, new UITemporalOptions { FollowCulture = true }, ownCulture: false));
        Assert.Equal(WebTemporalPatterns.FromCulture(american), WebTemporalPatterns.Resolve(american, new UITemporalOptions(), ownCulture: true));
        Assert.Equal(WebTemporalPatterns.FromCulture(american), WebTemporalPatterns.Resolve(american, options: null, ownCulture: true));
    }

    [Fact]
    public void ATwelveHourCycleCountsTheCanonicalClockTo12()
        => Assert.Equal(new WebTemporalPatterns("yyyy-MM-dd", "hh:mm tt", "hh:mm:ss tt"), WebTemporalPatterns.Resolve(CultureInfo.GetCultureInfo("ru-RU"), new UITemporalOptions { HourCycle = UIHourCycle.TwelveHour }, ownCulture: false));

    [Theory]
    [InlineData("en-US", "M/d/yyyy", "H:mm", "H:mm:ss")]
    [InlineData("ru-RU", "dd.MM.yyyy", "HH:mm", "HH:mm:ss")]
    [InlineData("", "yyyy-MM-dd", "HH:mm", "HH:mm:ss")]
    public void ATwentyFourHourCycleCountsEveryFollowedCulturesClockTo24(string culture, string date, string shortTime, string longTime)
        => Assert.Equal(new WebTemporalPatterns(date, shortTime, longTime), WebTemporalPatterns.Resolve(CultureInfo.GetCultureInfo(culture), new UITemporalOptions { FollowCulture = true, HourCycle = UIHourCycle.TwentyFourHour }, ownCulture: false));

    [Theory]
    [InlineData("en-US", "h:mm tt", "h:mm:ss tt")]
    [InlineData("ru-RU", "hh:mm tt", "hh:mm:ss tt")]
    public void ATwelveHourCycleCountsEveryNamedCulturesClockTo12(string culture, string shortTime, string longTime)
    {
        WebTemporalPatterns patterns = WebTemporalPatterns.Resolve(CultureInfo.GetCultureInfo(culture), new UITemporalOptions { HourCycle = UIHourCycle.TwelveHour }, ownCulture: true);

        Assert.Equal((shortTime, longTime), (patterns.ShortTime, patterns.LongTime));
    }

    [Fact]
    public void TheApplicationsPatternsWinOverTheCanonicalOnesAndTheCulturesAlike()
    {
        CultureInfo american = CultureInfo.GetCultureInfo("en-US");
        UITemporalOptions followed = new() { FollowCulture = true, DateFormat = "dd.MM.yyyy" };

        Assert.Equal(new WebTemporalPatterns("dd.MM.yyyy", "HH:mm", "HH:mm:ss"), WebTemporalPatterns.Resolve(american, new UITemporalOptions { DateFormat = "dd.MM.yyyy" }, ownCulture: false));
        Assert.Equal(new WebTemporalPatterns("dd.MM.yyyy", "h:mm tt", "h:mm:ss tt"), WebTemporalPatterns.Resolve(american, followed, ownCulture: false));
        Assert.Equal(new WebTemporalPatterns("M/d/yyyy", "HH.mm", "HH.mm.ss"), WebTemporalPatterns.Resolve(american, new UITemporalOptions { TimeFormat = "HH.mm" }, ownCulture: true));
        Assert.Equal(new WebTemporalPatterns("yyyy-MM-dd", "HH:mm:ss", "HH:mm:ss"), WebTemporalPatterns.Resolve(american, new UITemporalOptions { TimeFormat = "HH:mm:ss" }, ownCulture: false));
    }

    [Theory]
    [InlineData("HH:mm", "HH:mm:ss")]
    [InlineData("h:mm tt", "h:mm:ss tt")]
    [InlineData("HH.mm", "HH.mm.ss")]
    [InlineData("H mm", "H mm:ss")]
    [InlineData("HH:mm:ss", "HH:mm:ss")]
    public void ATimeTakesItsSecondsAfterItsMinutesByTheirSeparator(string time, string withSeconds)
        => Assert.Equal(withSeconds, WebTemporalPatterns.WithSeconds(time));

    [Fact]
    public void ATimeIsToTheSecondOnlyWhenAsked()
    {
        WebTemporalPatterns patterns = new("dd.MM.yyyy", "H:mm", "H:mm:ss");

        Assert.Equal("H:mm", patterns.Time(seconds: false));
        Assert.Equal("H:mm:ss", patterns.Time(seconds: true));
    }
}
