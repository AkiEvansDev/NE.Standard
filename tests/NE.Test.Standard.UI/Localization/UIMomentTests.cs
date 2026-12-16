using System;
using System.Collections.Generic;
using System.Text.Json;
using NE.Standard.UI.Primitives.Localization;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Localization;
using Xunit;

namespace NE.Test.Standard.UI.Localization;

/// <summary>
/// A moment as a phrase argument travels in a moment's shape — the instant in UTC and a timestamp's format — reads back strictly, and
/// where no page writes it reads in the canonical patterns in UTC.
/// </summary>
public sealed class UIMomentTests
{
    private static readonly JsonSerializerOptions WebOptions = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset Sent = new(2026, 9, 30, 13, 5, 0, TimeSpan.FromHours(3));

    [Fact]
    public void AnInstantArgumentShouldTravelAsAMomentInUtc()
    {
        UIPhrase phrase = UIPhrase.Of("home.sent", ("at", Sent));

        Assert.Equal(/*lang=json,strict*/ """{"key":"home.sent","args":{"at":{"moment":"2026-09-30T10:05:00.000Z"}}}""", JsonSerializer.Serialize(phrase, WebOptions));
    }

    [Fact]
    public void AMomentShouldTravelWithItsFormatUnlessItIsTheDayAndTheTime()
    {
        UIPhrase phrase = UIPhrase.Of("home.sent", ("at", new UIMoment(Sent, UITimestampFormat.Relative)), ("on", new UIMoment(Sent)));

        Assert.Equal(/*lang=json,strict*/ """{"key":"home.sent","args":{"at":{"moment":"2026-09-30T10:05:00.000Z","format":"relative"},"on":{"moment":"2026-09-30T10:05:00.000Z"}}}""", JsonSerializer.Serialize(phrase, WebOptions));
    }

    [Fact]
    public void ADateTimeWhoseKindNamesTheInstantShouldTravelAsAMoment()
    {
        UIPhrase phrase = UIPhrase.Of("home.sent", ("utc", new DateTime(2026, 9, 30, 10, 5, 0, DateTimeKind.Utc)), ("local", Sent.LocalDateTime));

        using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(phrase, WebOptions));
        JsonElement arguments = document.RootElement.GetProperty("args");

        Assert.Equal("2026-09-30T10:05:00.000Z", arguments.GetProperty("utc").GetProperty("moment").GetString());
        Assert.Equal("2026-09-30T10:05:00.000Z", arguments.GetProperty("local").GetProperty("moment").GetString());
    }

    [Fact]
    public void ADateTimeOfNoKindShouldBeRefusedWhereThePhraseIsWritten()
    {
        DateTime unspecified = new(2026, 9, 30, 10, 5, 0, DateTimeKind.Unspecified);

        ArgumentException refused = Assert.Throws<ArgumentException>(() => UIPhrase.Of("home.sent", ("at", unspecified)));

        Assert.Contains("'at'", refused.Message, StringComparison.Ordinal);
        Assert.Contains("DateTime.SpecifyKind", refused.Message, StringComparison.Ordinal);
        _ = Assert.Throws<ArgumentException>(() => new UIPhrase("home.sent", new Dictionary<string, object?> { ["at"] = unspecified }));
    }

    [Fact]
    public void AMomentInANestedPhraseShouldReadBackAsTheSameMoment()
    {
        UIPhrase phrase = UIPhrase.Of("home.hit", ("when", UIPhrase.Of("home.sent", ("at", new UIMoment(Sent, UITimestampFormat.Date)))));

        UIPhrase? read = JsonSerializer.Deserialize<UIPhrase>(JsonSerializer.Serialize(phrase, WebOptions), WebOptions);
        UIMoment moment = Assert.IsType<UIMoment>(((UIPhrase)read!.Arguments!["when"]!).Arguments!["at"]);

        Assert.Equal(phrase, read);
        Assert.Equal(Sent, moment.Instant);
        Assert.Equal(UITimestampFormat.Date, moment.Format);
    }

    [Theory]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":"2026-09-30T10:05:00.000Z","extra":1}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":"2026-09-30T10:05:00.000Z","format":"long"}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":"2026-09-30T10:05:00.000Z","format":3}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":"2026-09-30T13:05:00+03:00"}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":"30.09.2026 10:05"}}}""")]
    [InlineData(/*lang=json,strict*/ """{"key":"k","args":{"at":{"moment":1790762700000}}}""")]
    public void AMomentInAnyOtherShapeShouldBeRefused(string json)
        => Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<UIPhrase>(json, WebOptions));

    [Fact]
    public void AMomentWithoutAFractionShouldReadAsTheInstantItNames()
    {
        UIMoment moment = JsonSerializer.Deserialize<UIMoment>(/*lang=json,strict*/ """{"moment":"2026-09-30T10:05:00Z"}""", WebOptions);

        Assert.Equal(new DateTimeOffset(2026, 9, 30, 10, 5, 0, TimeSpan.Zero), moment.Instant);
    }

    [Fact]
    public void MomentsShouldBeEqualByInstantAndFormatWhateverTheOffset()
    {
        Assert.Equal(new UIMoment(Sent), new UIMoment(Sent.ToUniversalTime()));
        Assert.NotEqual(new UIMoment(Sent), new UIMoment(Sent, UITimestampFormat.Relative));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new UIMoment(Sent, (UITimestampFormat)9));
    }

    [Fact]
    public void WhereNoPageWritesItAMomentShouldReadInTheCanonicalPatternsInUtc()
    {
        Assert.Equal("Sent 2026-09-30 10:05 UTC", UIWords.Format("Sent {at}", new Dictionary<string, object?> { ["at"] = Sent }));
        Assert.Equal("2026-09-30", new UIMoment(Sent, UITimestampFormat.Date).ToString());
        Assert.Equal("10:05 UTC", new UIMoment(Sent, UITimestampFormat.Time).ToString());
        Assert.Equal("2026-09-30 10:05 UTC", new UIMoment(Sent, UITimestampFormat.Relative).ToString());
        Assert.Equal("2026-09-30", new UIMoment(Sent, UITimestampFormat.RelativeDate).ToString());
    }

    [Fact]
    public void ARelativeDayShouldTravelByItsNameAndReadBack()
    {
        UIMoment day = new(Sent, UITimestampFormat.RelativeDate);
        var json = JsonSerializer.Serialize(day, WebOptions);

        Assert.Equal(/*lang=json,strict*/ """{"moment":"2026-09-30T10:05:00.000Z","format":"relative-date"}""", json);
        Assert.Equal(day, JsonSerializer.Deserialize<UIMoment>(json, WebOptions));
    }
}
