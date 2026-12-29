using NE.Standard.UI.Abstractions.Identity;

namespace NE.Standard.UI.Compiled.Models;

/// <summary>
/// Represents a named or structural component slot in the compiled component graph.
/// </summary>
public sealed class UIComponentSlot
{
    /// <summary>
    /// Gets the slot kind.
    /// </summary>
    public required UIComponentSlotKind Kind { get; init; }

    /// <summary>
    /// Gets the component that owns the slot.
    /// </summary>
    public required UIComponentId OwnerComponentId { get; init; }

    /// <summary>
    /// Gets the root component rendered in the slot.
    /// </summary>
    public required UIComponentId RootComponentId { get; init; }

    /// <summary>
    /// Gets the slot key for named slots.
    /// </summary>
    public string? Key { get; init; }

    /// <summary>
    /// For a composite slot's variant — the base key or <c>base:kind</c> — the item property whose value names the typed
    /// variant a row wears; null for every other slot.
    /// </summary>
    public string? KeyProperty { get; init; }

    /// <summary>
    /// Whether this composite template variant is mounted on demand (such as a row detail panel or an inline cell editor) rather than
    /// worn passively by every row at rest.
    /// </summary>
    public bool IsOnDemand { get; init; }
}
