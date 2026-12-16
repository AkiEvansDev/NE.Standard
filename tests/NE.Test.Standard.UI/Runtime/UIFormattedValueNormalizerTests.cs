using System;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Runtime;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

internal sealed partial class NormalizerTargetModel : RecursiveObservable
{
    [RecursiveMember]
    public partial DateOnly? Date { get; set; }

    [RecursiveMember]
    public partial TimeOnly? Time { get; set; }

    [RecursiveMember]
    public partial DateTimeOffset? Moment { get; set; }

    [RecursiveMember]
    public partial decimal? Amount { get; set; }

    [RecursiveMember]
    public partial double? Large { get; set; }
}

/// <summary>Asserts on the typed value that lands on a model, not on the normalizer's intermediate string.</summary>
public sealed class UIFormattedValueNormalizerTests
{
    [Theory]
    [InlineData("03.04.2026", "dd.MM.yyyy", "ru-RU", 2026, 4, 3)]
    [InlineData("04/03/2026", "MM/dd/yyyy", "en-US", 2026, 4, 3)]
    [InlineData("2026-04-03", null, "ru-RU", 2026, 4, 3)]
    public void TypedDateShouldReachTheModelAsTheIntendedDay(string typed, string? format, string culture, int year, int month, int day)
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized(typed, format, culture)));
        Assert.Equal(new DateOnly(year, month, day), model.Date);
    }

    [Fact]
    public void SameTextUnderTwoFormatsShouldProduceTwoDifferentDays()
    {
        NormalizerTargetModel german = new();
        NormalizerTargetModel american = new();

        _ = german.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized("03.04.2026", "dd.MM.yyyy", "de-DE"));
        _ = american.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized("03.04.2026", "MM.dd.yyyy", "en-US"));

        Assert.Equal(new DateOnly(2026, 4, 3), german.Date);
        Assert.Equal(new DateOnly(2026, 3, 4), american.Date);
    }

    [Fact]
    public void TypedTimeShouldReachTheModel()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Time), Normalized("14:30", "HH:mm", "ru-RU")));
        Assert.Equal(new TimeOnly(14, 30), model.Time);
    }

    [Fact]
    public void TypedDateTimeShouldReachTheModel()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Moment), Normalized("03.04.2026 14:30", "dd.MM.yyyy HH:mm", "ru-RU")));
        Assert.Equal(new DateTime(2026, 4, 3, 14, 30, 0), model.Moment!.Value.DateTime);
    }

    /// <summary>A calendar pick sends the invariant canonical form, which the component's own format cannot read.</summary>
    [Theory]
    [InlineData("2026-04-03", "dd.MM.yyyy", "ru-RU")]
    [InlineData("2026-04-03T14:30:00", "dd.MM.yyyy HH:mm", "ru-RU")]
    public void CanonicalValueFromThePickerShouldReachTheModel(string canonical, string format, string culture)
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized(canonical, format, culture)));
        Assert.Equal(new DateOnly(2026, 4, 3), model.Date);
    }

    [Fact]
    public void CanonicalTimeFromThePickerShouldReachTheModel()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Time), Normalized("14:30:00", "HH:mm", "ru-RU")));
        Assert.Equal(new TimeOnly(14, 30), model.Time);
    }

    [Theory]
    [InlineData("dd.MM.yyyy HH:mm")]
    [InlineData(null)]
    public void CanonicalMomentFromThePickerShouldKeepItsOffset(string? format)
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Moment), Normalized("2026-04-03T14:30:00+03:00", format, "ru-RU")));
        Assert.Equal(new DateTimeOffset(2026, 4, 3, 14, 30, 0, TimeSpan.FromHours(3)), model.Moment);
    }

    [Fact]
    public void FormatMatchShouldStillWinOverTheCanonicalFallback()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized("03.04.2026", "MM.dd.yyyy", "en-US")));
        Assert.Equal(new DateOnly(2026, 3, 4), model.Date);
    }

    [Fact]
    public void TypedNumberShouldReachTheModelUnderItsCultureSeparators()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Amount), Normalized("1 250,75", null, "ru-RU")));
        Assert.Equal(1250.75m, model.Amount);
    }

    /// <summary>The client sends a number in its invariant canonical form; read under de-DE first, its '.' was a group separator.</summary>
    [Theory]
    [InlineData("1234.5", null, 1234.5)]
    [InlineData("-0.25", null, -0.25)]
    [InlineData("1234.5", "0.0 'ms'", 1234.5)]
    public void CanonicalNumberShouldBeReadBeforeTheCulture(string sent, string? format, double expected)
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Amount), Normalized(sent, format, "de-DE")));
        Assert.Equal((decimal)expected, model.Amount);
    }

    [Fact]
    public void PlainInvariantValueShouldBeLeftAlone()
    {
        Assert.Equal(UIFormattedValueNormalization.Untouched, UIFormattedValueNormalizer.Normalize("2026-04-03", null, null, out var normalized));
        Assert.Equal("2026-04-03", normalized);
    }

    [Fact]
    public void NonTextValueShouldBeLeftAlone()
    {
        Assert.Equal(UIFormattedValueNormalization.Untouched, UIFormattedValueNormalizer.Normalize(42, "dd.MM.yyyy", "ru-RU", out var normalized));
        Assert.Equal(42, normalized);
    }

    [Fact]
    public void TextThatDoesNotMatchTheFormatShouldBeRejected()
    {
        Assert.Equal(UIFormattedValueNormalization.Rejected, UIFormattedValueNormalizer.Normalize("31.02.2026", "dd.MM.yyyy", "ru-RU", out var normalized));
        Assert.Equal("31.02.2026", normalized);
    }

    [Fact]
    public void QuotedLiteralsInTemporalFormatsAndDoubleExponentsShouldNormalize()
    {
        NormalizerTargetModel model = new();

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Moment), Normalized("2026-04-03T14:30:00", "yyyy-MM-dd'T'HH:mm:ss", "de-DE")));
        Assert.Equal(new DateTime(2026, 4, 3, 14, 30, 0), model.Moment!.Value.DateTime);

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Date), Normalized("03 de abril de 2026", "dd 'de' MMMM 'de' yyyy", "es-ES")));
        Assert.Equal(new DateOnly(2026, 4, 3), model.Date);

        Assert.True(model.TrySetRecursiveValue(nameof(NormalizerTargetModel.Large), Normalized("1.5e30", null, "de-DE")));
        Assert.Equal(1.5e30, model.Large);
    }

    private static object? Normalized(object? value, string? format, string? culture)
    {
        Assert.Equal(UIFormattedValueNormalization.Normalized, UIFormattedValueNormalizer.Normalize(value, format, culture, out var normalized));
        return normalized;
    }
}
