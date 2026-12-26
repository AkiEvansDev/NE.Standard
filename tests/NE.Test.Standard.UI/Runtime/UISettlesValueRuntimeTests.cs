using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation.Inputs;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A <c>SettlesValue</c> command pipelined right behind a value write runs in the same turn when the write is accepted, and skips only for
/// the instance whose write the runtime refused.
/// </summary>
public sealed partial class UISettlesValueRuntimeTests
{
    private const string Route = "/runtime-settles-value";

    [Fact]
    public async Task PipelinedAcceptedWriteRunsSettlesValueCommandWithUpdatedValue()
    {
        using UITestHost testHost = CreateHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        SettlesValueController controller = Assert.IsType<SettlesValueController>(resolution.Runtime!.Controller);
        CompiledUIBinding binding = Assert.Single(resolution.CompiledView.Bindings.All);
        CompiledUIEvent changeEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(SettlesValueController.OnDateChanged));

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(binding.Address, "14.12.2026"), TestContext.Current.CancellationToken);
        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = changeEvent.Id, SettlesValue = true }, TestContext.Current.CancellationToken);

        Assert.False(result.Refused);
        Assert.True(result.Command.Success);
        Assert.Equal(1, controller.Runs);
        Assert.Equal(new DateTime(2026, 12, 14), controller.ObservedAtRun);
    }

    [Fact]
    public async Task PipelinedRefusedWriteSkipsSettlesValueCommandOnlyForRefusedInstance()
    {
        using UITestHost testHost = CreateHost();

        RuntimeResolution tabOne = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution tabTwo = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");
        SettlesValueController controller = Assert.IsType<SettlesValueController>(tabOne.Runtime!.Controller);
        CompiledUIBinding binding = Assert.Single(tabOne.CompiledView.Bindings.All);
        CompiledUIEvent changeEvent = UITestHostFactory.GetEvent(tabOne.CompiledView, nameof(SettlesValueController.OnDateChanged));

        Assert.Same(tabOne.Runtime, tabTwo.Runtime);

        _ = await testHost.Host.ProcessChangeSetAsync(tabOne.Handle, ChangeSet(binding.Address, "not-a-date"), TestContext.Current.CancellationToken);
        UICommandExecutionResult refusedTabOne = await testHost.Host.ProcessEventAsync(tabOne.Handle, new UICommandRequest { EventId = changeEvent.Id, SettlesValue = true }, TestContext.Current.CancellationToken);

        Assert.True(refusedTabOne.Refused);
        Assert.Equal(0, controller.Runs);

        // Another tab attached to the same shared runtime was not the one whose write failed, so its command still runs.
        UICommandExecutionResult acceptedTabTwo = await testHost.Host.ProcessEventAsync(tabTwo.Handle, new UICommandRequest { EventId = changeEvent.Id, SettlesValue = true }, TestContext.Current.CancellationToken);

        Assert.False(acceptedTabTwo.Refused);
        Assert.Equal(1, controller.Runs);

        // Once tab 1 commits a valid value, its own pipelined SettlesValue command runs again.
        _ = await testHost.Host.ProcessChangeSetAsync(tabOne.Handle, ChangeSet(binding.Address, "16.12.2026"), TestContext.Current.CancellationToken);
        UICommandExecutionResult recoveredTabOne = await testHost.Host.ProcessEventAsync(tabOne.Handle, new UICommandRequest { EventId = changeEvent.Id, SettlesValue = true }, TestContext.Current.CancellationToken);

        Assert.False(recoveredTabOne.Refused);
        Assert.Equal(2, controller.Runs);
        Assert.Equal(new DateTime(2026, 12, 16), controller.ObservedAtRun);
    }

    [Fact]
    public async Task PipelinedFormSubmitSkipsSaveCommandOnlyForInstanceWithRefusedSettledComponent()
    {
        using UITestHost testHost = CreateHost();

        RuntimeResolution tabOne = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution tabTwo = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");
        SettlesValueController controller = Assert.IsType<SettlesValueController>(tabOne.Runtime!.Controller);
        CompiledUIBinding binding = Assert.Single(tabOne.CompiledView.Bindings.All);
        CompiledUIEvent saveEvent = UITestHostFactory.GetEvent(tabOne.CompiledView, nameof(SettlesValueController.OnSaveForm));
        UIComponentAddress[] settled = [binding.Address.Component];

        _ = await testHost.Host.ProcessChangeSetAsync(tabOne.Handle, ChangeSet(binding.Address, "not-a-date"), TestContext.Current.CancellationToken);
        UICommandExecutionResult refusedTabOne = await testHost.Host.ProcessEventAsync(tabOne.Handle, new UICommandRequest { EventId = saveEvent.Id, SettledComponents = settled }, TestContext.Current.CancellationToken);

        Assert.True(refusedTabOne.Refused);
        Assert.Equal(0, controller.Saves);

        UICommandExecutionResult acceptedTabTwo = await testHost.Host.ProcessEventAsync(tabTwo.Handle, new UICommandRequest { EventId = saveEvent.Id, SettledComponents = settled }, TestContext.Current.CancellationToken);

        Assert.False(acceptedTabTwo.Refused);
        Assert.Equal(1, controller.Saves);

        _ = await testHost.Host.ProcessChangeSetAsync(tabOne.Handle, ChangeSet(binding.Address, "20.12.2026"), TestContext.Current.CancellationToken);
        UICommandExecutionResult acceptedTabOne = await testHost.Host.ProcessEventAsync(tabOne.Handle, new UICommandRequest { EventId = saveEvent.Id, SettledComponents = settled }, TestContext.Current.CancellationToken);

        Assert.False(acceptedTabOne.Refused);
        Assert.Equal(2, controller.Saves);
        Assert.Equal(new DateTime(2026, 12, 20), controller.SavedAtRun);
    }

    [Fact]
    public async Task SharedRuntimeSnapshotForAnotherTabPreservesRefusedWriteForPendingSettlesValueCommand()
    {
        using UITestHost testHost = CreateHost();

        RuntimeResolution tabOne = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-1");
        RuntimeResolution tabTwo = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, Route, "tab-2");
        SettlesValueController controller = Assert.IsType<SettlesValueController>(tabOne.Runtime!.Controller);
        CompiledUIBinding binding = Assert.Single(tabOne.CompiledView.Bindings.All);
        CompiledUIEvent changeEvent = UITestHostFactory.GetEvent(tabOne.CompiledView, nameof(SettlesValueController.OnDateChanged));
        UIBindingId[] bindingIds = [binding.Id];

        _ = await testHost.Host.ProcessChangeSetAsync(tabOne.Handle, ChangeSet(binding.Address, "not-a-date"), TestContext.Current.CancellationToken);

        // Concurrent SSR or attach snapshot on the shared runtime must not wipe tab 1's refused write record.
        _ = await tabTwo.Runtime!.BuildInitialChangeSetAsync(bindingIds, TestContext.Current.CancellationToken);
        _ = await tabTwo.Runtime!.BuildAttachChangesAsync("tab-3", bindingIds, since: null, TestContext.Current.CancellationToken);

        UICommandExecutionResult refusedTabOne = await testHost.Host.ProcessEventAsync(tabOne.Handle, new UICommandRequest { EventId = changeEvent.Id, SettlesValue = true }, TestContext.Current.CancellationToken);

        Assert.True(refusedTabOne.Refused);
        Assert.Equal(0, controller.Runs);
    }

    private static UITestHost CreateHost()
        => UITestHostFactory.Create(
            configureServices: static services => _ = services.AddTransient<SettlesValueController>(),
            configureApplication: static application =>
            {
                _ = application.ConfigurePersistence(static persistence => persistence.Lifetime = UIRuntimeLifetime.PerClient);
                _ = application.Route<SettlesValueView, SettlesValueController>(Route);
            }
        );

    private static ClientChangeSet ChangeSet(UIPropertyAddress address, object? value)
        => new() { Updates = [new ClientValueUIUpdate { Address = address, Value = value }] };

    private sealed class SettlesValueView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "test.settles-value";

        protected override IVisualComponent CreateContent()
            => new ContainerComponent()
                .AddChild(new DateInputComponent("ship-date")
                    .SetFormId("order")
                    .SetFormat("dd.MM.yyyy")
                    .SetCulture("ru-RU")
                    .BindValue(nameof(SettlesValueController.ShipDate))
                    .OnChange(nameof(SettlesValueController.OnDateChanged))
                )
                .AddChild(new ButtonComponent("save-order")
                    .SetTitle("Save")
                    .SetSubmitFormId("order")
                    .OnClick(nameof(SettlesValueController.OnSaveForm))
                );
    }

    internal sealed partial class SettlesValueController : UIControllerBase
    {
        [RecursiveMember]
        public partial DateTime? ShipDate { get; set; } = new DateTime(2026, 12, 10);

        public int Runs { get; private set; }

        public int Saves { get; private set; }

        public DateTime? ObservedAtRun { get; private set; }

        public DateTime? SavedAtRun { get; private set; }

        [UICommand]
        public UICommandResult OnDateChanged()
        {
            Runs++;
            ObservedAtRun = ShipDate;

            return UICommandResult.Ok();
        }

        [UICommand]
        public UICommandResult OnSaveForm()
        {
            Saves++;
            SavedAtRun = ShipDate;

            return UICommandResult.Ok();
        }
    }
}
