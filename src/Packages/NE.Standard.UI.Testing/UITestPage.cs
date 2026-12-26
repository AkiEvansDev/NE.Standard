using System;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Client;
using NE.Standard.UI.Navigation;

namespace NE.Standard.UI.Testing;

/// <summary>An open in-process test page holding synchronized client state and driving host actions.</summary>
public sealed class UITestPage : UIClientPage
{
    private readonly UITestApp _app;
    private readonly InProcessUIClientTransport _transport;
    private readonly UITestSession _initialSession;

    internal UITestPage(UITestApp app, InProcessUIClientTransport transport, UITestSession session)
        : base(transport)
    {
        _app = app;
        _transport = transport;
        _initialSession = session;
    }

    /// <summary>Gets the session of this page, reflecting sign-in, sign-out, language, time zone and notification permission updates.</summary>
    public UITestSession Session => _app.ReadCurrentSession(_transport, _initialSession, ClientState.NotificationPermission);

    /// <summary>Opens <paramref name="address"/> in another page of this page's session, as following a link to it would.</summary>
    public Task<UITestPage> OpenAsync(string address, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(address);

        return OpenAsync(UINavigationAddress.Parse(address), cancellationToken);
    }

    /// <summary>Opens <paramref name="navigation"/> — a <see cref="Abstractions.Effects.NavigateEffect"/>'s request — in another page of this page's session.</summary>
    public Task<UITestPage> OpenAsync(UINavigationRequest navigation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(navigation);

        return _app.OpenFromPageAsync(navigation, _transport.SessionId, _initialSession, ClientState.NotificationPermission, cancellationToken);
    }
}
