using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Interaction;
using NE.Standard.UI.Abstractions.Items;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compilation;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Items;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.BuiltIns.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Components.Foundation.Items;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>Pins runtime gates, submenu variant updates, bound windowed queries, and scoped row push/write addressing.</summary>
public sealed class UIRuntimeGateAndWindowRegressionTests
{
    private const string GateRoute = "/gate-and-window-regression";
    private const string TabsOnlyRoute = "/tabs-only-gate-regression";

    private static readonly object?[] MixedEmptyChoice = ["a", ""];
    private static readonly string[] SingleEmptyChoice = [""];
    private static readonly string[] ValidChoices = ["a", "b"];
    private static readonly string[] OversizedChoice = ["a", "b", "a", "b", "a"];

    [Fact]
    public async Task MultiSelectGateRefusesEmptyStringsInsideListPayloads()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);
        UIComponentId multiId = resolution.CompiledView.Graph.GetRequiredComponentId("tags");

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(multiId, IInputComponent.ValueProperty), MixedEmptyChoice);
        Assert.Equal(["a"], controller.Tags);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(multiId, IInputComponent.ValueProperty), SingleEmptyChoice);
        Assert.Equal(["a"], controller.Tags);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(multiId, IInputComponent.ValueProperty), ValidChoices);
        Assert.Equal(["a", "b"], controller.Tags);
    }

    [Fact]
    public async Task FlatAndNestedMenuGatesRefuseNonActionableOrClosedEntriesAndDeliverSubmenuUpdates()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);

        UIComponentId flatMenuId = resolution.CompiledView.Graph.GetRequiredComponentId("flat-menu");
        UIComponentId flatTemplate = resolution.CompiledView.Graph.GetRequiredSlot(flatMenuId, UIComponentSlotKind.Template).RootComponentId;

        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, "flat-disabled")).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, "flat-header")).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, "flat-sep")).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, "flat-open")).Command.Success);
        Assert.Equal(["flat-open"], controller.PickedMenuIds);

        UIComponentId nestedMenuId = resolution.CompiledView.Graph.GetRequiredComponentId("nested-menu");
        UIComponentId submenuSlot = resolution.CompiledView.Graph.GetRequiredSlot(nestedMenuId, UIComponentSlotKind.TemplateVariant, MenuComponent.SubmenuTemplateKey).RootComponentId;
        UIComponentId subEntryTemplate = resolution.CompiledView.Graph.GetRequiredSlot(submenuSlot, UIComponentSlotKind.Template).RootComponentId;

        Assert.True((await ClickEventAsync(testHost, resolution, subEntryTemplate, "disabled-parent", "disabled-child")).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, subEntryTemplate, "plain-leaf", "ghost-child")).Refused);

        controller.OpenGroup.Items.Add(new UITestCustomKindMenuItem { Id = "added-sub", Title = "Added" });
        ServerChangeSet submenuChanges = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerCollectionChangeUIUpdate insert = Assert.Single(
            submenuChanges.Updates.OfType<ServerCollectionChangeUIUpdate>(),
            update => update.Action == CollectionUpdateAction.Insert && update.Component.DynamicParameters is ["open-parent"]
        );
        Assert.Equal("added-sub", Assert.Single(insert.Items).Key);
    }

    [Fact]
    public async Task TabsSelectedKeyGateRefusesUndeclaredAndDisabledTabsWhenNoOtherGatesExist()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UITestTabsOnlyController()),
            configureApplication: static application => _ = application.Route<UITestTabsOnlyView, UITestTabsOnlyController>(TabsOnlyRoute)
        );
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, TabsOnlyRoute, "tab-1");
        UITestTabsOnlyController controller = Assert.IsType<UITestTabsOnlyController>(resolution.Runtime!.Controller);
        UIComponentId tabsId = resolution.CompiledView.Graph.GetRequiredComponentId("tabs");

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(tabsId, ISelectedKeyComponent.SelectedKeyProperty), "undeclared");
        Assert.Equal("one", controller.Tab);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(tabsId, ISelectedKeyComponent.SelectedKeyProperty), 42L);
        Assert.Equal("one", controller.Tab);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(tabsId, ISelectedKeyComponent.SelectedKeyProperty), "two");
        Assert.Equal("one", controller.Tab);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(tabsId, ISelectedKeyComponent.SelectedKeyProperty), "three");
        Assert.Equal("three", controller.Tab);
    }

    [Fact]
    public async Task CompositeRowVariantGateRefusesWriteThroughUnwornEditorVariant()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);

        UIComponentId defaultEditorId = resolution.CompiledView.Graph.GetRequiredComponentId("default-editor");
        UIComponentId numberEditorId = resolution.CompiledView.Graph.GetRequiredComponentId("number-editor");

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(defaultEditorId, IInputComponent.ValueProperty, ["port"]), "4");
        Assert.Equal(20m, controller.Settings[1].EditValue);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(numberEditorId, IInputComponent.ValueProperty, ["port"]), 24m);
        Assert.Equal(24m, controller.Settings[1].EditValue);
    }

    [Fact]
    public async Task WindowedHostWithBoundItemsViewReloadsWhenBoundViewOrItsRuleSourceChanges()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);
        UIComponentId windowedId = resolution.CompiledView.Graph.GetRequiredComponentId("windowed");
        UIComponentId secondFilterId = resolution.CompiledView.Graph.GetRequiredComponentId("second-filter");

        _ = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = windowedId,
                Anchor = UIItemAnchor.Start,
                Count = 4,
                Mode = UIItemWindowMode.Replace
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal("Message 1", Assert.Single(controller.Messages.LastRequest!.Query!.Filters).Value);
        var requestsBeforeSwitch = controller.Messages.Requests;

        controller.ActiveView = new UIItemsView(
            filters:
            [
                new UIItemsFilter(
                    new UIPropertyReference("second-filter", IInputComponent.ValueProperty),
                    nameof(UITestMessageItem.Title),
                    UIComparisonOperator.Like
                )
            ]
        );

        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.True(controller.Messages.Requests > requestsBeforeSwitch);
        Assert.Equal("Message 2", Assert.Single(controller.Messages.LastRequest!.Query!.Filters).Value);

        var requestsBeforeSecondInput = controller.Messages.Requests;
        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(secondFilterId, IInputComponent.ValueProperty), "Message 4");

        Assert.True(controller.Messages.Requests > requestsBeforeSecondInput);
        Assert.Equal("Message 4", Assert.Single(controller.Messages.LastRequest!.Query!.Filters).Value);
    }

    [Fact]
    public async Task ScopedRootContextPushAndNestedRootItemsWriteAddressTheRightTargets()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);
        UIComponentId rootNoteId = resolution.CompiledView.Graph.GetRequiredComponentId("root-note");
        UIComponentId nestedTagInputId = resolution.CompiledView.Graph.GetRequiredComponentId("nested-tag-input");

        ServerChangeSet initialChanges = await resolution.Runtime!.BuildInitialChangeSetAsync(
            [.. resolution.CompiledView.Bindings.All.Select(static binding => binding.Id)],
            TestContext.Current.CancellationToken
        );
        Assert.NotEmpty(initialChanges.Updates);

        controller.Shared.Title = "Broadcast note";
        ServerChangeSet pushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate noteUpdate = Assert.Single(
            pushed.Updates.OfType<ServerValueUIUpdate>(),
            update => update.Address.Component.Id == rootNoteId
        );
        Assert.Equal("Broadcast note", noteUpdate.Value);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(nestedTagInputId, IInputComponent.ValueProperty, ["r1", "t2"]), "Renamed tag");
        Assert.Equal("Renamed tag", controller.GlobalTags[1].Title);
        Assert.Equal("Tag 1", controller.GlobalTags[0].Title);
    }

    [Fact]
    public async Task HostMaxWindowSizeCapsInitialLoadExtendAndReassignedSource()
    {
        using UITestHost testHost = UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UITestCappedWindowController()),
            configureApplication: static application => _ = application.Route<UITestCappedWindowView, UITestCappedWindowController>("/capped-window")
        );

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/capped-window", "tab-cap");
        UITestCappedWindowController controller = Assert.IsType<UITestCappedWindowController>(resolution.Runtime!.Controller);
        UIComponentId feedId = resolution.CompiledView.Graph.GetRequiredComponentId("feed");

        // OnInitializeAsync requested 10 items, immediately clamped to the view's MaxWindowSize of 6.
        Assert.Equal(["m1", "m2", "m3", "m4", "m5", "m6"], controller.Messages.Items.Select(static item => item.Id));

        _ = await testHost.Host.RequestItemWindowAsync(
            resolution.Handle,
            new UIItemWindowClientRequest
            {
                ComponentId = feedId,
                Anchor = UIItemAnchor.After("m6"),
                Count = 4,
                Mode = UIItemWindowMode.Extend
            },
            TestContext.Current.CancellationToken
        );
        Assert.Equal(["m5", "m6", "m7", "m8", "m9", "m10"], controller.Messages.Items.Select(static item => item.Id));

        // Swapping the bound source instance transfers the host's MaxWindowSize cap to the new source.
        UITestMessageItemSource replacement = new();
        await replacement.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 10), TestContext.Current.CancellationToken);
        Assert.Equal(10, replacement.Items.Count);

        controller.Messages = replacement;
        _ = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        Assert.Equal(["m1", "m2", "m3", "m4", "m5", "m6"], replacement.Items.Select(static item => item.Id));
    }

    [Fact]
    public void WindowedHostInsideItemTemplateIsRejectedAtCompileTime()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => UIViewCompiler.Compile(new UITestNestedWindowedHostView(), typeof(UITestGateRegressionController))
        );

        Assert.Contains("inside an item template", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RequestItemWindowRefusesRowParametersAndOversizedDynamicParameters()
    {
        using UITestHost testHost = CreateGateHost(static security => security.MaxClientValueElements = 4);
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);
        UIComponentId windowedId = resolution.CompiledView.Graph.GetRequiredComponentId("windowed");

        _ = await resolution.Runtime!.RequestItemWindowAsync(
            new UIItemWindowClientRequest
            {
                ComponentId = windowedId,
                DynamicParameters = ["r1"],
                Anchor = UIItemAnchor.Start,
                Count = 4
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, controller.Messages.Requests);
        _ = Assert.IsType<ShowNotificationEffect>(Assert.Single(Assert.Single(testHost.Updates.CommandResults).Result.Command.Effects));

        _ = await resolution.Runtime.RequestItemWindowAsync(
            new UIItemWindowClientRequest
            {
                ComponentId = windowedId,
                DynamicParameters = new object?[6],
                Anchor = UIItemAnchor.Start,
                Count = 4
            },
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, controller.Messages.Requests);
        Assert.Equal(2, testHost.Updates.CommandResults.Count);
    }

    [Fact]
    public async Task NonStringRowParametersAreRefusedAcrossEventsAndWrites()
    {
        using UITestHost testHost = CreateGateHost();
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);

        UIComponentId flatMenuId = resolution.CompiledView.Graph.GetRequiredComponentId("flat-menu");
        UIComponentId flatTemplate = resolution.CompiledView.Graph.GetRequiredSlot(flatMenuId, UIComponentSlotKind.Template).RootComponentId;

        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, 0)).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, 1)).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, -1)).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, flatTemplate, "")).Refused);
        Assert.Empty(controller.PickedMenuIds);

        UIComponentId rowPingId = resolution.CompiledView.Graph.GetRequiredComponentId("row-ping");
        Assert.True((await ClickEventAsync(testHost, resolution, rowPingId, 0L)).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, rowPingId, true)).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, rowPingId, "")).Refused);
        Assert.True((await ClickEventAsync(testHost, resolution, rowPingId, -1)).Refused);
        Assert.Equal(0, controller.RowPings);

        UIComponentId defaultEditorId = resolution.CompiledView.Graph.GetRequiredComponentId("default-editor");
        UIComponentId nestedTagInputId = resolution.CompiledView.Graph.GetRequiredComponentId("nested-tag-input");

        ServerChangeSet indexedWrite = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(defaultEditorId, IInputComponent.ValueProperty, [0]), "forged-host");
        _ = Assert.Single(indexedWrite.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal("localhost", controller.Settings[0].EditValue);

        ServerChangeSet negativeWrite = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(defaultEditorId, IInputComponent.ValueProperty, [-1]), "forged-host");
        Assert.Empty(negativeWrite.Updates);

        ServerChangeSet emptyKeyWrite = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(defaultEditorId, IInputComponent.ValueProperty, [""]), "forged-host");
        Assert.Empty(emptyKeyWrite.Updates);

        ServerChangeSet nullKeyWrite = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(defaultEditorId, IInputComponent.ValueProperty, [null]), "forged-host");
        Assert.Empty(nullKeyWrite.Updates);

        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(nestedTagInputId, IInputComponent.ValueProperty, [0, "t2"]), "forged-tag");
        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(nestedTagInputId, IInputComponent.ValueProperty, ["r1", 1]), "forged-tag");
        _ = await WritePropertyAsync(testHost, resolution, new UIPropertyAddress(nestedTagInputId, IInputComponent.ValueProperty, ["forged-outer", "t2"]), "forged-tag");
        Assert.Equal("Tag 2", controller.GlobalTags[1].Title);
    }

    [Fact]
    public async Task InProcessChangeSetEnforcesElementAndDepthLimits()
    {
        using UITestHost testHost = CreateGateHost(static security =>
        {
            security.MaxClientValueElements = 4;
            security.MaxClientValueDepth = 2;
        });
        (RuntimeResolution resolution, UITestGateRegressionController controller) = await AttachGateAsync(testHost);
        UIComponentId secondFilterId = resolution.CompiledView.Graph.GetRequiredComponentId("second-filter");
        UIComponentId nestedTagInputId = resolution.CompiledView.Graph.GetRequiredComponentId("nested-tag-input");
        UIComponentId multiId = resolution.CompiledView.Graph.GetRequiredComponentId("tags");

        ClientUIUpdate[] oversizedBatch =
        [
            .. Enumerable.Range(0, 5).Select(_ => (ClientUIUpdate)new ClientValueUIUpdate
            {
                Address = new UIPropertyAddress(secondFilterId, IInputComponent.ValueProperty),
                Value = "Blocked"
            })
        ];

        _ = await resolution.Runtime!.ProcessChangeSetFromUIAsync(
            resolution.Handle,
            new ClientChangeSet { Updates = oversizedBatch },
            TestContext.Current.CancellationToken
        );
        Assert.Equal("Message 2", controller.SecondFilter);

        object?[] oversizedParameters = ["r1", "t2", "extra-1", "extra-2", "extra-3"];
        _ = await resolution.Runtime.ProcessChangeSetFromUIAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(nestedTagInputId, IInputComponent.ValueProperty, oversizedParameters),
                        Value = "Blocked"
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        Assert.Equal("Tag 2", controller.GlobalTags[1].Title);

        Dictionary<string, object?> deepPayload = new()
        {
            ["a"] = new Dictionary<string, object?>
            {
                ["b"] = new Dictionary<string, object?> { ["c"] = "too-deep" }
            }
        };
        ServerChangeSet deepAnswer = await resolution.Runtime.ProcessChangeSetFromUIAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(secondFilterId, IInputComponent.ValueProperty),
                        Value = deepPayload
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        _ = Assert.Single(deepAnswer.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Equal("Message 2", controller.SecondFilter);

        ServerChangeSet multiAnswer = await resolution.Runtime.ProcessChangeSetFromUIAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = new UIPropertyAddress(multiId, IInputComponent.ValueProperty),
                        Value = OversizedChoice
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );
        _ = Assert.Single(multiAnswer.Updates.OfType<ServerValidationUIUpdate>());
        Assert.Equal(["a"], controller.Tags);
    }

    private static UITestHost CreateGateHost(Action<UISecurityOptions>? configureSecurity = null)
        => UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient(static _ => new UITestGateRegressionController()),
            configureApplication: application =>
            {
                if (configureSecurity is not null)
                    _ = application.ConfigureSecurity(configureSecurity);

                _ = application.Route<UITestGateRegressionView, UITestGateRegressionController>(GateRoute);
            }
        );

    private static async Task<(RuntimeResolution Resolution, UITestGateRegressionController Controller)> AttachGateAsync(UITestHost testHost)
    {
        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, GateRoute, "tab-1").ConfigureAwait(false);

        return (resolution, Assert.IsType<UITestGateRegressionController>(resolution.Runtime!.Controller));
    }

    private static Task<ServerChangeSet> WritePropertyAsync(UITestHost testHost, RuntimeResolution resolution, UIPropertyAddress address, object? value)
        => testHost.Host.ProcessChangeSetAsync(
            resolution.Handle,
            new ClientChangeSet
            {
                Updates =
                [
                    new ClientValueUIUpdate
                    {
                        Address = address,
                        Value = value
                    }
                ]
            },
            TestContext.Current.CancellationToken
        );

    private static Task<UICommandExecutionResult> ClickEventAsync(UITestHost testHost, RuntimeResolution resolution, UIComponentId componentId, params object?[] dynamicParameters)
    {
        CompiledUIEvent click = resolution.CompiledView.Events.All.Single(candidate => candidate.Address.ComponentId == componentId);

        return testHost.Host.ProcessEventAsync(
            resolution.Handle,
            new UICommandRequest
            {
                EventId = click.Id,
                DynamicParameters = dynamicParameters
            },
            TestContext.Current.CancellationToken
        );
    }
}

