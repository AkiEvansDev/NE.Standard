using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DemoApp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Win32;
using NE.Colors;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Authoring.Views;
using NE.Standard.UI.Components.BuiltIns.Actions;
using NE.Standard.UI.Components.BuiltIns.Contents;
using NE.Standard.UI.Components.BuiltIns.Inputs;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Desktop.Hosting;
using NE.Standard.UI.Desktop.Startup;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.CodeInput;
using NE.Standard.UI.Web.Icons.Material;
using NE.Standard.UI.Web.Renderers.DI;
using NE.Standard.UI.Web.Rendering;
using Xunit;

namespace NE.Test.Standard.UI.Desktop;

public sealed partial class DesktopWebViewTests
{
    private const string ProtectedImageKey = "sample-badge.png";
    private static string? _zeroCopyStorageRoot;

    [Fact]
    public async Task LoopbackHostBindsStrictlyToLoopbackAndServesStaticAssets()
    {
        var webRoot = Path.Combine(RepositoryPaths.Root(), "examples", "DemoApp.Web", "wwwroot");

        await using DesktopBuiltHost host = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>(
            configureOptions: options => options.WebRootPath = webRoot
        );

        CancellationToken ct = TestContext.Current.CancellationToken;
        await host.StartAsync(ct);

        Assert.Equal("127.0.0.1", host.WebHost.BaseUri.Host);
        Assert.Equal("https", host.WebHost.BaseUri.Scheme);
        Assert.Equal(host.WebHost.BaseUri, host.WebHost.BrowserBaseUri);
        Assert.True(host.WebHost.BaseUri.Port > 0);

        using (SocketsHttpHandler unauthHandler = new())
        {
            unauthHandler.SslOptions.RemoteCertificateValidationCallback = static (_, certificate, _, _) =>
                certificate is X509Certificate2 cert
                && string.Equals(Convert.ToBase64String(SHA256.HashData(cert.PublicKey.ExportSubjectPublicKeyInfo())), DesktopLoopbackCertificate.Instance.SpkiSha256Base64, StringComparison.Ordinal);
            using HttpClient unauthHttp = new(unauthHandler);

            using HttpResponseMessage unauthHome = await unauthHttp.GetAsync(host.WebHost.ResolveUri("/"), ct);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthHome.StatusCode);

            using HttpResponseMessage unauthStatic = await unauthHttp.GetAsync(host.WebHost.ResolveUri("/images/harbour-sky.jpg"), ct);
            Assert.Equal(HttpStatusCode.Unauthorized, unauthStatic.StatusCode);

            using HttpRequestMessage forgedCookie = new(HttpMethod.Get, host.WebHost.ResolveUri("/_ne/icon.svg"));
            forgedCookie.Headers.Add("Cookie", $"{host.WebHost.LoopbackAuthCookieName}={new string('0', 64)}");
            using HttpResponseMessage forgedResponse = await unauthHttp.SendAsync(forgedCookie, ct);
            Assert.Equal(HttpStatusCode.Unauthorized, forgedResponse.StatusCode);
        }

        _ = Assert.Throws<ArgumentException>(() => host.WebHost.ResolveUri("https://evil.example/path"));
        _ = Assert.Throws<ArgumentException>(() => host.WebHost.ResolveBrowserUri("//evil.example/path"));
        _ = Assert.Throws<ArgumentException>(() => host.WebHost.ResolveBrowserUri("/\\evil.example"));
        _ = Assert.Throws<ArgumentException>(() => host.WebHost.ResolveUri("javascript:alert(1)"));

        using HttpClient http = host.WebHost.CreateHttpClient();
        using HttpResponseMessage homeResponse = await http.GetAsync(host.WebHost.ResolveUri("/"), ct);
        Assert.Equal(HttpStatusCode.OK, homeResponse.StatusCode);

        using HttpResponseMessage imageResponse = await http.GetAsync(host.WebHost.ResolveUri("/images/harbour-sky.jpg"), ct);
        Assert.Equal(HttpStatusCode.OK, imageResponse.StatusCode);
        var imageBytes = await imageResponse.Content.ReadAsByteArrayAsync(ct);
        Assert.True(imageBytes.Length > 1000);

