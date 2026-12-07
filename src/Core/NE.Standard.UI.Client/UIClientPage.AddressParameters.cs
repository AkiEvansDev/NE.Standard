using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Components.BuiltIns.Navigation;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Primitives.Binding;

namespace NE.Standard.UI.Client;

public sealed partial class UIClientPage
{
    private const string TabCaptionRegionPrefix = "tab-caption:";

    private bool _revisitingAddressTabs;

    private async Task SyncAddressKeyTabsFromNavigationAsync(bool initial, CancellationToken cancellationToken)
    {
        List<UIClientWrite> writes = [];

        lock (_sync)
            SyncAddressKeyTabsFromNavigationNoLock(writes, initial);

        if (writes.Count > 0)
            await SendValuesAsync(writes, cancellationToken).ConfigureAwait(false);
    }

    private void SyncAddressKeyTabsFromNavigationNoLock(List<UIClientWrite>? writes, bool initial)
    {
        List<UIClientWrite> targetWrites = writes ?? [];
        _revisitingAddressTabs = true;
        try
        {
            foreach (UIComponentNode node in View.Graph.All)
            {
                if (node.ContextParameterCount > 0 || !TryGetTabAddressKeyNoLock(node.ComponentId, out var addressKey))
                    continue;

                List<string> shownKeys = ResolveShownTabKeysNoLock(node);
                var hasRequested = _navigation.TryGetParameter(addressKey, out var requested) && !string.IsNullOrEmpty(requested);

                if (shownKeys.Count == 0)
                {
                    if (hasRequested)
                        SetValueEntryNoLock(new UIPropertyAddress(new UIComponentAddress(node.ComponentId, []), ISelectedKeyComponent.SelectedKeyProperty), requested);

                    continue;
                }

                var defaultKey = ResolveDefaultTabKeyNoLock(node.ComponentId, shownKeys);
                UIPropertyAddress selectedAddress = new(new UIComponentAddress(node.ComponentId, []), ISelectedKeyComponent.SelectedKeyProperty);
                var current = ReadNoLock(node.ComponentId, [], ISelectedKeyComponent.SelectedKeyProperty) as string;
                string targetKey;

                if (hasRequested)
                {
                    targetKey = shownKeys.Contains(requested!) ? requested! : defaultKey;
                }
                else if (initial)
                {
                    targetKey = !string.IsNullOrEmpty(current) && shownKeys.Contains(current) ? current : defaultKey;
                }
                else
                {
                    targetKey = defaultKey;
                }

                if (!string.Equals(current, targetKey, StringComparison.Ordinal))
                {
                    WriteValueNoLock(selectedAddress, targetKey, local: true, depth: 0, targetWrites);

                    if (BindingOf(node.ComponentId, ISelectedKeyComponent.SelectedKeyProperty) is { Mode: UIBindingMode.TwoWay or UIBindingMode.OneWayToSource })
                        targetWrites.Add(new UIClientWrite(selectedAddress, targetKey));
                }

                if (initial || (hasRequested && !string.Equals(requested, targetKey, StringComparison.Ordinal)))
                {
                    MergeAddressParametersNoLock(new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        [addressKey] = string.Equals(targetKey, defaultKey, StringComparison.Ordinal) ? null : targetKey
                    });
                }
            }
        }
        finally
        {
            _revisitingAddressTabs = false;
        }

        if (writes is null && targetWrites.Count > 0)
            _reactions.Add(new UIClientReaction(DeferredWrites: targetWrites));
    }

    private void SyncTabAddressKeyOnWriteNoLock(UIPropertyAddress address, object? value)
    {
        if (_revisitingAddressTabs || address.Component.DynamicParameters.Length > 0 || address.Property != ISelectedKeyComponent.SelectedKeyProperty)
            return;

        if (!TryGetTabAddressKeyNoLock(address.Component.Id, out var addressKey))
            return;

        UIComponentNode node = View.Graph.GetRequired(address.Component.Id);
        List<string> shownKeys = ResolveShownTabKeysNoLock(node);

        if (shownKeys.Count == 0)
            return;

        var defaultKey = ResolveDefaultTabKeyNoLock(node.ComponentId, shownKeys);
        var requested = value as string;
        var resolved = !string.IsNullOrEmpty(requested) && shownKeys.Contains(requested) ? requested : defaultKey;

        MergeAddressParametersNoLock(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [addressKey] = string.Equals(resolved, defaultKey, StringComparison.Ordinal) ? null : resolved
        });
    }

    private bool TryGetTabAddressKeyNoLock(UIComponentId componentId, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? addressKey)
    {
        if (View.State.TryGetValue(componentId, IAddressKeyComponent.AddressKeyProperty, out CompiledUIPropertyValue? prop)
            && prop.Value is string raw
            && !string.IsNullOrWhiteSpace(raw))
        {
            addressKey = raw.Trim();
            return true;
        }

        addressKey = null;
        return false;
    }

    private List<string> ResolveShownTabKeysNoLock(UIComponentNode node)
    {
        List<string> keys = [];

        if (string.Equals(node.TypeKey, TabsComponent.ComponentTypeKey, StringComparison.Ordinal))
        {
            for (var i = 0; i < node.Slots.Length; i++)
            {
                UIComponentSlot slot = node.Slots[i];

                if (slot.Kind == UIComponentSlotKind.Region
                    && slot.Key is { } name
                    && name.StartsWith(TabCaptionRegionPrefix, StringComparison.Ordinal)
                    && IsShownNoLock(slot.RootComponentId, []))
                {
                    keys.Add(name[TabCaptionRegionPrefix.Length..]);
                }
            }

            return keys;
        }

        if (string.Equals(node.TypeKey, TabsViewComponent.ComponentTypeKey, StringComparison.Ordinal))
        {
            List<UIClientRowEntry> rows = ReadVisibleRowsNoLock(new UIComponentAddress(node.ComponentId, []));

            for (var i = 0; i < rows.Count; i++)
                keys.Add(rows[i].Key);
        }

        return keys;
    }

    private string ResolveDefaultTabKeyNoLock(UIComponentId componentId, List<string> shownKeys)
    {
        if (View.State.TryGetValue(componentId, ISelectedKeyComponent.SelectedKeyProperty, out CompiledUIPropertyValue? prop)
            && !prop.IsBind
            && prop.Value is string { Length: > 0 } authored
            && shownKeys.Contains(authored))
        {
            return authored;
        }

        return shownKeys[0];
    }

    private void MergeAddressParametersNoLock(IReadOnlyDictionary<string, object?> patch)
    {
        var previousFormatted = UINavigationAddress.Format(_navigation);
        Dictionary<string, object?> next = [with(StringComparer.Ordinal)];

        if (_navigation.Parameters is { Count: > 0 } existing)
        {
            foreach (KeyValuePair<string, object?> entry in existing)
            {
                if (entry.Value is not null)
                    next[entry.Key] = entry.Value;
            }
        }

        foreach (KeyValuePair<string, object?> entry in patch)
        {
            if (entry.Value is null)
                _ = next.Remove(entry.Key);
            else
                next[entry.Key] = entry.Value;
        }

        UINavigationRequest updated = new()
        {
            Route = _navigation.Route,
            Parameters = next.Count == 0 ? null : next
        };

        _navigation = updated;
        StandInAddress = null;
        _history[_historyIndex] = updated;

        if (!string.Equals(previousFormatted, UINavigationAddress.Format(updated), StringComparison.Ordinal))
            _navigationChanged = true;
    }
}
