using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Client;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A composite's row is drawn with its <c>row</c> template and its cells stand beside it, so a test row reaches both.</summary>
public sealed class UITestRowCompositeTests
{
    private const string Route = "/composite-rows";

    [Fact]
    public async Task ATableRowIsPressedThroughItsRowTemplate()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        UIClientCommandResult click = await page.Component("rows").Row("b").ClickAsync(TestContext.Current.CancellationToken);

        Assert.True(click.Succeeded);
        Assert.Equal("b", page.Controller<UITestCompositeRowsController>().Picked);
    }

    [Fact]
    public async Task ATableRowReachesTheComponentsOfItsCells()
    {
        await using UITestApp app = CreateApp();
        UITestPage page = await app.OpenAsync(Route, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("A", page.Component("rows").Row("a").Component("note").Value);
        Assert.Equal("B", page.Component("rows").Row("b").ComponentBoundTo(nameof(UITestItem.Title)).Value);
    }

    private static UITestApp CreateApp()
        => UITestApp.Create<UITestStartup>(
            services => services.AddTransient(_ => new UITestCompositeRowsController()),
            application => application.Route<UITestCompositeRowsView, UITestCompositeRowsController>(Route)
        );
}

internal sealed class UITestCompositeRowsView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.composite-rows";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new TableComponent("rows")
                .BindItems(nameof(UITestCompositeRowsController.Items))
                .AddColumn("Title", new TextInputComponent("note").BindValue(nameof(UITestItem.Title), UIBindingScope.Relative))
                .OnItemClickWithItemKey(nameof(UITestCompositeRowsController.Pick))
            );
}

internal sealed partial class UITestCompositeRowsController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> Items { get; } = [new("a", "A"), new("b", "B")];

    public string? Picked { get; private set; }

    [UICommand]
    internal void Pick(string id)
        => Picked = id;
}