internal sealed partial class UITestCustomKindMenuItem : MenuItem
{
    [RecursiveMember]
    public partial string CustomKind { get; set; } = "plain";
}

internal sealed partial class UITestGateRegressionController : UIControllerBase
{
    public UITestGateRegressionController()
    {
        FlatEntries =
        [
            new MenuItem { Id = "flat-open", Title = "Open" },
            new MenuItem { Id = "flat-disabled", Title = "Disabled", Enabled = false },
            new MenuItem { Id = "flat-header", Title = "Section", Kind = UIMenuItemKind.Header },
            new MenuItem { Id = "flat-sep", Kind = UIMenuItemKind.Separator }
        ];

        UITestCustomKindMenuItem disabledParent = new() { Id = "disabled-parent", Title = "Locked", Enabled = false };
        disabledParent.Items.Add(new UITestCustomKindMenuItem { Id = "disabled-child", Title = "Locked child" });

        OpenGroup = new UITestCustomKindMenuItem { Id = "open-parent", Title = "Open group" };
        OpenGroup.Items.Add(new UITestCustomKindMenuItem { Id = "open-child", Title = "Initial child" });

        NestedEntries =
        [
            disabledParent,
            OpenGroup,
            new UITestCustomKindMenuItem { Id = "plain-leaf", Title = "Leaf" }
        ];
    }

