using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Properties;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Represents a visual component that can render content through templates.
/// </summary>
public interface ITemplatedComponent : IVisualComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="TemplateKeyProperty"/>.
    /// </summary>
    static UIProperty TemplateKeyPropertyProperty { get; } = new(nameof(TemplateKeyProperty));

    /// <summary>
    /// Gets the registered property key for <see cref="FallbackTemplateKey"/>.
    /// </summary>
    static UIProperty FallbackTemplateKeyProperty { get; } = new(nameof(FallbackTemplateKey));

    /// <summary>
    /// Gets the template applied to an item when no named variant is chosen for it.
    /// </summary>
    IVisualComponent? Template { get; }

    /// <summary>
    /// Gets whether a default item template is defined.
    /// </summary>
    bool HasTemplate { get; }

    /// <summary>
    /// Gets the named template variants, each selected when an item's <see cref="TemplateKeyProperty"/> matches
    /// the key it was registered under.
    /// </summary>
    IReadOnlyDictionary<string, IVisualComponent> Templates { get; }

    /// <summary>
    /// Gets whether one or more named item templates are defined.
    /// </summary>
    bool HasTemplates { get; }

    /// <summary>
    /// Gets the template used when no content is available.
    /// </summary>
    IVisualComponent? EmptyTemplate { get; }

    /// <summary>
    /// Gets whether an empty-content template is defined.
    /// </summary>
    bool HasEmptyTemplate { get; }

    /// <summary>
    /// Gets the name of the item field whose value selects a named template variant.
    /// </summary>
    string? TemplateKeyProperty { get; }

    /// <summary>
    /// Gets the fallback template key used when <see cref="TemplateKeyProperty"/> does not resolve to a template.
    /// </summary>
    string? FallbackTemplateKey { get; }

    /// <summary>The composite slots, keyed by base variant, with the item property naming each slot's typed variant.</summary>
    /// <remarks>
    /// A tree's <c>node</c> is keyed by <c>Kind</c>: a <c>folder</c> row wears <c>node:folder</c>. The runtime reads it to know which
    /// variant's nested collections a row holds.
    /// </remarks>
    IReadOnlyDictionary<string, string> CompositeSlotKeyProperties { get; }

    /// <summary>
    /// The composite slot base keys (such as an expandable detail panel or an inline cell editor) that are mounted on demand rather than
    /// worn passively by every row at rest.
    /// </summary>
    IReadOnlySet<string> OnDemandCompositeSlots => System.Collections.Frozen.FrozenSet<string>.Empty;
}
