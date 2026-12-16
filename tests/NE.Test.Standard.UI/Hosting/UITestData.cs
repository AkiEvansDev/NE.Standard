using System;
using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Test.Standard.UI.Hosting;

internal static class UITestData
{
    public static UINavigationRequest Navigation(string route)
        => new()
        {
            Route = route
        };

    public static UINavigationRequest Navigation(string route, params (string Name, object? Value)[] parameters)
    {
        Dictionary<string, object?> values = new(parameters.Length, StringComparer.Ordinal);

        for (var i = 0; i < parameters.Length; i++)
            values[parameters[i].Name] = parameters[i].Value;

        return new UINavigationRequest
        {
            Route = route,
            Parameters = values
        };
    }

    public static UserSessionInitData AuthenticatedSession(string clientWindowId = "tab-1")
        => new()
        {
            ConnectionId = Guid.NewGuid().ToString("N"),
            ClientWindowId = clientWindowId,
            Credential = UITestSessionResolver.AuthenticatedCredential
        };

    public static UserSessionInitData AnonymousSession(string clientWindowId = "tab-1")
        => new()
        {
            ConnectionId = Guid.NewGuid().ToString("N"),
            ClientWindowId = clientWindowId,
            Credential = UITestSessionResolver.AnonymousCredential
        };
}
