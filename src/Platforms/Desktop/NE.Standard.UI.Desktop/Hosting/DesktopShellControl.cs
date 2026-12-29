using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Primitives.Styling;

namespace NE.Standard.UI.Desktop.Hosting;

/// <summary>WPF control hosting a <see cref="WebView2"/> surface bound to a <see cref="DesktopWebHost"/>.</summary>
public sealed partial class DesktopShellControl : Border, IDisposable
{
    private const int HrErrorInvalidState = unchecked((int)0x8007139F);

    private const string ThemeBridgeScript = """
        (() => {
            if (window !== window.top) return;
            const media = window.matchMedia("(prefers-color-scheme: dark)");
            const report = () => {
                const attr = document.documentElement?.getAttribute("data-ui-theme") ?? "auto";
                const dark = attr === "dark" || (attr !== "light" && media.matches);
                window.chrome?.webview?.postMessage(JSON.stringify({ type: "theme", dark }));
            };
            const attach = () => {
                report();
                new MutationObserver(report).observe(document.documentElement, { attributes: true, attributeFilter: ["data-ui-theme"] });
            };
            if (document.documentElement) {
                attach();
            } else {
                document.addEventListener("DOMContentLoaded", attach, { once: true });
            }
            media.addEventListener("change", report);
        })();
        """;

    private static readonly TimeSpan CloseAckTimeout = TimeSpan.FromSeconds(4);

    private static readonly HashSet<string> AllowedEditMenuCommands =
    [
        with(StringComparer.OrdinalIgnoreCase),
        "cut",
        "copy",
        "paste",
        "pasteAndMatchStyle",
        "selectAll",
        "undo",
        "redo"
    ];

    private Task<CoreWebView2Environment>? _environmentTask;
    private Task? _initializationTask;
    private CoreWebView2? _attachedCore;
    private PendingNavigationRequest? _pendingNavigation;
    private PendingCloseRequest? _pendingCloseConfirmation;
    private DesktopToastNotifier? _toastNotifier;
    private string? _resolvedUserDataFolder;
    private long _navigationEpoch;
    private int _nextHostRequestId;
    private int _nextNotificationId;
    private volatile bool _disposed;

    /// <summary>Initializes a new <see cref="DesktopShellControl"/> bound to <paramref name="host"/>.</summary>
    public DesktopShellControl(DesktopWebHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        Host = host;
        IsDarkTheme = host.Options.DefaultThemeMode != UIThemeMode.Light;
        DocumentTitle = host.Options.WindowTitle;

        WebView = new WebView2
        {
            AllowExternalDrop = true,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        ApplyGroundColors();
        Child = WebView;
    }

    /// <summary>Occurs when the active page updates its <see cref="DocumentTitle"/>.</summary>
    public event EventHandler? TitleChanged;

    /// <summary>Occurs when the effective <see cref="IsDarkTheme"/> state changes on the page.</summary>
    public event EventHandler? ThemeChanged;

    /// <summary>Occurs when a file download initiated inside the shell finishes or fails.</summary>
    public event EventHandler<DesktopDownloadCompletedEventArgs>? DownloadCompleted;

    /// <summary>Occurs when the shell displays a native Windows system toast notification.</summary>
    public event EventHandler<DesktopNotificationShownEventArgs>? SystemNotificationShown;

    internal event EventHandler? WindowActivationRequested;

    internal string? LastToastFailureReason => _toastNotifier?.LastFailureReason;

    internal long NavigationEpoch => Volatile.Read(ref _navigationEpoch);

    internal TimeSpan UnsavedWorkTimeout { get; set; } = CloseAckTimeout;

    internal Func<string, string, string?>? SaveFileDialogPrompt { get; set; }

    internal Func<bool>? ConfirmCloseFallbackPrompt { get; set; }

    internal Action<Uri>? NotificationNavigationHandler { get; set; }

    internal Action<Uri>? ExternalUriLauncher { get; set; }

    internal bool SuppressToastPopups { get; set; }

    internal bool IsDisposed => _disposed;

    internal CoreWebView2? TryGetLiveCoreWebView2()
    {
        if (_disposed)
            return null;

        try
        {
            return WebView.CoreWebView2;
        }
        catch (Exception ex) when (ex is ObjectDisposedException or InvalidOperationException or COMException)
        {
            return null;
        }
    }

    /// <summary>Gets the backing <see cref="DesktopWebHost"/>.</summary>
    public DesktopWebHost Host { get; }

    /// <summary>Gets the underlying <see cref="WebView2"/> control.</summary>
    public WebView2 WebView { get; }

    /// <summary>Gets whether the active page currently resolves to the dark palette.</summary>
    public bool IsDarkTheme { get; private set; }

    /// <summary>Gets the latest document title reported by the page.</summary>
    public string DocumentTitle { get; private set; }

    /// <summary>Gets or sets whether the hosting desktop window is currently active and unminimized on screen.</summary>
    public bool IsSurfaceVisible
    {
        get;
        set
        {
            if (field == value)
                return;

            field = value;
            PostVisibilityState(value);
        }
    } = true;

    /// <summary>Initializes the WebView2 environment and starts the backing <see cref="DesktopWebHost"/> if needed.</summary>
    public Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _initializationTask ??= InitializeCoreAsync(cancellationToken);
    }