    [RecursiveMember]
    public partial string[] Tags { get; set; } = ["a"];

    [RecursiveMember(false)]
    public RecursiveCollection<MenuItem> FlatEntries { get; }

    [RecursiveMember(false)]
    public RecursiveCollection<UITestCustomKindMenuItem> NestedEntries { get; }

    public UITestCustomKindMenuItem OpenGroup { get; }

    [RecursiveMember(false)]
    public RecursiveCollection<KeyValueActionItem> Settings { get; } =
    [
        new KeyValueActionItem { Id = "host", Key = new TextItem { Title = "Host" }, Value = new TextItem { Title = "localhost" }, ShowInput = true, EditValue = "localhost" },
        new KeyValueActionItem { Id = "port", Key = new TextItem { Title = "Port" }, Value = new TextItem { Title = "20" }, ShowInput = true, InputTemplate = "number", EditValue = 20m }
    ];

    [RecursiveMember(false)]
    public UITestMessageItemSource Messages { get; } = new();

    [RecursiveMember]
    public partial string FirstFilter { get; set; } = "Message 1";

    [RecursiveMember]
    public partial string SecondFilter { get; set; } = "Message 2";

    [RecursiveMember]
    public partial UIItemsView? ActiveView { get; set; } = new(
        filters:
        [
            new UIItemsFilter(
                new UIPropertyReference("first-filter", IInputComponent.ValueProperty),
                nameof(UITestMessageItem.Title),
                UIComparisonOperator.Like
            )
        ]
    );

