using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Assets;
using NE.Standard.UI.Web.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A language's table carries the patterns a field in the page's culture is drawn with after a switch, under the application's own
/// dates and times: the canonical ones unless it follows the culture, and never the culture's clock it turned away from.
/// </summary>
public sealed class WebWordsTemporalTests
{
    [Fact]
    public void ATablesPatternsAreTheApplicationsWhereItSetsThem()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder()
            .ConfigureTemporal(options =>
            {
                options.FollowCulture = true;
                options.HourCycle = UIHourCycle.TwentyFourHour;
            })
            .Build(services);

        JsonElement temporal = Temporal(application, "en-US");

        Assert.Equal("M/d/yyyy", temporal.GetProperty("date").GetString());
        Assert.Equal("H:mm", temporal.GetProperty("shortTime").GetString());
        Assert.Equal("H:mm:ss", temporal.GetProperty("longTime").GetString());
    }

    [Fact]
    public void ATablesPatternsAreTheCanonicalOnesWhereTheApplicationSetsNone()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder().Build(services);
        JsonElement temporal = Temporal(application, "en-US");

        Assert.Equal("yyyy-MM-dd", temporal.GetProperty("date").GetString());
        Assert.Equal("HH:mm", temporal.GetProperty("shortTime").GetString());
        Assert.Equal("HH:mm:ss", temporal.GetProperty("longTime").GetString());
    }

    [Fact]
    public void ATablesPatternsAreTheCulturesWhereTheApplicationFollowsIt()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder()
            .ConfigureTemporal(options => options.FollowCulture = true)
            .Build(services);

        Assert.Equal("h:mm tt", Temporal(application, "en-US").GetProperty("shortTime").GetString());
    }

    [Fact]
    public void ATablesTemporalBlockIsTheCulturesPackAndPatternsAsTheWireNamesThem()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder().Build(services);
        JsonElement temporal = Temporal(application, "ru-RU");
        List<string> names = [.. temporal.EnumerateObject().Select(static field => field.Name)];

        Assert.Equal(["monthNames", "monthGenitiveNames", "abbreviatedMonthNames", "dayNames", "abbreviatedDayNames", "amDesignator", "pmDesignator", "date", "shortTime", "longTime"], names);
        Assert.Equal("сентября", temporal.GetProperty("monthGenitiveNames")[8].GetString());
        Assert.Equal("yyyy-MM-dd", temporal.GetProperty("date").GetString());
    }

    [Fact]
    public void ThePagesHeadCarriesTheTablesTemporalBlockAheadOfTheBootScript()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder().Build(services);
        WebWordsAsset asset = WebWordsAsset.Build(application.Translator, "ru-RU", [], reportMissing: false, application.Temporal);

        using (JsonDocument head = JsonDocument.Parse(asset.TemporalJson))
            Assert.Equal(Temporal(application, "ru-RU").GetRawText(), head.RootElement.GetRawText());

        var html = WebShellRenderer.Render(new WebShellContext
        {
            ThemeMode = null,
            Theme = UIThemeDefaults.Default,
            TemporalJson = asset.TemporalJson,
            Assets = [StandardWebAssetDescriptors.Boot]
        });
        var block = html.IndexOf($"<script type=\"application/json\" {WebAttributes.Temporal}>{asset.TemporalJson}</script>", StringComparison.Ordinal);

        Assert.InRange(block, 0, html.IndexOf("</head>", StringComparison.Ordinal));
        Assert.True(block < html.IndexOf("/_ne/js/ui-boot.js", StringComparison.Ordinal), "the boot script reads it as it starts");
    }

    [Fact]
    public void TheHeadsTemporalBlockEscapesAnAngleBracketAPatternMayHold()
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder()
            .ConfigureTemporal(options => options.DateFormat = "yyyy<MM<dd")
            .Build(services);

        Assert.DoesNotContain("<", WebWordsAsset.Build(application.Translator, "en-US", [], reportMissing: false, application.Temporal).TemporalJson, StringComparison.Ordinal);
    }

    private static JsonElement Temporal(UIApplication application, string language)
    {
        WebWordsAsset asset = WebWordsAsset.Build(application.Translator, language, [], reportMissing: false, application.Temporal);

        using JsonDocument table = JsonDocument.Parse(asset.Bytes);

        return table.RootElement.GetProperty("temporal").Clone();
    }
}
