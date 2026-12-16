using System.Collections.Generic;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A row holding a list of its own, whose rows carry a button reading their own key.</summary>
internal sealed partial class UITestNestedKeyGroup(string id) : RecursiveObservable, IBindableItem
{
    public string Id { get; init; } = id;

    [RecursiveMember(false)]
    public RecursiveCollection<TextItem> Children { get; } = [new TextItem { Id = "child-1", Title = "One" }, new TextItem { Id = "child-2", Title = "Two" }];
}

internal sealed partial class UITestNestedKeyController : UIControllerBase
{
    [RecursiveMember(false)]
    public RecursiveCollection<UITestNestedKeyGroup> Groups { get; } = [new UITestNestedKeyGroup("group-1")];

    public List<string> Picked { get; } = [];

    [UICommand]
    internal void Pick(string id)
        => Picked.Add(id);
}

internal sealed class UITestNestedKeyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested-key";

    protected override IVisualComponent CreateContent()
        => new ContainerComponent()
            .AddChild(new ItemsViewComponent("nested-key-groups")
                .BindItems(nameof(UITestNestedKeyController.Groups))
                .SetTemplate(new ItemsViewComponent("nested-key-children")
                    .BindItems(nameof(UITestNestedKeyGroup.Children), UIBindingScope.Relative)
                    .SetTemplate(new ButtonComponent("nested-key-pick").OnClick(nameof(UITestNestedKeyController.Pick), UIAction.ArgCurrentItemKey("id")))
                )
            );
}