    /// <summary>Navigates to <see cref="DesktopHostOptions.InitialRoute"/> and waits for initial document load.</summary>
    public Task OpenInitialPageAsync(CancellationToken cancellationToken = default)
        => NavigateAsync(Host.Options.InitialRoute, cancellationToken);

    /// <summary>Navigates to <paramref name="route"/> on <see cref="DesktopWebHost.BrowserBaseUri"/> and waits for navigation completion.</summary>
    public async Task NavigateAsync(string route, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        await EnsureInitializedAsync(cancellationToken).ConfigureAwait(true);
        ObjectDisposedException.ThrowIf(_disposed, this);

        Uri target = Host.ResolveBrowserUri(route);
        CoreWebView2 core = WebView.CoreWebView2;
        await SeedLoopbackAuthCookieAsync(core).ConfigureAwait(true);
        ObjectDisposedException.ThrowIf(_disposed, this);

        PendingNavigationRequest current = new() { Arming = true };
        PendingNavigationRequest? previous = Interlocked.Exchange(ref _pendingNavigation, current);
        _ = previous?.Completion.TrySetCanceled(CancellationToken.None);

        using CancellationTokenRegistration registration = cancellationToken.Register(static state => ((PendingNavigationRequest)state!).Completion.TrySetCanceled(), current);

        try
        {
            core.Navigate(target.AbsoluteUri);
        }
        finally
        {
            current.Arming = false;
        }

        _ = await current.Completion.Task.ConfigureAwait(true);
    }

