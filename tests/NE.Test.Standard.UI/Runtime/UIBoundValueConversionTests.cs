using System.Linq;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Styling;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Runtime;

/// <summary>A bound value reaches the client as the target property's shape, not as whatever the controller held.</summary>
public sealed class UIBoundValueConversionTests
{
    [Fact]
    public async Task InitialChangeSetShouldWrapAPlainValueIntoItsResponsiveEnvelope()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await AttachAsync(testHost);

        ServerChangeSet changes = await resolution.Runtime!.BuildInitialChangeSetAsync(
            [.. resolution.CompiledView.Bindings.All.Select(static binding => binding.Id)],
            TestContext.Current.CancellationToken
        );

        ServerValueUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());
        UIResponsive<double> responsive = Assert.IsType<UIResponsive<double>>(update.Value);

        Assert.Equal(4d, responsive.Base);
        Assert.Null(responsive.Sm);
    }

    [Fact]
    public async Task ValueUpdateShouldWrapAPlainValueIntoItsResponsiveEnvelope()
    {
        using UITestHost testHost = UITestHostFactory.Create();

        RuntimeResolution resolution = await AttachAsync(testHost);

        UITestResponsiveController controller = (UITestResponsiveController)resolution.Runtime!.Controller;

        controller.Spacing = 12d;

        ServerChangeSet changes = await testHost.Host.FlushAsync(resolution.Handle, TestContext.Current.CancellationToken);

        ServerValueUIUpdate update = Assert.Single(changes.Updates.OfType<ServerValueUIUpdate>());
        UIResponsive<double> responsive = Assert.IsType<UIResponsive<double>>(update.Value);

        Assert.Equal(12d, responsive.Base);
    }

    private static Task<RuntimeResolution> AttachAsync(UITestHost testHost)
        => UITestHostFactory.AttachRuntimeAsync(testHost.Host, "/runtime-responsive", "tab-1");
}
