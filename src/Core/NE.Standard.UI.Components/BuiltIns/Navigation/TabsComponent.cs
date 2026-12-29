using System;
using System.Collections.Generic;
using System.Globalization;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Components.BuiltIns.Layouts;
using NE.Standard.UI.Components.Foundation;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Localization;

namespace NE.Standard.UI.Components.BuiltIns.Navigation;

/// <summary>
/// A strip of captions over a set of fixed pages, each page authored from whatever controls it wants.
/// </summary>
/// <remarks>Pages are regions known when the view is written; pages from a collection are <see cref="TabsViewComponent"/>.</remarks>
[UIComponentPropertyBlock(typeof(ISelectionStyleComponent))]
[UIComponentPropertyBlock(typeof(ISelectedKeyComponent))]
[UIComponentPropertyBlock(typeof(IAddressKeyComponent))]
[UIComponentPropertyBlock(typeof(ITooltipComponent))]
[UIComponentPropertyBlock(typeof(IAccessibleNameComponent))]
public abstract partial class TabsComponent<T>(string? id = null) : RegionContainerComponentBase<T>(id), ISelectionStyleComponent, ISelectedKeyComponent, IAddressKeyComponent, ITooltipComponent, IAccessibleNameComponent
    where T : TabsComponent<T>, IUIComponentDefinition
{
    // Whose actions a flyout's anchor is refused among.
    private const string ActionsHost = "a strip's";

    private readonly List<string> _keys = [];
    private readonly Dictionary<string, int> _tabActions = [with(StringComparer.Ordinal)];
    private int _stripActions;

    /// <summary>
    /// Gets the tab keys, in the order their captions appear.
    /// </summary>
    public IReadOnlyList<string> TabKeys => _keys;

    /// <summary>
    /// Gets or sets whether the captions past the strip's room go behind a "…" list; off, the strip wraps them onto the next line.
    /// </summary>
    [UIComponentProperty(DefaultValue = true)]
    public bool? ShowOverflow { get; set; }

    /// <summary>
    /// Adds a tab with a plain caption; a string is the author's text, a key with arguments a phrase.
    /// </summary>
    public T AddTab(string key, UIPhrase title, IVisualComponent page)
    {
        ArgumentNullException.ThrowIfNull(title);

        // A tab no one can read the name of is no tab: the caption's words are its one handle.
        if (!UIPhrase.HasWords(title))
            throw new ArgumentException("A tab needs a caption.", nameof(title));

        return AddTab(key, new TabCaptionComponent().SetTitle(title), page);
    }

    /// <summary>
    /// Adds a tab whose caption is configured by the caller.
    /// </summary>
    public T AddTab(string key, TabCaptionComponent caption, IVisualComponent page)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(page);

        if (_keys.Contains(key))
            throw new InvalidOperationException($"Tab '{key}' is already added.");

        _ = caption.SetTabKey(key);

        _keys.Add(key);
        SetRegion(TabRegionNames.Caption(key), caption);
        SetRegion(TabRegionNames.Page(key), page);

        return Self;
    }

    /// <summary>Adds an action at the strip's end for every tab, after the shown tab's own.</summary>
    public T AddAction(IButtonComponent action)
        => AddStripAction(action);

    /// <summary>Adds a flyout at the strip's end for every tab, opening from its button.</summary>
    public T AddAction(FlyoutComponent action)
        => AddStripAction(action);

    /// <summary>Adds a control at the strip's end for every tab, after the shown tab's own (for example a <see cref="ButtonGroupComponent"/> mode switch).</summary>
    public T AddAction(IVisualComponent action)
        => AddStripAction(action);

    private T AddStripAction(IVisualComponent action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (action is FlyoutComponent flyout)
            _ = FlyoutComponent.ButtonAnchorOf(flyout, ActionsHost);

        SetRegion(TabRegionNames.Action(_stripActions++), action);

        return Self;
    }

    /// <summary>Adds an action at the strip's end shown only while the tab <paramref name="key"/> is in front.</summary>
    public T AddTabAction(string key, IButtonComponent action)
        => AddTabActionCore(key, action);

    /// <summary>Adds a flyout at the strip's end shown only while the tab <paramref name="key"/> is in front.</summary>
    public T AddTabAction(string key, FlyoutComponent action)
        => AddTabActionCore(key, action);

    /// <summary>Adds a control at the strip's end shown only while the tab <paramref name="key"/> is in front (for example a <see cref="ButtonGroupComponent"/> mode switch).</summary>
    public T AddTabAction(string key, IVisualComponent action)
        => AddTabActionCore(key, action);

    private T AddTabActionCore(string key, IVisualComponent action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(action);

        if (action is FlyoutComponent flyout)
            _ = FlyoutComponent.ButtonAnchorOf(flyout, ActionsHost);

        if (!_keys.Contains(key))
            throw new InvalidOperationException($"Tab '{key}' is not added: add the tab before its actions.");

        var index = _tabActions.GetValueOrDefault(key);

        _tabActions[key] = index + 1;
        SetRegion(TabRegionNames.TabAction(key, index), action);

        return Self;
    }

    /// <inheritdoc/>
    protected override Action? SnapshotAuthoredState()
    {
        Action? restoreBase = base.SnapshotAuthoredState();

        if (_keys.Count == 0 && _stripActions == 0)
            return restoreBase;

        string[] ownKeys = [.. _keys];
        KeyValuePair<string, int>[] ownTabActions = [.. _tabActions];
        var ownStripActions = _stripActions;

        _keys.Clear();
        _tabActions.Clear();
        _stripActions = 0;

        return () =>
        {
            var defaultStripActions = _stripActions;
            IVisualComponent[]? defaultActions = null;

            if (defaultStripActions > 0 && ownStripActions > 0)
            {
                defaultActions = new IVisualComponent[defaultStripActions];

                for (var i = 0; i < defaultStripActions; i++)
                    defaultActions[i] = RegionEntries[TabRegionNames.Action(i)];
            }

            restoreBase?.Invoke();

            for (var i = 0; i < ownKeys.Length; i++)
            {
                if (!_keys.Contains(ownKeys[i]))
                    _keys.Add(ownKeys[i]);
            }

            for (var i = 0; i < ownTabActions.Length; i++)
            {
                var key = ownTabActions[i].Key;
                var ownCount = ownTabActions[i].Value;

                if (_tabActions.TryGetValue(key, out var inheritedCount))
                {
                    for (var index = ownCount; index < inheritedCount; index++)
                        _ = RegionEntries.Remove(TabRegionNames.TabAction(key, index));
                }

                _tabActions[key] = ownCount;
            }

            if (defaultActions is not null)
            {
                for (var i = ownStripActions - 1; i >= 0; i--)
                    SetRegion(TabRegionNames.Action(defaultStripActions + i), RegionEntries[TabRegionNames.Action(i)]);

                for (var i = 0; i < defaultStripActions; i++)
                    RegionEntries[TabRegionNames.Action(i)] = defaultActions[i];

                _stripActions = defaultStripActions + ownStripActions;
            }
            else if (ownStripActions > 0)
            {
                _stripActions = ownStripActions;
            }
        };
    }
}

