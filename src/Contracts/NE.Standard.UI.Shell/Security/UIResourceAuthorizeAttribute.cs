using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Navigation;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Standard.UI.Shell.Security;

/// <summary>
/// Authorizes access to a route and its commands against the active navigation parameters and live user session.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public abstract class UIResourceAuthorizeAttribute : Attribute, IUIViewFilter, IUICommandFilter
{
    /// <summary>
    /// Gets the default filter order, immediately after static <c>[UIAuthorize]</c> checks and ahead of rate limiting and user filters.
    /// </summary>
    public const int DefaultOrder = int.MinValue + 1000;

    /// <inheritdoc />
    public int Order { get; init; } = DefaultOrder;

    /// <summary>
    /// Gets whether unauthenticated sessions reach <see cref="IsAuthorizedAsync"/> instead of being refused before it runs.
    /// </summary>
    public bool AllowAnonymous { get; init; }

    /// <inheritdoc />
    public async Task InvokeAsync(UIViewFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (!AllowAnonymous && !context.Session.IsAuthenticated)
            throw new UnauthorizedAccessException($"Route '{context.Route.Route}' requires authenticated session.");

        var authorized = await IsAuthorizedAsync(context.Navigation, context.Session, context.Services, context.CancellationToken).ConfigureAwait(false);

        if (!authorized)
        {
            if (!context.Session.IsAuthenticated)
                throw new UnauthorizedAccessException($"Route '{context.Route.Route}' requires authenticated session.");

            throw new UIForbiddenAccessException($"Route '{context.Route.Route}' is not authorized.");
        }

        await next().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InvokeAsync(UICommandFilterContext context, Func<Task> next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        if (!AllowAnonymous && context.Command.AllowAnonymous == true)
        {
            await next().ConfigureAwait(false);
            return;
        }

        if (context.Services.GetService(typeof(IUserSessionStore)) is not IUserSessionStore store)
            throw new InvalidOperationException($"No '{nameof(IUserSessionStore)}' is registered in the application service provider.");

        UserSessionState? session = await store.TryGetAsync(context.Handle.Session.SessionId, context.CancellationToken).ConfigureAwait(false);
        UISessionOptions? sessionOptions = context.Services.GetService(typeof(UISessionOptions)) as UISessionOptions;

        if (session is null || (sessionOptions is not null && session.IsIdle(sessionOptions, DateTime.UtcNow)))
            throw new UnauthorizedAccessException($"Command '{context.Command.Name}' has no live session; it was signed out or has expired.");

        if (!AllowAnonymous && !session.IsAuthenticated)
            throw new UnauthorizedAccessException($"Command '{context.Command.Name}' requires authenticated session.");

        var authorized = await EvaluateCommandAccessAsync(context, session).ConfigureAwait(false);

        if (!authorized)
        {
            if (!session.IsAuthenticated)
                throw new UnauthorizedAccessException($"Command '{context.Command.Name}' requires authenticated session.");

            throw new UIForbiddenAccessException($"Command '{context.Command.Name}' is not authorized.");
        }

        await next().ConfigureAwait(false);
    }

    private async ValueTask<bool> EvaluateCommandAccessAsync(UICommandFilterContext context, IUserSessionContext session)
    {
        if (context.Services.GetService(typeof(IServiceScopeFactory)) is not IServiceScopeFactory scopeFactory)
            return await IsAuthorizedAsync(context.Handle.Instance.Navigation, session, context.Services, context.CancellationToken).ConfigureAwait(false);

        AsyncServiceScope scope = scopeFactory.CreateAsyncScope();

        try
        {
            return await IsAuthorizedAsync(context.Handle.Instance.Navigation, session, scope.ServiceProvider, context.CancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await scope.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Determines whether <paramref name="session"/> is permitted to access <paramref name="navigation"/>.
    /// </summary>
    protected abstract ValueTask<bool> IsAuthorizedAsync(UINavigationRequest navigation, IUserSessionContext session, IServiceProvider services, CancellationToken cancellationToken);
}
