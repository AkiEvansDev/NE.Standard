using System;

namespace NE.Standard.UI.Abstractions.Effects;

/// <summary>
/// Registers a concrete <see cref="ClientEffect"/> type under <paramref name="kind"/> for polymorphic wire deserialization.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class UIClientEffectAttribute(string kind) : Attribute
{
    /// <summary>Gets the wire kind string carried by the effect's <c>kind</c> JSON discriminator.</summary>
    public string Kind { get; } = kind;
}
