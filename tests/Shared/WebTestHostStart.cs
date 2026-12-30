using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
using NE.Standard.UI.Web.Rendering;
using NE.Standard.UI.Web.Startup;

namespace NE.Test.Standard.UI.Shared;

/// <summary>
/// Builds and starts a test web app on a TestServer, seeds it with sessions and connects to its hub, for endpoint tests that talk to
/// the real hosting pipeline; linked into every test project that boots one.
/// </summary>
internal static partial class WebTestHostStart
{
    private static readonly Uri HubAddress = new("http://localhost/_ne/hub");

    /// <summary>
    /// An app of <typeparamref name="TWebStartup"/> on a TestServer, routing on: <paramref name="beforeStartup"/> registers ahead of the
    /// framework's own registrations, which only add what is missing, <paramref name="services"/> after them, and
    /// <paramref name="pipeline"/> puts the host's own middleware ahead of routing.
    /// </summary>
    public static WebApplication Build<TWebStartup, TUIStartup>(WebApplicationOptions? options = null, Action<IServiceCollection>? beforeStartup = null, Action<IServiceCollection>? services = null, Action<WebApplication>? pipeline = null)
        where TWebStartup : WebStartupBase<TUIStartup>, new()
        where TUIStartup : UIStartupBase, new()
    {
        WebApplicationBuilder builder = options is null ? WebApplication.CreateSlimBuilder() : WebApplication.CreateSlimBuilder(options);

        _ = builder.Logging.ClearProviders();
        _ = builder.WebHost.UseTestServer();

        // A long-polling connection not polled again within the 15-s default is dropped, and a loaded runner's whole test run can
        // stall a poll that long: no test here is about the idle timeout.
        _ = builder.Services.Configure<ConnectionOptions>(static connections => connections.DisconnectTimeout = TimeSpan.FromMinutes(2));
        TrackHubConnections(builder.Services);
        _ = builder.Services.AddSingleton<IsolatedRenderCacheDirectory>();
        _ = builder.Services.AddSingleton<IPostConfigureOptions<WebViewRenderCacheOptions>>(static provider => provider.GetRequiredService<IsolatedRenderCacheDirectory>());

        beforeStartup?.Invoke(builder.Services);
        WebStartupBuilder.Configure<TWebStartup, TUIStartup>(builder.Services);
        services?.Invoke(builder.Services);

        WebApplication app = builder.Build();

        pipeline?.Invoke(app);
        _ = app.UseRouting();

        return app;
    }

    /// <summary>Maps the framework's endpoints and starts the app; with a secret, a session for it is stored in <paramref name="language"/>.</summary>
    public static async Task StartAsync(WebApplication app, string? sessionSecret = null, string language = "en")
    {
        ArgumentNullException.ThrowIfNull(app);

        _ = app.MapStandardUIWeb();
        await app.StartAsync().ConfigureAwait(false);

        if (sessionSecret is not null)
            await SeedSessionAsync(app, sessionSecret, language).ConfigureAwait(false);
    }

    /// <summary>Stores one more session in a started app, for a test that needs a second client; its cookie carries the secret.</summary>
    public static async Task SeedSessionAsync(WebApplication app, string sessionSecret, string language = "en")
    {
        ArgumentNullException.ThrowIfNull(app);

        IUserSessionStore sessions = app.Services.GetRequiredService<IUserSessionStore>();
        DateTime now = DateTime.UtcNow;

        await sessions.SaveAsync(new UserSessionState
        {
            SessionId = UISessionSecret.ToSessionId(sessionSecret),
            Language = language,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        }).ConfigureAwait(false);
    }

    /// <summary>A connection to the app's hub, not yet started, over long polling, its every request wearing what <paramref name="headers"/> writes.</summary>
    public static HubConnection CreateConnection(WebApplication app, Action<IDictionary<string, string>> headers)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(headers);

        TestServer server = app.GetTestServer();

        return new HubConnectionBuilder()
            .WithUrl(HubAddress, HttpTransportType.LongPolling, options =>
            {
                options.HttpMessageHandlerFactory = _ => server.CreateHandler();
                headers(options.Headers);
            })
            .Build();
    }

    /// <summary>Registers the outermost hub lifetime tracker so <see cref="StopAndDisposeAsync"/> waits for in-flight disconnects before disposing services.</summary>
    public static void TrackHubConnections(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.AddSingleton<HubConnectionDrain>();
        _ = services.Configure<HubOptions>(static options => options.AddFilter<HubConnectionDrain>());
    }

    /// <summary>Stops the host and waits for any in-flight SignalR <c>OnDisconnectedAsync</c> dispatch to finish before disposing the root <see cref="IServiceProvider"/>.</summary>
    public static async ValueTask StopAndDisposeAsync(WebApplication? app)
    {
        if (app is null)
            return;

        HubConnectionDrain? drain = app.Services.GetService<HubConnectionDrain>();

        try
        {
            await app.StopAsync().ConfigureAwait(false);

            if (drain is not null)
                await drain.WaitForDrainAsync().ConfigureAwait(false);
        }
        finally
        {
            await app.DisposeAsync().ConfigureAwait(false);
        }
    }

    private sealed class IsolatedRenderCacheDirectory : IPostConfigureOptions<WebViewRenderCacheOptions>, IDisposable
    {
        private readonly TempDirectory _directory = new("ne.test.web-render-cache");

        public void PostConfigure(string? name, WebViewRenderCacheOptions options)
        {
            if (string.IsNullOrWhiteSpace(options.DirectoryPath))
                options.DirectoryPath = _directory.Path;
        }

        public void Dispose()
            => _directory.Dispose();
    }

    private sealed class HubConnectionDrain : IHubFilter
    {
        private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(10);

        private readonly Lock _sync = new();
        private TaskCompletionSource? _drained;
        private int _activeConnections;

        public async Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            EnterConnection();

            try
            {
                await next(context).ConfigureAwait(false);
            }
            catch
            {
                LeaveConnection();
                throw;
            }
        }

        private void EnterConnection()
        {
            lock (_sync)
                _activeConnections++;
        }

        private void LeaveConnection()
        {
            TaskCompletionSource? completed = null;

            lock (_sync)
            {
                if (--_activeConnections == 0)
                {
                    completed = _drained;
                    _drained = null;
                }
            }

            _ = completed?.TrySetResult();
        }

        public async Task OnDisconnectedAsync(HubLifetimeContext context, Exception? exception, Func<HubLifetimeContext, Exception?, Task> next)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(next);

            try
            {
                await next(context, exception).ConfigureAwait(false);
            }
            finally
            {
                LeaveConnection();
            }
        }

        public async Task WaitForDrainAsync()
        {
            Task? pending = null;

            lock (_sync)
            {
                if (_activeConnections > 0)
                    pending = (_drained ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
            }

            if (pending is not null)
                await pending.WaitAsync(DrainTimeout).ConfigureAwait(false);

            await Task.Yield();
        }
    }
}
