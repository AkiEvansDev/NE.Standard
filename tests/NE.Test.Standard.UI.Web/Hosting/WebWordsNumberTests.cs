using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Application;
using NE.Standard.UI.Server.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// A language's table carries the number pack a field or a grid in the page's culture is drawn with after a switch, in the shape
/// its culture attribute carries, so a switch draws a number again without a render.
/// </summary>
public sealed class WebWordsNumberTests
{
    [Fact]
    public void ATableCarriesItsLanguagesNumberPack()
    {
        JsonElement number = Number("de-DE");

        Assert.Equal(",", number.GetProperty("decimalSeparator").GetString());
        Assert.Equal(".", number.GetProperty("groupSeparator").GetString());
        Assert.Equal("€", number.GetProperty("currencySymbol").GetString());
    }

    [Fact]
    public void AnUnknownLanguagesTableCarriesTheInvariantPack()
        => Assert.Equal(".", Number("qq-unknown").GetProperty("decimalSeparator").GetString());

    private static JsonElement Number(string language)
    {
        using ServiceProvider services = new ServiceCollection().BuildServiceProvider();
        UIApplication application = new UIApplicationBuilder().Build(services);
        WebWordsAsset asset = WebWordsAsset.Build(application.Translator, language, [], reportMissing: false, application.Temporal);

        using JsonDocument table = JsonDocument.Parse(asset.Bytes);

        return table.RootElement.GetProperty("number").Clone();
    }
}
