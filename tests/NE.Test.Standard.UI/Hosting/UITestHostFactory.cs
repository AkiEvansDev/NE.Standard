using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Application;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Views;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Runtime;
using NE.Standard.UI.Shell.Hosting;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Shell.Updates.Server;
using NE.Standard.UI.Testing;
using Xunit;

namespace NE.Test.Standard.UI.Hosting;

internal static class UITestHostFactory
{
    public static UITestHost CreateRuntimeTestHost(Action<UIApplicationBuilder>? configureApplication = null, Action<IServiceCollection>? configureServices = null)
        => Create(
            configureServices: services =>
            {
                _ = services.AddTransient(_ => new UIHostRuntimeScenarioController());
                configureServices?.Invoke(services);
                // Only the scenario route the test attaches to needs compiling among the shared runtime routes.
                services.TryAddSingleton(new UIPlatformDefaults { DefaultViewCompilationMode = UIViewCompilationMode.Lazy });
            },
            configureApplication: application =>
            {
                configureApplication?.Invoke(application);

                _ = application.Route<UIHostRuntimeScenarioView, UIHostRuntimeScenarioController>("/runtime-scenario");

                _ = application.Route<UITestResolvableItemsViewRuntimeView, UIHostRuntimeScenarioController>("/runtime-resolvable-items-view");

                _ = application.Route<UITestTemplateKeyItemsView, UIHostRuntimeScenarioController>("/runtime-template-key-items");

                _ = application.Route<UITestSwappableItemsView, UIHostRuntimeScenarioController>("/runtime-swappable-items");

                _ = application.Route<UITestNestedStaticItemsView, UIHostRuntimeScenarioController>("/runtime-nested-static-items");

                _ = application.Route<UITestDeepItemsView, UIHostRuntimeScenarioController>("/runtime-deep-items");

                _ = application.Route<UITestItemValueView, UIHostRuntimeScenarioController>("/runtime-item-value");

                _ = application.Route<UITestRowSharedValueView, UIHostRuntimeScenarioController>("/runtime-row-shared-value");

                _ = application.Route<UITestTabsViewView, UIHostRuntimeScenarioController>("/runtime-tabs-view");

                _ = application.Route<UITestFormattedInputView, UIHostRuntimeScenarioController>("/runtime-formatted-input");

                _ = application.Route<UITestItemSourceRuntimeView, UIHostRuntimeScenarioController>("/runtime-item-source");

                _ = application.Route<UITestOnSubmitFormView, UIHostRuntimeScenarioController>("/runtime-on-submit-form");

                _ = application.Route<UITestVariantCollectionItemsView, UIHostRuntimeScenarioController>("/runtime-variant-collection-items");
                _ = application.Route<UITestFeedView, UIHostRuntimeScenarioController>("/runtime-feed");
                _ = application.Route<UITestVariantMenuItemsView, UIHostRuntimeScenarioController>("/runtime-variant-menu-items");
                _ = application.Route<UITestCompositeSlotCollectionView, UIHostRuntimeScenarioController>("/runtime-composite-slot-collection");
                _ = application.Route<UITestTableCellCollectionView, UIHostRuntimeScenarioController>("/runtime-table-cell-collection");
                _ = application.Route<UITestItemMoveView, UIHostRuntimeScenarioController>("/runtime-item-move");

                _ = application.Route<UITestItemsByKeyView, UIHostRuntimeScenarioController>("/runtime-items-by-key");
            }
        );

    /// <summary>
    /// The test startup's host, built as NE.Standard.UI.Testing builds an application's: no platform, the scheduler parked; the host's
    /// log, which a controller's context logs to as well, goes to <paramref name="logger"/> where one is given.
    /// </summary>
    public static UITestHost Create(Action<IServiceCollection>? configureServices = null, Action<UIApplicationBuilder>? configureApplication = null, ILogger<UIHost>? logger = null)
    {
        UITestBuiltHost built = UITestHostBuilder.Build<UITestStartup>(
            beforeStartup: null,
            services =>
            {
                _ = services.AddSingleton(logger ?? new NoopLogger());
                configureServices?.Invoke(services);
                // Direct Create callers exercise server startup behaviour, where routes compile eagerly unless configured otherwise.
                services.TryAddSingleton(new UIPlatformDefaults { DefaultViewCompilationMode = UIViewCompilationMode.Startup });
            },
            configureApplication
        );

        return new UITestHost
        {
            Services = built.Services,
            Application = built.Application,
            Host = (UIHost)built.Host
        };
    }

