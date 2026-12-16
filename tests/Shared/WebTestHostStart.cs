using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Shell.Sessions;
using NE.Standard.UI.Startup;
using NE.Standard.UI.Web.Hosting;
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

        _ = builder.WebHost.UseTestServer();

        // A long-polling connection not polled again within the 15-s default is dropped, and a loaded runner's whole test run can
        // stall a poll that long: no test here is about the idle timeout.
        _ = builder.Services.Configure<ConnectionOptions>(static connections => connections.DisconnectTimeout = TimeSpan.FromMinutes(2));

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

        _ = await app.MapStandardUIWebAsync().ConfigureAwait(false);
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
}