        using HttpResponseMessage iconResponse = await http.GetAsync(host.WebHost.ResolveUri("/_ne/icon.svg"), ct);
        Assert.Equal(HttpStatusCode.OK, iconResponse.StatusCode);
        Assert.Equal("image/svg+xml", iconResponse.Content.Headers.ContentType?.MediaType);
        var iconSvg = await iconResponse.Content.ReadAsStringAsync(ct);
        Assert.Contains("#006E64", iconSvg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DesktopWindowLoadsDefaultCustomAndSuppressedIcons()
    {
        await RunOnStaDispatcherAsync(async () =>
        {
            await using DesktopBuiltHost defaultHost = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>();
            DesktopWindow defaultWindow = defaultHost.CreateWindow();
            try
            {
                BitmapFrame defaultFrame = Assert.IsAssignableFrom<BitmapFrame>(defaultWindow.Icon);
                Assert.True(defaultFrame.PixelWidth > 0);
            }
            finally
            {
                defaultWindow.Close();
            }

            await using DesktopBuiltHost customHost = DesktopStartupBuilder.Build<CustomIconDesktopStartup, CustomIconAppStartup>();
            DesktopWindow customWindow = customHost.CreateWindow();
            try
            {
                BitmapFrame customFrame = Assert.IsAssignableFrom<BitmapFrame>(customWindow.Icon);
                Assert.Equal(2, customFrame.PixelWidth);
                Assert.Equal(2, customFrame.PixelHeight);
            }
            finally
            {
                customWindow.Close();
            }

            await using DesktopBuiltHost suppressedHost = DesktopStartupBuilder.Build<NoIconDesktopStartup, NoIconAppStartup>();
            DesktopWindow suppressedWindow = suppressedHost.CreateWindow();
            try
            {
                Assert.Null(suppressedWindow.Icon);
            }
            finally
            {
                suppressedWindow.Close();
            }

            await using DesktopBuiltHost hostOverride = DesktopStartupBuilder.Build<NoIconDesktopStartup, NoIconAppStartup>(
                ["--icon=data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAADklEQVR4nGP4z8DAwMAAAggB/1f8p6QAAAAASUVORK5CYII="]
            );
            DesktopWindow overrideWindow = hostOverride.CreateWindow();
            try
            {
                BitmapFrame overrideFrame = Assert.IsAssignableFrom<BitmapFrame>(overrideWindow.Icon);
                Assert.Equal(2, overrideFrame.PixelWidth);
            }
            finally
            {
                overrideWindow.Close();
            }

            await using DesktopBuiltHost remoteHost = DesktopStartupBuilder.Build<RemoteThemedDesktopStartup, RemoteThemedAppStartup>(
                ["--server=https://remote.example.com"]
            );
            Assert.Equal(ColorName.NovaPurple, remoteHost.WebHost.ActiveTheme.Dark.Primary.Name);
            Assert.NotNull(remoteHost.WebHost.ActiveIcon);

            var iconTempDir = Path.Combine(Path.GetTempPath(), $"ne-desktop-icon-hash-{Guid.NewGuid():N}");
            try
            {
                _ = Directory.CreateDirectory(iconTempDir);
                var mutableIconPath = Path.Combine(iconTempDir, "app.png");
                WriteSolidPng(mutableIconPath, 2, 2, System.Windows.Media.Colors.Teal);

                await using DesktopBuiltHost iconHost = DesktopStartupBuilder.Build<NoIconDesktopStartup, NoIconAppStartup>(
                    configureOptions: opts => opts.Icon = mutableIconPath
                );

                var firstCached = DesktopIconLoader.EnsureToastIconFile(iconHost.WebHost, iconTempDir);
                Assert.NotNull(firstCached);
                Assert.True(File.Exists(firstCached));

                WriteSolidPng(mutableIconPath, 4, 4, System.Windows.Media.Colors.Coral);
                var secondCached = DesktopIconLoader.EnsureToastIconFile(iconHost.WebHost, iconTempDir);
                Assert.NotNull(secondCached);
                Assert.NotEqual(firstCached, secondCached);
                Assert.True(File.Exists(secondCached));
            }
            finally
            {
                DeleteTempDirectory(iconTempDir);
            }
        });

        AsyncOnlyDisposableProbe probe;
        using (DesktopBuiltHost syncDisposedHost = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>(
            configureServices: static services => _ = services.AddSingleton<AsyncOnlyDisposableProbe>()
        ))
        {
            await syncDisposedHost.StartAsync(TestContext.Current.CancellationToken);
            probe = syncDisposedHost.Services.GetRequiredService<AsyncOnlyDisposableProbe>();
        }

        Assert.True(probe.Disposed);
    }

    [Fact]
    public async Task WebView2RendersDemoIconsImagesUploadsDownloadsAndMaximizedFill()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ne-desktop-test-{Guid.NewGuid():N}");
        var userDataDir = Path.Combine(tempRoot, "userdata");
        var downloadsDir = Path.Combine(tempRoot, "downloads");
        var webRoot = Path.Combine(RepositoryPaths.Root(), "examples", "DemoApp.Web", "wwwroot");

        try
        {
            await RunOnStaDispatcherAsync(async () =>
            {
                await using DesktopBuiltHost host = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>(
                    configureOptions: options =>
                    {
                        options.WebRootPath = webRoot;
                        options.UserDataFolder = userDataDir;
                        options.DownloadMode = DesktopDownloadMode.Directory;
                        options.DownloadsDirectory = downloadsDir;
                        options.InitialWidth = 1440;
                        options.InitialHeight = 900;
                    },
                    configureServices: services => _ = services.AddSingleton<IUIContentProvider, TestProtectedContentProvider>()
                );

                DesktopWindow window = host.CreateWindow();
                List<Uri> externalLaunches = [];
                window.ConfigureBackgroundMode();
                window.ShellControl.ExternalUriLauncher = externalLaunches.Add;
                window.Show();

                try
                {
                    DesktopShellControl shell = window.ShellControl;

                    // 1. Home route, localized window title, Material Symbols font, dark/light theme bridge, iframe origin isolation, and non-user vs user-gesture external navigation gating.
                    await shell.OpenInitialPageAsync();

                    _ = await shell.WebView.CoreWebView2.CallDevToolsProtocolMethodAsync(
                        "Runtime.evaluate",
                        JsonSerializer.Serialize(new { expression = "window.location.href = 'https://example.invalid/auto'", userGesture = false })
                    );
                    await Task.Delay(250);
                    Assert.Empty(externalLaunches);

                    await WaitUntilAsync(shell, "document.fonts?.status === 'loaded' && document.querySelectorAll('[data-ui-id]').length > 10");

                    Assert.True(shell.IsDarkTheme);
                    Assert.False(string.IsNullOrWhiteSpace(window.Title));

                    _ = await shell.ExecuteScriptAsync(
                        """
                        (() => {
                            const frame = document.createElement('iframe');
                            frame.src = 'data:text/html,<script>window.chrome?.webview?.postMessage(JSON.stringify({type:"theme",dark:false}));</script>';
                            document.body.appendChild(frame);
                            return true;
                        })()
                        """
                    );
                    await Task.Delay(250);
                    Assert.True(shell.IsDarkTheme);

                    _ = await shell.ExecuteScriptAsync("(() => { window.location.href = 'https://example.invalid/outside'; return true; })()");
                    await Task.Delay(250);
                    var stayedOrigin = await shell.ExecuteScriptAsync("window.location.origin");
                    Assert.Contains("127.0.0.1", stayedOrigin, StringComparison.Ordinal);
                    Assert.Equal("https://example.invalid/outside", Assert.Single(externalLaunches).AbsoluteUri);

                    var iconCheckJson = await shell.ExecuteScriptAsync(
                        """
                        (() => {
                            const icons = [...document.querySelectorAll('.ui-icon')].filter(el => {
                                const r = el.getBoundingClientRect();
                                return r.width > 0 && r.height > 0 && getComputedStyle(el).visibility !== 'hidden';
                            });
                            if (icons.length === 0) return { ok: false, reason: 'no-visible-icon' };
                            const msIcon = icons.find(el => [...el.classList].some(c => c.includes('ms-'))) ?? icons[0];
                            const rect = msIcon.getBoundingClientRect();
                            const beforeFamily = getComputedStyle(msIcon, '::before').fontFamily;
                            return { ok: rect.width > 8 && rect.height > 8, count: icons.length, beforeFamily, width: rect.width, height: rect.height };
                        })()
                        """
                    );
                    using (JsonDocument iconDoc = JsonDocument.Parse(iconCheckJson))
                        Assert.True(iconDoc.RootElement.GetProperty("ok").GetBoolean(), iconCheckJson);

                    _ = await shell.ExecuteScriptAsync("document.documentElement.setAttribute('data-ui-theme', 'light')");
                    await WaitForConditionAsync(() => !shell.IsDarkTheme, TimeSpan.FromSeconds(4));

                    _ = await shell.ExecuteScriptAsync("document.documentElement.setAttribute('data-ui-theme', 'dark')");
                    await WaitForConditionAsync(() => shell.IsDarkTheme, TimeSpan.FromSeconds(4));

                    // 2. Static images (/images/*) + authenticated session content (/_ne/content/*).
                    await shell.NavigateAsync("/contents/image");
                    await WaitUntilAsync(
                        shell,
                        """
                        (() => {
                            const imgs = [...document.querySelectorAll('img')].filter(i => !i.src.includes('there-is-no-such-file'));
                            return imgs.length >= 4 && imgs.every(i => i.complete && i.naturalWidth > 0 && i.naturalHeight > 0);
                        })()
                        """
                    );

                    _ = await shell.ExecuteScriptAsync(
                        $$"""
                        (() => {
                            window.__protectedImgState = null;
                            const img = new Image();
                            img.onload = () => { window.__protectedImgState = { ok: img.naturalWidth === 2 && img.naturalHeight === 2, w: img.naturalWidth, h: img.naturalHeight }; };
                            img.onerror = () => { window.__protectedImgState = { ok: false, w: 0, h: 0 }; };
                            img.src = '/_ne/content/{{ProtectedImageKey}}';
                            return true;
                        })()
                        """
                    );
                    await WaitUntilAsync(shell, "window.__protectedImgState !== null");
                    var protectedLoadedJson = await shell.ExecuteScriptAsync("window.__protectedImgState");
                    using (JsonDocument protectedDoc = JsonDocument.Parse(protectedLoadedJson))
                        Assert.True(protectedDoc.RootElement.GetProperty("ok").GetBoolean(), protectedLoadedJson);

                    // 3. Multipart image upload via <input type="file"> on /inputs/image-input?tab=options -> server reads upload & updates all 3 preview variants.
                    await shell.NavigateAsync("/inputs/image-input?tab=options");
                    await WaitUntilAsync(shell, "document.querySelectorAll('input[type=\"file\"]').length >= 3");

                    _ = await shell.ExecuteScriptAsync(
                        """
                        (() => {
                            const pngBase64 = 'iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAADklEQVR4nGP4z8DAwMAAAggB/1f8p6QAAAAASUVORK5CYII=';
                            const binary = atob(pngBase64);
                            const bytes = new Uint8Array(binary.length);
                            for (let i = 0; i < binary.length; i++) bytes[i] = binary.charCodeAt(i);
                            const file = new File([bytes], 'tiny-sample.png', { type: 'image/png' });
                            const dt = new DataTransfer();
                            dt.items.add(file);
                            const input = document.querySelector('input[type="file"]');
                            input.files = dt.files;
                            input.dispatchEvent(new Event('change', { bubbles: true }));
                            return true;
                        })()
                        """
                    );

                    await WaitUntilAsync(
                        shell,
                        """
                        (() => {
                            const imgs = [...document.querySelectorAll('img')].filter(i => i.src.startsWith('data:image/png') || i.src.includes('/_ne/files/upload/'));
                            return imgs.length >= 2 && imgs.every(i => i.complete && i.naturalWidth === 2 && i.naturalHeight === 2);
                        })()
                        """
                    );

                    // 4. File download on /mechanisms/commands -> CoreWebView2.DownloadStarting -> file saved on disk.
                    TaskCompletionSource<DesktopDownloadCompletedEventArgs> downloadTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    void OnDownloadDone(object? sender, DesktopDownloadCompletedEventArgs args)
                    {
                        _ = downloadTcs.TrySetResult(args);
                    }

                    shell.DownloadCompleted += OnDownloadDone;
                    try
                    {
                        await shell.NavigateAsync("/mechanisms/commands");
                        await WaitUntilAsync(
                            shell,
                            """
                            (() => {
                                const buttons = [...document.querySelectorAll('button')];
                                return buttons.some(b => b.textContent?.toLowerCase().includes('download'));
                            })()
                            """
                        );

                        _ = await shell.ExecuteScriptAsync(
                            """
                            (() => {
                                const btn = [...document.querySelectorAll('button')].find(b => b.textContent?.toLowerCase().includes('download'));
                                btn?.click();
                                return Boolean(btn);
                            })()
                            """
                        );

                        DesktopDownloadCompletedEventArgs completed = await downloadTcs.Task.WaitAsync(TimeSpan.FromSeconds(10));
                        Assert.True(completed.Succeeded);
                        Assert.True(File.Exists(completed.ResultFilePath));
                        Assert.True(new FileInfo(completed.ResultFilePath).Length > 0);
                    }
                    finally
                    {
                        shell.DownloadCompleted -= OnDownloadDone;
                    }

                    // 5. KVA option cycle stability (0 px value-column jump) + maximized /screens/chat full-height fill.
                    await shell.NavigateAsync("/actions/button?tab=options");
                    await WaitUntilAsync(shell, "document.querySelectorAll('.ui-key-value-action__row').length > 4");

                    _ = await shell.ExecuteScriptAsync(
                        """
                        (() => {
                            window.__kvaCheck = null;
                            const clickableRow = [...document.querySelectorAll('.ui-key-value-action__row')].find(r => getComputedStyle(r).cursor === 'pointer');
                            if (!clickableRow) {
                                window.__kvaCheck = { ok: false, reason: 'no-clickable-row' };
                                return false;
                            }
                            const valCell = clickableRow.children[1];
                            const beforeLeft = valCell.getBoundingClientRect().left;
                            const beforeRight = valCell.getBoundingClientRect().right;
                            const beforeText = valCell.textContent;
                            clickableRow.click();
                            setTimeout(() => {
                                const afterLeft = valCell.getBoundingClientRect().left;
                                const afterRight = valCell.getBoundingClientRect().right;
                                const afterText = valCell.textContent;
                                window.__kvaCheck = {
                                    ok: Math.abs(afterRight - beforeRight) <= 1.0 && beforeText !== afterText,
                                    beforeText,
                                    afterText,
                                    leftDelta: Math.abs(afterLeft - beforeLeft),
                                    rightDelta: Math.abs(afterRight - beforeRight)
                                };
                            }, 300);
                            return true;
                        })()
                        """
                    );
                    await WaitUntilAsync(shell, "window.__kvaCheck !== null");
                    var kvaDeltaJson = await shell.ExecuteScriptAsync("window.__kvaCheck");
                    using (JsonDocument kvaDoc = JsonDocument.Parse(kvaDeltaJson))
                        Assert.True(kvaDoc.RootElement.GetProperty("ok").GetBoolean(), kvaDeltaJson);

                    await shell.NavigateAsync("/screens/chat");
                    window.WindowState = WindowState.Maximized;
                    await Task.Delay(250);

                    var chatFillJson = await shell.ExecuteScriptAsync(
                        """
                        (() => {
                            const region = document.querySelector('[data-ui-region="content"]');
                            const root = region?.querySelector(':scope > [data-ui-id]');
                            if (!region || !root) return { ok: false, gap: 999 };
                            const regionRect = region.getBoundingClientRect();
                            const rootRect = root.getBoundingClientRect();
                            const bottomGap = Math.abs(regionRect.bottom - rootRect.bottom);
                            return { ok: regionRect.height > 500 && bottomGap <= 2.0, regionHeight: regionRect.height, rootHeight: rootRect.height, bottomGap };
                        })()
                        """
                    );
                    using JsonDocument chatDoc = JsonDocument.Parse(chatFillJson);
                    Assert.True(chatDoc.RootElement.GetProperty("ok").GetBoolean(), chatFillJson);
                }
                finally
                {
                    window.Close();
                }
            });
        }
        finally
        {
            DeleteTempDirectory(tempRoot);
        }
    }

