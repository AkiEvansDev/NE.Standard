using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Web.WebView2.Core;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Desktop.Hosting;
using NE.Standard.UI.Desktop.Startup;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Startup;
using Xunit;

namespace NE.Test.Standard.UI.Desktop;

public sealed partial class DesktopHardeningTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(Path.GetTempPath(), string.Create(CultureInfo.InvariantCulture, $"ne-desktop-harden-{Guid.NewGuid():N}"));

    [Fact]
    public void SanitizeWindowsFileNameRejectsDriveRelativeAdsPipeReservedNamesAndTraversal()
    {
        Assert.Equal("foo", DesktopShellControl.SanitizeWindowsFileName("C:foo"));
        Assert.Equal("bar.txt", DesktopShellControl.SanitizeWindowsFileName(@"d:sub\bar.txt"));
        Assert.Equal("download", DesktopShellControl.SanitizeWindowsFileName("C:"));

        Assert.Equal("foo_bar.txt", DesktopShellControl.SanitizeWindowsFileName("foo:bar.txt"));
        Assert.Equal("foo_bar", DesktopShellControl.SanitizeWindowsFileName("C:foo:bar"));
        Assert.Equal("foo_bar_.txt_", DesktopShellControl.SanitizeWindowsFileName("foo|bar*.txt?"));
        Assert.Equal("a_b_c", DesktopShellControl.SanitizeWindowsFileName("a\u0007b\nc"));

        Assert.Equal("_CON", DesktopShellControl.SanitizeWindowsFileName("CON"));
        Assert.Equal("_con", DesktopShellControl.SanitizeWindowsFileName("con"));
        Assert.Equal("_NUL.txt", DesktopShellControl.SanitizeWindowsFileName("NUL.txt"));
        Assert.Equal("_COM1", DesktopShellControl.SanitizeWindowsFileName("COM1"));
        Assert.Equal("_COM\u00B9.log", DesktopShellControl.SanitizeWindowsFileName("COM\u00B9.log"));
        Assert.Equal("_LPT9.tar.gz", DesktopShellControl.SanitizeWindowsFileName("LPT9.tar.gz"));
        Assert.Equal("_AUX   .txt", DesktopShellControl.SanitizeWindowsFileName("AUX   .txt"));

        Assert.Equal("report", DesktopShellControl.SanitizeWindowsFileName("report. . "));
        Assert.Equal("notes.txt", DesktopShellControl.SanitizeWindowsFileName("   notes.txt...   "));

        Assert.Equal("secret.txt", DesktopShellControl.SanitizeWindowsFileName("../../secret.txt"));
        Assert.Equal("passwd", DesktopShellControl.SanitizeWindowsFileName(@"..\..\..\etc\passwd"));
        Assert.Equal("download", DesktopShellControl.SanitizeWindowsFileName("../.."));
        Assert.Equal("download", DesktopShellControl.SanitizeWindowsFileName("..."));
        Assert.Equal("download", DesktopShellControl.SanitizeWindowsFileName(null));
        Assert.Equal("download", DesktopShellControl.SanitizeWindowsFileName("   "));
        Assert.Equal("export.bin", DesktopShellControl.SanitizeWindowsFileName("", fallback: "export.bin"));

        var filter = DesktopShellControl.TryBuildSaveDialogFilter("archive.tar|exe; ?\t", out var defaultExt);
        Assert.Equal(".tarexe", defaultExt);
        Assert.Equal("*.tarexe|*.tarexe|*.*|*.*", filter);
        var multiDotFilter = DesktopShellControl.TryBuildSaveDialogFilter("archive.tar|*.exe; ?\t", out var multiDotExt);
        Assert.Equal(".exe", multiDotExt);
        Assert.Equal("*.exe|*.exe|*.*|*.*", multiDotFilter);
        Assert.Null(DesktopShellControl.TryBuildSaveDialogFilter("no-extension", out var noExt));
        Assert.Null(noExt);

        var downloadsDir = Path.Combine(_tempRoot, "unique-downloads");
        _ = Directory.CreateDirectory(downloadsDir);

        var firstPath = DesktopShellControl.ResolveUniqueFilePath(downloadsDir, @"..\..\C:CON.txt");
        Assert.Equal(Path.Combine(Path.GetFullPath(downloadsDir), "_CON.txt"), firstPath);
        File.WriteAllText(firstPath, "one");

        var secondPath = DesktopShellControl.ResolveUniqueFilePath(downloadsDir, @"..\..\C:CON.txt");
        Assert.Equal(Path.Combine(Path.GetFullPath(downloadsDir), "_CON (2).txt"), secondPath);
    }

    [Fact]
    public async Task DeliverStagedDownloadClaimsBeforeModalDialogReleasesOnCancelAndOverwritesAtomically()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var storageDir = Path.Combine(_tempRoot, "store");
        var saveDir = Path.Combine(_tempRoot, "saved");
        _ = Directory.CreateDirectory(saveDir);

        DownloadStoreAppStartup.StorageRoot = storageDir;

        await RunOnStaDispatcherAsync(async () =>
        {
            await using DesktopBuiltHost host = DesktopStartupBuilder.Build<DownloadStoreDesktopStartup, DownloadStoreAppStartup>(
                configureOptions: options =>
                {
                    options.DownloadMode = DesktopDownloadMode.SaveDialog;
                    options.DownloadsDirectory = saveDir;
                }
            );
            await host.StartAsync(ct);

            IUIFileStore store = host.Services.GetRequiredService<IUIFileStore>();
            using DesktopShellControl shell = host.CreateShellControl();
            List<DesktopDownloadCompletedEventArgs> completedEvents = [];
            shell.DownloadCompleted += (_, args) => completedEvents.Add(args);

            // 1. Claim happens before opening SaveFileDialog: even if retention sweep runs while dialog is open, save succeeds.
            var payload = Encoding.UTF8.GetBytes("claimed-before-save-dialog");
            string claimedToken;
            using (MemoryStream stagedInput = new(payload))
                claimedToken = await store.StageDownloadAsync("s1", "C:report:v1.txt", "text/plain", stagedInput, ct);

            var claimedTarget = Path.Combine(saveDir, "saved-after-sweep.txt");
            var sweptWhileDialogOpen = false;
            var tokenAlreadyTakenInDialog = false;
            shell.SaveFileDialogPrompt = (initialDir, suggestedName) =>
            {
                Assert.False(string.IsNullOrWhiteSpace(initialDir));
                Assert.Equal("report_v1.txt", suggestedName);
                tokenAlreadyTakenInDialog = store.TakeDownloadAsync("s1", claimedToken, CancellationToken.None).GetAwaiter().GetResult() is null;
                _ = store.CleanupAsync(DateTime.UtcNow.AddHours(4), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(2), CancellationToken.None).GetAwaiter().GetResult();
                sweptWhileDialogOpen = true;
                return claimedTarget;
            };

            var handledSave = await shell.DeliverStagedDownloadAsync(store, "s1", host.WebHost.ResolveUri("/_ne/files/" + claimedToken), claimedToken, "C:report:v1.txt", ct);
            Assert.True(handledSave);
            Assert.True(sweptWhileDialogOpen);
            Assert.True(tokenAlreadyTakenInDialog);
            Assert.Equal("claimed-before-save-dialog", await File.ReadAllTextAsync(claimedTarget, ct));
            Assert.Empty(Directory.GetFiles(storageDir, "*", SearchOption.AllDirectories));
            Assert.Empty(Directory.GetFiles(saveDir, "*.tmp"));
            DesktopDownloadCompletedEventArgs firstCompleted = Assert.Single(completedEvents);
            Assert.True(firstCompleted.Succeeded);
            Assert.Equal(Path.GetFullPath(claimedTarget), firstCompleted.ResultFilePath);

            // Canceling SaveFileDialog on a stream-backed staged file deletes the staged file immediately via ClaimDownloadAsync.DisposeAsync.
            string streamCancelToken;
            using (MemoryStream streamCancelInput = new("delete-on-cancel"u8.ToArray()))
                streamCancelToken = await store.StageDownloadAsync("s1", "cancel-me.txt", "text/plain", streamCancelInput, ct);

            Assert.NotEmpty(Directory.GetFiles(storageDir, "*", SearchOption.AllDirectories));
            shell.SaveFileDialogPrompt = (_, _) => null;
            var handledStreamCancel = await shell.DeliverStagedDownloadAsync(store, "s1", host.WebHost.ResolveUri("/_ne/files/" + streamCancelToken), streamCancelToken, null, ct);
            Assert.True(handledStreamCancel);
            Assert.Empty(Directory.GetFiles(storageDir, "*", SearchOption.AllDirectories));

            // 2. Canceling SaveFileDialog disposes the claimed staged download and releases its session download lease.
            var leasedToken = await store.StageDownloadAsync(
                "s2",
                "CON.csv",
                "text/csv",
                static (stream, innerCt) => stream.WriteAsync(new byte[64], innerCt),
                ct
            );

            var leaseHeldDuringDialog = false;
            shell.SaveFileDialogPrompt = (initialDir, suggestedName) =>
            {
                Assert.False(string.IsNullOrWhiteSpace(initialDir));
                Assert.Equal("_CON.csv", suggestedName);
                try
                {
                    _ = store.StageDownloadAsync("s2", "second.csv", "text/csv", static (s, inner) => s.WriteAsync(new byte[8], inner), CancellationToken.None).GetAwaiter().GetResult();
                }
                catch (InvalidOperationException)
                {
                    leaseHeldDuringDialog = true;
                }

                return null;
            };

            var handledCancel = await shell.DeliverStagedDownloadAsync(store, "s2", host.WebHost.ResolveUri("/_ne/files/" + leasedToken), leasedToken, null, ct);
            Assert.True(handledCancel);
            Assert.True(leaseHeldDuringDialog);
            _ = Assert.Single(completedEvents);

            // Lease was released on cancel, so staging another download under the 400-byte session cap succeeds immediately.
            var secondLeasedToken = await store.StageDownloadAsync(
                "s2",
                "next.csv",
                "text/csv",
                static (stream, innerCt) => stream.WriteAsync(new byte[64], innerCt),
                ct
            );
            UIStagedDownload? cleanupSecond = await store.TakeDownloadAsync("s2", secondLeasedToken, ct);
            Assert.NotNull(cleanupSecond);
            await cleanupSecond.DisposeAsync();

            // 3. Atomic overwrite: mid-stream producer error leaves an existing target file untouched, deletes .tmp, and reports Succeeded = false.
            var existingTarget = Path.Combine(saveDir, "important.txt");
            await File.WriteAllTextAsync(existingTarget, "original-intact-content", ct);

            var failingToken = await store.StageDownloadAsync(
                "s1",
                "important.txt",
                "text/plain",
                static async (stream, innerCt) =>
                {
                    await stream.WriteAsync("partial-corrupt-"u8.ToArray(), innerCt);
                    throw new IOException("Simulated disk write failure mid-stream.");
                },
                ct
            );

            shell.SaveFileDialogPrompt = (_, _) => existingTarget;
            var handledFailure = await shell.DeliverStagedDownloadAsync(store, "s1", host.WebHost.ResolveUri("/_ne/files/" + failingToken), failingToken, "important.txt", ct);
            Assert.True(handledFailure);
            Assert.Equal("original-intact-content", await File.ReadAllTextAsync(existingTarget, ct));
            Assert.Empty(Directory.GetFiles(saveDir, "*.tmp"));

            Assert.Equal(2, completedEvents.Count);
            Assert.False(completedEvents[1].Succeeded);
            Assert.Equal(Path.GetFullPath(existingTarget), completedEvents[1].ResultFilePath);
        });
    }

    [Fact]
    public void ResolveAgainstAllowsLeadingSlashColonSegmentsAndBlocksAuthorityAndSchemeEscapes()
    {
        Uri root = new("https://127.0.0.1:54320/");

        Assert.Equal(root, DesktopWebHost.ResolveAgainst(root, null));
        Assert.Equal(root, DesktopWebHost.ResolveAgainst(root, "/"));
        Assert.Equal("https://127.0.0.1:54320/urn:123", DesktopWebHost.ResolveAgainst(root, "/urn:123").AbsoluteUri);
        Assert.Equal("https://127.0.0.1:54320/urn:item:1?tab=details#sec", DesktopWebHost.ResolveAgainst(root, "/urn:item:1?tab=details#sec").AbsoluteUri);
        Assert.Equal("https://127.0.0.1:54320/orders/42", DesktopWebHost.ResolveAgainst(root, "/orders/42").AbsoluteUri);
        Assert.Equal("https://127.0.0.1:54320/orders/42", DesktopWebHost.ResolveAgainst(root, "orders/42").AbsoluteUri);

        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, "//evil.com"));
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, @"/\evil.com"));
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, "/\t/evil.com"));
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, "urn:123"));
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, "https://evil.com/path"));
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(root, "javascript:alert(1)"));

        Uri subRoot = new("https://remote.example/app/");
        Assert.Equal("https://remote.example/app/urn:item:2", DesktopWebHost.ResolveAgainst(subRoot, "/urn:item:2").AbsoluteUri);
        _ = Assert.Throws<ArgumentException>(() => DesktopWebHost.ResolveAgainst(subRoot, "/../../outside"));
    }

    [Fact]
    public async Task LoopbackCookieIsolationUserDataProfilesUnsavedTimeoutStartupFaultLoggingAndConcurrentDisposeWork()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;

        // 1. Port-scoped loopback cookie names & mode-isolated default UserDataFolder paths.
        Assert.Equal("ne.desktop.auth.51234", DesktopWebHost.GetLoopbackAuthCookieName(51234));
        Assert.NotEqual(DesktopWebHost.GetLoopbackAuthCookieName(51234), DesktopWebHost.GetLoopbackAuthCookieName(51235));

        DesktopHostOptions inProcOpts = new() { WindowTitle = "CON", Mode = DesktopHostMode.InProcess };
        DesktopHostOptions remoteOpts = new() { WindowTitle = "CON", Mode = DesktopHostMode.Remote };
        var inProcFolder = DesktopShellControl.ResolveUserDataFolder(inProcOpts);
        var remoteFolder = DesktopShellControl.ResolveUserDataFolder(remoteOpts);
        Assert.EndsWith(Path.Combine("_CON", "WebView2", "inproc"), inProcFolder, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith(Path.Combine("_CON", "WebView2", "remote"), remoteFolder, StringComparison.OrdinalIgnoreCase);
        Assert.NotEqual(inProcFolder, remoteFolder);

        var explicitDir = Path.Combine(_tempRoot, "custom-profile");
        DesktopHostOptions explicitOpts = new() { UserDataFolder = explicitDir, Mode = DesktopHostMode.Remote };
        Assert.Equal(Path.GetFullPath(explicitDir), DesktopShellControl.ResolveUserDataFolder(explicitOpts));

        // 2. Bounded HasUnsavedWorkAsync returns false cleanly when script evaluation hangs past timeout.
        TaskCompletionSource<string> hungScript = new(TaskCreationOptions.RunContinuationsAsynchronously);
        var hungResult = await DesktopShellControl.EvaluateUnsavedWorkAsync(() => hungScript.Task, TimeSpan.FromMilliseconds(80));
        Assert.False(hungResult);
        var dirtyResult = await DesktopShellControl.EvaluateUnsavedWorkAsync(static () => Task.FromResult("true"), TimeSpan.FromSeconds(2));
        Assert.True(dirtyResult);

        // 3. ObserveStartupTask logs startup and WebView2 faults to ILogger instead of swallowing silently.
        var logDir = Path.Combine(_tempRoot, "fault-logs");
        FaultLoggingAppStartup.LogDirectory = logDir;
        await using (DesktopBuiltHost loggedHost = DesktopStartupBuilder.Build<FaultLoggingDesktopStartup, FaultLoggingAppStartup>())
        {
            Task faultedTask = Task.FromException(new InvalidOperationException("Simulated WebView2 init failure"));
            await DesktopStartupBuilder.ObserveStartupTask(faultedTask, loggedHost.WebHost, "WarmEnvironmentAsync");
        }

        var logFile = Assert.Single(Directory.GetFiles(logDir, "*.log"));
        var logText = await File.ReadAllTextAsync(logFile, ct);
        Assert.Contains("WarmEnvironmentAsync", logText, StringComparison.Ordinal);
        Assert.Contains("Simulated WebView2 init failure", logText, StringComparison.Ordinal);

        // 4. Concurrent StartAsync and DisposeAsync never throw SemaphoreSlim ObjectDisposedException.
        for (var i = 0; i < 6; i++)
        {
            DesktopBuiltHost raceHost = DesktopStartupBuilder.Build<HardeningDesktopStartup, HardeningAppStartup>();
            using Barrier barrier = new(2);
            Task startTask = Task.Run(async () =>
            {
                barrier.SignalAndWait(ct);
                try
                {
                    await raceHost.StartAsync(ct);
                }
                catch (ObjectDisposedException ex)
                {
                    Assert.Equal(typeof(DesktopWebHost).FullName, ex.ObjectName);
                }
            }, ct);

            Task disposeTask = Task.Run(async () =>
            {
                barrier.SignalAndWait(ct);
                await raceHost.DisposeAsync();
            }, ct);

            await Task.WhenAll(startTask, disposeTask);
        }

        // 5. Notification epoch & bringTo unit checks on DesktopShellControl.
        await RunOnStaDispatcherAsync(async () =>
        {
            await using DesktopBuiltHost host = DesktopStartupBuilder.Build<HardeningDesktopStartup, HardeningAppStartup>();
            await host.StartAsync(ct);

            using DesktopShellControl shell = host.CreateShellControl();
            var activatedCount = 0;
            List<Uri> navigatedTargets = [];
            shell.WindowActivationRequested += (_, _) => activatedCount++;
            shell.NotificationNavigationHandler = uri => navigatedTargets.Add(uri);

            Assert.Null(shell.TryResolveNotificationTargetUri("//evil.example/phish"));
            Assert.Null(shell.TryResolveNotificationTargetUri("https://evil.example/phish"));
            Assert.Null(shell.TryResolveNotificationTargetUri("javascript:alert(1)"));

            Uri? resolvedBringTo = shell.TryResolveNotificationTargetUri("/urn:room:42?msg=8");
            Assert.NotNull(resolvedBringTo);
            Assert.Equal(host.WebHost.ResolveBrowserUri("/urn:room:42?msg=8"), resolvedBringTo);

            var initialEpoch = shell.NavigationEpoch;
            Action sameEpochClick = shell.CreateNotificationActivationAction(initialEpoch, 1, 1, "epoch-a", resolvedBringTo);
            sameEpochClick();
            Assert.Equal(1, activatedCount);
            Assert.Empty(navigatedTargets);

            _ = shell.AdvanceNavigationEpoch();
            Action crossEpochClick = shell.CreateNotificationActivationAction(initialEpoch, 2, 1, "epoch-a", resolvedBringTo);
            crossEpochClick();
            Assert.Equal(2, activatedCount);
            Uri navigated = Assert.Single(navigatedTargets);
            Assert.Equal(resolvedBringTo, navigated);

            // 6. Subprocess exits (GPU/Utility/Frame) never silently approve unsaved close confirmation or fault top-level navigation;
            // fatal RenderProcessExited consults ConfirmCloseFallbackPrompt and CompletePendingNavigation ignores stale NavigationIds.
            Assert.False(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.GpuProcessExited));
            Assert.False(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.UtilityProcessExited));
            Assert.False(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.FrameRenderProcessExited));
            Assert.False(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.RenderProcessUnresponsive));
            Assert.True(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.RenderProcessExited));
            Assert.True(DesktopShellControl.IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind.BrowserProcessExited));

            var fallbackPromptCalls = 0;
            shell.ConfirmCloseFallbackPrompt = () =>
            {
                fallbackPromptCalls++;
                return false;
            };

            Task<bool> pendingClose = shell.ArmPendingCloseConfirmationForTests();
            Task<bool> pendingNav = shell.ArmPendingNavigationForTests(navigationId: 42UL);

            shell.HandleProcessFailed(CoreWebView2ProcessFailedKind.GpuProcessExited);
            Assert.False(pendingClose.IsCompleted);
            Assert.False(pendingNav.IsCompleted);
            Assert.Equal(0, fallbackPromptCalls);

            // Stale navigation completion from an earlier request is ignored until matching NavigationId arrives.
            shell.CompletePendingNavigation(41UL, isSuccess: true, CoreWebView2WebErrorStatus.Unknown, httpStatusCode: 200);
            Assert.False(pendingNav.IsCompleted);

            shell.CompletePendingNavigation(42UL, isSuccess: true, CoreWebView2WebErrorStatus.Unknown, httpStatusCode: 200);
            Assert.True(await pendingNav);

            Task<bool> crashingNav = shell.ArmPendingNavigationForTests(navigationId: 44UL);
            shell.HandleProcessFailed(CoreWebView2ProcessFailedKind.RenderProcessExited);
            Assert.Equal(1, fallbackPromptCalls);
            Assert.False(await pendingClose);
            _ = await Assert.ThrowsAsync<InvalidOperationException>(() => crashingNav);
        });
    }

    [Fact]
    public async Task WebView2IsolatesSharedProfileCookiesSkipsServiceWorkerAndNavigatesStaleEpochToastsToBringTo()
    {
        var sharedUserData = Path.Combine(_tempRoot, "shared-webview-profile");
        var aumidA = string.Create(CultureInfo.InvariantCulture, $"NE.Standard.HardenA.{Guid.NewGuid():N}");
        var aumidB = string.Create(CultureInfo.InvariantCulture, $"NE.Standard.HardenB.{Guid.NewGuid():N}");

        try
        {
            await RunOnStaDispatcherAsync(async () =>
            {
                await using DesktopBuiltHost hostA = DesktopStartupBuilder.Build<EpochToastDesktopStartup, EpochToastAppStartup>(
                    configureOptions: options =>
                    {
                        options.UserDataFolder = sharedUserData;
                        options.WindowTitle = "Desktop Harden A";
                        options.AppUserModelId = aumidA;
                    }
                );
                await using DesktopBuiltHost hostB = DesktopStartupBuilder.Build<EpochToastDesktopStartup, EpochToastAppStartup>(
                    configureOptions: options =>
                    {
                        options.UserDataFolder = sharedUserData;
                        options.WindowTitle = "Desktop Harden B";
                        options.AppUserModelId = aumidB;
                    }
                );

                DesktopWindow windowA = hostA.CreateWindow();
                windowA.ConfigureBackgroundMode();
                windowA.Show();

                DesktopWindow windowB = hostB.CreateWindow();
                windowB.ConfigureBackgroundMode();
                windowB.Show();

                try
                {
                    DesktopShellControl shellA = windowA.ShellControl;
                    DesktopShellControl shellB = windowB.ShellControl;

                    await shellA.OpenInitialPageAsync();
                    await shellB.OpenInitialPageAsync();

                    await WaitUntilAsync(shellA, "document.body.textContent?.includes('route:home') === true");
                    await WaitUntilAsync(shellB, "document.body.textContent?.includes('route:home') === true");

                    Assert.NotEqual(hostA.WebHost.BaseUri.Port, hostB.WebHost.BaseUri.Port);
                    Assert.NotEqual(hostA.WebHost.LoopbackAuthCookieName, hostB.WebHost.LoopbackAuthCookieName);

                    // Instance B's loopback cookie did not clobber Instance A's: navigating Instance A still succeeds.
                    await shellA.NavigateAsync("/urn:check:1");
                    await WaitUntilAsync(shellA, "document.body.textContent?.includes('route:urn') === true");

                    // Deleting Instance A's loopback cookie from CookieManager is healed automatically by NavigateAsync re-seeding.
                    var authorityA = hostA.WebHost.BrowserBaseUri.GetLeftPart(UriPartial.Authority);
                    List<CoreWebView2Cookie> cookiesBefore = await shellA.WebView.CoreWebView2.CookieManager.GetCookiesAsync(authorityA);
                    foreach (CoreWebView2Cookie cookie in cookiesBefore)
                    {
                        if (string.Equals(cookie.Name, hostA.WebHost.LoopbackAuthCookieName, StringComparison.Ordinal))
                            shellA.WebView.CoreWebView2.CookieManager.DeleteCookie(cookie);
                    }

                    _ = await shellA.WebView.CoreWebView2.CookieManager.GetCookiesAsync(authorityA);
                    await shellA.NavigateAsync("/");
                    await WaitUntilAsync(shellA, "document.body.textContent?.includes('route:home') === true");

                    // Service worker registration is skipped in Desktop even when AddSystemNotifications() stamped data-ui-service-worker="/_ne/sw.js".
                    _ = await shellA.ExecuteScriptAsync(
                        """
                        (() => {
                            window.__swInfo = null;
                            navigator.serviceWorker.getRegistrations().then(regs => {
                                window.__swInfo = {
                                    attr: document.documentElement.getAttribute('data-ui-service-worker') ?? '',
                                    registrations: regs.length
                                };
                            });
                            return true;
                        })()
                        """
                    );
                    await WaitUntilAsync(shellA, "window.__swInfo !== null");
                    var swInfoJson = await shellA.ExecuteScriptAsync("window.__swInfo");
                    using (JsonDocument swDoc = JsonDocument.Parse(swInfoJson))
                    {
                        Assert.StartsWith("/_ne/sw.js", swDoc.RootElement.GetProperty("attr").GetString(), StringComparison.Ordinal);
                        Assert.Equal(0, swDoc.RootElement.GetProperty("registrations").GetInt32());
                    }

                    // Route A ("/") shows toast #1 with bringTo="/target"; navigating to "/other" also shows its own toast #1.
                    // Clicking Route A's toast must NOT fire "/other"'s callback — it must navigate WebView2 to "/target".
                    await shellA.NavigateAsync("/");
                    await WaitUntilAsync(shellA, "document.body.textContent?.includes('route:home') === true");

                    List<DesktopNotificationShownEventArgs> shownToasts = [];
                    void OnToastShown(object? sender, DesktopNotificationShownEventArgs args)
                    {
                        shownToasts.Add(args);
                    }

                    shellA.SystemNotificationShown += OnToastShown;
                    try
                    {
                        _ = await shellA.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Send Home Toast')?.click()");
                        await WaitForConditionAsync(() => shownToasts.Count == 1, TimeSpan.FromSeconds(6), () => $"count={shownToasts.Count}, reason={shellA.LastToastFailureReason}");
                        DesktopNotificationShownEventArgs homeToast = shownToasts[0];
                        Assert.Equal("/target", homeToast.BringTo);

                        await shellA.NavigateAsync("/other");
                        await WaitUntilAsync(shellA, "document.body.textContent?.includes('route:other|clicked:0') === true");

                        _ = await shellA.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Send Other Toast')?.click()");
                        await WaitForConditionAsync(() => shownToasts.Count == 2, TimeSpan.FromSeconds(6));

                        windowA.WindowState = WindowState.Minimized;
                        homeToast.Activate();

                        Assert.Equal(WindowState.Normal, windowA.WindowState);
                        await WaitUntilAsync(shellA, "window.location.pathname === '/target' && document.body.textContent?.includes('route:target') === true");

                        shownToasts[1].Dismiss();
                    }
                    finally
                    {
                        shellA.SystemNotificationShown -= OnToastShown;
                    }
                }
                finally
                {
                    windowB.Close();
                    windowA.Close();
                }
            });
        }
        finally
        {
            DesktopToastNotifier.UnregisterAndClearHistory(aumidA);
            DesktopToastNotifier.UnregisterAndClearHistory(aumidB);
        }
    }

    public void Dispose()
    {
        if (!Directory.Exists(_tempRoot))
            return;

        try
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
        }
    }

    private static Task RunOnStaDispatcherAsync(Func<Task> action)
    {
        TaskCompletionSource tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Thread thread = new(() =>
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));

            _ = dispatcher.InvokeAsync(async () =>
            {
                try
                {
                    await action();
                    tcs.SetResult();
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
                finally
                {
                    dispatcher.InvokeShutdown();
                }
            });

            Dispatcher.Run();
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();

        return tcs.Task;
    }

    private static async Task WaitUntilAsync(DesktopShellControl shell, string predicateJs)
    {
        var wrapped = string.Create(CultureInfo.InvariantCulture, $"Boolean({predicateJs})");
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < 12000)
        {
            var result = await shell.ExecuteScriptAsync(wrapped);
            if (string.Equals(result, "true", StringComparison.Ordinal))
                return;

            await Task.Delay(80);
        }

        throw new TimeoutException($"Timed out waiting for WebView2 predicate: {predicateJs}");
    }

    private static async Task WaitForConditionAsync(Func<bool> predicate, TimeSpan timeout, Func<string>? describeFailure = null)
    {
        var start = Environment.TickCount64;
        while (Environment.TickCount64 - start < (long)timeout.TotalMilliseconds)
        {
            if (predicate())
                return;

            await Task.Delay(50);
        }

        Assert.True(predicate(), describeFailure?.Invoke() ?? "Timed out waiting for condition.");
    }

    private sealed class HardeningView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-hardening-stub";

        protected override IVisualComponent CreateContent()
            => new TextComponent().SetTitle("ok").AsContent(TextComponent.TitleProperty);
    }

    private sealed class HardeningAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.Route<HardeningView>("/");
        }
    }

    private sealed class HardeningDesktopStartup : DesktopStartupBase<HardeningAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class DownloadStoreAppStartup : UIStartupBase
    {
        public static string StorageRoot { get; set; } = string.Empty;

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.Route<HardeningView>("/");
            _ = application.ConfigureFiles(files =>
            {
                files.StorageRoot = StorageRoot;
                files.MaxFileSize = 1024 * 1024;
                files.MaxDownloadBytesPerSession = 1500;
            });
        }
    }

    private sealed class DownloadStoreDesktopStartup : DesktopStartupBase<DownloadStoreAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class FaultLoggingAppStartup : UIStartupBase
    {
        public static string LogDirectory { get; set; } = string.Empty;

        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.Route<HardeningView>("/");
            _ = application.ConfigureLogging(logging => _ = logging.UseFile(LogDirectory, TimeSpan.FromDays(4), TimeSpan.FromMinutes(20)));
        }
    }

    private sealed class FaultLoggingDesktopStartup : DesktopStartupBase<FaultLoggingAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class EpochToastAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.AddFrameworkWords();
            _ = application.Route<EpochHomeView, EpochHomeController>("/");
            _ = application.Route<EpochOtherView, EpochOtherController>("/other");
            _ = application.Route<EpochTargetView>("/target");
            _ = application.Route<EpochUrnView>("/urn:check:1");
        }
    }

    private sealed class EpochToastDesktopStartup : DesktopStartupBase<EpochToastAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
            _ = services.AddSystemNotifications();
        }
    }

    private sealed class EpochHomeView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-epoch-home";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("label").BindTitle(nameof(EpochHomeController.Status)).AsContent(TextComponent.TitleProperty))
                .AddChild(new ButtonComponent("send-home-toast").SetTitle("Send Home Toast").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(EpochHomeController.SendHomeToast)));
    }

    private sealed partial class EpochHomeController : UIControllerBase
    {
        [RecursiveMember]
        public partial string Status { get; set; } = "route:home";

        [UICommand]
        public static UICommandResult SendHomeToast()
            => UICommandResult.Ok(
            [
                new ShowSystemNotificationEffect("Home Alert", "Navigate to target")
                {
                    Tag = "epoch-home",
                    Address = "/target",
                    Silent = true,
                    When = UINotificationWhen.Always,
                    Action = new UINotificationAction("Open", nameof(OnHomeToastClicked))
                }
            ]);

        [UICommand]
        public void OnHomeToastClicked()
            => Status = "route:home|clicked:1";
    }

    private sealed class EpochOtherView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-epoch-other";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("other-status").BindTitle(nameof(EpochOtherController.Status)).AsContent(TextComponent.TitleProperty))
                .AddChild(new ButtonComponent("send-other-toast").SetTitle("Send Other Toast").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(EpochOtherController.SendOtherToast)));
    }

    private sealed partial class EpochOtherController : UIControllerBase
    {
        [RecursiveMember]
        public partial string Status { get; set; } = "route:other|clicked:0";

        [UICommand]
        public static UICommandResult SendOtherToast()
            => UICommandResult.Ok(
            [
                new ShowSystemNotificationEffect("Other Alert", "Stays on other")
                {
                    Tag = "epoch-other",
                    Silent = true,
                    When = UINotificationWhen.Always,
                    Action = new UINotificationAction("Run", nameof(OnOtherToastClicked))
                }
            ]);

        [UICommand]
        public void OnOtherToastClicked()
            => Status = "route:other|clicked:999";
    }

    private sealed class EpochTargetView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-epoch-target";

        protected override IVisualComponent CreateContent()
            => new TextComponent("target-status").SetTitle("route:target").AsContent(TextComponent.TitleProperty);
    }

    private sealed class EpochUrnView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-epoch-urn";

        protected override IVisualComponent CreateContent()
            => new TextComponent("urn-status").SetTitle("route:urn").AsContent(TextComponent.TitleProperty);
    }
}
