using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NE.Standard.UI.Abstractions.Effects;
using NE.Standard.UI.Abstractions.Navigation;
using NE.Standard.UI.Controllers;
using NE.Standard.UI.Hosting;
using NE.Standard.UI.Navigation;
using NE.Standard.UI.Shell.Commands;
using NE.Standard.UI.Shell.Controllers;
using NE.Standard.UI.Shell.Runtime;
using NE.Standard.UI.Shell.Updates.Server;

namespace NE.Standard.UI.Runtime;

internal sealed partial class UIRuntime
{
    private const string NavigatedOperation = "Navigated";

    /// <inheritdoc />
    public async Task<UICommandExecutionResult> NavigateInPlaceAsync(UIHandle invoker, UINavigationRequest navigation, CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        EnsureStarted();

        ArgumentNullException.ThrowIfNull(invoker);
        ArgumentNullException.ThrowIfNull(navigation);
        navigation.Validate();

        // In a command's turn, as a leave is: the hook reads and writes the controller as a command does.
        return await InCommandTurnAsync(invoker, async cancellation =>
        {
            invoker.Instance.RefreshNavigation(navigation);

            UICommandResult result = await RunNavigatedAsync(navigation, cancellation).ConfigureAwait(false);
            ServerChangeSet changes = await AnswerAsync(invoker.Instance.Id, cancellation).ConfigureAwait(false);

            // Answered, never pushed: the page applies it as the answer to its own going back.
            return new UICommandExecutionResult
            {
                Command = result,
                Changes = changes
            };
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The controller's navigation hook; one that fails is reported as a failed command is.</summary>
    private async Task<UICommandResult> RunNavigatedAsync(UINavigationRequest navigation, CancellationToken cancellationToken)
    {
        if (Controller is not IUIControllerLifecycle && _queryParameters.Length == 0)
            return UICommandResult.Ok();

        try
        {
            await ApplyNavigationQueryParametersAsync(navigation, cancellationToken).ConfigureAwait(false);

            if (Controller is IUIControllerLifecycle lifecycle)
                await lifecycle.NavigatedAsync(navigation, cancellationToken).ConfigureAwait(false);

            return UICommandResult.Ok();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            RuntimeExceptionResult error = await HandleRuntimeExceptionAsync(exception, NavigatedOperation, commandRequest: null, clientChangeSet: null, cancellationToken).ConfigureAwait(false);

            return ResolveCommandResult(error, exception);
        }
    }

    private void RefreshInvokerNavigationFromEffects(UIHandle invoker, ClientEffect[] effects)
    {
        for (var i = 0; i < effects.Length; i++)
        {
            IReadOnlyDictionary<string, object?>? parameters = effects[i] switch
            {
                ReplaceAddressEffect replace => replace.Parameters,
                PushAddressEffect push => push.Parameters,
                _ => null
            };

            if (parameters is null)
                continue;

            UINavigationRequest current = invoker.Instance.Navigation;
            UINavigationRequest candidate = new()
            {
                Route = current.Route,
                Parameters = parameters.Count == 0 ? null : parameters
            };

            if (!_application.Routes.TryGetEntry(current.Route, out UIRouteEntry? routeEntry)
                || UIHost.SameRouteIdentity(routeEntry.Definition, current, candidate))
            {
                invoker.Instance.RefreshNavigation(candidate);
            }
        }
    }

    private void RefreshViewerNavigationsFromQueryPatch(IReadOnlyDictionary<string, object?> patch)
    {
        IReadOnlyList<UIHandle> viewers = ViewerHandles;

        for (var i = 0; i < viewers.Count; i++)
        {
            UINavigationRequest current = viewers[i].Instance.Navigation;
            Dictionary<string, object?> merged = [with(StringComparer.Ordinal)];

            if (current.Parameters is { Count: > 0 } existing)
            {
                foreach (KeyValuePair<string, object?> entry in existing)
                {
                    if (entry.Value is not null)
                        merged[entry.Key] = entry.Value;
                }
            }

            foreach (KeyValuePair<string, object?> entry in patch)
            {
                if (entry.Value is null)
                    _ = merged.Remove(entry.Key);
                else
                    merged[entry.Key] = entry.Value;
            }

            viewers[i].Instance.RefreshNavigation(new UINavigationRequest
            {
                Route = current.Route,
                Parameters = merged.Count == 0 ? null : merged
            });
        }
    }
}
