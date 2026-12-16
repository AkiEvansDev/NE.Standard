using System.Threading.Tasks;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A value as the test page shows it: a number as the page's script writes it, and one JSON has no literal for as nothing.</summary>
public sealed class UITestPageWordsTests
{
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public async Task ANumberJsonHasNoLiteralForShowsAsTheNullItTravelsAs(double value)
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Null(page.Words(value));
        Assert.Null(page.Words((float)value));
    }

    [Fact]
    public async Task ADecimalShowsAsThePageReadsItsDigits()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-lifecycle", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("1522867936.046437", page.Words(1522867936.0464371247640621m));
        Assert.Equal("1.5", page.Words(1.500m));
    }
}