    [Fact]
    public async Task WebView2PassesVisualQaGeometryAndHoverAuditAcrossViewports()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ne-desktop-vqa-{Guid.NewGuid():N}");
        var userDataDir = Path.Combine(tempRoot, "userdata");
        var webRoot = Path.Combine(RepositoryPaths.Root(), "examples", "DemoApp.Web", "wwwroot");
        string[] routes = ["/", "/actions/button", "/actions/split-button", "/contents/image", "/inputs/file-input", "/inputs/image-input", "/screens/chat", "/screens/files"];

        try
        {
            await RunOnStaDispatcherAsync(async () =>
            {
                await using DesktopBuiltHost host = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>(
                    configureOptions: options =>
                    {
                        options.WebRootPath = webRoot;
                        options.UserDataFolder = userDataDir;
                        options.InitialWidth = 1440;
                        options.InitialHeight = 900;
                    }
                );

                DesktopWindow window = host.CreateWindow();
                window.ConfigureBackgroundMode();
                window.Show();

                try
                {
                    DesktopShellControl shell = window.ShellControl;

                    foreach (var route in routes)
                    {
                        await shell.NavigateAsync(route);
                        await WaitUntilAsync(shell, "document.fonts?.status === 'loaded' && document.querySelectorAll('[data-ui-id]').length > 6");

                        await VisualQaAudit.AssertRouteCleanAsync(shell, route, 1440, 900);
                        await VisualQaAudit.AssertRouteCleanAsync(shell, route, 390, 844);
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }
        finally
        {
            DeleteTempDirectory(tempRoot);
        }
    }

    [Fact]
    public async Task InProcessDesktopUsesHttp2InMemoryCacheAndZeroCopyLocalFileTransfers()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ne-desktop-h2-{Guid.NewGuid():N}");
        var userDataDir = Path.Combine(tempRoot, "userdata");
        var downloadsDir = Path.Combine(tempRoot, "downloads");
        var storageRoot = Path.Combine(tempRoot, "filestore");
        var localSourceFile = Path.Combine(tempRoot, "local-sample.bin");

        _ = Directory.CreateDirectory(tempRoot);
        var payload = new byte[16 * 1024];
        for (var i = 0; i < payload.Length; i++)
            payload[i] = (byte)((i * 31) & 0xFF);

        await File.WriteAllBytesAsync(localSourceFile, payload, TestContext.Current.CancellationToken);

        try
        {
            await using (DesktopBuiltHost defaultHost = DesktopStartupBuilder.Build<DemoDesktopTestStartup, DemoAppStartup>())
            {
                _ = Assert.IsType<InMemoryWebViewRenderCache>(defaultHost.Services.GetRequiredService<IWebViewRenderCache>());
                Assert.False(defaultHost.Services.GetRequiredService<IOptions<UIResponseCompressionOptions>>().Value.Enabled);

                UIFileOptions defaultFiles = defaultHost.Services.GetRequiredService<UIApplication>().Files;
                Assert.Equal(4L * 1024 * 1024 * 1024, defaultFiles.MaxFileSize);
                Assert.Equal(128, defaultFiles.MaxFilesPerSelection);
                Assert.Equal(16L * 1024 * 1024 * 1024, defaultFiles.MaxUploadBytesPerSession);
                Assert.Null(defaultFiles.MaxUploadBytesTotal);
                Assert.Null(defaultFiles.MaxDownloadBytesTotal);
            }

            _zeroCopyStorageRoot = storageRoot;

            await RunOnStaDispatcherAsync(async () =>
            {
                await using DesktopBuiltHost host = DesktopStartupBuilder.Build<ZeroCopyDesktopStartup, ZeroCopyAppStartup>(
                    configureOptions: options =>
                    {
                        options.UserDataFolder = userDataDir;
                        options.DownloadMode = DesktopDownloadMode.Directory;
                        options.DownloadsDirectory = downloadsDir;
                    }
                );

                UIFileOptions appFiles = host.Services.GetRequiredService<UIApplication>().Files;
                Assert.Equal(64L * 1024 * 1024, appFiles.MaxFileSize);
                Assert.Equal(4096L, appFiles.MaxUploadBytesPerSession);

                DesktopWindow window = host.CreateWindow();
                window.ConfigureBackgroundMode();
                window.Show();

                try
                {
                    DesktopShellControl shell = window.ShellControl;
                    await shell.OpenInitialPageAsync();
                    await WaitUntilAsync(shell, "document.querySelector('input[type=\"file\"]') !== null");

                    Assert.Equal("https", host.WebHost.BaseUri.Scheme);
                    Assert.Equal(host.WebHost.BaseUri, host.WebHost.BrowserBaseUri);

                    var protocolJson = await shell.ExecuteScriptAsync("({ scheme: window.location.protocol, hop: performance.getEntriesByType('navigation')[0]?.nextHopProtocol ?? '' })");
                    using (JsonDocument protoDoc = JsonDocument.Parse(protocolJson))
                    {
                        Assert.Equal("https:", protoDoc.RootElement.GetProperty("scheme").GetString());
                        Assert.Equal("h2", protoDoc.RootElement.GetProperty("hop").GetString());
                    }

                    // Attach a real OS file via CDP DOM.setFileInputFiles so WebView2 hands a CoreWebView2File with its disk path.
                    await AttachLocalFileViaCdpAsync(shell, localSourceFile);
                    _ = await shell.ExecuteScriptAsync("document.querySelector('input[type=\"file\"]').dispatchEvent(new Event('change', { bubbles: true }))");

                    await WaitUntilAsync(shell, "document.body.textContent?.includes('local-sample.bin:16384') === true");

                    // Zero bytes copied into StorageRoot, and the user's source file remains untouched on disk.
                    var storedFilesAfterUpload = Directory.Exists(storageRoot)
                        ? Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories)
                        : [];
                    Assert.Empty(storedFilesAfterUpload);
                    Assert.True(File.Exists(localSourceFile));

                    // Trigger streaming download producer -> delivered directly to targetPath without staging in StorageRoot.
                    TaskCompletionSource<DesktopDownloadCompletedEventArgs> downloadTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    void OnDownloadDone(object? sender, DesktopDownloadCompletedEventArgs args)
                    {
                        _ = downloadTcs.TrySetResult(args);
                    }

                    shell.DownloadCompleted += OnDownloadDone;
                    try
                    {
                        _ = await shell.ExecuteScriptAsync(
                            """
                            (() => {
                                const btn = [...document.querySelectorAll('button')].find(b => b.textContent?.includes('Export Stream'));
                                btn?.click();
                                return Boolean(btn);
                            })()
                            """
                        );

                        DesktopDownloadCompletedEventArgs completed = await downloadTcs.Task.WaitAsync(TimeSpan.FromSeconds(10));
                        Assert.True(completed.Succeeded);
                        Assert.Equal("Id,Name\n1,Alpha\n2,Beta\n", await File.ReadAllTextAsync(completed.ResultFilePath));

                        var storedFilesAfterDownload = Directory.Exists(storageRoot)
                            ? Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories)
                            : [];
                        Assert.Empty(storedFilesAfterDownload);
                    }
                    finally
                    {
                        shell.DownloadCompleted -= OnDownloadDone;
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }
        finally
        {
            _zeroCopyStorageRoot = null;
            DeleteTempDirectory(tempRoot);
        }
    }

    [Fact]
    public async Task DesktopShowsNativeSystemToastNotificationsTracksWindowVisibilityAndActivatesCommandOnClick()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ne-desktop-toast-{Guid.NewGuid():N}");
        var userDataDir = Path.Combine(tempRoot, "userdata");
        var appUserModelId = $"NE.Standard.Test.{Guid.NewGuid():N}";

        try
        {
            await RunOnStaDispatcherAsync(async () =>
            {
                await using DesktopBuiltHost host = DesktopStartupBuilder.Build<SystemNotificationDesktopStartup, SystemNotificationAppStartup>(
                    configureOptions: options =>
                    {
                        options.UserDataFolder = userDataDir;
                        options.WindowTitle = "NE.Standard Toast Test";
                        options.AppUserModelId = appUserModelId;
                    }
                );

                DesktopWindow window = host.CreateWindow();
                window.ConfigureBackgroundMode();
                var windowClosed = false;
                window.Closed += (_, _) => windowClosed = true;
                window.Show();

                try
                {
                    DesktopShellControl shell = window.ShellControl;
                    await shell.OpenInitialPageAsync();
                    await WaitUntilAsync(shell, "document.body.textContent?.includes('perm:Granted') === true && document.body.textContent?.includes('vis:True') === true");

                    Assert.True(shell.IsSurfaceVisible);

                    DesktopNotificationShownEventArgs? latestShown = null;
                    var shownCount = 0;
                    void OnSystemNotification(object? sender, DesktopNotificationShownEventArgs args)
                    {
                        latestShown = args;
                        shownCount++;
                    }

                    shell.SystemNotificationShown += OnSystemNotification;
                    try
                    {
                        // 1. While on-screen, When = WhenHidden renders an in-page toast instead of an OS notification.
                        _ = await shell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Notify Hidden')?.click()");
                        await WaitUntilAsync(shell, "document.querySelectorAll('.ui-notification').length >= 1");
                        Assert.Equal(0, shownCount);

                        // 2. While on-screen, When = Always displays a native Windows Toast notification with AUMID + PNG icon.
                        _ = await shell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Notify Always')?.click()");
                        await WaitForConditionAsync(() => shownCount == 1, TimeSpan.FromSeconds(4), () => $"shownCount={shownCount}, failure={shell.LastToastFailureReason}");

                        Assert.NotNull(latestShown);
                        Assert.Equal("Release #601", latestShown.Title);
                        Assert.Equal("All regions serving", latestShown.Body);
                        Assert.Equal("release", latestShown.Tag);
                        Assert.True(latestShown.Silent);

                        var iconFiles = Directory.GetFiles(userDataDir, "toast-icon-*.png");
                        _ = Assert.Single(iconFiles);

                        using (RegistryKey? regKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\AppUserModelId\" + appUserModelId))
                        {
                            Assert.NotNull(regKey);
                            Assert.Equal("NE.Standard Toast Test", regKey.GetValue("DisplayName") as string);
                            Assert.Equal(iconFiles[0], regKey.GetValue("IconUri") as string);
                        }

                        latestShown.Dismiss();

                        // 3. Minimizing the window flips IsSurfaceVisible -> false and server HasVisibleViewers -> false.
                        window.WindowState = WindowState.Minimized;
                        Assert.False(shell.IsSurfaceVisible);
                        await WaitUntilAsync(shell, "document.body.textContent?.includes('vis:False') === true");

                        // 4. While minimized, When = WhenHidden routes through native Windows Toast; Activate() restores window & runs [UICommand].
                        _ = await shell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Notify Hidden')?.click()");
                        await WaitForConditionAsync(() => shownCount == 2, TimeSpan.FromSeconds(6));

                        Assert.NotNull(latestShown);
                        Assert.Equal("Hidden Alert #602", latestShown.Title);
                        Assert.Equal("Window minimized", latestShown.Body);
                        Assert.Equal("hidden-release", latestShown.Tag);

                        latestShown.Activate();

                        Assert.Equal(WindowState.Normal, window.WindowState);
                        Assert.True(shell.IsSurfaceVisible);
                        await WaitUntilAsync(shell, "document.body.textContent?.includes('opened:602') === true && document.body.textContent?.includes('vis:True') === true");

                        // 5. Losing active window focus (IsSurfaceVisible = false while unminimized) also routes When = WhenHidden to OS Toast.
                        shell.IsSurfaceVisible = false;
                        await WaitUntilAsync(shell, "document.body.textContent?.includes('vis:False') === true");

                        _ = await shell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Notify Hidden')?.click()");
                        await WaitForConditionAsync(() => shownCount == 3, TimeSpan.FromSeconds(6));
                        latestShown.Dismiss();

                        // 6. Unsaved-work window close opens the localized in-page leave dialog (ui.leave.*) instead of a hardcoded OS MessageBox.
                        shell.IsSurfaceVisible = true;
                        _ = await shell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Mark Dirty')?.click()");
                        await WaitUntilAsync(shell, "document.documentElement.lang === 'ru' && window.__neStandardUIRuntime?.hasUnsavedCloseWork?.() === true");

                        window.WindowState = WindowState.Minimized;
                        window.Close();

                        await WaitUntilAsync(shell, "document.querySelector('.ui-leave-dialog:not([hidden])') !== null");
                        Assert.False(windowClosed);
                        Assert.Equal(WindowState.Normal, window.WindowState);

                        var dialogWordsJson = await shell.ExecuteScriptAsync(
                            """
                            (() => {
                                const dlg = document.querySelector('.ui-leave-dialog');
                                return {
                                    title: dlg?.querySelector('[data-ui-leave-part="title"]')?.textContent ?? '',
                                    stay: dlg?.querySelector('[data-ui-leave-part="stay"]')?.textContent ?? '',
                                    leave: dlg?.querySelector('[data-ui-leave-part="leave"]')?.textContent ?? ''
                                };
                            })()
                            """
                        );
                        using (JsonDocument wordsDoc = JsonDocument.Parse(dialogWordsJson))
                        {
                            Assert.Equal("Уйти без сохранения?", wordsDoc.RootElement.GetProperty("title").GetString());
                            Assert.Equal("Остаться", wordsDoc.RootElement.GetProperty("stay").GetString());
                            Assert.Equal("Уйти", wordsDoc.RootElement.GetProperty("leave").GetString());
                        }

                        _ = await shell.ExecuteScriptAsync("document.querySelector('[data-ui-leave-part=\"stay\"]')?.click()");
                        await WaitUntilAsync(shell, "document.querySelector('.ui-leave-dialog')?.hasAttribute('hidden') === true");
                        Assert.False(windowClosed);

                        window.Close();
                        await WaitUntilAsync(shell, "document.querySelector('.ui-leave-dialog:not([hidden])') !== null");
                        _ = await shell.ExecuteScriptAsync("document.querySelector('[data-ui-leave-part=\"leave\"]')?.click()");
                        await WaitForConditionAsync(() => windowClosed, TimeSpan.FromSeconds(4));
                    }
                    finally
                    {
                        shell.SystemNotificationShown -= OnSystemNotification;
                    }
                }
                finally
                {
                    if (!windowClosed)
                        window.Close();
                }
            });
        }
        finally
        {
            DesktopToastNotifier.UnregisterAndClearHistory(appUserModelId);
            using RegistryKey? cleanedKey = Registry.CurrentUser.OpenSubKey(@"Software\Classes\AppUserModelId\" + appUserModelId);
            Assert.Null(cleanedKey);
            DeleteTempDirectory(tempRoot);
        }
    }

    [Fact]
    public async Task DesktopWindowClosesCleanlyWhenWebViewDisposedOrDispatcherShutsDownDuringConfirmClose()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ne-desktop-close-{Guid.NewGuid():N}");
        var userDataDir = Path.Combine(tempRoot, "userdata");

        try
        {
            await using DesktopBuiltHost host = DesktopStartupBuilder.Build<SystemNotificationDesktopStartup, SystemNotificationAppStartup>(
                configureOptions: options =>
                {
                    options.UserDataFolder = userDataDir;
                    options.WindowTitle = "NE.Standard Shutdown Close Test";
                }
            );

            await RunOnStaDispatcherAsync(async () =>
            {
                DesktopWindow disposedFirstWindow = host.CreateWindow();
                disposedFirstWindow.ConfigureBackgroundMode();
                var firstClosed = false;
                disposedFirstWindow.Closed += (_, _) => firstClosed = true;
                disposedFirstWindow.Show();

                DesktopShellControl firstShell = disposedFirstWindow.ShellControl;
                await firstShell.OpenInitialPageAsync();
                _ = await firstShell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Mark Dirty')?.click()");
                await WaitUntilAsync(firstShell, "window.__neStandardUIRuntime?.hasUnsavedCloseWork?.() === true");

                // Simulate WPF HwndHost tearing down WebView2 before Window.Closed -> DesktopShellControl.Dispose() detaches COM handlers.
                firstShell.WebView.Dispose();
                disposedFirstWindow.Close();

                Assert.True(firstClosed);
                Assert.True(firstShell.IsDisposed);

                // Also start an asynchronous unsaved-work close right as the STA Dispatcher shuts down (the exact race from parallel test teardown).
                DesktopWindow shuttingDownWindow = host.CreateWindow();
                shuttingDownWindow.ConfigureBackgroundMode();
                shuttingDownWindow.Show();

                DesktopShellControl secondShell = shuttingDownWindow.ShellControl;
                await secondShell.OpenInitialPageAsync();
                _ = await secondShell.ExecuteScriptAsync("[...document.querySelectorAll('button')].find(b => b.textContent === 'Mark Dirty')?.click()");
                await WaitUntilAsync(secondShell, "window.__neStandardUIRuntime?.hasUnsavedCloseWork?.() === true");

                shuttingDownWindow.Close();
            });
        }
        finally
        {
            DeleteTempDirectory(tempRoot);
        }
    }

    private static async Task AttachLocalFileViaCdpAsync(DesktopShellControl shell, string filePath)
    {
        var docJson = await shell.WebView.CoreWebView2.CallDevToolsProtocolMethodAsync("DOM.getDocument", "{}");
        using JsonDocument doc = JsonDocument.Parse(docJson);
        var rootNodeId = doc.RootElement.GetProperty("root").GetProperty("nodeId").GetInt32();

        var queryJson = await shell.WebView.CoreWebView2.CallDevToolsProtocolMethodAsync(
            "DOM.querySelector",
            JsonSerializer.Serialize(new { nodeId = rootNodeId, selector = "input[type=\"file\"]" })
        );
        using JsonDocument queryDoc = JsonDocument.Parse(queryJson);
        var inputNodeId = queryDoc.RootElement.GetProperty("nodeId").GetInt32();

        _ = await shell.WebView.CoreWebView2.CallDevToolsProtocolMethodAsync(
            "DOM.setFileInputFiles",
            JsonSerializer.Serialize(new { files = new[] { filePath }, nodeId = inputNodeId })
        );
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

        Assert.True(predicate(), describeFailure?.Invoke() ?? "Timed out waiting for host condition.");
    }

    private static void DeleteTempDirectory(string path)
    {
        if (!Directory.Exists(path))
            return;

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch
        {
            // WebView2 child processes may release lock handles slightly after window disposal.
        }
    }

    private static void WriteSolidPng(string path, int width, int height, System.Windows.Media.Color color)
    {
        WriteableBitmap bitmap = new(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, palette: null);
        var pixels = new byte[width * height * 4];
        for (var i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = color.B;
            pixels[i + 1] = color.G;
            pixels[i + 2] = color.R;
            pixels[i + 3] = color.A;
        }

        bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        PngBitmapEncoder encoder = new();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using FileStream output = File.Create(path);
        encoder.Save(output);
    }

    private sealed class AsyncOnlyDisposableProbe : IAsyncDisposable
    {
        public bool Disposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RemoteThemedAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application
                .ConfigureTheme(static theme => theme.ConfigureDarkPalette(static p => p.WithPrimary(new ColorVariant(ColorName.NovaPurple))))
                .SetIcon("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAADklEQVR4nGP4z8DAwMAAAggB/1f8p6QAAAAASUVORK5CYII=");
        }
    }

    private sealed class RemoteThemedDesktopStartup : DesktopStartupBase<RemoteThemedAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
            => throw new InvalidOperationException("Remote desktop mode must not run server renderer registrations.");
    }

    private sealed class DemoDesktopTestStartup : DesktopStartupBase<DemoAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);

            _ = services.AddStandardRenderers();
            _ = services.AddCodeInput();
            _ = services.AddMaterialWebIcons(MaterialIconStyle.Fill | MaterialIconStyle.Outlined, DemoIcons.All());
        }
    }

    private sealed class CustomIconAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.SetIcon("data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAADklEQVR4nGP4z8DAwMAAAggB/1f8p6QAAAAASUVORK5CYII=");
        }
    }

    private sealed class CustomIconDesktopStartup : DesktopStartupBase<CustomIconAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class NoIconAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.SetNoIcon();
        }
    }

    private sealed class NoIconDesktopStartup : DesktopStartupBase<NoIconAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class ZeroCopyAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.AddFrameworkWords();
            _ = application.ConfigureFiles(files =>
            {
                files.StorageRoot = _zeroCopyStorageRoot;
                files.MaxFileSize = 64L * 1024 * 1024;
                files.MaxUploadBytesPerSession = 4096;
            });
            _ = application.Route<ZeroCopyView, ZeroCopyController>("/");
        }
    }

    private sealed class ZeroCopyDesktopStartup : DesktopStartupBase<ZeroCopyAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class ZeroCopyView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-zero-copy";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new FileInputComponent("picker").BindSelectionId(nameof(ZeroCopyController.SelectionId)))
                .AddChild(new TextComponent("summary").BindTitle(nameof(ZeroCopyController.Summary)).AsContent(TextComponent.TitleProperty))
                .AddChild(new ButtonComponent("export").SetTitle("Export Stream").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(ZeroCopyController.ExportStreamAsync)));
    }

    private sealed partial class ZeroCopyController : UIControllerBase
    {
        [RecursiveMember]
        public partial string? SelectionId { get; set; }

        [RecursiveMember]
        public partial string Summary { get; set; } = "idle";

        protected override void OnNotify(RecursiveChange change)
        {
            base.OnNotify(change);

            if (string.Equals(change.Path.ToString(), nameof(SelectionId), StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(SelectionId))
            {
                var captured = SelectionId;
                Context.Runtime.Start(ct => ReadUploadAsync(captured, ct));
            }
        }

        private async Task ReadUploadAsync(string selectionId, CancellationToken cancellationToken)
        {
            UIUploadSelection selection = await Context.Uploads.GetSelectionAsync(Context.Handle, selectionId, cancellationToken);
            if (selection.Files.Length == 0)
                return;

            UIUploadFile first = selection.Files[0];
            using MemoryStream copy = new();
            _ = await Context.Uploads.CopyToAsync(Context.Handle, first.FileId, copy, cancellationToken: cancellationToken);

            await Context.Runtime.InvokeAsync(() => Summary = $"{first.FileName}:{copy.Length}", cancellationToken);
        }

        [UICommand]
        public async Task<UICommandResult> ExportStreamAsync(CancellationToken cancellationToken)
        {
            var csvBytes = Encoding.UTF8.GetBytes("Id,Name\n1,Alpha\n2,Beta\n");
            _ = await Context.Downloads.DownloadAsync(
                Context.Handle,
                "streamed.csv",
                "text/csv",
                (output, ct) => output.WriteAsync(csvBytes, ct),
                cancellationToken
            );
            return UICommandResult.Ok();
        }
    }

    private sealed class TestProtectedContentProvider : IUIContentProvider
    {
        private static readonly byte[] PngBytes = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAADklEQVR4nGP4z8DAwMAAAggB/1f8p6QAAAAASUVORK5CYII="
        );

        public Task<UIContent?> ResolveAsync(UIContentRequest request, CancellationToken cancellationToken = default)
        {
            if (!string.Equals(request.Key, ProtectedImageKey, StringComparison.Ordinal))
                return Task.FromResult<UIContent?>(null);

            MemoryStream stream = new(PngBytes, writable: false);
            return Task.FromResult<UIContent?>(new UIContent
            {
                Content = stream,
                ContentType = "image/png",
                Immutable = true
            });
        }
    }

    private sealed class SystemNotificationAppStartup : UIStartupBase
    {
        protected override void ConfigureApplication(UIApplicationBuilder application)
        {
            ArgumentNullException.ThrowIfNull(application);
            _ = application.AddLocalizationSource(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
            {
                ["en"] = new Dictionary<string, string>(StringComparer.Ordinal),
                ["ru"] = new Dictionary<string, string>(StringComparer.Ordinal)
            });
            _ = application.AddFrameworkWords("ru");
            _ = application.Route<SystemNotificationTestView, SystemNotificationTestController>("/");
        }
    }

    private sealed class SystemNotificationDesktopStartup : DesktopStartupBase<SystemNotificationAppStartup>
    {
        protected override void ConfigureServices(IServiceCollection services)
        {
            ArgumentNullException.ThrowIfNull(services);
            _ = services.AddStandardRenderers();
        }
    }

    private sealed class SystemNotificationTestView : UIViewBase, IUIViewDefinition
    {
        public static string ViewKey => "desktop-system-notification";

        protected override IVisualComponent CreateContent()
            => new StackPanelComponent()
                .AddChild(new TextComponent("status").BindTitle(nameof(SystemNotificationTestController.Status)).AsContent(TextComponent.TitleProperty))
                .AddChild(new TextComponent("opened").BindTitle(nameof(SystemNotificationTestController.Opened)).AsContent(TextComponent.TitleProperty))
                .AddChild(new ButtonComponent("notify-always").SetTitle("Notify Always").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(SystemNotificationTestController.NotifyAlways)))
                .AddChild(new ButtonComponent("notify-hidden").SetTitle("Notify Hidden").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(SystemNotificationTestController.NotifyHidden)))
                .AddChild(new ButtonComponent("mark-dirty").SetTitle("Mark Dirty").AsContent(ButtonComponent.TitleProperty).OnClick(nameof(SystemNotificationTestController.MarkDirtyRussian)));
    }

    private sealed partial class SystemNotificationTestController : UIControllerBase
    {
        [RecursiveMember]
        public partial string Status { get; set; } = "init";

        [RecursiveMember]
        public partial string Opened { get; set; } = "none";

        protected override Task OnAttachedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
        {
            RefreshStatus();
            return Task.CompletedTask;
        }

        protected override Task OnVisibilityChangedAsync(bool wasVisible, CancellationToken cancellationToken)
        {
            RefreshStatus();
            return Task.CompletedTask;
        }

        private void RefreshStatus()
            => Status = $"perm:{Context.NotificationPermission}|vis:{HasVisibleViewers}";

        [UICommand]
        public static UICommandResult NotifyAlways()
            => UICommandResult.Ok(
            [
                new ShowSystemNotificationEffect("Release #601", "All regions serving")
                {
                    Tag = "release",
                    Silent = true,
                    When = UINotificationWhen.Always,
                    Action = new UINotificationAction("Open", nameof(OpenRelease), 601)
                }
            ]);

        [UICommand]
        public static UICommandResult NotifyHidden()
            => UICommandResult.Ok(
            [
                new ShowSystemNotificationEffect("Hidden Alert #602", "Window minimized")
                {
                    Tag = "hidden-release",
                    Silent = true,
                    When = UINotificationWhen.WhenHidden,
                    Action = new UINotificationAction("Open", nameof(OpenRelease), 602)
                }
            ]);

        [UICommand]
        public void OpenRelease(int release)
            => Opened = $"opened:{release}";

        [UICommand]
        public UICommandResult MarkDirtyRussian()
        {
            HoldsUnsavedWork = true;
            return UICommandResult.Ok([new SetLanguageEffect("ru")]);
        }
    }
}
