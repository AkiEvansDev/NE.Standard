using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NE.Standard.UI.Application;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Security;
using NE.Standard.UI.Shell.Files;
using NE.Standard.UI.Shell.Security;
using NE.Standard.UI.Shell.Services;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates;
using NE.Standard.UI.Startup;

namespace NE.Test.Standard.UI.Hosting;

internal sealed class UITestStartup : UIStartupBase
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        services.TryAddSingleton<IUIAuthorizationService, StandardAuthorizationService>();
        services.TryAddSingleton<IUserSessionResolver, UITestSessionResolver>();

        services.TryAddSingleton<UITestUpdateSink>();
        services.TryAddSingleton<IUIUpdateSink>(static provider => provider.GetRequiredService<UITestUpdateSink>());

        services.TryAddSingleton<UITestDownloadStager>();
        services.TryAddSingleton<IUIDownloadStager>(static provider => provider.GetRequiredService<UITestDownloadStager>());

        services.TryAddSingleton<UITestUploadService>();
        services.TryAddSingleton<IUIUploadService>(static provider => provider.GetRequiredService<UITestUploadService>());

        _ = services.AddTransient(_ => new UITestController());
    }

    protected override void ConfigureApplication(UIApplicationBuilder application)
    {
        _ = application.Route<UITestRuntimeView, UITestController>("/runtime");

        _ = application.Route<UITestRuntimeView, UITestController>("/runtime-twin");

        // One parameter is part of the address, so two values of it are two runtimes; the others are not.
        _ = application.Route<UITestRuntimeView, UITestController>(
            "/runtime-identity",
            route => route.Identity("id")
        );

        _ = application.Route<UITestKeyValueActionRowClickView, UITestController>("/key-value-action-row-click");

        _ = application.Route<UITestStaticView, UITestSlowInitController>("/runtime-slow-init");
        _ = application.Route<UITestStaticView, UITestLifecycleController>("/runtime-lifecycle");
        _ = application.Route<UITestResponsiveView, UITestResponsiveController>("/runtime-responsive");

        _ = application.Route<UITestStaticView>("/static", route => route.AllowAnonymous());
        _ = application.Route<UITestLoginView>("/login", route => route.AllowAnonymous());
        _ = application.Route<UITestInteractionView>("/interaction", route => route.AllowAnonymous());
        _ = application.Route<UITestAddOnEffectView>("/add-on-effect", route => route.AllowAnonymous());
        // Lazy: this view is meant to fail compilation, and at startup that failure is the whole test host's.
        _ = application.Route<UITestRefusedEffectView>("/refused-effect", route => route.AllowAnonymous().CompilationMode(UIViewCompilationMode.Lazy));
        _ = application.Route<UITestItemsViewRulesView>("/items-view-rules", route => route.AllowAnonymous());
    }
}
