using System.Collections.Generic;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// An input component some of whose events remain interactive while the component is read-only — optionally restricted to
/// specific first event values (such as a read-only node graph's non-mutating run reasons).
/// </summary>
public interface IReadOnlyInteractiveComponent : IInputComponent
{
    /// <summary>
    /// Whether <paramref name="eventName"/> stays open when the input is read-only, and when only specific first event values
    /// are allowed (empty when every invocation of <paramref name="eventName"/> is allowed).
    /// </summary>
    bool AllowsWhenReadOnly(string eventName, out IReadOnlyList<string> allowedFirstEventValues);
}
