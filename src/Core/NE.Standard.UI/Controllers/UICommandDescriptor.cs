using System.Collections.Generic;
using System.Linq;
using NE.Standard.UI.Primitives.Annotations;
using NE.Standard.UI.Primitives.Security;
using NE.Standard.UI.Shell.Commands;

namespace NE.Standard.UI.Controllers;

internal sealed class UICommandDescriptor : IUICommandMetadata
{
    public required string Name { get; init; }
    public required UICommandInvoker Invoker { get; init; }
    public required UIAccessRule[] AccessRules { get; init; }
    public required UICommandConcurrencyMode ConcurrencyMode { get; init; }
    public int MaxConcurrent { get; init; } = 1;
    public bool ShowsPending { get; init; } = true;
    public bool? AllowAnonymous { get; init; }
    public required IUICommandFilter[] Filters { get; init; }

    IReadOnlyList<UIAccessRule> IUICommandMetadata.AccessRules => AccessRules;

    public IReadOnlyList<string> Parameters => Invoker.ParameterNames;

    /// <summary>The parameters a press must supply, which the view compiler checks each event against.</summary>
    public IReadOnlyList<string> RequiredParameters => Invoker.RequiredParameterNames;

    private volatile OrderedRun? _ordered;

    /// <summary>The global, route and method filters in one run, ordered once per global and route set; ties keep global, route, then method.</summary>
    public IUICommandFilter[] OrderedFilters(IUICommandFilter[] globalFilters, IUICommandFilter[] routeFilters)
    {
        OrderedRun? cached = _ordered;

        if (cached is not null && ReferenceEquals(cached.Global, globalFilters) && ReferenceEquals(cached.Route, routeFilters))
            return cached.Filters;

        IUICommandFilter[] filters = [.. globalFilters, .. routeFilters, .. Filters];

        // A stable sort: filters of one order keep their attachment order.
        filters = [.. filters.OrderBy(static filter => filter.Order)];
        _ordered = new OrderedRun(globalFilters, routeFilters, filters);

        return filters;
    }

    private sealed record OrderedRun(IUICommandFilter[] Global, IUICommandFilter[] Route, IUICommandFilter[] Filters);
}
