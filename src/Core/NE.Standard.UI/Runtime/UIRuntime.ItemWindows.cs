using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Binding.Addresses;
using NE.Standard.UI.Abstractions.Data;
using NE.Standard.UI.Abstractions.Identity;
using NE.Standard.UI.Abstractions.Recursive;
using NE.Standard.UI.Authoring.Components;
using NE.Standard.UI.Compiled.Items;
using NE.Standard.UI.Compiled.Models;
using NE.Standard.UI.Compiled.Resolution;
using NE.Standard.UI.Data;
using NE.Standard.UI.Items;
using NE.Standard.UI.Primitives.Binding;
using NE.Standard.UI.Primitives.Interaction;
using NE.Standard.UI.Primitives.Recursive;
using NE.Standard.UI.Primitives.Styling;
using NE.Standard.UI.Scheduling;
using NE.Standard.UI.Shell.Data;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Client;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    // What a window is re-read as when the host declares no size of its own, matching ItemsViewComponent's.
    private const int DefaultRuleWindowSize = 50;

    /// <summary>
    /// One client write that a source has to approve, held aside so applying it need not await author code under the state lock;
    /// <see cref="Value"/> is the update's value as its input's format reads it.
    /// </summary>
    private readonly record struct PendingSourceWrite(UIItemSourceBase Source, CompiledUIBinding Binding, ClientValueUIUpdate Update, string ItemKey, string ItemProperty, object? Value, RecursivePath Path);

    /// <summary>
    /// A windowed host whose rules read controller state, with the paths a change to which invalidates the
    /// window it is holding.
    /// </summary>
    private sealed record WindowedRuleHost(UIComponentId ComponentId, int WindowSize, RecursivePath[] RulePaths, RecursivePath? ItemsViewPath = null);

    private readonly record struct ConfiguredSourceLimit(RecursivePath SourcePath, int MaxWindowSize);

    // Resolved once: the compiled view is immutable, so which hosts have rules or window caps cannot change under a running runtime.
    private List<WindowedRuleHost>? _windowedRuleHosts;
    private ConfiguredSourceLimit[]? _configuredSourceLimits;

    private HashSet<UIComponentId>? _dirtyItemWindows;

    /// <inheritdoc />
    /// <remarks>Answers the connection the runtime answers for outside a command.</remarks>
    public Task<ServerChangeSet> RequestItemWindowAsync(UIItemWindowClientRequest request, CancellationToken cancellationToken = default)
        => RequestItemWindowAsync(Connection.Handle, request, cancellationToken);

    /// <inheritdoc />
    public async Task<ServerChangeSet> RequestItemWindowAsync(UIHandle requester, UIItemWindowClientRequest request, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentNullException.ThrowIfNull(requester);
        ArgumentNullException.ThrowIfNull(request);
        request.Validate();

        // Refused here as at the host: the read waits for the state lock, which an action holds until it returns.
        ThrowIfInsideAction(nameof(RequestItemWindowAsync));

        // Held as a command holds it: the read awaits the author's data, which a runtime disposed meanwhile would take away. One
        // method rather than two, since each would allocate its own task for the answer.
        await using ConfiguredAsyncDisposable hold = HoldAsCommand().ConfigureAwait(false);
        ThrowIfAskedToGo();

        // The source's read is the requesting tab's, as a command is the tab's that raised it.
        using IDisposable invocation = BeginInvocation(requester);

        try
        {
            if (!RecursiveValueCoercion.IsWithinLimits(request.DynamicParameters, _application.Security.MaxClientValueElements, _application.Security.MaxClientValueDepth))
                throw new InvalidOperationException("Dynamic parameters exceed the configured value limits.");

            if (request.DynamicParameters.Length != 0)
                throw new UnauthorizedAccessException($"A window request for component '{request.ComponentId}' must not carry row parameters.");

            UIItemSourceBase source;
            UIItemsQuery query;

            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                EnsureItemWindowHostOpenNoLock(request.ComponentId, request.DynamicParameters);

                source = ResolveItemSourceNoLock(request.ComponentId, request.DynamicParameters);
                query = BuildItemsQueryNoLock(request.ComponentId);
            }
            finally
            {
                _ = _stateLock.Release();
            }

            // Outside the lock on purpose: this reads the author's data and takes as long as that takes.
            await source
                .LoadWindowAsync(new UIItemWindowRequest(request.Anchor, request.Count, request.Mode, query), cancellationToken)
                .ConfigureAwait(false);

            return await AnswerAsync(requester.Instance.Id, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            await ReportFailureAsync(requester, exception, "RequestItemWindow", changeSet: null, cancellationToken).ConfigureAwait(false);

            return await AnswerAsync(requester.Instance.Id, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Refuses a window asked of a host the server knows is hidden — itself or an ancestor: the author's read is never run for a host
    /// the page could not have shown.
    /// </summary>
    /// <remarks>
    /// Visibility alone, not the whole chain a command answers to: a disabled or loading host is still shown, and its rows with it.
    /// </remarks>
    private void EnsureItemWindowHostOpenNoLock(UIComponentId componentId, object?[] dynamicParameters)
    {
        if (View.Graph.TryGet(componentId, out UIComponentNode? node) && node.ContextParameterCount > 0)
            throw new UnauthorizedAccessException($"A window was asked of component '{componentId}', which stands inside a row template.");

        if (Gates.TryGet(componentId, out UIComponentGates? host) && IsHiddenNoLock(host!.Chain, dynamicParameters))
            throw new UnauthorizedAccessException($"A window was asked of component '{componentId}', which is hidden.");
    }

    /// <summary>Whether a <c>Visibility</c> gate of the chain hides the component for the row keys given.</summary>
    private bool IsHiddenNoLock(UIComponentGate[] chain, object?[] dynamicParameters)
    {
        for (var i = 0; i < chain.Length; i++)
        {
            if (chain[i].Kind == UIComponentGateKind.Visibility && IsClosedNoLock(chain[i], dynamicParameters))
                return true;
        }

        return false;
    }

    private UIItemSourceBase ResolveItemSourceNoLock(UIComponentId componentId, object?[] dynamicParameters)
    {
        // The collection index, not the property one: an items binding compiles as a ComponentCollection with no property twin.
        if (!View.Bindings.TryGetCollection(componentId, out CompiledUIBinding? binding))
            throw new InvalidOperationException($"Component '{componentId}' does not bind an item collection.");

        CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, dynamicParameters);

        if (resolution.Source.Kind != CompiledUIBindingSourceKind.Controller || resolution.Path.Count == 0)
            throw new InvalidOperationException($"Component '{componentId}' does not bind a windowed source.");

        PathSegment window = resolution.Path[^1];

        if (!IsWindowSegment(window))
            throw new InvalidOperationException($"Component '{componentId}' binds '{resolution.Path}', which does not address a source window.");

        RecursivePath sourcePath = resolution.Path.Take(resolution.Path.Count - 1);
        UIItemSourceBase source = TryGetControllerValue(sourcePath) as UIItemSourceBase
            ?? throw new InvalidOperationException($"Path '{sourcePath}' does not resolve to an item source.");

        if (ReadMaxWindowSizeNoLock(componentId) is int maxWindowSize)
            source.ApplyHostMaxWindowSize(maxWindowSize);

        return source;
    }

    private int? ReadMaxWindowSizeNoLock(UIComponentId componentId)
        => View.State.TryGetValue(componentId, IItemsHostComponent.MaxWindowSizeProperty, out CompiledUIPropertyValue? value) && value.Value is int size && size > 0
            ? size
            : null;

    internal void ApplyConfiguredSourceLimitsNoLock()
    {
        ConfiguredSourceLimit[] limits = GetConfiguredSourceLimitsNoLock();

        for (var i = 0; i < limits.Length; i++)
        {
            if (TryGetControllerValue(limits[i].SourcePath) is UIItemSourceBase source)
                source.ApplyHostMaxWindowSize(limits[i].MaxWindowSize);
        }
    }

    private ConfiguredSourceLimit[] GetConfiguredSourceLimitsNoLock()
    {
        if (_configuredSourceLimits is not null)
            return _configuredSourceLimits;

        IReadOnlyList<CompiledUIBinding> bindings = View.Bindings.All;
        List<ConfiguredSourceLimit>? found = null;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            if (binding.Kind != CompiledUIBindingKind.ComponentCollection || CompiledUIBindingParameterResolver.CountSlots(binding.Parameters) > 0)
                continue;

            if (ReadMaxWindowSizeNoLock(binding.Address.Component.Id) is not int maxWindowSize)
                continue;

            CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, []);

            if (resolution.Source.Kind != CompiledUIBindingSourceKind.Controller || resolution.Path.Count == 0 || !IsWindowSegment(resolution.Path[^1]))
                continue;

            (found ??= []).Add(new ConfiguredSourceLimit(resolution.Path.Take(resolution.Path.Count - 1), maxWindowSize));
        }

        _configuredSourceLimits = found is null ? [] : [.. found];

        return _configuredSourceLimits;
    }

    internal void ApplyConfiguredSourceLimitNoLock(CompiledUIBinding binding, RecursivePath windowPath)
    {
        if (windowPath.Count == 0 || !IsWindowSegment(windowPath[^1]))
            return;

        if (ReadMaxWindowSizeNoLock(binding.Address.Component.Id) is int maxWindowSize
            && TryGetControllerValue(windowPath.Take(windowPath.Count - 1)) is UIItemSourceBase source)
        {
            source.ApplyHostMaxWindowSize(maxWindowSize);
        }
    }

    /// <summary>Whether a path segment reads a source's window (<see cref="UIItemSourceBase.WindowProperty"/>), where a windowed host binds.</summary>
    private static bool IsWindowSegment(PathSegment segment)
        => segment.Kind == PathSegmentKind.Property && string.Equals(segment.Property, UIItemSourceBase.WindowProperty, StringComparison.Ordinal);

    /// <summary>
    /// Resolves the viewer's <c>Query</c> and the host's <c>ItemsView</c> rules into the query the source is asked to answer.
    /// </summary>
    /// <remarks>
    /// Resolved here, not on the client: a windowed host holds only part of the data, so only the source can answer filtering and sorting.
    /// </remarks>
    private UIItemsQuery BuildItemsQueryNoLock(UIComponentId componentId)
    {
        // The viewer's terms first: a sort chosen by a header outranks the authored one.
        UIItemsQuery query = ReadItemsQueryNoLock(componentId) ?? UIItemsQuery.Empty;

        CompiledUIItemsView? itemsView = ReadItemsViewNoLock(componentId);

        if (itemsView is null)
            return query.IsEmpty ? UIItemsQuery.Empty : query;

        List<UIItemFilterTerm> filters = [.. query.Filters];

        for (var i = 0; i < itemsView.Filters.Length; i++)
        {
            CompiledUIItemsFilter filter = itemsView.Filters[i];

            if (TryResolveRuleNoLock(filter.Source, out var sourceValue))
                filters.Add(new UIItemFilterTerm(filter.ItemProperty, filter.Operator, filter.Source.Source is null ? filter.Value : sourceValue));
        }

        List<UIItemSortTerm> sorts = [.. query.Sorts];
        List<int> priorities = [with(itemsView.Sorts.Length)];
        var authored = sorts.Count;

        for (var i = 0; i < itemsView.Sorts.Length; i++)
        {
            CompiledUIItemsSort sort = itemsView.Sorts[i];

            if (!TryResolveRuleNoLock(sort.Source, out _))
                continue;

            // Placed after every active rule of its priority or less: a stable order, as the client's Array.sort keeps equal priorities.
            var at = priorities.Count;

            while (at > 0 && priorities[at - 1] > sort.Priority)
                at--;

            priorities.Insert(at, sort.Priority);
            sorts.Insert(authored + at, new UIItemSortTerm(sort.ItemProperty, sort.Direction));
        }

        return filters.Count == 0 && sorts.Count == 0 && query.Search is null
            ? UIItemsQuery.Empty
            : new UIItemsQuery([.. filters], [.. sorts], query.Search);
    }

    /// <summary>The host's <c>ItemsView</c> — bound and resolved against the view, or authored as compiled; none where it has no rules.</summary>
    private CompiledUIItemsView? ReadItemsViewNoLock(UIComponentId componentId, object?[]? dynamicParameters = null)
    {
        if (!View.State.TryGetValue(componentId, IItemsComponent.ItemsViewProperty, out CompiledUIPropertyValue? propertyValue))
            return null;

        CompiledUIItemsView? itemsView = propertyValue.IsBind
            ? ResolveRuntimeValue(TryGetScopedBoundValueNoLock(new UIPropertyAddress(componentId, IItemsComponent.ItemsViewProperty), dynamicParameters ?? [])) as CompiledUIItemsView
            : propertyValue.Value as CompiledUIItemsView;

        return itemsView is { IsEmpty: false } ? itemsView : null;
    }

    /// <summary>
    /// Whether a viewer's query the page writes names a term its host does not offer: a filter on a property with an operator neither
    /// its <c>ItemsView</c>'s filters nor its <see cref="IItemsQueryTermsComponent.QueryTerms"/> name, a sort on a property neither
    /// names, or any regular expression, which the source would run as the page wrote it.
    /// </summary>
    /// <remarks>
    /// Judged as the page writes it, not as the window is read: a query the controller sets is the author's own, never refused. Refused
    /// whole rather than the term dropped: a window read under fewer terms than the viewer chose would show rows it filtered out.
    /// </remarks>
    private bool IsViewerQueryRefusedNoLock(UIComponentId componentId, object?[] dynamicParameters, CompiledUIBindingResolution resolution, UIItemsQuery query)
    {
        UIItemsQuery? current = resolution.Source.Kind == CompiledUIBindingSourceKind.Controller
            ? TryGetControllerValue(resolution.Path) as UIItemsQuery
            : ReadItemsQueryNoLock(componentId, dynamicParameters);

        if (query.IsEmpty && (current is null || current.IsEmpty))
            return false;

        CompiledUIItemsView? itemsView = ReadItemsViewNoLock(componentId, dynamicParameters);
        UIItemsQueryTerms? offered = View.State.TryGetValue(componentId, IItemsQueryTermsComponent.QueryTermsProperty, out CompiledUIPropertyValue? terms) && terms.Value is UIItemsQueryTerms declared
            ? declared
            : null;

        if (offered?.AllowSearch != true && !string.Equals(current?.Search, query.Search, StringComparison.Ordinal))
            return true;
        List<UIItemFilterTerm>? unofferedHeld = null;

        if (current is not null)
        {
            foreach (UIItemFilterTerm held in current.Filters)
            {
                if (!IsOfferedFilter(itemsView, offered, held))
                    (unofferedHeld ??= []).Add(held);
            }
        }

        foreach (UIItemFilterTerm filter in query.Filters)
        {
            if (IsOfferedFilter(itemsView, offered, filter))
                continue;

            if (!TryConsumeHeldFilter(unofferedHeld, filter))
                return true;
        }

        if (unofferedHeld is { Count: > 0 })
            return true;

        foreach (UIItemSortTerm sort in query.Sorts)
        {
            if (!(IsAuthoredSort(itemsView, sort) || offered?.Allows(sort) == true || IsHeldSort(current, sort)))
                return true;
        }

        return false;
    }

    private static bool IsOfferedFilter(CompiledUIItemsView? itemsView, UIItemsQueryTerms? offered, UIItemFilterTerm filter)
        => filter.Operator is not (UIComparisonOperator.Regex or UIComparisonOperator.RegexEach)
            && (IsAuthoredFilter(itemsView, filter) || offered?.Allows(filter) == true);

    private static bool IsAuthoredFilter(CompiledUIItemsView? itemsView, UIItemFilterTerm term)
    {
        if (itemsView is null)
            return false;

        foreach (CompiledUIItemsFilter filter in itemsView.Filters)
        {
            if (filter.Operator == term.Operator && string.Equals(filter.ItemProperty, term.ItemProperty, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool TryConsumeHeldFilter(List<UIItemFilterTerm>? unofferedHeld, UIItemFilterTerm incoming)
    {
        if (unofferedHeld is null)
            return false;

        for (var i = 0; i < unofferedHeld.Count; i++)
        {
            if (SameFilterTerm(unofferedHeld[i], incoming))
            {
                unofferedHeld.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    private static bool SameFilterTerm(UIItemFilterTerm held, UIItemFilterTerm incoming)
        => held.Operator == incoming.Operator
            && string.Equals(held.ItemProperty, incoming.ItemProperty, StringComparison.Ordinal)
            && SameFilterValue(held.Value, incoming.Value);

    private static bool SameFilterValue(object? heldValue, object? incomingValue)
    {
        var left = UnwrapFilterValue(heldValue);
        var right = UnwrapFilterValue(incomingValue);

        if (left is null || right is null)
            return left is null && right is null;

        if (Equals(left, right))
            return true;

        if (IsFilterNumber(left) || IsFilterNumber(right))
            return IsFilterNumber(left) && IsFilterNumber(right) && SameFilterNumber(left, right);

        if (left is bool || right is bool)
            return false;

        return right is string && left is not string && RecursiveValueCoercion.TryCoerce(right, left.GetType(), out var coerced) && Equals(left, coerced);
    }

    private static object? UnwrapFilterValue(object? value)
        => value is JsonElement element
            ? element.ValueKind is JsonValueKind.Array or JsonValueKind.Object
                ? element.GetRawText()
                : ObjectToInferredTypesConverter.ToInferredValue(element)
            : value;

    private static bool IsFilterNumber(object value)
        => value is sbyte or byte or short or ushort or int or uint or long or ulong or float or double or decimal;

    private static bool SameFilterNumber(object left, object right)
        => left is not (float or double) && right is not (float or double)
            ? Convert.ToDecimal(left, CultureInfo.InvariantCulture) == Convert.ToDecimal(right, CultureInfo.InvariantCulture)
            : Convert.ToDouble(left, CultureInfo.InvariantCulture) == Convert.ToDouble(right, CultureInfo.InvariantCulture);

    private static bool IsAuthoredSort(CompiledUIItemsView? itemsView, UIItemSortTerm term)
    {
        if (itemsView is null)
            return false;

        foreach (CompiledUIItemsSort sort in itemsView.Sorts)
        {
            if (string.Equals(sort.ItemProperty, term.ItemProperty, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool IsHeldSort(UIItemsQuery? current, UIItemSortTerm term)
    {
        if (current is null)
            return false;

        foreach (UIItemSortTerm held in current.Sorts)
        {
            if (held.Direction == term.Direction && string.Equals(held.ItemProperty, term.ItemProperty, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The viewer's terms on the host: bound, they're read through the binding; unbound, the authored value — a windowed host
    /// must bind, since an unbound change never reaches here.
    /// </summary>
    private UIItemsQuery? ReadItemsQueryNoLock(UIComponentId componentId, object?[]? dynamicParameters = null)
    {
        if (!View.State.TryGetValue(componentId, IItemsComponent.QueryProperty, out CompiledUIPropertyValue? propertyValue))
            return null;

        return propertyValue.IsBind
            ? TryGetScopedBoundValueNoLock(new UIPropertyAddress(componentId, IItemsComponent.QueryProperty), dynamicParameters ?? []) as UIItemsQuery
            : propertyValue.Value as UIItemsQuery;
    }

    private object? TryGetScopedBoundValueNoLock(UIPropertyAddress address, object?[] dynamicParameters)
    {
        if (!View.Bindings.TryGetProperty(address, out CompiledUIBinding? binding))
            return null;

        var dynamicCount = CompiledUIBindingParameterResolver.CountDynamic(binding.Parameters);

        if (dynamicParameters.Length < dynamicCount)
            return null;

        for (var i = 0; i < dynamicCount; i++)
        {
            if (dynamicParameters[i] is not string { Length: > 0 })
                return null;
        }

        CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, TakeDynamicParameters(dynamicParameters, dynamicCount));

        if (resolution.Source.Kind == CompiledUIBindingSourceKind.Controller)
            return TryGetControllerValue(resolution.Path);

        return resolution.Source.Kind == CompiledUIBindingSourceKind.ComponentItems
            && resolution.Source.ComponentId is UIComponentId hostId
            && View.State.TryGetValue(hostId, IItemsComponent.ItemsProperty, out CompiledUIPropertyValue? items)
            && !items.IsBind
            && items.Value is IEnumerable declared
            && TryReadDeclaredValue(declared, resolution.Path, out var declaredValue)
                ? declaredValue
                : null;
    }

    /// <summary>
    /// Whether a rule is active, and the value its source currently holds.
    /// </summary>
    private bool TryResolveRuleNoLock(CompiledUIItemsRuleSource source, out object? sourceValue)
    {
        sourceValue = null;

        if (source.Source is not UIPropertyAddress address)
            return true;

        sourceValue = TryGetRuleSourceValueNoLock(address);

        return UIComparisonEvaluator.Evaluate(sourceValue, source.ActiveOperator, source.ActiveValue);
    }

    /// <summary>The controller value behind a rule's source component property.</summary>
    /// <remarks>
    /// Only a bound source can be read; parameterized bindings are refused, since a host's rules belong to the host, not a row.
    /// </remarks>
    private object? TryGetRuleSourceValueNoLock(UIPropertyAddress address)
        => TryGetRuleSourcePathNoLock(address, out RecursivePath? path) ? TryGetControllerValue(path) : null;

    private bool TryGetRuleSourcePathNoLock(UIPropertyAddress address, [NotNullWhen(true)] out RecursivePath? path)
    {
        path = null;

        if (!View.Bindings.TryGetProperty(address, out CompiledUIBinding? binding)
            || CompiledUIBindingParameterResolver.CountSlots(binding.Parameters) > 0)
        {
            return false;
        }

        CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, []);

        if (resolution.Source.Kind != CompiledUIBindingSourceKind.Controller)
            return false;

        path = resolution.Path;
        return true;
    }

    /// <summary>
    /// Notes every windowed host whose rules read the path that just changed, since what it holds was read under rules no longer valid.
    /// </summary>
    /// <remarks>
    /// Server-side on purpose: a rule can change from a command the client never observes, not only from a visible search box.
    /// </remarks>
    private void MarkChangedItemWindowRulesNoLock(RecursivePath path)
    {
        List<WindowedRuleHost> hosts = GetWindowedRuleHostsNoLock();
        var invalidateHosts = false;

        for (var i = 0; i < hosts.Count; i++)
        {
            WindowedRuleHost host = hosts[i];

            if (host.ItemsViewPath is not null && IsSameOrDescendantPath(path, host.ItemsViewPath))
                invalidateHosts = true;

            for (var j = 0; j < host.RulePaths.Length; j++)
            {
                // The rule's own path or one enclosing it: replacing an object replaces every value inside it.
                if (!IsSameOrDescendantPath(path, host.RulePaths[j]))
                    continue;

                HashSet<UIComponentId> dirty = _dirtyItemWindows ??= [];

                if (dirty.Add(host.ComponentId) && dirty.Count == 1 && !_suppressDirtySignal)
                    NotifyPendingWork();

                break;
            }
        }

        if (invalidateHosts)
            _windowedRuleHosts = null;
    }

    private List<WindowedRuleHost> GetWindowedRuleHostsNoLock()
    {
        if (_windowedRuleHosts is not null)
            return _windowedRuleHosts;

        _windowedRuleHosts = [];

        IReadOnlyList<CompiledUIBinding> bindings = View.Bindings.All;

        for (var i = 0; i < bindings.Count; i++)
        {
            CompiledUIBinding binding = bindings[i];

            if (binding.Kind != CompiledUIBindingKind.ComponentCollection || CompiledUIBindingParameterResolver.CountSlots(binding.Parameters) > 0)
                continue;

            UIComponentId componentId = binding.Address.Component.Id;

            if (!IsWindowedSourceBindingNoLock(binding) || TryGetRulePathsNoLock(componentId, out RecursivePath? itemsViewPath) is not RecursivePath[] rulePaths)
                continue;

            _windowedRuleHosts.Add(new WindowedRuleHost(componentId, ReadWindowSizeNoLock(componentId), rulePaths, itemsViewPath));
        }

        return _windowedRuleHosts;
    }

    private bool IsWindowedSourceBindingNoLock(CompiledUIBinding binding)
    {
        CompiledUIBindingResolution resolution = View.Bindings.Resolve(binding, []);

        return resolution.Source.Kind == CompiledUIBindingSourceKind.Controller
            && resolution.Path.Count > 0
            && IsWindowSegment(resolution.Path[^1]);
    }

    private RecursivePath[]? TryGetRulePathsNoLock(UIComponentId componentId, out RecursivePath? itemsViewPath)
    {
        List<RecursivePath> paths = [];

        // The viewer's terms, when bound: a window read under the old ones is stale the moment they change.
        if (TryGetRuleSourcePathNoLock(new UIPropertyAddress(componentId, IItemsComponent.QueryProperty), out RecursivePath? queryPath))
            paths.Add(queryPath);

        if (TryGetRuleSourcePathNoLock(new UIPropertyAddress(componentId, IItemsComponent.ItemsViewProperty), out itemsViewPath))
            paths.Add(itemsViewPath);

        if (ReadItemsViewNoLock(componentId) is { } itemsView)
        {
            for (var i = 0; i < itemsView.Filters.Length; i++)
                AppendRulePathNoLock(paths, itemsView.Filters[i].Source);

            for (var i = 0; i < itemsView.Sorts.Length; i++)
                AppendRulePathNoLock(paths, itemsView.Sorts[i].Source);
        }

        return paths.Count == 0 ? null : [.. paths];
    }

    private void AppendRulePathNoLock(List<RecursivePath> paths, CompiledUIItemsRuleSource source)
    {
        if (source.Source is UIPropertyAddress address && TryGetRuleSourcePathNoLock(address, out RecursivePath? path))
            paths.Add(path);
    }

    private int ReadWindowSizeNoLock(UIComponentId componentId)
        => View.State.TryGetValue(componentId, IItemsHostComponent.WindowSizeProperty, out CompiledUIPropertyValue? value) && value.Value is int size && size > 0
            ? size
            : DefaultRuleWindowSize;

    private List<UIComponentId>? DrainDirtyItemWindowsNoLock()
    {
        if (_dirtyItemWindows is not { Count: > 0 })
            return null;

        List<UIComponentId> drained = [.. _dirtyItemWindows];

        _dirtyItemWindows.Clear();

        return drained;
    }

    /// <summary>
    /// Appends what re-reading the invalidated windows produced to the change set the drain that found them stale took, taken in a turn
    /// of its own.
    /// </summary>
    private Task<ServerChangeSet> AppendItemWindowReloadsAsync(ServerChangeSet changes, List<UIComponentId>? staleWindows, DrainTarget target, CancellationToken cancellationToken)
        => AppendItemWindowReloadsAsync(changes, staleWindows, target, reportTo: null, cancellationToken);

    /// <summary>
    /// Appends the re-reads, a failed one shown to <paramref name="reportTo"/> — the page whose request found the windows stale — and
    /// only said in the log where there is none.
    /// </summary>
    private async Task<ServerChangeSet> AppendItemWindowReloadsAsync(ServerChangeSet changes, List<UIComponentId>? staleWindows, DrainTarget target, UIHandle? reportTo, CancellationToken cancellationToken)
    {
        if (staleWindows is null)
            return changes;

        // Outside every turn: the source's read may await this runtime.
        await ReloadItemWindowsAsync(staleWindows, reportTo, cancellationToken).ConfigureAwait(false);

        ServerChangeSet reloaded = await TakeReloadedTurnAsync(target, cancellationToken).ConfigureAwait(false);

        return changes.Append(reloaded);
    }

    /// <summary>The handle an instance is attached under now; null for none, or for an instance no longer attached.</summary>
    private UIHandle? AttachedHandle(string? instanceId)
        => _connections.TryGetHandle(instanceId);

    /// <summary>
    /// Reads each invalidated window again from the start, since a changed filter makes the previous offset meaningless; a read that
    /// fails is shown to <paramref name="reportTo"/> where there is one.
    /// </summary>
    private async Task ReloadItemWindowsAsync(List<UIComponentId> components, UIHandle? reportTo, CancellationToken cancellationToken)
    {
        for (var i = 0; i < components.Count; i++)
        {
            UIComponentId componentId = components[i];
            UIItemSourceBase source;
            UIItemsQuery query;
            UIItemAnchor anchor;
            int count;

            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                source = ResolveItemSourceNoLock(componentId, []);

                // Read on this very flow (the author's read wrote a rule source), it would wait for itself: left for the next drain.
                if (source.IsReadOnThisFlow)
                {
                    HashSet<UIComponentId> dirty = _dirtyItemWindows ??= [];

                    if (dirty.Add(componentId) && dirty.Count == 1 && !_suppressDirtySignal)
                        NotifyPendingWork();

                    continue;
                }

                query = BuildItemsQueryNoLock(componentId);
                anchor = ReadWindowReloadAnchorNoLock(componentId);
                // The size the page last asked for — a page size the viewer chose — else the host's own.
                count = source.ReplacingCount ?? ReadWindowSizeNoLock(componentId);
            }
            catch (InvalidOperationException)
            {
                // The host no longer resolves to a source; a rule change is not the place to report that.
                continue;
            }
            finally
            {
                _ = _stateLock.Release();
            }

            try
            {
                await source
                    .LoadWindowAsync(new UIItemWindowRequest(anchor, count, UIItemWindowMode.Replace, query), cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                await ReportReloadFailureAsync(exception, reportTo, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>A re-read's failure: shown to the page whose request found the window stale, only handled where there is none.</summary>
    private async Task ReportReloadFailureAsync(Exception exception, UIHandle? reportTo, CancellationToken cancellationToken)
    {
        if (reportTo is null)
            _ = await HandleRuntimeExceptionAsync(exception, "ReloadItemWindow", commandRequest: null, clientChangeSet: null, cancellationToken).ConfigureAwait(false);
        else
            await ReportFailureAsync(reportTo, exception, "ReloadItemWindow", changeSet: null, cancellationToken).ConfigureAwait(false);
    }

    private UIItemAnchor ReadWindowReloadAnchorNoLock(UIComponentId componentId)
        => View.State.TryGetValue(componentId, IScrollableComponent.ScrollAnchorProperty, out CompiledUIPropertyValue? value)
            && (value.IsBind
                ? ResolveRuntimeValue(TryGetRuleSourceValueNoLock(new UIPropertyAddress(componentId, IScrollableComponent.ScrollAnchorProperty)))
                : value.Value) is UIScrollAnchor.End
            ? UIItemAnchor.End
            : UIItemAnchor.Start;

    /// <summary>
    /// Takes what the re-reads queued, for the same caller the drain that found the windows stale was for; a window a re-read left
    /// stale waits for the next drain.
    /// </summary>
    private async Task<ServerChangeSet> TakeReloadedTurnAsync(DrainTarget target, CancellationToken cancellationToken)
    {
        ServerChangeSet reloaded;
        UIUpdateDispatcher.InlineDispatch flushDispatch;

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DrainControllerChangesNoLock();

            reloaded = TakePendingUpdatesNoLock(target, out flushDispatch);
        }
        finally
        {
            _ = _stateLock.Release();
        }

        if (flushDispatch.HasWork)
            await _dispatcher.CompleteInlineAsync(this, flushDispatch, cancellationToken).ConfigureAwait(false);

        return reloaded;
    }

    /// <summary>
    /// Recognizes a client write that lands inside a source's realized window, which the source must apply rather than the runtime.
    /// </summary>
    private bool TryResolveSourceWriteNoLock(ClientValueUIUpdate update, CompiledUIBindingResolution resolution, [NotNullWhen(true)] out PendingSourceWrite? pending)
    {
        pending = null;

        RecursivePath path = resolution.Path;

        // "<source>.Items["key"].Property" is the shortest shape that can carry a write.
        if (path.Count < 3)
            return false;

        PathSegment property = path[^1];
        PathSegment key = path[^2];
        PathSegment window = path[^3];

        if (property.Kind != PathSegmentKind.Property || key.Kind != PathSegmentKind.Key || !IsWindowSegment(window))
            return false;

        if (TryGetControllerValue(path.Take(path.Count - 3)) is not UIItemSourceBase source)
            return false;

        pending = new PendingSourceWrite(
            source,
            resolution.Binding,
            update,
            key.Key,
            property.Property,
            update.Value,
            path
        );

        return true;
    }

    /// <summary>
    /// Hands each held-aside write to its source, answering with the item's actual value for each write the source refuses; one it
    /// accepts is held as an inline write is, so the writer is not sent its own value back.
    /// </summary>
    private async Task<List<ServerUIUpdate>?> ApplySourceWritesAsync(List<PendingSourceWrite> writes, string writerInstanceId, CancellationToken cancellationToken)
    {
        List<ServerUIUpdate>? refusals = null;

        for (var i = 0; i < writes.Count; i++)
        {
            PendingSourceWrite write = writes[i];

            var accepted = await write.Source
                .TryWriteAsync(write.ItemKey, write.ItemProperty, write.Value, cancellationToken)
                .ConfigureAwait(false);

            await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!accepted)
                {
                    NoteRefusedWriteNoLock(writerInstanceId, write.Update.Address);
                    _host.Metrics.ValueRefused("refused");

                    if (write.Binding.Mode != UIBindingMode.OneWayToSource)
                        (refusals ??= []).Add(BuildServerValueNoLock(write.Binding, write.Path, BindingKeys(write.Update, write.Binding)));

                    continue;
                }

                ForgetRefusedWriteNoLock(writerInstanceId, write.Update.Address);
                HoldWrittenValueNoLock(new ClientValueUIUpdate { Address = write.Update.Address, Value = write.Value }, write.Binding, writerInstanceId);
                DrainControllerChangesNoLock();

                if (ClearRejectionNoLock(write.Update) is { } cleared)
                    (refusals ??= []).Add(cleared);
            }
            finally
            {
                _ = _stateLock.Release();
            }
        }

        return refusals;
    }
}
