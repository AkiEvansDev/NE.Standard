using System.Threading.Tasks;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Testing;
using NE.Test.Standard.UI.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Testing;

/// <summary>A test page opens with the permission its session's browser reports, and goes off screen and back as a tab does.</summary>
public sealed class UITestPageClientStateTests
{
    [Fact]
    public async Task APageGoesOffScreenAndReportsAPermissionAsATabDoes()
    {
        await using UITestApp app = UITestApp.Create<UITestStartup>();
        UITestPage page = await app.OpenAsync("/runtime-lifecycle", static session => session.WithNotificationPermission(UINotificationPermission.Default), TestContext.Current.CancellationToken);
        UITestLifecycleController controller = page.Controller<UITestLifecycleController>();

        Assert.Equal(new UIClientState(IsVisible: true, UINotificationPermission.Default), page.ClientState);
        Assert.True(controller.HasVisibleViewers);

        await page.HideAsync(TestContext.Current.CancellationToken);

        Assert.False(controller.HasVisibleViewers);

        await page.ReportNotificationPermissionAsync(UINotificationPermission.Granted, TestContext.Current.CancellationToken);

        // Heard as posted work, which the step waits for.
        Assert.Equal(UINotificationPermission.Granted, Assert.Single(controller.PermissionChanges).Now);

        await page.ShowAsync(TestContext.Current.CancellationToken);

        Assert.True(controller.HasVisibleViewers);
        Assert.Equal([(false, true), (true, false), (false, true)], controller.VisibilityChanges);
    }
}
