using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Sessions;
using NE.Standard.UI.Shell.Sessions;

namespace NE.Test.Standard.UI.Hosting;

/// <summary>A memory store a test double steps into: every call passes to the store it wraps unless the double overrides it.</summary>
internal class DelegatingSessionStore : IUserSessionStore
{
    protected UserSessionMemoryStore Inner { get; } = new();

    public virtual ValueTask<UserSessionState?> TryGetAsync(string sessionId, CancellationToken cancellationToken = default)
        => Inner.TryGetAsync(sessionId, cancellationToken);

    public virtual ValueTask SaveAsync(UserSessionState session, CancellationToken cancellationToken = default)
        => Inner.SaveAsync(session, cancellationToken);

    public virtual ValueTask<bool> TryUpdateAsync(string sessionId, Func<UserSessionState, UserSessionState> update, CancellationToken cancellationToken = default)
        => Inner.TryUpdateAsync(sessionId, update, cancellationToken);

    public virtual ValueTask<bool> TouchAsync(string sessionId, DateTime utcNow, CancellationToken cancellationToken = default)
        => Inner.TouchAsync(sessionId, utcNow, cancellationToken);

    public virtual ValueTask RemoveAsync(string sessionId, CancellationToken cancellationToken = default)
        => Inner.RemoveAsync(sessionId, cancellationToken);

    public virtual ValueTask<IReadOnlyList<string>> FindByUserAsync(string userId, CancellationToken cancellationToken = default)
        => Inner.FindByUserAsync(userId, cancellationToken);

    public virtual ValueTask<IReadOnlyList<string>> CleanupAsync(DateTime utcNow, UISessionOptions options, CancellationToken cancellationToken = default)
        => Inner.CleanupAsync(utcNow, options, cancellationToken);
}
