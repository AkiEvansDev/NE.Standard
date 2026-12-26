using System.Collections.Generic;
using NE.Standard.UI.Abstractions.Binding.Properties;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Items;

namespace NE.Standard.UI.Authoring.Components;

/// <summary>
/// Represents an items host that says how it holds its rows: whole, virtualized, or windowed from a source.
/// </summary>
public interface IItemsHostComponent : IItemsComponent
{
    /// <summary>
    /// Gets the registered property key for <see cref="HostMode"/>.
    /// </summary>
    static UIProperty HostModeProperty { get; } = new(nameof(HostMode));

    /// <summary>
    /// Gets the registered property key for <see cref="WindowSize"/>.
    /// </summary>
    static UIProperty WindowSizeProperty { get; } = new(nameof(WindowSize));

    /// <summary>
    /// Gets how the host holds its rows. Set by <c>Virtualized()</c> or by binding a source, never directly.
    /// </summary>
    [UIComponentProperty(DefaultValue = UIItemsHostMode.Plain, GenerateSetter = false, IsBindable = false)]
    UIItemsHostMode? HostMode { get; set; }

    /// <summary>
    /// Gets how many items one window holds.
    /// </summary>
    [UIComponentProperty(DefaultValue = 50, IsBindable = false)]
    int? WindowSize { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="MaxWindowSize"/>.
    /// </summary>
    static UIProperty MaxWindowSizeProperty { get; } = new(nameof(MaxWindowSize));

    /// <summary>
    /// Gets the most items a bound source's realized window holds before trimming its far end, or <see langword="null"/> to keep the source's own limit.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, IsBindable = false)]
    int? MaxWindowSize => null;

    /// <summary>
    /// Gets the registered property key for <see cref="Paging"/>.
    /// </summary>
    static UIProperty PagingProperty { get; } = new(nameof(Paging));

    /// <summary>
    /// Gets whether a windowed host shows its window as a page of <see cref="WindowSize"/> rows: the scroll asks for no window, and a
    /// pager aimed at the host, or Page Up and Page Down in it, asks for another by offset. A host holding its rows whole has nothing
    /// to page.
    /// </summary>
    [UIComponentProperty(DefaultValue = false)]
    bool? Paging { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="WindowOffset"/>.
    /// </summary>
    static UIProperty WindowOffsetProperty { get; } = new(nameof(WindowOffset));

    /// <summary>
    /// Gets the registered property key for <see cref="WindowTotalCount"/>.
    /// </summary>
    static UIProperty WindowTotalCountProperty { get; } = new(nameof(WindowTotalCount));

    /// <summary>
    /// Gets the registered property key for <see cref="WindowHasMoreBefore"/>.
    /// </summary>
    static UIProperty WindowHasMoreBeforeProperty { get; } = new(nameof(WindowHasMoreBefore));

    /// <summary>
    /// Gets the registered property key for <see cref="WindowHasMoreAfter"/>.
    /// </summary>
    static UIProperty WindowHasMoreAfterProperty { get; } = new(nameof(WindowHasMoreAfter));

    /// <summary>
    /// Gets where the realized window starts, as the source last reported it. This and the three below are
    /// bound by the compiler only; binding one by hand is refused.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false, IsBindable = false)]
    int? WindowOffset { get; }

    /// <summary>
    /// Gets how many items the source holds, as it last reported.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false, IsBindable = false)]
    int? WindowTotalCount { get; }

    /// <summary>
    /// Gets whether the source has items before the realized window.
    /// </summary>
    [UIComponentProperty(DefaultValue = false, GenerateSetter = false, IsBindable = false)]
    bool? WindowHasMoreBefore { get; }

    /// <summary>
    /// Gets whether the source has items after the realized window.
    /// </summary>
    [UIComponentProperty(DefaultValue = false, GenerateSetter = false, IsBindable = false)]
    bool? WindowHasMoreAfter { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="WindowGroupBefore"/>.
    /// </summary>
    static UIProperty WindowGroupBeforeProperty { get; } = new(nameof(WindowGroupBefore));

    /// <summary>
    /// Gets the group of the item just before the realized window, as the source last reported it; bound by the compiler only.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false, IsBindable = false)]
    string? WindowGroupBefore { get; }

    /// <summary>
    /// Gets the registered property key for <see cref="WindowAggregates"/>.
    /// </summary>
    static UIProperty WindowAggregatesProperty { get; } = new(nameof(WindowAggregates));

    /// <summary>
    /// Gets what the source computed over every item the query leaves, by item property, as it last reported; bound by the compiler only.
    /// </summary>
    [UIComponentProperty(DefaultValue = null, GenerateSetter = false, IsBindable = false)]
    IReadOnlyDictionary<string, object>? WindowAggregates { get; }
}
