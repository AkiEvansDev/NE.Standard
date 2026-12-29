using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Abstractions.Styling.Theme;
using NE.Standard.UI.Application;
using NE.Standard.UI.Files;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Logging;
using NE.Standard.UI.Security;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Services;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates;

namespace NE.Standard.UI.Startup;

/// <summary>
/// Base class for configuring UI services, application routes, persistence, localization, and theme tokens.
/// </summary>
public abstract class UIStartupBase
{
    /// <summary>
    /// Runs startup configuration, applies default services, and validates required UI services.
    /// </summary>
    public void Configure(IServiceCollection services)
        => Configure(services, configureApplication: null);

    /// <summary>
    /// Runs startup configuration as <see cref="Configure(IServiceCollection)"/> does, then <paramref name="configureApplication"/> on
    /// the application builder before it is built.
    /// </summary>
    internal void Configure(IServiceCollection services, Action<UIApplicationBuilder>? configureApplication)
    {
        UIApplicationBuilder application = new();

        Configure(services, application);
        configureApplication?.Invoke(application);

        UILoggingRegistration.Register(services, application.BuildLoggingOptions());

        // Built in the host's own container, on first resolve: a provider built here would construct every singleton the build touches a second time.
        _ = services.AddSingleton(application.Build);
        _ = services.AddSingleton<IUIHost, UIHost>();
        AddHostServices(services, static provider => (UIHost)provider.GetRequiredService<IUIHost>());
    }

    internal (UITheme Theme, string? Icon) ReadShellDefaults()
    {
        UIApplicationBuilder application = new();
        ConfigureApplication(application);
        return application.BuildShellDefaults();
    }

    internal UILoggingOptions ReadLoggingDefaults()
    {
        UIApplicationBuilder application = new();
        ConfigureApplication(application);
        return application.BuildLoggingOptions();
    }

    /// <summary>Registers what the host itself serves, read from <paramref name="host"/>.</summary>
    private static void AddHostServices(IServiceCollection services, Func<IServiceProvider, UIHost> host)
    {
        // The host holds the runtimes a session's end has to reach, so it is what ends one.
        _ = services.AddSingleton<IUISessions>(host);
        // The host's too: its runtimes are what a topic and a user's pages are.
        _ = services.AddSingleton<IUIBroadcast>(provider => host(provider).Broadcast);
        // And a user's notification: it reaches the pages a broadcast to the user would.
        _ = services.AddSingleton<IUINotifier>(provider => host(provider).Broadcast);
    }

    internal void Configure(IServiceCollection services, UIApplicationBuilder application)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(application);

        ConfigureServices(services);
        ConfigureApplication(application);
        ConfigureDefaults(services);
        ValidateRequiredServices(services);
    }

    /// <summary>
    /// Configures dependency injection services for the UI application.
    /// </summary>
    protected virtual void ConfigureServices(IServiceCollection services)
        => ArgumentNullException.ThrowIfNull(services);

    /// <summary>
    /// Configures UI application routes, persistence, localization, and theme tokens.
    /// </summary>
    protected virtual void ConfigureApplication(UIApplicationBuilder application)
        => ArgumentNullException.ThrowIfNull(application);

    private static void ConfigureDefaults(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(static provider => provider.GetRequiredService<UIApplication>().Sessions);
        services.TryAddSingleton(static provider => provider.GetRequiredService<UIApplication>().Security);
        services.TryAddSingleton<IUserSessionStore, UserSessionMemoryStore>();
        services.TryAddSingleton<IUIFileStore, FileSystemUIFileStore>();
        services.TryAddSingleton<IUIUploadService, StandardUploadService>();
        services.TryAddSingleton<IUIDownloadStager, StandardDownloadStager>();
        services.TryAddSingleton<IUserSessionResolver, StoredUserSessionResolver>();
        services.TryAddSingleton<IUserClaimsMapper, StandardUserClaimsMapper>();
        services.TryAddSingleton<IUIAuthorizationService, StandardAuthorizationService>();
        services.TryAddSingleton<IUISignInAttemptLimiter, StandardSignInAttemptLimiter>();
        services.TryAddSingleton<IUICommandRateLimiter, StandardCommandRateLimiter>();
        services.TryAddSingleton<IResolveExceptionViewHandler, StandardResolveExceptionViewHandler>();

        // The application's own collector, so a test or a page reads what the translator records; resolves to nothing while
        // the report is off.
        services.TryAddSingleton(static provider => provider.GetRequiredService<UIApplication>().MissingWords!);
    }

    private static void ValidateRequiredServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = ServiceRequirement.Validate(services)
            .Required<IUserSessionStore>()
            .Required<IUIFileStore>()
            .Required<IUserSessionResolver>()
            .Required<IUserClaimsMapper>()
            .Required<IUIAuthorizationService>()
            .Required<IUISignInAttemptLimiter>()
            .Required<IUICommandRateLimiter>()
            .Required<IResolveExceptionViewHandler>()
            .Required<IUIUpdateSink>()
            .Required<IUIDownloadStager>()
            .Required<IUIUploadService>();
    }
}