    /// <summary>Executes <paramref name="javaScript"/> inside the current page and returns the JSON-encoded result.</summary>
    public async Task<string> ExecuteScriptAsync(string javaScript)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(javaScript);
        await EnsureInitializedAsync().ConfigureAwait(true);
        ObjectDisposedException.ThrowIf(_disposed, this);
        return await WebView.CoreWebView2.ExecuteScriptAsync(javaScript).ConfigureAwait(true);
    }

    /// <summary>Checks whether the active page's leave guard currently reports unsaved work or pending commits.</summary>
    public Task<bool> HasUnsavedWorkAsync()
    {
        if (TryGetLiveCoreWebView2() is not { } core)
            return Task.FromResult(false);

        return EvaluateUnsavedWorkAsync(
            () => core.ExecuteScriptAsync("window.__neStandardUIRuntime?.hasUnsavedCloseWork?.() ?? (window.dispatchEvent(new Event('beforeunload', { cancelable: true })) === false)"),
            UnsavedWorkTimeout
        );
    }

    internal static async Task<bool> EvaluateUnsavedWorkAsync(Func<Task<string>> executeScriptAsync, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(executeScriptAsync);

        try
        {
            Task<string> scriptTask = executeScriptAsync();
            ObserveIgnoredScriptTask(scriptTask);
            var json = await scriptTask.WaitAsync(timeout).ConfigureAwait(true);
            return string.Equals(json, "true", StringComparison.Ordinal);
        }
        catch (TimeoutException)
        {
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static void ObserveIgnoredScriptTask(Task task)
        => _ = task.ContinueWith(static t => _ = t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

    /// <summary>Asks the active page to settle pending values and, if unsaved work remains, opens the framework's localized leave confirmation dialog.</summary>
    public async Task<bool> ConfirmCloseAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetLiveCoreWebView2() is null)
            return true;

        if (!await HasUnsavedWorkAsync().ConfigureAwait(true))
            return true;

        return await PromptConfirmCloseCoreAsync(cancellationToken).ConfigureAwait(true);
    }

    internal async Task<bool> PromptConfirmCloseCoreAsync(CancellationToken cancellationToken = default)
    {
        if (TryGetLiveCoreWebView2() is null)
            return true;

        var requestId = Interlocked.Increment(ref _nextHostRequestId);
        TaskCompletionSource ack = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingCloseRequest current = new(requestId, ack, completion);
        PendingCloseRequest? previous = Interlocked.Exchange(ref _pendingCloseConfirmation, current);
        _ = previous?.Completion.TrySetResult(false);

        using CancellationTokenRegistration registration = cancellationToken.Register(static state => ((TaskCompletionSource<bool>)state!).TrySetResult(false), completion);

        PostBridgeObject(new ConfirmCloseBridgeMessage("confirm-close", requestId));

        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task ackTimeout = Task.Delay(UnsavedWorkTimeout, timeoutCts.Token);
        Task first = await Task.WhenAny(ack.Task, completion.Task, ackTimeout).ConfigureAwait(true);

        if (ReferenceEquals(first, ackTimeout))
        {
            _ = Interlocked.CompareExchange(ref _pendingCloseConfirmation, null, current);

            if (cancellationToken.IsCancellationRequested)
                return false;

            return ConfirmCloseFallbackPrompt is { } prompt ? prompt() : PromptNativeUnsavedClose();
        }

        await timeoutCts.CancelAsync().ConfigureAwait(true);
        return await completion.Task.ConfigureAwait(true);
    }

    private bool PromptNativeUnsavedClose()
    {
        Window? owner = Window.GetWindow(this);
        var caption = !string.IsNullOrWhiteSpace(DocumentTitle) ? DocumentTitle : owner?.Title ?? "Close window";
        const string Message = "This page has unsaved changes that have not been saved. Close anyway?";

        MessageBoxResult answer = owner is { IsLoaded: true }
            ? MessageBox.Show(owner, Message, caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel)
            : MessageBox.Show(Message, caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);

        return answer == MessageBoxResult.OK;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _ = Interlocked.Exchange(ref _pendingNavigation, null)?.Completion.TrySetCanceled();
        _ = Interlocked.Exchange(ref _pendingCloseConfirmation, null)?.Completion.TrySetResult(true);

        if (Interlocked.Exchange(ref _attachedCore, null) is { } core)
            DetachCoreHandlers(core);

        _toastNotifier?.Dispose();
        _toastNotifier = null;
        WebView.Dispose();
    }

    internal Task<CoreWebView2Environment> WarmEnvironmentAsync()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _environmentTask ??= CreateEnvironmentAsync();
    }

    private async Task<CoreWebView2Environment> CreateEnvironmentAsync()
    {
        var userDataFolder = ResolveUserDataFolder(Host.Options);
        _ = Directory.CreateDirectory(userDataFolder);

        CoreWebView2EnvironmentOptions? environmentOptions = Host.Options.Mode == DesktopHostMode.InProcess
            ? new CoreWebView2EnvironmentOptions(additionalBrowserArguments: $"--ignore-certificate-errors-spki-list={DesktopLoopbackCertificate.Instance.SpkiSha256Base64}")
            : null;

        try
        {
            CoreWebView2Environment environment = await CoreWebView2Environment
                .CreateAsync(browserExecutableFolder: null, userDataFolder: userDataFolder, options: environmentOptions)
                .ConfigureAwait(true);
            _resolvedUserDataFolder = userDataFolder;
            return environment;
        }
        catch (COMException ex) when (string.IsNullOrWhiteSpace(Host.Options.UserDataFolder) && ex.HResult == HrErrorInvalidState)
        {
            var fallbackFolder = BuildFallbackInProcessUserDataFolder(Host.Options);
            _ = Directory.CreateDirectory(fallbackFolder);
            Host.LogHostWarning(typeof(DesktopShellControl).FullName!, $"Default WebView2 profile '{userDataFolder}' is locked with incompatible browser options; using '{fallbackFolder}'.", ex);

            CoreWebView2Environment fallbackEnvironment = await CoreWebView2Environment
                .CreateAsync(browserExecutableFolder: null, userDataFolder: fallbackFolder, options: environmentOptions)
                .ConfigureAwait(true);
            _resolvedUserDataFolder = fallbackFolder;
            return fallbackEnvironment;
        }
        catch (Exception ex)
        {
            Host.LogStartupError(typeof(DesktopShellControl).FullName!, "CreateWebView2Environment", ex);
            throw;
        }
    }

    internal static string ResolveUserDataFolder(DesktopHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!string.IsNullOrWhiteSpace(options.UserDataFolder))
            return Path.GetFullPath(options.UserDataFolder);

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = SanitizeWindowsFileName(options.WindowTitle, "NE.Standard");
        var modeSegment = options.Mode == DesktopHostMode.InProcess ? "inproc" : "remote";
        return Path.Combine(localAppData, appFolder, "WebView2", modeSegment);
    }

    private static string BuildFallbackInProcessUserDataFolder(DesktopHostOptions options)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = SanitizeWindowsFileName(options.WindowTitle, "NE.Standard");
        var modePrefix = options.Mode == DesktopHostMode.InProcess ? "inproc" : "remote";
        var instanceSegment = string.Create(CultureInfo.InvariantCulture, $"{modePrefix}-{Environment.ProcessId}");
        return Path.Combine(localAppData, appFolder, "WebView2", instanceSegment);
    }

    private void ApplyGroundColors()
    {
        UITheme theme = Host.ActiveTheme;
        UIColorPalette palette = IsDarkTheme ? theme.Dark : theme.Light;
        System.Drawing.Color bg = palette.Background.ToColor();

        Background = new SolidColorBrush(Color.FromRgb(bg.R, bg.G, bg.B));
        WebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(255, bg.R, bg.G, bg.B);
    }

    private async Task InitializeCoreAsync(CancellationToken cancellationToken)
    {
        Task hostStartTask = Host.StartAsync(cancellationToken);
        var hostStartAwaited = false;
        _ = hostStartTask.ContinueWith(
            t =>
            {
                AggregateException? aggregate = t.Exception;
                if (aggregate is not null && !Volatile.Read(ref hostStartAwaited) && !_disposed)
                    Host.LogStartupError(typeof(DesktopShellControl).FullName!, "StartAsync", aggregate.Flatten().InnerException ?? aggregate);
            },
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default
        );

        try
        {
            CoreWebView2Environment environment = await WarmEnvironmentAsync().ConfigureAwait(true);
            if (_disposed)
                return;

            await WebView.EnsureCoreWebView2Async(environment).ConfigureAwait(true);
            if (_disposed)
                return;

            CoreWebView2 core = WebView.CoreWebView2;
            core.Profile.PreferredColorScheme = Host.Options.DefaultThemeMode switch
            {
                UIThemeMode.Dark => CoreWebView2PreferredColorScheme.Dark,
                UIThemeMode.Light => CoreWebView2PreferredColorScheme.Light,
                _ => CoreWebView2PreferredColorScheme.Auto
            };

            CoreWebView2Settings settings = core.Settings;
            settings.IsStatusBarEnabled = false;
            settings.IsBuiltInErrorPageEnabled = false;
            settings.AreBrowserAcceleratorKeysEnabled = false;
            settings.IsZoomControlEnabled = false;
            settings.IsPinchZoomEnabled = false;
            settings.AreDevToolsEnabled = Host.Options.EnableDevTools;

            _ = await core.AddScriptToExecuteOnDocumentCreatedAsync(ThemeBridgeScript).ConfigureAwait(true);
            if (_disposed)
                return;

            _ = await core.AddScriptToExecuteOnDocumentCreatedAsync(BuildDesktopBridgeScript(Host.Options.Mode == DesktopHostMode.InProcess, IsSurfaceVisible)).ConfigureAwait(true);
            if (_disposed)
                return;

            Volatile.Write(ref hostStartAwaited, true);
            await hostStartTask.ConfigureAwait(true);
            if (_disposed)
                return;

            await SeedLoopbackAuthCookieAsync(core).ConfigureAwait(true);
            if (_disposed)
                return;

            await GrantNotificationPermissionsAsync(core).ConfigureAwait(true);
            if (_disposed)
                return;

            var userDataFolder = _resolvedUserDataFolder ?? ResolveUserDataFolder(Host.Options);
            DesktopToastNotifier notifier = new(Host, userDataFolder);
            AttachCoreHandlers(core);
            _toastNotifier = notifier;
            _attachedCore = core;

            if (_disposed)
            {
                if (Interlocked.Exchange(ref _attachedCore, null) is { } racedCore)
                    DetachCoreHandlers(racedCore);

                Interlocked.Exchange(ref _toastNotifier, null)?.Dispose();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !_disposed)
        {
            Host.LogStartupError(typeof(DesktopShellControl).FullName!, "InitializeShellControl", ex);
            throw;
        }
    }

    private async Task SeedLoopbackAuthCookieAsync(CoreWebView2 core)
    {
        if (!Host.IsStarted || Host.LoopbackAuthToken is not { } authToken)
            return;

        var authority = Host.BrowserBaseUri.GetLeftPart(UriPartial.Authority);
        List<CoreWebView2Cookie> existing = await core.CookieManager.GetCookiesAsync(authority).ConfigureAwait(true);
        for (var i = 0; i < existing.Count; i++)
        {
            if (string.Equals(existing[i].Name, Host.LoopbackAuthCookieName, StringComparison.Ordinal)
                && string.Equals(existing[i].Value, authToken, StringComparison.Ordinal))
            {
                return;
            }
        }

        SeedLoopbackAuthCookie(core);
        for (var attempt = 0; attempt < 10; attempt++)
        {
            List<CoreWebView2Cookie> updated = await core.CookieManager.GetCookiesAsync(authority).ConfigureAwait(true);
            for (var i = 0; i < updated.Count; i++)
            {
                if (string.Equals(updated[i].Name, Host.LoopbackAuthCookieName, StringComparison.Ordinal)
                    && string.Equals(updated[i].Value, authToken, StringComparison.Ordinal))
                {
                    return;
                }
            }

            await Task.Delay(10).ConfigureAwait(true);
        }
    }

    private void SeedLoopbackAuthCookie(CoreWebView2 core)
    {
        if (!Host.IsStarted || Host.LoopbackAuthToken is not { } authToken)
            return;

        CoreWebView2Cookie cookie = core.CookieManager.CreateCookie(Host.LoopbackAuthCookieName, authToken, Host.BrowserBaseUri.Host, "/");
        cookie.IsHttpOnly = true;
        cookie.IsSecure = true;
        cookie.SameSite = CoreWebView2CookieSameSiteKind.Strict;
        core.CookieManager.AddOrUpdateCookie(cookie);
    }

    private void AttachCoreHandlers(CoreWebView2 core)
    {
        core.NavigationStarting += OnNavigationStarting;
        core.ContentLoading += OnContentLoading;
        core.NavigationCompleted += OnNavigationCompleted;
        core.NewWindowRequested += OnNewWindowRequested;
        core.DocumentTitleChanged += OnDocumentTitleChanged;
        core.WebMessageReceived += OnWebMessageReceived;
        core.ContextMenuRequested += OnContextMenuRequested;
        core.DownloadStarting += OnDownloadStarting;
        core.PermissionRequested += OnPermissionRequested;
        core.NotificationReceived += OnNotificationReceived;
        core.ProcessFailed += OnProcessFailed;
    }

    private void DetachCoreHandlers(CoreWebView2 core)
    {
        DetachCoreHandler(core, this, static (c, s) => c.NavigationStarting -= s.OnNavigationStarting);
        DetachCoreHandler(core, this, static (c, s) => c.ContentLoading -= s.OnContentLoading);
        DetachCoreHandler(core, this, static (c, s) => c.NavigationCompleted -= s.OnNavigationCompleted);
        DetachCoreHandler(core, this, static (c, s) => c.NewWindowRequested -= s.OnNewWindowRequested);
        DetachCoreHandler(core, this, static (c, s) => c.DocumentTitleChanged -= s.OnDocumentTitleChanged);
        DetachCoreHandler(core, this, static (c, s) => c.WebMessageReceived -= s.OnWebMessageReceived);
        DetachCoreHandler(core, this, static (c, s) => c.ContextMenuRequested -= s.OnContextMenuRequested);
        DetachCoreHandler(core, this, static (c, s) => c.DownloadStarting -= s.OnDownloadStarting);
        DetachCoreHandler(core, this, static (c, s) => c.PermissionRequested -= s.OnPermissionRequested);
        DetachCoreHandler(core, this, static (c, s) => c.NotificationReceived -= s.OnNotificationReceived);
        DetachCoreHandler(core, this, static (c, s) => c.ProcessFailed -= s.OnProcessFailed);
    }

    private static void DetachCoreHandler(CoreWebView2 core, DesktopShellControl shell, Action<CoreWebView2, DesktopShellControl> detach)
    {
        try
        {
            detach(core, shell);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ObjectDisposedException)
        {
        }
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (Volatile.Read(ref _pendingNavigation) is { Arming: true, NavigationId: null } pending)
        {
            pending.NavigationId = e.NavigationId;
            pending.Arming = false;
        }

        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? targetUri))
            return;

        if (string.Equals(targetUri.Scheme, "about", StringComparison.OrdinalIgnoreCase) || IsSameOrigin(targetUri))
            return;

        e.Cancel = true;
        if (e.IsUserInitiated)
            OpenExternalUri(targetUri);
    }

    private bool IsSameOrigin(Uri uri)
        => Host.IsStarted && (DesktopWebHost.MatchesOrigin(uri, Host.BrowserBaseUri) || DesktopWebHost.MatchesOrigin(uri, Host.BaseUri));

    private void OpenExternalUri(Uri uri)
    {
        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, "mailto", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (ExternalUriLauncher is { } launcher)
        {
            launcher(uri);
            return;
        }

        _ = Process.Start(new ProcessStartInfo(uri.AbsoluteUri)
        {
            UseShellExecute = true
        });
    }

    private void OnContentLoading(object? sender, CoreWebView2ContentLoadingEventArgs e)
        => _ = AdvanceNavigationEpoch();

    internal long AdvanceNavigationEpoch()
        => Interlocked.Increment(ref _navigationEpoch);

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _ = Interlocked.Exchange(ref _pendingCloseConfirmation, null)?.Completion.TrySetResult(false);

        if (e.IsSuccess)
            PostVisibilityState(IsSurfaceVisible);

        CompletePendingNavigation(e.NavigationId, e.IsSuccess, e.WebErrorStatus, e.HttpStatusCode);
    }

    internal void CompletePendingNavigation(ulong navigationId, bool isSuccess, CoreWebView2WebErrorStatus errorStatus, int httpStatusCode)
    {
        PendingNavigationRequest? pending = Volatile.Read(ref _pendingNavigation);
        if (pending is null)
            return;

        if (pending.NavigationId is ulong expectedId && expectedId != navigationId)
            return;

        if (Interlocked.CompareExchange(ref _pendingNavigation, null, pending) != pending)
            return;

        if (isSuccess || errorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
            _ = pending.Completion.TrySetResult(isSuccess);
        else
            _ = pending.Completion.TrySetException(new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"WebView2 navigation failed with status '{errorStatus}' (HTTP {httpStatusCode}).")));
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
        => HandleProcessFailed(e.ProcessFailedKind);

    internal void HandleProcessFailed(CoreWebView2ProcessFailedKind kind)
    {
        InvalidOperationException failure = new($"WebView2 process failed with kind '{kind}'.");

        if (!IsTopLevelDocumentFatal(kind))
        {
            Host.LogHostWarning(typeof(DesktopShellControl).FullName!, $"Non-fatal WebView2 subprocess exited ('{kind}').", failure);
            return;
        }

        Host.LogStartupError(typeof(DesktopShellControl).FullName!, "WebView2ProcessFailed", failure);

        if (Interlocked.Exchange(ref _pendingCloseConfirmation, null) is { } pendingClose)
        {
            var allowClose = (ConfirmCloseFallbackPrompt ?? PromptNativeUnsavedClose)();
            _ = pendingClose.Completion.TrySetResult(allowClose);
        }

        _ = Interlocked.Exchange(ref _pendingNavigation, null)?.Completion.TrySetException(failure);
    }

    internal static bool IsTopLevelDocumentFatal(CoreWebView2ProcessFailedKind kind)
        => kind is CoreWebView2ProcessFailedKind.BrowserProcessExited or CoreWebView2ProcessFailedKind.RenderProcessExited;

    internal Task<bool> ArmPendingCloseConfirmationForTests()
    {
        var requestId = Interlocked.Increment(ref _nextHostRequestId);
        TaskCompletionSource ack = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        PendingCloseRequest current = new(requestId, ack, completion);
        _ = Interlocked.Exchange(ref _pendingCloseConfirmation, current)?.Completion.TrySetResult(false);
        return completion.Task;
    }

    internal Task<bool> ArmPendingNavigationForTests(ulong? navigationId)
    {
        PendingNavigationRequest current = new() { NavigationId = navigationId };
        _ = Interlocked.Exchange(ref _pendingNavigation, current)?.Completion.TrySetCanceled(CancellationToken.None);
        return current.Completion.Task;
    }

    private sealed class PendingNavigationRequest
    {
        public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ulong? NavigationId { get; set; }

        public bool Arming { get; set; }
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        e.Handled = true;
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? targetUri))
            return;

        if (IsSameOrigin(targetUri))
        {
            CoreWebView2 core = WebView.CoreWebView2;
            SeedLoopbackAuthCookie(core);
            core.Navigate(targetUri.AbsoluteUri);
        }
        else if (e.IsUserInitiated)
        {
            OpenExternalUri(targetUri);
        }
    }

    private void OnDocumentTitleChanged(object? sender, object e)
    {
        var title = TryGetLiveCoreWebView2()?.DocumentTitle;
        DocumentTitle = string.IsNullOrWhiteSpace(title) ? Host.Options.WindowTitle : title;
        TitleChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnContextMenuRequested(object? sender, CoreWebView2ContextMenuRequestedEventArgs e)
    {
        CoreWebView2ContextMenuTarget target = e.ContextMenuTarget;
        if (!target.IsEditable && !target.HasSelection)
        {
            if (!Host.Options.EnableDevTools)
            {
                e.Handled = true;
                return;
            }

            FilterContextMenuItems(e.MenuItems, allowEdit: false, allowInspect: true);
            if (e.MenuItems.Count == 0)
                e.Handled = true;

            return;
        }

        FilterContextMenuItems(e.MenuItems, allowEdit: true, allowInspect: Host.Options.EnableDevTools);
    }

    private static void FilterContextMenuItems(IList<CoreWebView2ContextMenuItem> items, bool allowEdit, bool allowInspect)
    {
        for (var i = items.Count - 1; i >= 0; i--)
        {
            CoreWebView2ContextMenuItem item = items[i];
            var keep = (allowEdit && AllowedEditMenuCommands.Contains(item.Name))
                || (allowInspect && string.Equals(item.Name, "inspectElement", StringComparison.OrdinalIgnoreCase));

            if (!keep)
                items.RemoveAt(i);
        }
    }
}
