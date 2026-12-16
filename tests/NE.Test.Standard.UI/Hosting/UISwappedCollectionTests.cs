using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Templates;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>An object holding a list of its own, assigned whole.</summary>
internal sealed partial class UITestShelf : RecursiveObservable
{
    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Books { get; } = [];
}

/// <summary>A row holding a list of its own.</summary>
internal sealed partial class UITestShelfGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Children { get; } = [];
}

internal sealed partial class UITestSwapController : UIControllerBase
{
    [RecursiveMember]
    public partial UITestShelf Shelf { get; set; } = new();

    [RecursiveMember]
    public partial RecursiveCollection<UITestShelfGroup> Groups { get; set; } = [];
}

internal sealed class UITestSwapView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.swapped-collections";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("shelf-books")
                .BindItems($"{nameof(UITestSwapController.Shelf)}.{nameof(UITestShelf.Books)}")
                .SetTemplate(new DefaultTextTemplate(binds: true))
            )
            .AddChild(new ItemsViewComponent("groups")
                .BindItems(nameof(UITestSwapController.Groups))
                .SetTemplate(new ItemsViewComponent("group-children")
                    .BindItems(nameof(UITestShelfGroup.Children), UIBindingScope.Relative)
                    .SetTemplate(new DefaultTextTemplate(binds: true))
                )
            );
}

/// <summary>
/// A <c>Set</c> that replaces a bound list — the list itself, or the object holding it — sends it whole, and each new row's own list
/// with it; otherwise the page keeps the rows of the list that is gone.
/// </summary>
public sealed class UISwappedCollectionTests
{
    [Fact]
    public async Task AnObjectAssignedAnewSendsTheListItHolds()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestSwapController controller) = await AttachAsync(testHost);

        UITestShelf shelf = new();
        shelf.Books.Add(new TextItem { Id = "b-1", Title = "One" });

        controller.Shelf = shelf;

        ServerCollectionChangeUIUpdate[] updates = await FlushAsync(testHost, resolution);

        Assert.Equal([CollectionUpdateAction.Reset, CollectionUpdateAction.Insert], updates.Select(static update => update.Action));
        Assert.Equal("b-1", Assert.Single(updates[1].Items).Key);
    }

    [Fact]
    public async Task AListAssignedAnewSendsItsRowsOwnLists()
    {
        using UITestHost testHost = CreateHost();
        (RuntimeResolution resolution, UITestSwapController controller) = await AttachAsync(testHost);

        UITestShelfGroup group = new("g-1");
        group.Children.Add(new TextItem { Id = "c-1", Title = "Child" });

        controller.Groups = [group];

        ServerCollectionChangeUIUpdate[] updates = await FlushAsync(testHost, resolution);
        ServerCollectionChangeUIUpdate children = Assert.Single(updates, static update => update.Action == CollectionUpdateAction.Insert && update.Component.DynamicParameters.Length == 1);

        Assert.Equal("g-1", Assert.Single(children.Component.DynamicParameters));
        Assert.Equal("c-1", Assert.Single(children.Items).Key);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestSwapView, UITestSwapController>("/swapped-collections"));

    private static async Task<(RuntimeResolution Resolution, UITestSwapController Controller)> AttachAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/swapped-collections", "tab-1").ConfigureAwait(false);

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken).ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestSwapController>(resolution.Runtime!.Controller));
    }

    private static async Task<ServerCollectionChangeUIUpdate[]> FlushAsync(UITestHost testHost, RuntimeResolution resolution)
    {
        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken).ConfigureAwait(false);

        return [.. changes.Updates.OfType<ServerCollectionChangeUIUpdate>()];
    }
}
