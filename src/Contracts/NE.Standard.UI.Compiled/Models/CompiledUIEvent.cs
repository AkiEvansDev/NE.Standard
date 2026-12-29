using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Abstractions.Identity;

namespace NE.Standard.UI.Compiled.Models;

/// <summary>
/// Represents a compiled UI event handler.
/// </summary>
public sealed class CompiledUIEvent
{
    /// <summary>
    /// Gets the compiled event id.
    /// </summary>
    public required UIEventId Id { get; init; }

    /// <summary>
    /// Gets the component event address.
    /// </summary>
    public required CompiledUIEventAddress Address { get; init; }

    /// <summary>
    /// Gets the command invoked by the event.
    /// </summary>
    public required string Command { get; init; }

    /// <summary>
    /// Gets the compiled command arguments.
    /// </summary>
    public CompiledUIActionArgument[] Arguments { get; init; } = [];

    /// <summary>
    /// Gets whether the event submits its component's form before the command, as a submit button's press does
    /// (<c>IFormSubmittingComponent</c>).
    /// </summary>
    public bool SubmitsForm { get; init; }

    /// <summary>
    /// Gets whether the event submits only its own component's buffered value before the command without touching sibling fields in its form.
    /// </summary>
    public bool SubmitsComponent { get; init; }

    /// <summary>
    /// Gets the boolean component property that must be <see langword="true"/> for the event to remain open (<c>IEventGateComponent</c>), or <see langword="null"/>.
    /// </summary>
    public UIProperty? GateProperty { get; init; }

    /// <summary>
    /// Gets whether the element pressed to run the command shows it is working when the answer is slow (the command's
    /// <c>UICommandAttribute.ShowsPending</c>).
    /// </summary>
    public bool ShowsPending { get; init; } = true;

    /// <summary>
    /// Gets whether the event stays open when its input component is read-only (<c>IReadOnlyInteractiveComponent</c>).
    /// </summary>
    public bool AllowsWhenReadOnly { get; init; }

    /// <summary>
    /// Gets the allowed first event values when <see cref="AllowsWhenReadOnly"/> is restricted to specific non-mutating reasons;
    /// empty when every invocation of the event is allowed while read-only.
    /// </summary>
    public string[] ReadOnlyAllowedValues { get; init; } = [];
}
