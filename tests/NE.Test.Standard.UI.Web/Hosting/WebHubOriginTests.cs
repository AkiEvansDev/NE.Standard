using System;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using NE.Standard.UI.Server.Hosting;
using Xunit;

namespace NE.Test.Standard.UI.Web.Hosting;

/// <summary>
/// The hub refuses another origin the way the upload and the staged value do, on its negotiate and on every transport: a WebSocket
/// passes no CORS, and a sibling subdomain's page is sent the session's cookie.
/// </summary>
public sealed class WebHubOriginTests : IAsyncDisposable
{
    private const string SessionSecret = "hub-origin-session";

    private readonly WebApplication _app;

    public WebHubOriginTests()
    {
        _app = WebTestHostStart.Build<WebTestEmptyWebStartup, WebTestEmptyUIStartup>();
    }

    [Theory]
    [InlineData("cross-site", "https://evil.example")]
    [InlineData("same-site", "http://sibling.localhost")]
    [InlineData(null, "https://evil.example")]
    [InlineData(null, "http://localhost:5001")]
    [InlineData(null, "https://localhost")]
    [InlineData(null, "null")]
    public async Task AnotherOriginIsRefusedOnEveryWayIn(string? fetchSite, string? origin)
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage negotiate = await SendAsync(HttpMethod.Post, "/_ne/hub/negotiate?negotiateVersion=1", fetchSite, origin);
        using HttpResponseMessage poll = await SendAsync(HttpMethod.Get, "/_ne/hub?id=unknown", fetchSite, origin);
        using HttpResponseMessage send = await SendAsync(HttpMethod.Post, "/_ne/hub?id=unknown", fetchSite, origin);

        Assert.Equal(HttpStatusCode.Forbidden, negotiate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, poll.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, send.StatusCode);

        // A WebSocket needs no negotiate: its handshake alone is refused.
        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() => ConnectWebSocketAsync(fetchSite, origin));

        Assert.Contains("403", refused.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("same-origin", "http://localhost")]
    [InlineData("none", null)]
    [InlineData(null, "http://localhost")]
    [InlineData(null, "http://LOCALHOST:80")]
    [InlineData(null, null)]
    public async Task TheSameOriginAndAClientSendingNeitherHeaderConnect(string? fetchSite, string? origin)
    {
        await WebTestHostStart.StartAsync(_app, SessionSecret);

        using HttpResponseMessage negotiate = await SendAsync(HttpMethod.Post, "/_ne/hub/negotiate?negotiateVersion=1", fetchSite, origin);

        Assert.Equal(HttpStatusCode.OK, negotiate.StatusCode);

        using WebSocket socket = await ConnectWebSocketAsync(fetchSite, origin);

        Assert.Equal(WebSocketState.Open, socket.State);
        await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, string.Empty, CancellationToken.None);

        // Long polling end to end: every poll and send carries the same headers.
        await using HubConnection connection = WebTestHostStart.CreateConnection(_app, headers =>
        {
            if (fetchSite is not null)
                headers["Sec-Fetch-Site"] = fetchSite;

            if (origin is not null)
                headers["Origin"] = origin;
        });

        await connection.StartAsync(CancellationToken.None);

        Assert.Equal(HubConnectionState.Connected, connection.State);
    }

    /// <summary>A port left out of <c>Origin</c> is its scheme's default, as a <c>Host</c> header may still spell out.</summary>
    [Theory]
    [InlineData("https", "example.com:443", "https://example.com", false)]
    [InlineData("https", "example.com", "https://example.com:443", false)]
    [InlineData("http", "example.com:80", "http://example.com", false)]
    [InlineData("https", "Example.COM", "https://example.com", false)]
    [InlineData("http", "[::1]:5000", "http://[::1]:5000", false)]
    [InlineData("https", "example.com:8443", "https://example.com", true)]
    [InlineData("https", "example.com", "https://example.com:8443", true)]
    [InlineData("https", "example.com", "http://example.com", true)]
    [InlineData("https", "example.com", "https://sub.example.com", true)]
    public void TheOriginFallbackComparesSchemeHostAndPort(string scheme, string host, string origin, bool crossSite)
    {
        DefaultHttpContext http = new();

        http.Request.Scheme = scheme;
        http.Request.Host = new HostString(host);
        http.Request.Headers.Origin = origin;

        Assert.Equal(crossSite, WebRequestGuards.IsCrossSiteRequest(http));
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? fetchSite, string? origin)
    {
        using HttpClient client = _app.GetTestClient();
        using HttpRequestMessage request = new(method, new Uri(path, UriKind.Relative));

        request.Headers.Add("Cookie", $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}");

        if (fetchSite is not null)
            request.Headers.Add("Sec-Fetch-Site", fetchSite);

        if (origin is not null)
            request.Headers.Add("Origin", origin);

        return await client.SendAsync(request, CancellationToken.None).ConfigureAwait(false);
    }

    private Task<WebSocket> ConnectWebSocketAsync(string? fetchSite, string? origin)
    {
        WebSocketClient client = _app.GetTestServer().CreateWebSocketClient();

        client.ConfigureRequest = request =>
        {
            request.Headers.Cookie = $"{WebTestHostStart.SessionCookieName(_app)}={SessionSecret}";

            if (fetchSite is not null)
                request.Headers["Sec-Fetch-Site"] = fetchSite;

            if (origin is not null)
                request.Headers.Origin = origin;
        };

        return client.ConnectAsync(new Uri("ws://localhost/_ne/hub"), CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
        => await WebTestHostStart.StopAndDisposeAsync(_app).ConfigureAwait(false);
}
