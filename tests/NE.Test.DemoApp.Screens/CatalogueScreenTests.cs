using System;
using System.Linq;
using System.Threading.Tasks;
using DemoApp;
using DemoApp.Controllers.Screens;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Client;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.DemoApp.Screens;

/// <summary>The catalogue keeps its shelf in the address: a filter rewrites it, and an address opens the shelf it names.</summary>
public sealed class CatalogueScreenTests
{
    [Fact]
    public async Task AChosenRoleIsWrittenIntoTheAddress()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage catalogue = await app.OpenAsync("/screens/catalogue", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent shelf = catalogue.ComponentBoundTo(nameof(CatalogueController.Offers));
        var initialCount = shelf.Rows.Count;

        _ = await catalogue.ComponentBoundTo(nameof(CatalogueController.Role)).SetValueAsync(CatalogueController.Db, TestContext.Current.CancellationToken);

        ReplaceAddressEffect written = Assert.Single(catalogue.EffectsOf<ReplaceAddressEffect>());

        Assert.Equal(CatalogueController.Db, written.Parameters["role"]);
        Assert.Equal("/screens/catalogue?role=db", catalogue.Address);
        Assert.InRange(shelf.Rows.Count, 1, initialCount - 1);
        Assert.All(shelf.Rows, static row => Assert.Equal(CatalogueController.Db, row.ItemAs<DemoOfferItem>().Role));
    }

    [Fact]
    public async Task AnAddressOpensTheShelfItNames()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();

        UITestPage empty = await app.OpenAsync("/screens/catalogue?q=edge&sort=price-asc", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("edge", empty.ComponentBoundTo(nameof(CatalogueController.Search)).Value);
        Assert.Equal(CatalogueController.Cheapest, empty.ComponentBoundTo(nameof(CatalogueController.Sort)).Value);
        Assert.Empty(empty.ComponentBoundTo(nameof(CatalogueController.Offers)).Rows);

        UITestPage standard = await app.OpenAsync("/screens/catalogue?q=Standard&sort=price-asc", cancellationToken: TestContext.Current.CancellationToken);
        UIClientComponent shelf = standard.ComponentBoundTo(nameof(CatalogueController.Offers));
        decimal[] prices = [.. shelf.Rows.Select(static row => row.ItemAs<DemoOfferItem>().Price)];

        Assert.NotEmpty(prices);
        Assert.All(shelf.Rows, static row => Assert.Contains("Standard", row.ItemAs<DemoOfferItem>().Title?.Key, StringComparison.Ordinal));
        Assert.Equal([.. prices.Order()], prices);
    }
}