    [RecursiveMember]
    public partial UITestItem Shared { get; set; } = new("shared", "Initial note");

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> OuterRows { get; } = [new("r1", "Row 1")];

    [RecursiveMember(false)]
    public RecursiveCollection<UITestItem> GlobalTags { get; } = [new("t1", "Tag 1"), new("t2", "Tag 2")];

    public List<string> PickedMenuIds { get; } = [];

    public int RowPings { get; private set; }

    [UICommand]
    internal void Pick(string id)
        => PickedMenuIds.Add(id);

    [UICommand]
    internal void PingRow()
        => RowPings++;

    [UICommand]
    internal void SaveSetting(string id)
        => _ = id;
}

internal sealed class UITestGateRegressionView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.gate-and-window-regression";

    protected override IVisualComponent CreateContent()
        => new StackPanelComponent()
            .AddChild(new MultiSelectComponent("tags")
                .SetOptions([new OptionItem { Id = "a", Title = "Alpha" }, new OptionItem { Id = "b", Title = "Beta" }])
                .BindValue(nameof(UITestGateRegressionController.Tags), mode: UIBindingMode.TwoWay)
            )
            .AddChild(new MenuComponent("flat-menu")
                .SetSubmenuDepth(0)
                .BindItems(nameof(UITestGateRegressionController.FlatEntries))
                .OnItemClick(nameof(UITestGateRegressionController.Pick), UIAction.ArgCurrentItemKey("id"))
            )
            .AddChild(new MenuComponent("nested-menu")
                .SetTemplateKeyProperty(nameof(UITestCustomKindMenuItem.CustomKind))
                .BindItems(nameof(UITestGateRegressionController.NestedEntries))
                .OnItemClick(nameof(UITestGateRegressionController.Pick), UIAction.ArgCurrentItemKey("id"))
            )
            .AddChild(new KeyValueActionComponent("settings")
                .BindItems(nameof(UITestGateRegressionController.Settings))
                .SetValueInputTemplate(new TextInputComponent("default-editor"))
                .AddValueInputTemplate("number", new NumberInputComponent("number-editor").SetMin(10))
                .EnableEditing(nameof(UITestGateRegressionController.SaveSetting))
            )
            .AddChild(new TextInputComponent("first-filter").BindValue(nameof(UITestGateRegressionController.FirstFilter), mode: UIBindingMode.TwoWay))
            .AddChild(new TextInputComponent("second-filter").BindValue(nameof(UITestGateRegressionController.SecondFilter), mode: UIBindingMode.TwoWay))
            .AddChild(new ItemsViewComponent("windowed")
                .BindSource(nameof(UITestGateRegressionController.Messages))
                .BindItemsView(nameof(UITestGateRegressionController.ActiveView))
                .SetTemplate(new TextComponent().BindTitle(nameof(UITestMessageItem.Title), UIBindingScope.Relative))
            )
            .AddChild(new ItemsViewComponent("outer")
                .BindItems(nameof(UITestGateRegressionController.OuterRows))
                .SetTemplate(new ContainerComponent()
                    .AddChild(new TextComponent("root-note")
                        .BindContext(nameof(UITestGateRegressionController.Shared), UIBindingScope.Root)
                        .BindTitle(nameof(UITestItem.Title), UIBindingScope.Relative)
                    )
                    .AddChild(new NE.Standard.UI.Components.BuiltIns.Actions.ButtonComponent("row-ping")
                        .OnClick(nameof(UITestGateRegressionController.PingRow))
                    )
                    .AddChild(new ItemsViewComponent("inner")
                        .BindItems(nameof(UITestGateRegressionController.GlobalTags), UIBindingScope.Root)
                        .SetTemplate(new TextInputComponent("nested-tag-input").BindValue(nameof(UITestItem.Title), UIBindingScope.Relative, UIBindingMode.TwoWay))
                    )
                )
            );
}

