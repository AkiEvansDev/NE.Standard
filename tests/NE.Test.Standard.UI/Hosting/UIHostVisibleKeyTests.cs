using System;
using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// An items view's FirstVisibleKey and LastVisibleKey are the page's to write: bound one way from the page by default, a key the page
/// writes lands on the controller's property, whose setter follows it — the way a pinned bar picks the latest pin at or above the
/// reader's place, whether that place is read at the view's top or at its foot.
/// </summary>
public sealed class UIHostVisibleKeyTests
{
    private const string Route = "/visible-keys";
    private const string FeedId = "feed";

    [Fact]
    public async Task BothKeysAreBoundOneWayFromThePageByDefault()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        CompiledUIBinding first = resolution.CompiledView.Bindings.All.Single(binding => binding.Address.Property == ItemsViewComponent.FirstVisibleKeyProperty);
        CompiledUIBinding last = resolution.CompiledView.Bindings.All.Single(binding => binding.Address.Property == ItemsViewComponent.LastVisibleKeyProperty);

        Assert.Equal(UIBindingMode.OneWayToSource, first.Mode);
        Assert.Equal(UIBindingMode.OneWayToSource, last.Mode);
    }

    [Fact]
    public void AKeyBoundBothWaysIsRefused()
    {
        _ = Assert.Throws<InvalidOperationException>(() => new ItemsViewComponent().BindFirstVisibleKey("Top", mode: UIBindingMode.TwoWay));
        _ = Assert.Throws<InvalidOperationException>(() => new ItemsViewComponent().BindLastVisibleKey("Bottom", mode: UIBindingMode.TwoWay));
    }

    [Fact]
    public async Task AKeyThePageWritesReachesTheControllerWhoseSetterFollowsIt()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIVisibleKeyController controller = Assert.IsType<UIVisibleKeyController>(resolution.Runtime!.Controller);

        ServerChangeSet changes = await WriteAsync(testHost, resolution, ItemsViewComponent.FirstVisibleKeyProperty, "m4");

        Assert.Equal("m4", controller.TopKey);
        Assert.Equal("m2", controller.Pinned);
        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());

        _ = await WriteAsync(testHost, resolution, ItemsViewComponent.FirstVisibleKeyProperty, "m1");

        Assert.Null(controller.Pinned);
    }

    [Fact]
    public async Task AFootKeyThePageWritesReachesItsOwnProperty()
    {
        using UITestHost testHost = CreateHost();
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        UIVisibleKeyController controller = Assert.IsType<UIVisibleKeyController>(resolution.Runtime!.Controller);

        ServerChangeSet changes = await WriteAsync(testHost, resolution, ItemsViewComponent.LastVisibleKeyProperty, "m5");

        Assert.Equal("m5", controller.BottomKey);
        Assert.Null(controller.TopKey);
        Assert.Empty(changes.Updates.OfType<ServerValidationUIUpdate>());
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(configureApplication: application => _ = application.Route<UIVisibleKeyView, UIVisibleKeyController>(Route));

    private static Task<ServerChangeSet> WriteAsync(UITestHost testHost, RuntimeResolution resolution, UIProperty property, string key)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(resolution.CompiledView.Graph.GetRequiredComponentId(FeedId), property),
                        Value = key
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
}

internal sealed partial class UIVisibleKeyController : UIControllerBase
{
    private static readonly PathSegment TopKeySegment = PathSegment.ForProperty(nameof(TopKey));
    private static readonly string[] Feed = ["m1", "m2", "m3", "m4", "m5"];
    private static readonly string[] Pins = ["m2", "m5"];

    /// <summary>Followed as it lands: the pin shown is the latest at or above the row at the top.</summary>
    [RecursiveMember(false)]
    public string? TopKey
    {
        get;
        set
        {
            if (SetRecursiveProperty(ref field, value, TopKeySegment))
                Pinned = Pins.LastOrDefault(pin => Array.IndexOf(Feed, pin) <= Array.IndexOf(Feed, value));
        }
    }

    [RecursiveMember]
    public partial string? BottomKey { get; set; }

    [RecursiveMember]
    public partial string? Pinned { get; set; }
}

internal sealed class UIVisibleKeyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.visible-keys";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("feed")
            .SetItems([new TextItem { Id = "m1", Title = "One" }, new TextItem { Id = "m2", Title = "Two" }])
            .BindFirstVisibleKey(nameof(UIVisibleKeyController.TopKey))
            .BindLastVisibleKey(nameof(UIVisibleKeyController.BottomKey));
}
