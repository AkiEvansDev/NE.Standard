using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>
/// A command whose controller adds rows one by one sends its caller one insert, as a flush and an attach already do, in a runtime
/// that batches.
/// </summary>
public sealed class UIHostAnswerInsertMergeTests
{
    [Fact]
    public async Task ACommandAddingRowsOneByOneAnswersOneInsert()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost);
        CompiledUIEvent compiledEvent = UITestHostFactory.GetEvent(resolution.CompiledView, nameof(UIHostRuntimeScenarioController.AddThreeItems));

        UICommandExecutionResult result = await testHost.Host.ProcessEventAsync(resolution.Handle, new UICommandRequest { EventId = compiledEvent.Id }, TestContext.Current.CancellationToken);

        Assert.True(result.Command.Success);

        ServerCollectionChangeUIUpdate[] inserts = [.. testHost.Updates.SentTo(resolution.Handle.Instance.Id).Updates.OfType<ServerCollectionChangeUIUpdate>().Where(update => update.Action == CollectionUpdateAction.Insert)];

        Assert.NotEmpty(inserts);
        Assert.All(inserts, insert => Assert.Equal(3, insert.Items.Length));
        Assert.Equal(inserts.Length, inserts.Select(insert => insert.Component).Distinct().Count());
    }
}