public sealed class UIHostCommandArgumentTests
{
    /// <summary>
    /// A nested row named by its place is refused: the gates read the row at that place, while the innermost key the argument found
    /// would be the outer row's.
    /// </summary>
    [Fact]
    public async Task CommandShouldRefuseANestedRowNamedByItsPlace()
    {
        using UITestHost testHost = UITestHostFactory.Create(configureApplication: static application => _ = application.Route<UITestNestedKeyView, UITestNestedKeyController>("/nested-key"));

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/nested-key", "tab-1");
        UITestNestedKeyController controller = Assert.IsType<UITestNestedKeyController>(resolution.Runtime!.Controller);
        CompiledUIEvent pick = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UITestNestedKeyController.Pick));

        UICommandExecutionResult refused = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = pick.Id, DynamicParameters = ["group-1", 0] }, TestContext.Current.CancellationToken);

        Assert.False(refused.Command.Success);
        Assert.Empty(controller.Picked);

        UICommandExecutionResult taken = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = pick.Id, DynamicParameters = ["group-1", "child-2"] }, TestContext.Current.CancellationToken);

        Assert.True(taken.Command.Success);
        Assert.Equal(["child-2"], controller.Picked);
    }

    [Fact]
    public async Task CommandShouldResolveCurrentItemArgumentByKey()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        controller.Items.Add(new UITestItem
        {
            Id = "item-2",
            Title = "Second"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["item-2"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("Second", controller.Title);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "Second");
    }

    [Fact]
    public async Task CommandShouldResolveEventKeysByTheirPlaceInTheChain()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromEventKeys)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["point-7", "cpu"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("point-7+cpu", controller.Title);
    }

    [Fact]
    public async Task CommandShouldLeaveAnEventKeyEmptyWhereTheEventNamedFewer()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromEventKeys)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["point-7"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("point-7+", controller.Title);
    }

    /// <summary>
    /// A current item named by its place is refused, as a current-item key is: an index would reach the row by its place, past every
    /// gate read by key.
    /// </summary>
    [Fact]
    public async Task CommandShouldRefuseACurrentItemArgumentNamedByItsPlace()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        controller.Items.Add(new UITestItem
        {
            Id = "item-2",
            Title = "Second"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = [1]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Refused);
        Assert.False(result.Command.Success);
        Assert.NotEqual("Second", controller.Title);
        Assert.Equal("BuildCommandArguments", controller.LastRuntimeExceptionOperation);
    }

    [Fact]
    public async Task CommandShouldHandleMissingCurrentItemArgument()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["missing"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Handled runtime error.", result.Command.Error);
        Assert.True(controller.RuntimeExceptionHandled);
        Assert.True(result.Refused);
        Assert.Equal("EnsureEventTarget", controller.LastRuntimeExceptionOperation);
        Assert.Equal("RuntimeError", controller.Title);
        UITestHostFactory.AssertContainsValueUpdate(testHost.Updates.SentTo(resolution.Handle.Instance.Id), "RuntimeError");
    }

    [Fact]
    public async Task CommandShouldHandleInvalidCurrentItemArgumentType()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromCurrentItem)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = [new object()]
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Equal("Handled runtime error.", result.Command.Error);
        Assert.True(controller.RuntimeExceptionHandled);
        Assert.Equal("BuildCommandArguments", controller.LastRuntimeExceptionOperation);
    }

    [Fact]
    public async Task CommandShouldResolveCurrentItemKeyArgument()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-items-by-key", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SelectItemByKey)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["item-1"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("item-1", controller.SelectedItemKey);
    }

    /// <summary>A key naming no row in the bound collection refuses the command rather than run it on nothing.</summary>
    [Fact]
    public async Task CommandShouldRefuseACurrentItemKeyArgumentTheCollectionDoesNotHold()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-items-by-key", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SelectItemByKey)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["missing"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Null(controller.SelectedItemKey);
    }

    [Fact]
    public async Task CommandShouldConvertABoundOrdinalIntoItsDefinedEnumMember()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        controller.PriorityOrdinal = (int)UITestPriority.Medium;

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UITestController.SetPriority));

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest { EventId = compiledEvent.Id },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal(UITestPriority.Medium, controller.LastPriority);
    }

    /// <summary>An ordinal outside the enum's members is refused by <c>UICommandInvoker</c> rather than smuggled through.</summary>
    [Fact]
    public async Task CommandShouldRefuseAnUndefinedEnumOrdinal()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime", "tab-1");
        UITestController controller = Assert.IsType<UITestController>(resolution.Runtime!.Controller);

        controller.PriorityOrdinal = 99;

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UITestController.SetPriority));

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest { EventId = compiledEvent.Id },
            TestContext.Current.CancellationToken
        );

        Assert.False(result.Command.Success);
        Assert.Null(controller.LastPriority);
    }

    /// <summary>A click site in two item scopes carries both keys in its address, outermost first.</summary>
    [Fact]
    public async Task NestedStaticItemsShouldAddressBothScopes()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-nested-static-items", "tab-1");

        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem
        {
            Id = "item-1",
            Title = "First"
        });

        controller.Items.Add(new UITestItem
        {
            Id = "item-2",
            Title = "Second"
        });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UIComponentNode entryNode = Assert.Single(
            resolution.CompiledView.Graph.All,
            node => node.AuthoringId == "inner-entry"
        );

        Assert.Equal(2, entryNode.ContextParameterCount);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(
            resolution.CompiledView,
            nameof(UIHostRuntimeScenarioController.SetTitleFromNestedEntry)
        );

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = compiledEvent.Id,
                DynamicParameters = ["item-2", "entry-1"]
            },
            TestContext.Current.CancellationToken
        );

        Assert.True(result.Command.Success);
        Assert.Equal("Second/entry-1", controller.Title);
    }

    /// <summary>Three items views deep, a click carries all three keys, and each argument reads its own scope.</summary>
    [Fact]
    public async Task ThreeLevelsOfItemsAddressEveryScope()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-deep-items", "tab-1");
        UIHostRuntimeScenarioController controller = UITestHostFactory.GetScenarioController(resolution);

        controller.Items.Add(new UITestItem { Id = "item-1", Title = "First" });
        controller.Items.Add(new UITestItem { Id = "item-2", Title = "Second" });

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        UIComponentNode entryNode = Assert.Single(resolution.CompiledView.Graph.All, node => node.AuthoringId == "deep-entry");

        Assert.Equal(3, entryNode.ContextParameterCount);

        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.SetTitleFromDeepEntry));
        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id, DynamicParameters = ["item-2", "m-2", "e-1"] }, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success, result.Command.Error);
        Assert.Equal("item-2/Two/e-1", controller.Title);
    }
}
