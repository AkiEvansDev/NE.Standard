using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>
/// <c>OnSubmit</c> buffering is a client concern: the runtime carries the value on attach and, today, still fans
/// out a controller-side <c>Set</c> immediately — nothing on the server withholds it until a submit.
/// </summary>
public sealed class UIOnSubmitRuntimeTests
{
    [Fact]
    public async Task InitialChangeSetShouldCarryTheOnSubmitBoundValue()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-on-submit-form", "tab-1");

        ServerChangeSet changes = await resolution.Runtime!.BuildInitialChangeSetAsync(
            GetAllBindingIds(resolution),
            TestContext.Current.CancellationToken
        );

        ServerValueUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal("Initial", update.Value);
    }

    [Fact]
    public async Task ControllerSetOnAnOnSubmitBoundPropertyIsFannedOutImmediately()
    {
        using UITestHost testHost = UITestHostFactory.CreateRuntimeTestHost();

        RuntimeResolution resolution = await UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-on-submit-form", "tab-1");
        UIHostRuntimeScenarioController controller = Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime!.Controller);

        controller.Title = "Changed from server";

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());
        Assert.Equal("Changed from server", update.Value);
    }

    private static UIBindingId[] GetAllBindingIds(RuntimeResolution resolution)
    {
        Assert.NotNull(resolution.Runtime);

        return [.. resolution.Runtime.View.Bindings.All.Select(binding => binding.Id)];
    }
}
