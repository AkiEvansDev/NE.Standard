using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Desktop.Hosting;
using NE.Standard.UI.Server.Hosting;
using NE.Standard.UI.Server.Logging;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Abstractions.Rendering;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;

namespace NE.Standard.UI.Desktop.Startup;

/// <summary>Base class for configuring a WebView2 desktop application backed by <typeparamref name="TStartup"/>.</summary>
public abstract class DesktopStartupBase<TStartup> : WebStartupBase<TStartup>
    where TStartup : UIStartupBase, new()
{
    private const long DefaultDesktopMaxFileBytes = 4L * 1024 * 1024 * 1024;
    private const long DefaultDesktopSessionTransferBytes = 16L * 1024 * 1024 * 1024;
    private const int DefaultDesktopMaxFilesPerSelection = 128;

    /// <summary>Configures desktop host options such as window size, title, mode, and static asset paths.</summary>
    protected internal virtual void ConfigureHost(DesktopHostOptions options)
        => ArgumentNullException.ThrowIfNull(options);

    /// <inheritdoc />
    protected override void RegisterRenderCache(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton<IWebViewRenderCache, InMemoryWebViewRenderCache>();
    }

    /// <inheritdoc />
    protected override UIPlatformDefaults CreatePlatformDefaults(IServiceProvider provider)
    {
        UIPlatformDefaults defaults = base.CreatePlatformDefaults(provider);

        return new UIPlatformDefaults
        {
            ReportMissingWords = defaults.ReportMissingWords,
            ReportsToPage = defaults.ReportsToPage,
            DefaultViewCompilationMode = defaults.DefaultViewCompilationMode,
            ConfigureDefaultFiles = SeedDesktopFileDefaults
        };
    }

    internal static (UITheme Theme, string? Icon) ReadShellDefaults()
        => UIStartupBuilder.ReadShellDefaults<TStartup>();

    internal void ConfigureDesktop(IServiceCollection services, DesktopHostOptions options, DesktopRemoteApplicationDefaults remoteDefaults)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(remoteDefaults);

        if (options.Mode == DesktopHostMode.InProcess)
        {
            // Loopback over localhost gains nothing from Brotli/Gzip and saves cold-start asset precompression CPU.
            _ = services.Configure<UIResponseCompressionOptions>(static compression => compression.Enabled = false);
            Configure(services);
        }
        else
        {
            _ = services.AddSingleton(remoteDefaults);
            UIStartupBuilder.ConfigureLogging<TStartup>(services);
            UIConsoleLoggerRegistration.EnsureConsoleProviderIfEnabled(services);
        }
    }

    private static void SeedDesktopFileDefaults(UIFileOptions files)
    {
        files.MaxFileSize = DefaultDesktopMaxFileBytes;
        files.MaxFilesPerSelection = DefaultDesktopMaxFilesPerSelection;
        files.MaxUploadBytesPerSession = DefaultDesktopSessionTransferBytes;
        files.MaxUploadBytesTotal = null;
        files.MaxDownloadBytesPerSession = DefaultDesktopSessionTransferBytes;
        files.MaxDownloadBytesTotal = null;
    }
}