internal sealed partial class UITestTabsOnlyController : UIControllerBase
{
    [RecursiveMember]
    public partial string Tab { get; set; } = "one";
}

internal sealed class UITestTabsOnlyView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.tabs-only-gate-regression";

    protected override IVisualComponent CreateContent()
        => new TabsComponent("tabs")
            .BindSelectedKey(nameof(UITestTabsOnlyController.Tab), mode: UIBindingMode.TwoWay)
            .AddTab("one", "One", new TextComponent().SetTitle("First"))
            .AddTab("two", new TabCaptionComponent().SetTitle("Two").SetEnabled(false), new TextComponent().SetTitle("Second"))
            .AddTab("three", "Three", new TextComponent().SetTitle("Third"));
}

internal sealed partial class UITestCappedWindowController : UIControllerBase
{
    [RecursiveMember]
    public partial UITestMessageItemSource Messages { get; set; } = new();

    protected override Task OnInitializeAsync(System.Threading.CancellationToken cancellationToken)
        => Messages.LoadWindowAsync(new UIItemWindowRequest(UIItemAnchor.Start, 10), cancellationToken);
}

internal sealed class UITestCappedWindowView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.capped-window";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("feed")
            .BindSource(nameof(UITestCappedWindowController.Messages))
            .SetWindowSize(4)
            .SetMaxWindowSize(6)
            .SetTemplate(new TextComponent().BindTitle(nameof(UITestMessageItem.Title), UIBindingScope.Relative));
}

internal sealed class UITestNestedWindowedHostView : UIViewBase, IUIViewDefinition
{
    public static string ViewKey => "test.nested-windowed-host";

    protected override IVisualComponent CreateContent()
        => new ItemsViewComponent("outer")
            .BindItems(nameof(UITestGateRegressionController.OuterRows))
            .SetTemplate(new ItemsViewComponent("nested-windowed")
                .BindSource(nameof(UITestGateRegressionController.Messages), UIBindingScope.Root)
                .SetTemplate(new TextComponent().BindTitle(nameof(UITestMessageItem.Title), UIBindingScope.Relative))
            );
}
