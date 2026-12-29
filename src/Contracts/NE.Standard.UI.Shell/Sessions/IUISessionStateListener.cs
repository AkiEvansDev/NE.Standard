namespace NE.Standard.UI.Shell.Sessions;

/// <summary>
/// Receives session lifecycle notifications when <c>UIHost</c> rotates a session identifier (sign-in/sign-out) or removes an ended session,
/// allowing process-local staging stores and byte allowances to migrate or release held entries atomically.
/// </summary>
public interface IUISessionStateListener
{
    /// <summary>Re-associates any state held under <paramref name="oldSessionId"/> with <paramref name="newSessionId"/>.</summary>
    void MoveSession(string oldSessionId, string newSessionId);

    /// <summary>Releases any state held under <paramref name="sessionId"/> after the session has ended.</summary>
    void RemoveSession(string sessionId);
}