/// <summary>
/// A strip of captions over a set of fixed pages.
/// </summary>
public sealed class TabsComponent(string? id = null) : TabsComponent<TabsComponent>(id), IUIComponentDefinition
{
    /// <inheritdoc/>
    public static string ComponentTypeKey => "standard.tabs";
}

/// <summary>
/// The two region names a tab occupies, and those of the actions at the strip's end.
/// </summary>
public static class TabRegionNames
{
    private const string CaptionPrefix = "tab-caption:";
    private const string PagePrefix = "tab-page:";
    private const string ActionPrefix = "strip-action:";
    private const string TabActionPrefix = "tab-action:";

    /// <summary>The region holding the strip's <paramref name="index"/>th action for every tab.</summary>
    public static string Action(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return ActionPrefix + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The region holding the <paramref name="index"/>th action shown while <paramref name="key"/> is in front.</summary>
    public static string TabAction(string key, int index)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        return TabActionPrefix + key + ":" + index.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The region holding <paramref name="key"/>'s caption.</summary>
    public static string Caption(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return CaptionPrefix + key;
    }

    /// <summary>The region holding <paramref name="key"/>'s page.</summary>
    public static string Page(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return PagePrefix + key;
    }

    /// <summary>Extracts the owning tab key when <paramref name="regionName"/> names a tab page or a tab-scoped action.</summary>
    public static bool TryGetTabKey(string? regionName, out string tabKey)
    {
        if (regionName is not null)
        {
            if (regionName.StartsWith(PagePrefix, StringComparison.Ordinal) && regionName.Length > PagePrefix.Length)
            {
                tabKey = regionName[PagePrefix.Length..];
                return true;
            }

            if (regionName.StartsWith(TabActionPrefix, StringComparison.Ordinal))
            {
                var separator = regionName.AsSpan().LastIndexOf(':');
                if (separator > TabActionPrefix.Length)
                {
                    tabKey = regionName[TabActionPrefix.Length..separator];
                    return true;
                }
            }
        }

        tabKey = string.Empty;
        return false;
    }
}
