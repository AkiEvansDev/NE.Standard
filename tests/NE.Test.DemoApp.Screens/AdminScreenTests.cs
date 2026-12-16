using System;
using System.Threading.Tasks;
using DemoApp;
using DemoApp.Controllers.Screens;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.DemoApp.Screens;

/// <summary>The admin console is the admin role's: anyone else lands on one of the two pages a refusal has.</summary>
public sealed class AdminScreenTests
{
    [Fact]
    public async Task AnAnonymousVisitorIsSentToSignInAndBack()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();

        UITestPage page = await app.OpenAsync("/screens/admin", cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal("/screens/sign-in", page.Route);
        Assert.Equal("/screens/admin", page.Address);
    }

    [Fact]
    public async Task AViewerIsForbidden()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();

        UITestPage page = await app.OpenAsync("/screens/admin", session => session.SignIn("mika", roles: ["viewer"]), TestContext.Current.CancellationToken);

        Assert.Equal("/screens/forbidden", page.Route);
    }

    [Fact]
    public async Task AnAdminOpensIt()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();

        UITestPage page = await app.OpenAsync("/screens/admin", session => session.SignIn("robin", roles: ["admin"]), TestContext.Current.CancellationToken);

        Assert.Equal("/screens/admin", page.Route);
    }

    [Fact]
    public async Task RefreshAuditShowsNewlyRecordedAdminCommands()
    {
        await using UITestApp app = UITestApp.Create<DemoAppStartup>();
        UITestPage page = await app.OpenAsync("/screens/admin", session => session.SignIn("robin", roles: ["admin"]), TestContext.Current.CancellationToken);

        _ = await page.ComponentNamed("Rotate the key").ClickAsync(TestContext.Current.CancellationToken);
        _ = await page.ComponentNamed("Refresh").ClickAsync(TestContext.Current.CancellationToken);

        Assert.Contains("RotateKeyAsync", page.Controller<AdminController>().AuditLines, StringComparison.Ordinal);
    }
}
