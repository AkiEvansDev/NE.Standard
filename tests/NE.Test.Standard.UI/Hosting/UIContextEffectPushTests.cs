using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// Effects sent outside a command's answer: the channel work that takes a while reports through, since a command's own effects
/// reach the page only when it is done.
/// </summary>
public sealed class UIContextEffectPushTests
{
    /// <summary>An effect raised outside a command reaches the page through the runtime's send queue, resolved as a command's own are.</summary>
    [Fact]
    public async Task EffectsSentOutsideACommandShouldReachTheConnectionResolved()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        Assert.NotNull(resolution.Runtime);

        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime.Controller);

        await controller.Context.SendEffectsAsync(
            [new FocusEffect("runtime-search-input")],
            TestContext.Current.CancellationToken
        );

        UITestUpdateSink sink = testHost.Services.GetRequiredService<UITestUpdateSink>();
        (UIHandle handle, UICommandExecutionResult result) = Assert.Single(sink.CommandResults);

        Assert.Equal(resolution.Handle.Instance.Id, handle.Instance.Id);
        Assert.True(result.Changes.IsEmpty);

        ClientEffect effect = Assert.Single(result.Command.Effects);

        // Resolved against the runtime on the way out, exactly as a command's own effects are: what travels names a component
        // by its address, not by the id the application wrote.
        Assert.Equal(ClientEffectKinds.Focus, effect.Kind);
        FocusEffect resolved = Assert.IsType<FocusEffect>(effect);
        _ = Assert.NotNull(resolved.ResolvedTarget);
    }

    /// <summary>
    /// An effect pushed after a write goes out behind it: the state is drained and queued first, so a focus lands on the page the value
    /// before it made rather than overtaking it.
    /// </summary>
    [Fact]
    public async Task APushedEffectGoesOutBehindTheWritesBeforeIt()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        await resolution.Runtime.InvokeAsync(() => controller.RuntimeResolvableValue = new CustomResolvableValue("Written"), TestContext.Current.CancellationToken);
        await controller.Context.SendEffectsAsync([new FocusEffect("runtime-search-input")], TestContext.Current.CancellationToken);

        IReadOnlyList<object> sent = testHost.Updates.Sequence;
        var written = IndexOf(sent, static entry => entry is ServerChangeSet changes && changes.Updates.OfType<ServerValueUIUpdate>().Any(static update => Equals(update.Value, "Written")));
        var focused = IndexOf(sent, static entry => entry is UICommandExecutionResult);

        Assert.True(written >= 0, "The write was never sent.");
        Assert.True(focused > written, $"The effect went out at {focused}, ahead of the write at {written}.");
    }

    private static int IndexOf(IReadOnlyList<object> sent, Func<object, bool> match)
    {
        for (var i = 0; i < sent.Count; i++)
        {
            if (match(sent[i]))
                return i;
        }

        return -1;
    }

    [Fact]
    public async Task SendingNoEffectsShouldSendNothing()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");

        Assert.NotNull(resolution.Runtime);

        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime.Controller);

        await controller.Context.SendEffectsAsync([], TestContext.Current.CancellationToken);

        Assert.Empty(testHost.Services.GetRequiredService<UITestUpdateSink>().CommandResults);
    }

    [Fact]
    public async Task PushingEvenEmptyEffectsInsideInvokeAsyncThrows()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-resolvable-items-view", "tab-1");
        IUIRuntime runtime = Assert.IsAssignableFrom<IUIRuntime>(resolution.Runtime);
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(runtime.Controller);

        await runtime.InvokeAsync(async cancellation =>
        {
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Context.SendEffectsAsync([], cancellation)).ConfigureAwait(false);
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => controller.Context.SendEffectsToAllAsync([], cancellation)).ConfigureAwait(false);
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => runtime.SendEffectsToAsync([], [], cancellation)).ConfigureAwait(false);
        }, TestContext.Current.CancellationToken);
    }
}
