using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// A tab that writes a value is not sent that value back; every other binding of the property, and every other tab, still is.
/// </summary>
public sealed class UIHeldValueTests
{
    [Fact]
    public async Task WriterIsNotSentItsOwnValueBack()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate[] values = [.. flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>()];

        Assert.DoesNotContain(values, update => IsAddress(update, input.Address));
        Assert.Contains(values, update => update.Address.Property == TextComponent.TitleProperty && Equals(update.Value, "FromClient"));
    }

    [Fact]
    public async Task LaterValueFromTheControllerReachesTheWriter()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        controller.Title = "FromServer";

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        Assert.Contains(flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address) && Equals(update.Value, "FromServer"));
    }

    [Fact]
    public async Task TheFlushSendsTheValueToEveryTabButTheWriter()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIBinding input = UITestHostFactory.GetInputValueBinding(resolution.CompiledView);

        _ = await testHost.Host.ProcessChangeSetAsync(resolution.Handle, ChangeSet(input.Address, "FromClient"), TestContext.Current.CancellationToken);

        ServerChangeSet flushed = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);
        ServerValueUIUpdate echo = Assert.Single(flushed.Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address));

        Assert.Equal(resolution.Handle.Instance.Id, echo.ExceptInstanceId);
        Assert.DoesNotContain(flushed.For(resolution.Handle.Instance.Id).Updates.OfType<ServerValueUIUpdate>(), update => IsAddress(update, input.Address));
    }

    [Fact]
    public async Task OtherInstancesReceiveTheWholeChangeSet()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        UITestUpdateSink sink = new();
        UIPropertyAddress address = new(new UIComponentId(1), "Value");
        ServerChangeSet changes = new()
        {
            Updates =
            [
                new ServerValueUIUpdate { Address = address, Value = "held", ExceptInstanceId = "writer" },
                new ServerValueUIUpdate { Address = new(new UIComponentId(2), "Title"), Value = "held" }
            ]
        };

        await UIChangeDelivery.SendAsync(sink, resolution.Runtime!, resolution.Handle, ["writer", "reader-1", "reader-2"], changes, Timeout.InfiniteTimeSpan, TestContext.Current.CancellationToken);

        (IReadOnlyCollection<string> writerIds, ServerChangeSet writerChanges) = Assert.Single(sink.Deliveries, sent => sent.InstanceIds.Contains("writer"));
        (IReadOnlyCollection<string> readerIds, ServerChangeSet readerChanges) = Assert.Single(sink.Deliveries, sent => sent.InstanceIds.Contains("reader-1"));

        Assert.Equal(["writer"], writerIds);
        _ = Assert.Single(writerChanges.Updates);
        Assert.Equal(["reader-1", "reader-2"], readerIds);
        Assert.Same(changes, readerChanges);
    }

    [Fact]
    public void ChangeSetWithNothingWithheldIsTheSameInstance()
    {
        ServerChangeSet changes = new() { Updates = [new ServerValueUIUpdate { Address = new(new UIComponentId(1), "Value"), Value = "x" }] };

        Assert.Same(changes, changes.For("any"));
        Assert.False(changes.HasExceptions);
    }

    private static bool IsAddress(ServerValueUIUpdate update, UIPropertyAddress address)
        => update.Address.Component.Id.Equals(address.Component.Id) && update.Address.Property.Equals(address.Property);

    private static ClientChangeSet ChangeSet(UIPropertyAddress address, object? value)
        => new() { Updates = [new ClientValueUIUpdate { Address = address, Value = value }] };
}