    public static Task<RuntimeResolution> AttachRuntimeAsync(UITestHost testHost)
        => AttachRuntimeAsync(testHost.Host, "/runtime-scenario", "tab-1");

    public static async Task<RuntimeResolution> AttachRuntimeAsync(UIHost host, string route, string clientWindowId, string credential = "authenticated")
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        ArgumentException.ThrowIfNullOrWhiteSpace(clientWindowId);

        UIViewResolution view = await host.ResolveViewAsync(
            new UINavigationRequest
            {
                Route = route
            },
            new UserSessionInitData
            {
                ConnectionId = Guid.NewGuid().ToString("N"),
                ClientWindowId = clientWindowId,
                Credential = credential
            },
            cancellationToken: TestContext.Current.CancellationToken
        ).ConfigureAwait(false);

        return await host.AttachRuntimeAsync(view, clientWindowId, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Attaches a tab at <paramref name="navigation"/> as the connection <paramref name="instanceId"/> (a fresh one where none is
    /// given), keyed by <paramref name="pageId"/> where a page's render prepared the runtime.
    /// </summary>
    public static async Task<RuntimeResolution> AttachRuntimeAsync(UIHost host, UINavigationRequest navigation, string clientWindowId, string? instanceId = null, string? pageId = null, CancellationToken? cancellationToken = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(navigation);

        CancellationToken token = cancellationToken ?? TestContext.Current.CancellationToken;
        UIViewResolution view = await host.ResolveViewAsync(navigation, UITestData.AuthenticatedSession(clientWindowId), cancellationToken: token).ConfigureAwait(false);

        UIInstance instance = new()
        {
            Id = instanceId ?? Guid.NewGuid().ToString("N"),
            WindowId = clientWindowId,
            Navigation = view.Navigation,
            PageId = pageId
        };

        return await host.AttachRuntimeAsync(view, instance, token).ConfigureAwait(false);
    }

    public static UIHostRuntimeScenarioController GetScenarioController(RuntimeResolution resolution)
    {
        Assert.NotNull(resolution.Runtime);

        return Assert.IsType<UIHostRuntimeScenarioController>(resolution.Runtime.Controller);
    }

    public static CompiledUIEvent GetEvent(CompiledView view, string command)
    {
        CompiledUIEvent[] events =
        [
            .. view.Events.All.Where(compiledEvent => compiledEvent.Command == command)
        ];

        return Assert.Single(events);
    }

    /// <summary>The one two-way input value binding a view holds.</summary>
    public static CompiledUIBinding GetInputValueBinding(CompiledView view)
        => Assert.Single(view.Bindings.All, static binding => binding.Kind == CompiledUIBindingKind.ComponentProperty && binding.Address.Property == IInputComponent.ValueProperty && binding.Mode == UIBindingMode.TwoWay);

    /// <summary>
    /// Flushes a runtime as the host's explicit flush does — to every page attached now, through its send queue — and answers what it
    /// drained; for a runtime no page handle reaches yet, a render's own.
    /// </summary>
    public static Task<ServerChangeSet> FlushRuntimeAsync(IUIRuntime runtime)
        => ((IUIRuntimeConnectionUpdater)runtime).FlushAndSendAsync(TestContext.Current.CancellationToken);

    public static void AssertContainsValueUpdate(ServerChangeSet changes, object? value)
    {
        ServerValueUIUpdate[] updates = [.. changes.Updates.OfType<ServerValueUIUpdate>()];

        Assert.NotEmpty(updates);
        Assert.Contains(updates, update => Equals(update.Value, value));
    }

    private sealed class NoopLogger : ILogger<UIHost>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
    }
}
