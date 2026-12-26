using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Server.Hosting;

namespace NE.Test.Standard.UI.Shared;

/// <summary>The session cookie's half of <see cref="WebTestHostStart"/>: its name is the web platform's own, which only these tests see.</summary>
internal static partial class WebTestHostStart
{
    /// <summary>The name the app's session cookie goes by — the default, which carries the test host's application name.</summary>
    public static string SessionCookieName(WebApplication app)
        => app.Services.GetRequiredService<WebSessionCookie>().Name;

    /// <summary>
    /// A connection to the app's hub, not yet started, over long polling: the test server has no WebSocket upgrade, and each poll
    /// carries the headers a browser's would — the session's cookie where <paramref name="sessionSecret"/> is given.
    /// </summary>
    public static HubConnection CreateConnection(WebApplication app, string? sessionSecret, string? cookieName = null)
        => CreateConnection(app, headers =>
        {
            if (sessionSecret is not null)
                headers["Cookie"] = $"{cookieName ?? SessionCookieName(app)}={sessionSecret}";
        });
}
