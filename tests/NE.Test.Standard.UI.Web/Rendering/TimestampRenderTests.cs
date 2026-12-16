using System;
using System.Globalization;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Abstractions.Theming;
using Xunit;

namespace NE.Test.Standard.UI.Web.Rendering;

/// <summary>
/// A timestamp is a <c>&lt;time&gt;</c> naming its instant in UTC, whatever offset it was given, with a first paint in UTC that says
/// so where it shows a clock; the page writes it again in the reader's zone.
/// </summary>
public sealed class TimestampRenderTests
{
    [Fact]
    public async Task ATimestampNamesItsInstantInUtcAndHowThePageWritesIt()
    {
        var html = await RenderedView.RenderAsync<TimestampsView>();
        var relative = RenderedView.FirstTag(RenderedView.From(html, "ui-timestamp"));

        Assert.StartsWith("<time ", relative, StringComparison.Ordinal);
        Assert.Contains("datetime=\"2026-09-30T10:05:00.000Z\"", relative, StringComparison.Ordinal);
        Assert.Contains("data-ui-timestamp-format=\"relative\"", relative, StringComparison.Ordinal);
        Assert.Contains("UTC</span>", RenderedView.From(html, "ui-timestamp"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATimestampWithNoFormatIsTheDayAndTheTime()
    {
        var html = await RenderedView.RenderAsync<PlainTimestampView>();

        Assert.Contains("data-ui-timestamp-format=\"date-time\"", RenderedView.FirstTag(RenderedView.From(html, "ui-timestamp")), StringComparison.Ordinal);
    }

    [Fact]
    public void TheFirstPaintIsTheInstantInUtcInTheCanonicalPatterns()
    {
        DateTimeOffset instant = new(2026, 9, 30, 13, 5, 0, TimeSpan.FromHours(3));
        CultureInfo russian = CultureInfo.GetCultureInfo("ru-RU");

        Assert.Equal("2026-09-30", WebMoments.FirstPaint(instant, UITimestampFormat.Date, russian, options: null));
        Assert.Equal("10:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.Time, russian, options: null));
        Assert.Equal("2026-09-30 10:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, russian, options: null));
        Assert.Equal("2026-09-30 10:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.Relative, russian, new UITemporalOptions()));
        Assert.Equal("2026-09-30", WebMoments.FirstPaint(instant, UITimestampFormat.RelativeDate, russian, options: null));
    }

    [Fact]
    public void TheFirstPaintFollowsTheApplicationsHourCyclePatternsAndCulture()
    {
        DateTimeOffset instant = new(2026, 9, 30, 14, 5, 0, TimeSpan.Zero);
        CultureInfo american = CultureInfo.GetCultureInfo("en-US");

        Assert.Equal("2026-09-30 14:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, options: null));
        Assert.Equal("2026-09-30 02:05 PM UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, new UITemporalOptions { HourCycle = UIHourCycle.TwelveHour }));
        Assert.Equal("9/30/2026 2:05 PM UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, new UITemporalOptions { FollowCulture = true }));
        Assert.Equal("9/30/2026 14:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, new UITemporalOptions { FollowCulture = true, HourCycle = UIHourCycle.TwentyFourHour }));
        Assert.Equal("30.09.2026 14:05 UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, new UITemporalOptions { DateFormat = "dd.MM.yyyy", TimeFormat = "HH:mm" }));
    }

    [Fact]
    public void TheFirstPaintIsTheWordsTablesPatternsSoThePageKeepsItsForm()
    {
        DateTimeOffset instant = new(2026, 9, 30, 14, 5, 0, TimeSpan.Zero);
        CultureInfo american = CultureInfo.GetCultureInfo("en-US");
        UITemporalOptions options = new() { FollowCulture = true, HourCycle = UIHourCycle.TwentyFourHour };
        WebTemporalPatterns patterns = WebTemporalPatterns.Resolve(american, options, ownCulture: false);
        WebTemporalCulturePack names = WebTemporalCulturePack.FromCulture(american);

        Assert.Equal($"{WebTemporalFormat.Format(instant.UtcDateTime, patterns.DateTime(seconds: false), names)} UTC", WebMoments.FirstPaint(instant, UITimestampFormat.DateTime, american, options));
        Assert.Equal($"{WebTemporalFormat.Format(instant.UtcDateTime, patterns.ShortTime, names)} UTC", WebMoments.FirstPaint(instant, UITimestampFormat.Time, american, options));
        Assert.Equal(WebTemporalFormat.Format(instant.UtcDateTime, patterns.Date, names), WebMoments.FirstPaint(instant, UITimestampFormat.Date, american, options));
    }

    [Theory]
    [InlineData(UITimestampFormat.DateTime, "date-time")]
    [InlineData(UITimestampFormat.Date, "date")]
    [InlineData(UITimestampFormat.Time, "time")]
    [InlineData(UITimestampFormat.Relative, "relative")]
    [InlineData(UITimestampFormat.RelativeDate, "relative-date")]
    public void AFormatIsNamedAsThePageReadsIt(UITimestampFormat format, string name)
        => Assert.Equal(name, UIMomentJsonConverter.FormatName(format));

    internal sealed class TimestampsView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.timestamps";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TimestampComponent("relative")
                    .SetValue(new DateTimeOffset(2026, 9, 30, 13, 5, 0, TimeSpan.FromHours(3)))
                    .SetFormat(UITimestampFormat.Relative)
                    .SetTextType(UITextAppearance.Caption)
                );
    }

    internal sealed class PlainTimestampView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.timestamp-plain";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TimestampComponent("plain").SetValue(DateTimeOffset.UnixEpoch));
    }
}
