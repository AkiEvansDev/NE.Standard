using NE.Standard.UI.Abstractions.Binding.Properties;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// A component some of whose events are offered only while one of its boolean switch properties is <see langword="true"/>.
/// </summary>
public interface IEventGateComponent : IVisualComponent
{
    /// <summary>
    /// Returns the boolean component property that must be <see langword="true"/> for <paramref name="eventName"/> to remain open,
    /// or <see langword="null"/> when no switch property gates the event.
    /// </summary>
    UIProperty? GetEventGateProperty(string eventName);
}
