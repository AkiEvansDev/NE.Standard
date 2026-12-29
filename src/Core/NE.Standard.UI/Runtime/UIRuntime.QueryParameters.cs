using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Primitives.Recursive;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    private readonly UIQueryParameterDescriptor[] _queryParameters;
    private object?[]? _queryDefaults;
    private object?[]? _navigationQueryValues;
    private bool _applyingNavigationQuery;
    private bool _queryParametersDirty;

    private void CaptureQueryParameterDefaultsNoLock()
    {
        if (_queryParameters.Length == 0)
            return;

        var defaults = new object?[_queryParameters.Length];
        var baseline = new object?[_queryParameters.Length];

        for (var i = 0; i < _queryParameters.Length; i++)
        {
            var initial = _queryParameters[i].Read(Controller);
            defaults[i] = initial is string[] array ? (string[])array.Clone() : initial;
            baseline[i] = null;
        }

        _queryDefaults = defaults;
        _navigationQueryValues = baseline;
    }

    private async Task ApplyNavigationQueryParametersAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        if (_queryParameters.Length == 0)
            return;

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ApplyNavigationQueryParametersNoLock(navigation.Parameters);
        }
        finally
        {
            _ = _stateLock.Release();
        }
    }

    private void ApplyNavigationQueryParametersNoLock(IReadOnlyDictionary<string, object?>? parameters)
    {
        if (_queryParameters.Length == 0 || _queryDefaults is null || _navigationQueryValues is null)
            return;

        _applyingNavigationQuery = true;
        try
        {
            for (var i = 0; i < _queryParameters.Length; i++)
            {
                UIQueryParameterDescriptor descriptor = _queryParameters[i];
                var defaultValue = _queryDefaults[i];
                var resolved = descriptor.ResolveFromNavigation(parameters, defaultValue);
                var current = descriptor.Read(Controller);

                if (!UIQueryParameterDescriptor.QueryEntriesEqual(current, resolved))
                    descriptor.Write(Controller, resolved);

                _navigationQueryValues[i] = NormalizeNavigationEntry(descriptor, parameters);
            }

            DrainControllerChangesNoLock();
            _queryParametersDirty = false;
        }
        finally
        {
            _applyingNavigationQuery = false;
        }
    }

    private static object? NormalizeNavigationEntry(UIQueryParameterDescriptor descriptor, IReadOnlyDictionary<string, object?>? parameters)
    {
        if (parameters is null || !parameters.TryGetValue(descriptor.Key, out var raw) || raw is null)
            return null;

        if (raw is string text)
            return text;

        if (raw is string[] items)
        {
            return items.Length == 0
                ? null
                : items.Length == 1 && descriptor.PropertyType != typeof(string[]) && descriptor.PropertyType != typeof(IReadOnlyList<string>)
                    ? items[0]
                    : (string[])items.Clone();
        }

        return descriptor.FormatForQuery(raw, defaultValue: null);
    }

    private bool MatchesQueryParameterProperty(RecursivePath path)
    {
        if (_applyingNavigationQuery || _queryParameters.Length == 0 || path.Count != 1 || path[0].Kind != PathSegmentKind.Property)
            return false;

        var propertyName = path[0].Property;

        for (var i = 0; i < _queryParameters.Length; i++)
        {
            if (string.Equals(_queryParameters[i].PropertyName, propertyName, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private bool HasQueryParameterDriftNoLock()
    {
        if (_queryParameters.Length == 0 || _queryDefaults is null || _navigationQueryValues is null)
            return false;

        for (var i = 0; i < _queryParameters.Length; i++)
        {
            UIQueryParameterDescriptor descriptor = _queryParameters[i];
            var formatted = descriptor.FormatForQuery(descriptor.Read(Controller), _queryDefaults[i]);

            if (!NavigationEntryMatchesFormatted(_navigationQueryValues[i], formatted))
                return true;
        }

        return false;
    }

    private static bool NavigationEntryMatchesFormatted(object? navigationEntry, object? formatted)
    {
        if (navigationEntry is string single && formatted is string[] { Length: 1 } singleItem)
            return string.Equals(single, singleItem[0], StringComparison.Ordinal);

        return UIQueryParameterDescriptor.QueryEntriesEqual(navigationEntry, formatted);
    }

    private Dictionary<string, object?>? BuildQueryParameterPatchNoLock()
    {
        if (_queryParameters.Length == 0 || _queryDefaults is null || _navigationQueryValues is null)
            return null;

        Dictionary<string, object?> patch = [with(_queryParameters.Length, StringComparer.Ordinal)];

        for (var i = 0; i < _queryParameters.Length; i++)
        {
            UIQueryParameterDescriptor descriptor = _queryParameters[i];
            var formatted = descriptor.FormatForQuery(descriptor.Read(Controller), _queryDefaults[i]);

            patch[descriptor.Key] = formatted;
        }

        _queryParametersDirty = false;
        RefreshViewerNavigationsFromQueryPatch(patch);

        return patch;
    }
}
